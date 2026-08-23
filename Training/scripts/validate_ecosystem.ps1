[CmdletBinding()]
param(
    [int]$Seed = 58,
    [ValidateRange(60, 900)]
    [int]$SimulationSeconds = 200,
    [ValidateRange(20, 300)]
    [int]$SeasonSeconds = 60,
    [ValidateRange(1, 100)]
    [int]$TimeScale = 20,
    [string]$RunId = 'evolife_v3_spacing_stage5',
    [switch]$Rebuild
)

$ErrorActionPreference = 'Stop'
$evaluate = Join-Path $PSScriptRoot 'evaluate.ps1'

Write-Host 'Validating the full 72-unit production ecology without presentation rendering.'
Write-Host "Population 80 prey / 12 predators; seed $Seed; $SeasonSeconds seconds per validation season."
& $evaluate `
    -RunId $RunId `
    -Stage 5 `
    -SchemaVersion 3 `
    -Seed $Seed `
    -SimulationSeconds $SimulationSeconds `
    -TimeScale $TimeScale `
    -ProductionWorld `
    -SeasonSeconds $SeasonSeconds `
    -Rebuild:$Rebuild
