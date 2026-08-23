<#
.SYNOPSIS
    Builds (when needed) and launches the playable EvoLife presentation demo.

.DESCRIPTION
    Wraps EvoLife.EditorTools.DemoBuildCli.BuildWindows64 so the demo can be
    started without the Unity Editor. This is the presentation scene with the
    creature HUD and day counter, not the ML-Agents training environment that
    Training\scripts\run_demo.ps1 drives.

.EXAMPLE
    .\Tools\demo.ps1
    Launches the existing build, building it first if it is missing.

.EXAMPLE
    .\Tools\demo.ps1 -Rebuild
    Rebuilds from current sources, then launches. Unity must be closed.
#>
[CmdletBinding()]
param(
    [switch]$Rebuild,
    [switch]$BuildOnly,
    [int]$Width = 1600,
    [int]$Height = 900,
    [switch]$Fullscreen,
    [string]$UnityPath
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$exePath = Join-Path $root 'Build\EvoLifeDemo.exe'
$logPath = Join-Path $root 'Build\unity-demo-build.log'

function Resolve-UnityExecutable {
    param([string]$Requested)

    if (-not [string]::IsNullOrWhiteSpace($Requested)) {
        if (-not (Test-Path -LiteralPath $Requested -PathType Leaf)) {
            throw "Unity executable does not exist: $Requested"
        }
        return (Resolve-Path -LiteralPath $Requested).Path
    }

    if (-not [string]::IsNullOrWhiteSpace($env:EVOLIFE_UNITY_PATH) -and
        (Test-Path -LiteralPath $env:EVOLIFE_UNITY_PATH -PathType Leaf)) {
        return $env:EVOLIFE_UNITY_PATH
    }

    $versionFile = Join-Path $root 'ProjectSettings\ProjectVersion.txt'
    $versionLine = Get-Content -LiteralPath $versionFile |
        Where-Object { $_ -like 'm_EditorVersion:*' } |
        Select-Object -First 1
    $version = if ($versionLine) { ($versionLine -split ':', 2)[1].Trim() } else { '' }
    if (-not [string]::IsNullOrWhiteSpace($version)) {
        $hubUnity = Join-Path ${env:ProgramFiles} "Unity\Hub\Editor\$version\Editor\Unity.exe"
        if (Test-Path -LiteralPath $hubUnity -PathType Leaf) {
            return $hubUnity
        }
    }

    throw 'Unity was not found. Pass -UnityPath or set EVOLIFE_UNITY_PATH.'
}

function Build-Demo {
    $editorRunning = Get-Process -Name 'Unity' -ErrorAction SilentlyContinue |
        Where-Object { $_.Path -and $_.Path -like '*\Editor\Unity.exe' }
    if ($editorRunning) {
        throw 'Close the Unity Editor before building; it holds a lock on the project.'
    }

    $unity = Resolve-UnityExecutable -Requested $UnityPath
    New-Item -ItemType Directory -Path (Split-Path -Parent $exePath) -Force | Out-Null
    Write-Host "Building EvoLife demo player with $unity"
    Write-Host 'This takes a few minutes on a cold Library.'

    $arguments = @(
        '-batchmode',
        '-nographics',
        '-quit',
        '-projectPath', $root,
        '-executeMethod', 'EvoLife.EditorTools.DemoBuildCli.BuildWindows64',
        '-evolifeBuildPath', $exePath,
        '-logFile', $logPath
    )
    $process = Start-Process -FilePath $unity -ArgumentList $arguments -Wait -PassThru -NoNewWindow
    if ($process.ExitCode -ne 0) {
        throw "Unity build failed with exit code $($process.ExitCode). See $logPath"
    }

    if (-not (Test-Path -LiteralPath $exePath -PathType Leaf)) {
        throw "Unity reported success but $exePath is missing. See $logPath"
    }

    Write-Host "Built $exePath"
}

if ($Rebuild -or -not (Test-Path -LiteralPath $exePath -PathType Leaf)) {
    Build-Demo
}

if ($BuildOnly) {
    return
}

$playerArguments = if ($Fullscreen) {
    @('-screen-fullscreen', '1')
}
else {
    @('-screen-fullscreen', '0', '-screen-width', $Width, '-screen-height', $Height)
}

Write-Host "Launching $exePath"
Write-Host 'Click an animal to inspect it. H hides the HUD, P pauses, Esc deselects.'
Start-Process -FilePath $exePath -ArgumentList $playerArguments
