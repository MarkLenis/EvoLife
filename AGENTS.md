# AGENTS.md

## Repository overview

EvoLife is a Unity project. Runtime and gameplay code is primarily under `Assets/`; project configuration is under `ProjectSettings/` and `Packages/`. Generated directories such as `Library/`, `TempCliCompile/`, `Logs/`, `Build/`, and `Dist/` should generally not be edited manually.

## Working guidelines

- Preserve existing project conventions and keep changes focused.
- Prefer editing source assets and scripts under `Assets/` rather than generated output.
- Do not commit generated build artifacts, local editor state, or logs unless explicitly requested.
- Before changing behavior, inspect related tests under `tests/` and existing documentation under `Docs/`.
- For Unity changes, validate with the narrowest relevant EditMode or PlayMode test available, then report any validation limitations.

## Git hygiene

- Avoid destructive commands and unrelated cleanup.
- Keep commits small and descriptive when commits are requested.
- Review the diff before handing work back.
