[CmdletBinding()]
param(
    [ValidateSet('both', 'predator', 'herbivore')][string]$Role = 'both',
    [string[]]$PredatorRuns = @('evolife_v3_spacing_stage4', 'evolife_v3_spacing_stage5'),
    [string[]]$HerbivoreRuns = @('evolife_v3_spacing_stage4', 'evolife_v3_spacing_stage5'),
    [int[]]$Seeds = @(42, 1337, 2025),
    [ValidateRange(60, 600)][int]$SimulationSeconds = 600,
    [switch]$Rebuild
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$evaluate = Join-Path $PSScriptRoot 'evaluate.ps1'
$summaryDirectory = Join-Path $root ('Training\evaluation\v3r2-sweep-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $summaryDirectory -Force | Out-Null
$rows = @()
$first = $true
$roles = if ($Role -eq 'both') { @('predator', 'herbivore') } else { @($Role) }
foreach ($role in $roles) {
    $runs = if ($role -eq 'predator') { $PredatorRuns } else { $HerbivoreRuns }
    foreach ($run in $runs) {
        foreach ($seed in $Seeds) {
            Write-Host "Evaluating $role initializer $run, seed $seed"
            & $evaluate -Role $role -RunId $run -Stage 5 -Seed $seed `
                -SimulationSeconds $SimulationSeconds -SchemaVersion 3 -Rebuild:($Rebuild -and $first)
            $first = $false
            # evaluate.ps1 throws on any missing/failed report. Do not inspect
            # LASTEXITCODE here: ML-Agents may retain its forced post-report shutdown
            # code even after a complete, validated JSON result has been written.
            $report = Get-ChildItem -LiteralPath (Join-Path $root 'Training\evaluation') -Filter result.json -Recurse |
                Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1
            if ($null -eq $report) { throw 'Evaluation result.json was not found.' }
            $data = Get-Content -LiteralPath $report.FullName -Raw | ConvertFrom-Json
            $rows += [pscustomobject]@{
                role = $role; run = $run; seed = $seed; report = $report.FullName
                survivingHerbivores = $data.final_herbivores
                survivingPredators = $data.final_predators
                attacks = $data.successful_attack_interactions
                hunts = $data.predator_hunt_attempts
                kills = $data.successful_hunts
                births = $data.new_births
                crowding = $data.crowding_agent_fraction
                waterViolation = $data.water_violation_agent_fraction
            }
        }
    }
}
$csv = Join-Path $summaryDirectory 'candidate-sweep.csv'
$json = Join-Path $summaryDirectory 'candidate-sweep.json'
$rows | Export-Csv -LiteralPath $csv -NoTypeInformation
$rows | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $json -Encoding UTF8
Write-Host "Candidate sweep: $csv"
