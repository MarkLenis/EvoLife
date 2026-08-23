[CmdletBinding()]
param(
    [ValidateSet(5, 6)]
    [int]$Stage = 5,
    [int]$Seed = 42,
    [ValidateRange(10, 3600)]
    [int]$SimulationSeconds = 120,
    [ValidateRange(1, 100)]
    [int]$TimeScale = 20,
    [string]$RunId = 'evolife_v3_spacing_stage5',
    [ValidateSet(2, 3)]
    [int]$SchemaVersion = 3,
    [string]$ConfigPath,
    [string]$EnvironmentPath,
    [string]$UnityPath,
    [string]$BuildPath,
    [switch]$Visual,
    [switch]$ProductionWorld,
    [ValidateRange(20, 3600)]
    [int]$SeasonSeconds = 300,
    [switch]$Rebuild
)

$ErrorActionPreference = 'Stop'
$env:PYTHONUTF8 = '1'
$env:PYTHONIOENCODING = 'utf-8'
if ([string]::IsNullOrWhiteSpace($env:PYTHONWARNINGS)) {
    $env:PYTHONWARNINGS = 'ignore:pkg_resources is deprecated as an API:UserWarning'
}

$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
if ($Visual -and -not $PSBoundParameters.ContainsKey('TimeScale')) {
    # A visible run defaults to real time so behavior is easy to follow.
    $TimeScale = 1
}
if ([string]::IsNullOrWhiteSpace($EnvironmentPath)) {
    $EnvironmentPath = Join-Path $root 'Training\.conda'
}
if ([string]::IsNullOrWhiteSpace($BuildPath)) {
    $BuildPath = Join-Path $root 'Training\build\EvoLifeTraining.exe'
}
$EnvironmentPath = [System.IO.Path]::GetFullPath($EnvironmentPath)
$BuildPath = [System.IO.Path]::GetFullPath($BuildPath)

$windowsTrainer = Join-Path $EnvironmentPath 'Scripts\mlagents-learn.exe'
$unixTrainer = Join-Path $EnvironmentPath 'bin\mlagents-learn'
$trainer = $windowsTrainer
if (-not (Test-Path -LiteralPath $windowsTrainer -PathType Leaf) -and
    (Test-Path -LiteralPath $unixTrainer -PathType Leaf)) {
    $trainer = $unixTrainer
}
if (-not (Test-Path -LiteralPath $trainer -PathType Leaf)) {
    throw "mlagents-learn was not found in $EnvironmentPath. Run setup_training_env.ps1 first."
}
$preexistingTrainingPythonIds = New-Object 'System.Collections.Generic.HashSet[int]'
Get-Process -Name 'python' -ErrorAction SilentlyContinue | ForEach-Object {
    if ($_.Path -and $_.Path.StartsWith($EnvironmentPath, [System.StringComparison]::OrdinalIgnoreCase)) {
        [void]$preexistingTrainingPythonIds.Add($_.Id)
    }
}

$sourceRun = Join-Path $root "Training\results\$RunId"
if (-not (Test-Path -LiteralPath $sourceRun -PathType Container)) {
    throw "Trained run does not exist: $sourceRun"
}
foreach ($behavior in @('EvoLifeHerbivore', 'EvoLifePredator')) {
    $checkpoint = Join-Path $sourceRun "$behavior\checkpoint.pt"
    if (-not (Test-Path -LiteralPath $checkpoint -PathType Leaf)) {
        throw "Final checkpoint is missing: $checkpoint"
    }
}

$sourceIsNewer = $false
if (Test-Path -LiteralPath $BuildPath -PathType Leaf) {
    $playerData = Join-Path (Split-Path -Parent $BuildPath) `
        ([System.IO.Path]::GetFileNameWithoutExtension($BuildPath) + '_Data')
    $runtimeAssembly = Join-Path $playerData 'Managed\EvoLife.AI.dll'
    $buildTimestamp = if (Test-Path -LiteralPath $runtimeAssembly -PathType Leaf) {
        (Get-Item -LiteralPath $runtimeAssembly).LastWriteTimeUtc
    }
    else {
        (Get-Item -LiteralPath $BuildPath).LastWriteTimeUtc
    }
    $newestRuntimeSource = Get-ChildItem -LiteralPath (Join-Path $root 'Assets\EvoLife') `
        -Recurse -File -Include '*.cs','*.shader','*.asmdef' |
        Sort-Object LastWriteTimeUtc -Descending |
        Select-Object -First 1
    $sourceIsNewer = $null -ne $newestRuntimeSource `
        -and $newestRuntimeSource.LastWriteTimeUtc -gt $buildTimestamp
    if ($sourceIsNewer) {
        Write-Host "Runtime source is newer than the player; rebuilding automatically."
    }
}
if ($Rebuild -or $sourceIsNewer -or -not (Test-Path -LiteralPath $BuildPath -PathType Leaf)) {
    & (Join-Path $PSScriptRoot 'build_training_environment.ps1') `
        -UnityPath $UnityPath `
        -OutputPath $BuildPath
}
if (-not (Test-Path -LiteralPath $BuildPath -PathType Leaf)) {
    throw "Training player does not exist: $BuildPath"
}

if ([string]::IsNullOrWhiteSpace($ConfigPath)) {
    $relativeConfig = if ($SchemaVersion -eq 3) {
        'Training\configs\imitation\combined.yaml'
    }
    else {
        'Training\configs\curriculum\combined.yaml'
    }
    $config = Join-Path $root $relativeConfig
}
else {
    $config = [System.IO.Path]::GetFullPath($ConfigPath)
}
if (-not (Test-Path -LiteralPath $config -PathType Leaf)) {
    throw "Training configuration does not exist: $config"
}

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$evaluationDirectory = Join-Path $root "Training\evaluation\stage$Stage-seed$Seed-$stamp"
$evaluationResults = Join-Path $evaluationDirectory 'results'
$stagedRun = Join-Path $evaluationResults $RunId
New-Item -ItemType Directory -Path $evaluationResults -Force | Out-Null

# ML-Agents resumes by run ID. Use a private copy so inference cannot alter the
# original checkpoints, event files, or configuration from the completed run.
Copy-Item -LiteralPath $sourceRun -Destination $stagedRun -Recurse -Force

$jsonPath = Join-Path $evaluationDirectory 'result.json'
$screenshotPath = Join-Path $evaluationDirectory 'screenshot.png'
$stdoutPath = Join-Path $evaluationDirectory 'mlagents.stdout.log'
$stderrPath = Join-Path $evaluationDirectory 'mlagents.stderr.log'
$arguments = @(
    $config,
    "--env=$BuildPath",
    "--run-id=$RunId",
    "--results-dir=$evaluationResults",
    '--num-envs=1',
    "--seed=$Seed",
    "--time-scale=$TimeScale",
    '--resume',
    '--inference',
    '--deterministic'
)
if ($Visual) {
    $arguments += @(
        '--width=1280',
        '--height=720',
        '--quality-level=2',
        '--target-frame-rate=60'
    )
}
else {
    $arguments += '--no-graphics'
}
$arguments += @(
    '--env-args',
    "--evolife-stage=$Stage",
    '--evolife-focus=combined',
    "--evolife-seed=$Seed",
    "--evolife-schema-version=$SchemaVersion",
    '--evolife-external-evaluation=true',
    "--evolife-evaluation-seconds=$SimulationSeconds",
    "--evolife-time-scale=$TimeScale",
    "--evolife-production-world=$($ProductionWorld.IsPresent -or $Visual.IsPresent)",
    "--evolife-season-seconds=$SeasonSeconds",
    "--evolife-model-id=$RunId",
    "--evolife-output=$jsonPath"
)
if ($Visual) {
    $arguments += @(
        '--evolife-visual=true',
        "--evolife-screenshot=$screenshotPath"
    )
}
$nativeArguments = $arguments | ForEach-Object {
    if ($_ -match '[\s"]') {
        '"' + ($_ -replace '"', '\"') + '"'
    }
    else {
        $_
    }
}

$mode = if ($Visual) { 'visual' } else { 'headless' }
Write-Host "Testing frozen run '$RunId' in stage $Stage ($mode, seed $Seed, $SimulationSeconds simulated seconds)"
Write-Host "Evaluation output: $evaluationDirectory"
$startInfo = New-Object System.Diagnostics.ProcessStartInfo
$startInfo.FileName = $trainer
$startInfo.Arguments = $nativeArguments -join ' '
$startInfo.UseShellExecute = $false
$startInfo.CreateNoWindow = $true
$startInfo.RedirectStandardOutput = $true
$startInfo.RedirectStandardError = $true
$process = New-Object System.Diagnostics.Process
$process.StartInfo = $startInfo
[void]$process.Start()
$stdoutTask = $process.StandardOutput.ReadToEndAsync()
$stderrTask = $process.StandardError.ReadToEndAsync()
$descendantIds = New-Object 'System.Collections.Generic.HashSet[int]'

function Update-EvaluatorDescendants {
    param([int]$RootProcessId, [System.Collections.Generic.HashSet[int]]$Known)
    try {
        $processes = Get-CimInstance Win32_Process -ErrorAction Stop
        $frontier = New-Object 'System.Collections.Generic.Queue[int]'
        $frontier.Enqueue($RootProcessId)
        while ($frontier.Count -gt 0) {
            $parentId = $frontier.Dequeue()
            foreach ($child in $processes | Where-Object { $_.ParentProcessId -eq $parentId }) {
                if ($Known.Add([int]$child.ProcessId)) { $frontier.Enqueue([int]$child.ProcessId) }
            }
        }
    }
    catch {
        # Process-tree capture is best-effort; the exact Unity executable cleanup below remains authoritative.
    }
}

$wallFactor = if ($Visual) { 8 } else { 12 }
$wallLimitSeconds = [Math]::Max(180, [Math]::Ceiling($SimulationSeconds / $TimeScale * $wallFactor + 120))
$deadline = (Get-Date).AddSeconds($wallLimitSeconds)
$reportReady = $false
$nextDescendantScan = Get-Date
while (-not $process.HasExited -and (Get-Date) -lt $deadline) {
    if (Test-Path -LiteralPath $jsonPath -PathType Leaf) {
        $reportReady = $true
        break
    }
    if ((Get-Date) -ge $nextDescendantScan) {
        Update-EvaluatorDescendants -RootProcessId $process.Id -Known $descendantIds
        $nextDescendantScan = (Get-Date).AddSeconds(2)
    }
    Start-Sleep -Milliseconds 250
}

$completed = $process.HasExited -or $reportReady
if ($reportReady -and -not $process.HasExited) {
    # Unity writes the report before Application.Quit completes. Give ML-Agents a
    # short graceful window, then release port 5005 so another demo can start.
    if (-not $process.WaitForExit(15000)) {
        Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
    }
}
elseif (-not $completed) {
    Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
}
foreach ($descendantId in $descendantIds) {
    Stop-Process -Id $descendantId -Force -ErrorAction SilentlyContinue
}
# Multiprocessing workers may be spawned during shutdown after their trainer parent
# has already exited. Preserve Python processes that existed before this evaluation
# (for example the dashboard), and remove only new workers from this conda environment.
Get-Process -Name 'python' -ErrorAction SilentlyContinue | ForEach-Object {
    if ($_.Path -and
        $_.Path.StartsWith($EnvironmentPath, [System.StringComparison]::OrdinalIgnoreCase) -and
        -not $preexistingTrainingPythonIds.Contains($_.Id)) {
        Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue
    }
}
$playerName = [System.IO.Path]::GetFileNameWithoutExtension($BuildPath)
Get-Process -Name $playerName -ErrorAction SilentlyContinue |
    Where-Object { $_.Path -eq $BuildPath } |
    Stop-Process -Force -ErrorAction SilentlyContinue
$process.WaitForExit()
$stdout = $stdoutTask.GetAwaiter().GetResult()
$stderr = $stderrTask.GetAwaiter().GetResult()
[System.IO.File]::WriteAllText($stdoutPath, $stdout)
[System.IO.File]::WriteAllText($stderrPath, $stderr)
if (-not $completed) {
    throw "Evaluation exceeded its $wallLimitSeconds second wall-clock safety limit. See $evaluationDirectory"
}
if ($process.ExitCode -ne 0 -and -not (Test-Path -LiteralPath $jsonPath -PathType Leaf)) {
    if (-not [string]::IsNullOrWhiteSpace($stderr)) {
        Write-Host $stderr.TrimEnd()
    }
    elseif (-not [string]::IsNullOrWhiteSpace($stdout)) {
        Write-Host $stdout.TrimEnd()
    }
    throw "Frozen-policy inference failed with exit code $($process.ExitCode). See $evaluationDirectory"
}
if (-not (Test-Path -LiteralPath $jsonPath -PathType Leaf)) {
    throw "Inference stopped without a JSON report. See $evaluationDirectory"
}

Write-Host "Frozen-policy evaluation completed. Report: $jsonPath"
if ($Visual -and (Test-Path -LiteralPath $screenshotPath -PathType Leaf)) {
    Write-Host "Screenshot: $screenshotPath"
}
Get-Content -LiteralPath $jsonPath
