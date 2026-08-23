[CmdletBinding()]
param(
    [ValidateRange(1, 60)]
    [int]$Minutes = 5,
    [int]$Seed = 42,
    [ValidateRange(1, 20)]
    [int]$TimeScale = 1,
    [ValidateSet(5, 6)]
    [int]$Stage = 5,
    [string]$RunId = 'evolife_v3_spacing_stage5',
    [switch]$Rebuild
)

$ErrorActionPreference = 'Stop'
$simulationSeconds = $Minutes * 60
$evaluate = Join-Path $PSScriptRoot 'evaluate.ps1'

Write-Host "Opening EvoLife demo: $Minutes simulated minute(s), seed $Seed, ${TimeScale}x speed."
Write-Host 'Loading the recurrent checkpoints can take 1-2 minutes before the Unity window appears.'
& $evaluate `
    -RunId $RunId `
    -Stage $Stage `
    -SchemaVersion 3 `
    -Seed $Seed `
    -SimulationSeconds $simulationSeconds `
    -TimeScale $TimeScale `
    -Visual `
    -Rebuild:$Rebuild
