[CmdletBinding()]
param(
    [string[]]$PredatorRuns = @(
        'finetune_v3r2_predator_adapt_stage3',
        'finetune_v3r2_predator_ecosystem_stage5'
    ),
    [string[]]$HerbivoreRuns = @(
        'finetune_v3r2_herbivore_adapt_stage3',
        'finetune_v3r2_herbivore_deficit_stage5'
    ),
    [int[]]$Seeds = @(42, 1337, 2025),
    [ValidateRange(60, 600)][int]$SimulationSeconds = 600,
    [ValidateRange(1024, 65500)][int]$BasePort = 5005
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$results = Join-Path $root 'Training\results'
$evaluate = Join-Path $PSScriptRoot 'evaluate.ps1'
$summaryDirectory = Join-Path $root ('Training\evaluation\v3r2-pairs-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $summaryDirectory -Force | Out-Null
$rows = @()

function PairToken([string]$value) {
    return ($value -replace '^finetune_v3r2_', '' -replace '[^A-Za-z0-9_-]', '_')
}

foreach ($predatorRun in $PredatorRuns) {
    $predatorBehavior = Join-Path $results "$predatorRun\EvoLifePredator"
    if (-not (Test-Path -LiteralPath (Join-Path $predatorBehavior 'checkpoint.pt') -PathType Leaf)) {
        throw "Predator checkpoint is missing: $predatorBehavior"
    }
    foreach ($herbivoreRun in $HerbivoreRuns) {
        $herbivoreBehavior = Join-Path $results "$herbivoreRun\EvoLifeHerbivore"
        if (-not (Test-Path -LiteralPath (Join-Path $herbivoreBehavior 'checkpoint.pt') -PathType Leaf)) {
            throw "Herbivore checkpoint is missing: $herbivoreBehavior"
        }

        $pairRun = 'v3r2_pair_' + (PairToken $predatorRun) + '__' + (PairToken $herbivoreRun)
        $pairRoot = Join-Path $results $pairRun
        New-Item -ItemType Directory -Path $pairRoot -Force | Out-Null
        $pairedPredator = Join-Path $pairRoot 'EvoLifePredator'
        $pairedHerbivore = Join-Path $pairRoot 'EvoLifeHerbivore'
        if (-not (Test-Path -LiteralPath $pairedPredator -PathType Container)) {
            Copy-Item -LiteralPath $predatorBehavior -Destination $pairedPredator -Recurse
        }
        if (-not (Test-Path -LiteralPath $pairedHerbivore -PathType Container)) {
            Copy-Item -LiteralPath $herbivoreBehavior -Destination $pairedHerbivore -Recurse
        }

        foreach ($seed in $Seeds) {
            Write-Host "Evaluating pair predator=$predatorRun herbivore=$herbivoreRun seed=$seed"
            & $evaluate -Role combined -RunId $pairRun -Stage 5 -Seed $seed `
                -SimulationSeconds $SimulationSeconds -SchemaVersion 3 -BasePort $BasePort `
                -HerbivoreModelId $herbivoreRun -PredatorModelId $predatorRun
            $report = Get-ChildItem -LiteralPath (Join-Path $root 'Training\evaluation') -Filter result.json -Recurse |
                Where-Object {
                    try {
                        $candidate = Get-Content -LiteralPath $_.FullName -Raw | ConvertFrom-Json
                        $candidate.seed -eq $seed `
                            -and $candidate.herbivore_model -eq $herbivoreRun `
                            -and $candidate.predator_model -eq $predatorRun
                    }
                    catch { $false }
                } |
                Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1
            if ($null -eq $report) { throw "Pair report was not found for seed $seed." }
            $data = Get-Content -LiteralPath $report.FullName -Raw | ConvertFrom-Json
            $rows += [pscustomobject]@{
                predator = $predatorRun
                herbivore = $herbivoreRun
                seed = $seed
                report = $report.FullName
                finalHerbivores = $data.final_herbivores
                finalPredators = $data.final_predators
                births = $data.new_births
                kills = $data.predation_deaths
                hits = $data.successful_attack_interactions
                starvationDeaths = $data.starvation_deaths
                dehydrationDeaths = $data.dehydration_deaths
                crowding = $data.crowding_agent_fraction
                waterViolation = $data.water_violation_agent_fraction
                stalled = $data.stalled_navigation_agent_fraction
                packParticipation = $data.mean_pack_hunt_participation
                plannerAuthority = $data.mean_planner_authority
            }
        }
    }
}

$csv = Join-Path $summaryDirectory 'pair-sweep.csv'
$json = Join-Path $summaryDirectory 'pair-sweep.json'
$rows | Export-Csv -LiteralPath $csv -NoTypeInformation
$rows | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $json -Encoding UTF8
Write-Host "Pair sweep: $csv"
