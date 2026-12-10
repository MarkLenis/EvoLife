[CmdletBinding()]
param(
    [string]$UnityPath,
    [string]$OutputPath
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
if ([string]::IsNullOrWhiteSpace($OutputPath)) {
    $OutputPath = Join-Path $root 'Training\build\EvoLifeTraining.exe'
}
$OutputPath = [System.IO.Path]::GetFullPath($OutputPath)

function Resolve-UnityExecutable {
    param([string]$Requested)

    if (-not [string]::IsNullOrWhiteSpace($Requested)) {
        if (-not (Test-Path -LiteralPath $Requested -PathType Leaf)) {
            throw "Unity executable does not exist: $Requested"
        }
        return (Resolve-Path -LiteralPath $Requested).Path
    }

    if ((-not [string]::IsNullOrWhiteSpace($env:EVOLIFE_UNITY_PATH)) -and
        (Test-Path -LiteralPath $env:EVOLIFE_UNITY_PATH -PathType Leaf)) {
        return $env:EVOLIFE_UNITY_PATH
    }

    $versionFile = Join-Path $root 'ProjectSettings\ProjectVersion.txt'
    $versionLine = Get-Content -LiteralPath $versionFile | Where-Object { $_ -like 'm_EditorVersion:*' } | Select-Object -First 1
    $version = if ($versionLine) { ($versionLine -split ':', 2)[1].Trim() } else { '' }
    if (-not [string]::IsNullOrWhiteSpace($version)) {
        $hubUnity = Join-Path ${env:ProgramFiles} "Unity\Hub\Editor\$version\Editor\Unity.exe"
        if (Test-Path -LiteralPath $hubUnity -PathType Leaf) {
            return $hubUnity
        }
    }

    $command = Get-Command 'Unity.exe' -ErrorAction SilentlyContinue
    if ($null -eq $command) {
        $command = Get-Command 'unity' -ErrorAction SilentlyContinue
    }
    if ($null -ne $command) {
        return $command.Source
    }

    throw 'Unity was not found. Pass -UnityPath or set EVOLIFE_UNITY_PATH.'
}

$unity = Resolve-UnityExecutable -Requested $UnityPath
$outputDirectory = Split-Path -Parent $OutputPath
New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
$logPath = Join-Path $root 'Training\build\unity-training-build.log'

Write-Host "Building EvoLife training player with $unity"
$buildStarted = Get-Date
$unityArguments = @(
    '-batchmode',
    '-nographics',
    '-quit',
    '-projectPath', "`"$root`"",
    '-executeMethod', 'EvoLife.EditorTools.TrainingBuildCli.BuildWindows64',
    '-evolifeBuildPath', "`"$OutputPath`"",
    '-logFile', "`"$logPath`""
)
$unityProcess = Start-Process `
    -FilePath $unity `
    -ArgumentList $unityArguments `
    -WindowStyle Hidden `
    -Wait `
    -PassThru

if ($unityProcess.ExitCode -ne 0) {
    $managedAssembly = Join-Path (
        Join-Path $outputDirectory ([System.IO.Path]::GetFileNameWithoutExtension($OutputPath) + '_Data')) `
        'Managed\EvoLife.AI.dll'
    $logReportsSuccess = (Test-Path -LiteralPath $logPath -PathType Leaf) -and
        [bool](Select-String -LiteralPath $logPath -Pattern 'Build Finished, Result: Success.' -SimpleMatch -Quiet)
    $assemblyWasUpdated = (Test-Path -LiteralPath $managedAssembly -PathType Leaf) -and
        ((Get-Item -LiteralPath $managedAssembly).LastWriteTime -ge $buildStarted.AddMinutes(-1))
    if (-not ($logReportsSuccess -and $assemblyWasUpdated)) {
        throw "Unity build failed with exit code $($unityProcess.ExitCode). See $logPath"
    }
    Write-Warning "Unity returned $($unityProcess.ExitCode) during batch shutdown after reporting a successful, updated build."
}
if (-not (Test-Path -LiteralPath $OutputPath -PathType Leaf)) {
    throw "Unity reported success but the player was not created: $OutputPath"
}

Write-Host "Training player ready: $OutputPath"
