[CmdletBinding()]
param(
    [ValidateSet('combined', 'herbivore', 'predator')][string]$Role = 'combined',
    [ValidateRange(100, 500000)][int]$Steps = 20000,
    [int]$Seed = 42,
    [ValidateRange(1, 100)][int]$TimeScale = 20,
    [ValidateRange(5, 120)][int]$MaxMinutes = 30,
    [ValidateRange(1, 2)][int]$SemanticRevision = 2,
    [string]$BuildPath,
    [switch]$Rebuild
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
if ([string]::IsNullOrWhiteSpace($BuildPath)) { $BuildPath = Join-Path $root 'Training\build\EvoLifeTraining.exe' }
$demoDirectory = if ($SemanticRevision -eq 2) {
    Join-Path $root "Training\Demonstrations\semantic_v3r2\$Role"
} else {
    Join-Path $root "Training\Demonstrations\$Role"
}
New-Item -ItemType Directory -Path $demoDirectory -Force | Out-Null
if ($Rebuild -or -not (Test-Path -LiteralPath $BuildPath)) {
    & (Join-Path $PSScriptRoot 'build_training_environment.ps1') -OutputPath $BuildPath
}
$arguments = @(
    '--evolife-stage=3', "--evolife-focus=$Role", "--evolife-seed=$Seed",
    '--evolife-schema-version=3', '--evolife-record-demonstrations=true',
    "--evolife-demonstration-directory=$demoDirectory", "--evolife-demonstration-steps=$Steps",
    "--evolife-time-scale=$TimeScale",
    '-batchmode', '-nographics'
)
$recordingStarted = Get-Date
Write-Host "Recording $Role demonstrations: $Steps steps per selected role at ${TimeScale}x."
$process = Start-Process -FilePath $BuildPath -ArgumentList $arguments -WindowStyle Hidden -PassThru
$deadline = $recordingStarted.AddMinutes($MaxMinutes)
while (-not $process.HasExited) {
    if ((Get-Date) -ge $deadline) {
        Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
        throw "Demonstration recording exceeded $MaxMinutes minutes and was stopped."
    }
    Start-Sleep -Seconds 5
    $recent = Get-ChildItem -LiteralPath $demoDirectory -Filter '*.demo' -ErrorAction SilentlyContinue |
        Where-Object { $_.LastWriteTime -ge $recordingStarted.AddSeconds(-2) }
    $bytes = ($recent | Measure-Object Length -Sum).Sum
    if ($null -eq $bytes) { $bytes = 0 }
    $elapsed = [int]((Get-Date) - $recordingStarted).TotalSeconds
    Write-Host ("  {0}s: {1} active file(s), {2:N1} MB written" -f $elapsed, @($recent).Count, ($bytes / 1MB))
    $process.Refresh()
}
$process.WaitForExit()
if ($process.ExitCode -ne 0) { throw "Demonstration recording failed with exit code $($process.ExitCode)." }

$names = switch ($Role) {
    'herbivore' { @('HerbivoreV3_72') }
    'predator' { @('PredatorV3_72') }
    default { @('HerbivoreV3_72', 'PredatorV3_72') }
}
$canonicalFiles = @()
foreach ($name in $names) {
    $sanitized = $name -replace '[^a-zA-Z0-9 -]', ''
    $best = Get-ChildItem -LiteralPath $demoDirectory -Filter "$sanitized*.demo" |
        Where-Object { $_.LastWriteTime -ge $recordingStarted.AddSeconds(-2) } |
        Sort-Object Length -Descending |
        Select-Object -First 1
    if ($null -eq $best) {
        throw "No completed $name demonstration was produced."
    }
    $canonical = Join-Path $demoDirectory "$name.demo"
    if ($best.FullName -ne $canonical) { Copy-Item -LiteralPath $best.FullName -Destination $canonical -Force }
    $canonicalFiles += Get-Item -LiteralPath $canonical
}
Write-Host 'Canonical demonstrations ready:'
$canonicalFiles | Select-Object FullName,Length,LastWriteTime
