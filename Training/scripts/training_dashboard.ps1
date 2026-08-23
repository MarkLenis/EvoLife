[CmdletBinding()]
param(
    [ValidateRange(1024, 65535)]
    [int]$Port = 8765,
    [string]$ResultsPath,
    [switch]$NoBrowser
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$python = Join-Path $root 'Training\.conda\python.exe'
$server = Join-Path $root 'Training\dashboard\server.py'
if (-not (Test-Path -LiteralPath $python -PathType Leaf)) {
    throw "Training Python environment not found. Run Training\scripts\setup_training_env.ps1 first."
}
if ([string]::IsNullOrWhiteSpace($ResultsPath)) {
    $ResultsPath = Join-Path $root 'Training\results'
}
$url = "http://127.0.0.1:$Port"
Write-Host "Starting EvoLife training dashboard at $url"
if (-not $NoBrowser) {
    Start-Process $url
}
& $python $server --host 127.0.0.1 --port $Port --results-dir ([System.IO.Path]::GetFullPath($ResultsPath))
