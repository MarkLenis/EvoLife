#!/usr/bin/env python3
"""Local, read-only dashboard for EvoLife ML-Agents training results."""

from __future__ import annotations

import argparse
import csv
import io
import json
import math
import re
import subprocess
import sys
import time
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import parse_qs, urlparse

import yaml
from tensorboard.backend.event_processing.event_accumulator import EventAccumulator


DASHBOARD_DIR = Path(__file__).resolve().parent
PROJECT_ROOT = DASHBOARD_DIR.parents[1]
DEFAULT_RESULTS = PROJECT_ROOT / "Training" / "results"
RUN_PATTERN = re.compile(r"^(?P<prefix>.+)_stage(?P<stage>\d+)$")
MAX_POINTS = 240

CHART_TAGS = {
    "reward": "Environment/Cumulative Reward",
    "episode_length": "Environment/Episode Length",
    "policy_loss": "Losses/Policy Loss",
    "value_loss": "Losses/Value Loss",
    "entropy": "Policy/Entropy",
    "learning_rate": "Policy/Learning Rate",
}


def safe_float(value):
    try:
        value = float(value)
        return value if math.isfinite(value) else None
    except (TypeError, ValueError):
        return None


def load_yaml(path: Path):
    try:
        with path.open("r", encoding="utf-8") as stream:
            return yaml.safe_load(stream) or {}
    except (OSError, yaml.YAMLError):
        return {}


def sample_points(events, limit=MAX_POINTS):
    if len(events) <= limit:
        chosen = events
    else:
        stride = (len(events) - 1) / (limit - 1)
        chosen = [events[round(index * stride)] for index in range(limit)]
    return [[item.step, safe_float(item.value), safe_float(item.wall_time)] for item in chosen]


def process_snapshot():
    names = {"python.exe": 0, "mlagents-learn.exe": 0, "evolifetraining.exe": 0}
    try:
        result = subprocess.run(
            ["tasklist", "/fo", "csv", "/nh"], capture_output=True, text=True,
            timeout=3, creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0), check=False
        )
        for row in csv.reader(io.StringIO(result.stdout)):
            if row:
                key = row[0].lower()
                if key in names:
                    names[key] += 1
    except (OSError, subprocess.SubprocessError):
        pass
    return {
        # Do not count arbitrary python.exe processes: the dashboard itself is one.
        "trainer": names["mlagents-learn.exe"] > 0 or names["evolifetraining.exe"] > 0,
        "unity_environments": names["evolifetraining.exe"],
    }


def gpu_snapshot():
    command = [
        "nvidia-smi", "--query-gpu=name,utilization.gpu,memory.used,memory.total,temperature.gpu",
        "--format=csv,noheader,nounits"
    ]
    try:
        result = subprocess.run(
            command, capture_output=True, text=True, timeout=3,
            creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0), check=False
        )
        first = next(csv.reader(io.StringIO(result.stdout)), None)
        if first and len(first) >= 5:
            return {
                "available": True,
                "name": first[0].strip(),
                "utilization": safe_float(first[1]),
                "memory_used_mb": safe_float(first[2]),
                "memory_total_mb": safe_float(first[3]),
                "temperature_c": safe_float(first[4]),
            }
    except (OSError, subprocess.SubprocessError, StopIteration):
        pass
    return {"available": False}


class DashboardData:
    def __init__(self, results_dir: Path):
        self.results_dir = results_dir.resolve()

    def runs(self):
        groups = {}
        if not self.results_dir.is_dir():
            return []
        for folder in self.results_dir.iterdir():
            if not folder.is_dir():
                continue
            match = RUN_PATTERN.match(folder.name)
            prefix = match.group("prefix") if match else folder.name
            stage = int(match.group("stage")) if match else 0
            event_files = list(folder.glob("*/events.out.tfevents.*"))
            if not event_files:
                continue
            modified = max(item.stat().st_mtime for item in event_files)
            entry = groups.setdefault(prefix, {"prefix": prefix, "stages": [], "modified": 0})
            entry["stages"].append({"run_id": folder.name, "stage": stage, "modified": modified})
            entry["modified"] = max(entry["modified"], modified)
        output = []
        for entry in groups.values():
            entry["stages"].sort(key=lambda item: (item["stage"], item["run_id"]))
            entry["latest_run"] = max(entry["stages"], key=lambda item: item["modified"])["run_id"]
            output.append(entry)
        return sorted(output, key=lambda item: item["modified"], reverse=True)

    def _resolve_prefix(self, prefix):
        groups = self.runs()
        if not groups:
            return None, []
        selected = next((item for item in groups if item["prefix"] == prefix), groups[0])
        return selected, groups

    def snapshot(self, prefix=None):
        selected, groups = self._resolve_prefix(prefix)
        now = time.time()
        processes = process_snapshot()
        response = {
            "generated_at": now,
            "results_dir": str(self.results_dir),
            "groups": groups,
            "selected_prefix": selected["prefix"] if selected else None,
            "processes": processes,
            "gpu": gpu_snapshot(),
            "stages": [],
            "active": False,
        }
        if not selected:
            return response

        for stage_ref in selected["stages"]:
            run_dir = self.results_dir / stage_ref["run_id"]
            config = load_yaml(run_dir / "configuration.yaml")
            behavior_configs = config.get("behaviors", {}) or {}
            stage_data = {
                "run_id": stage_ref["run_id"],
                "stage": stage_ref["stage"],
                "modified": stage_ref["modified"],
                "behaviors": [],
                "complete": False,
            }
            for behavior_dir in sorted(run_dir.iterdir()):
                if not behavior_dir.is_dir() or not list(behavior_dir.glob("events.out.tfevents.*")):
                    continue
                behavior_name = behavior_dir.name
                behavior_config = behavior_configs.get(behavior_name, {}) or {}
                max_steps = int(behavior_config.get("max_steps", 0) or 0)
                behavior = {
                    "name": behavior_name,
                    "label": "Prey" if "herbivore" in behavior_name.lower() else "Predator" if "predator" in behavior_name.lower() else behavior_name,
                    "max_steps": max_steps,
                    "step": 0,
                    "progress": 0,
                    "latest": {},
                    "charts": {},
                    "steps_per_second": None,
                    "eta_seconds": None,
                }
                try:
                    accumulator = EventAccumulator(str(behavior_dir), size_guidance={"scalars": 0})
                    accumulator.Reload()
                    scalar_tags = set(accumulator.Tags().get("scalars", []))
                    for key, tag in CHART_TAGS.items():
                        if tag not in scalar_tags:
                            continue
                        events = accumulator.Scalars(tag)
                        if not events:
                            continue
                        behavior["charts"][key] = sample_points(events)
                        behavior["latest"][key] = safe_float(events[-1].value)
                        behavior["step"] = max(behavior["step"], int(events[-1].step))
                        if key == "reward" and len(events) > 1:
                            elapsed = events[-1].wall_time - events[0].wall_time
                            advanced = events[-1].step - events[0].step
                            if elapsed > 0 and advanced > 0:
                                behavior["steps_per_second"] = advanced / elapsed
                except (OSError, KeyError, ValueError, EOFError):
                    behavior["read_warning"] = "Event file is currently being written; retrying on next refresh."
                if max_steps:
                    behavior["progress"] = min(1.0, behavior["step"] / max_steps)
                    if behavior["steps_per_second"] and behavior["step"] < max_steps:
                        behavior["eta_seconds"] = (max_steps - behavior["step"]) / behavior["steps_per_second"]
                stage_data["behaviors"].append(behavior)
            stage_data["complete"] = (
                bool(stage_data["behaviors"])
                and all(item["progress"] >= 1.0 for item in stage_data["behaviors"])
                and bool(list(run_dir.glob("*.onnx")))
            )
            response["stages"].append(stage_data)

        latest_modified = max((item["modified"] for item in selected["stages"]), default=0)
        # A recently appended TensorBoard event is the most reliable indication
        # across Windows launchers and restricted tasklist permissions.
        response["active"] = now - latest_modified < 180
        response["last_update_seconds"] = max(0, now - latest_modified) if latest_modified else None
        return response


class DashboardHandler(SimpleHTTPRequestHandler):
    server_version = "EvoLifeDashboard/1.0"

    def __init__(self, *args, directory=None, **kwargs):
        super().__init__(*args, directory=str(DASHBOARD_DIR), **kwargs)

    def do_GET(self):
        parsed = urlparse(self.path)
        if parsed.path == "/api/status":
            prefix = parse_qs(parsed.query).get("prefix", [None])[0]
            self.send_json(self.server.data.snapshot(prefix))
            return
        if parsed.path == "/api/health":
            self.send_json({"ok": True})
            return
        if parsed.path == "/":
            self.path = "/index.html"
        super().do_GET()

    def send_json(self, value):
        payload = json.dumps(value, separators=(",", ":"), allow_nan=False).encode("utf-8")
        self.send_response(200)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Cache-Control", "no-store")
        self.send_header("Content-Length", str(len(payload)))
        self.end_headers()
        self.wfile.write(payload)

    def log_message(self, fmt, *args):
        if self.path.startswith("/api/"):
            return
        super().log_message(fmt, *args)


def main():
    parser = argparse.ArgumentParser(description="EvoLife localhost training dashboard")
    parser.add_argument("--host", default="127.0.0.1")
    parser.add_argument("--port", type=int, default=8765)
    parser.add_argument("--results-dir", type=Path, default=DEFAULT_RESULTS)
    parser.add_argument("--snapshot", action="store_true", help="Print one JSON snapshot and exit")
    args = parser.parse_args()
    data = DashboardData(args.results_dir)
    if args.snapshot:
        print(json.dumps(data.snapshot(), indent=2, allow_nan=False))
        return 0
    server = ThreadingHTTPServer((args.host, args.port), DashboardHandler)
    server.data = data
    print(f"EvoLife training dashboard: http://{args.host}:{args.port}", flush=True)
    print(f"Reading results from: {data.results_dir}", flush=True)
    print("Press Ctrl+C to stop.", flush=True)
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        pass
    finally:
        server.server_close()
    return 0


if __name__ == "__main__":
    sys.exit(main())
