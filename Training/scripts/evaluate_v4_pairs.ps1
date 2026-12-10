[CmdletBinding()]
param(
    [string[]]$Runs = @('retrain_v4_encounter_stage3','retrain_v4_ecosystem_stage5','retrain_v4_robustness_stage5'),
    [int[]]$Seeds = @(42, 1337, 2025),
    [ValidateRange(60, 600)][int]$SimulationSeconds = 600,
    [ValidateRange(1024, 65500)][int]$BasePort = 5005
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$results = Join-Path $root 'Training\results'
$evaluate = Join-Path $PSScriptRoot 'evaluate.ps1'
$summaryDirectory = Join-Path $root ('Training\evaluation\v4-pairs-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $summaryDirectory -Force | Out-Null
$rows = @()

function PairToken([string]$value) { return ($value -replace '[^A-Za-z0-9_-]', '_') }

function Find-ExistingReport([string]$predatorModel, [string]$herbivoreModel, [int]$evaluationSeed) {
    return Get-ChildItem -LiteralPath (Join-Path $root 'Training\evaluation') -Filter result.json -Recurse |
        Where-Object {
            try {
                $candidate = Get-Content -LiteralPath $_.FullName -Raw | ConvertFrom-Json
                $candidate.seed -eq $evaluationSeed -and $candidate.herbivore_model -eq $herbivoreModel `
                    -and $candidate.predator_model -eq $predatorModel -and $candidate.status -eq 'complete'
            } catch { $false }
        } | Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1
}

foreach ($predatorRun in $Runs) {
    $predatorBehavior = Join-Path $results "$predatorRun\EvoLifePredator"
    if (-not (Test-Path -LiteralPath (Join-Path $predatorBehavior 'checkpoint.pt') -PathType Leaf)) {
        throw "Predator checkpoint is missing: $predatorBehavior"
    }
    foreach ($herbivoreRun in $Runs) {
        $herbivoreBehavior = Join-Path $results "$herbivoreRun\EvoLifeHerbivore"
        if (-not (Test-Path -LiteralPath (Join-Path $herbivoreBehavior 'checkpoint.pt') -PathType Leaf)) {
            throw "Herbivore checkpoint is missing: $herbivoreBehavior"
        }
        $pairRun = 'v4_pair_' + (PairToken $predatorRun) + '__' + (PairToken $herbivoreRun)
        $pairRoot = Join-Path $results $pairRun
        New-Item -ItemType Directory -Path $pairRoot -Force | Out-Null
        foreach ($entry in @(
            @{Source=$predatorBehavior; Name='EvoLifePredator'},
            @{Source=$herbivoreBehavior; Name='EvoLifeHerbivore'})) {
            $destination = Join-Path $pairRoot $entry.Name
            if (Test-Path -LiteralPath $destination) { Remove-Item -LiteralPath $destination -Recurse -Force }
            Copy-Item -LiteralPath $entry.Source -Destination $destination -Recurse
        }
        foreach ($seed in $Seeds) {
            $report = Find-ExistingReport $predatorRun $herbivoreRun $seed
            if ($null -ne $report) {
                Write-Host "Reusing completed v4 report predator=$predatorRun herbivore=$herbivoreRun seed=$seed"
            }
            else {
                Write-Host "Evaluating v4 pair predator=$predatorRun herbivore=$herbivoreRun seed=$seed"
                & $evaluate -Role combined -RunId $pairRun -Stage 5 -Seed $seed `
                    -SimulationSeconds $SimulationSeconds -SchemaVersion 4 -BasePort $BasePort `
                    -ProductionWorld -HerbivoreModelId $herbivoreRun -PredatorModelId $predatorRun
                $report = Find-ExistingReport $predatorRun $herbivoreRun $seed
            }
            if ($null -eq $report) { throw "Pair report was not found for seed $seed." }
            $data = Get-Content -LiteralPath $report.FullName -Raw | ConvertFrom-Json
            $rows += [pscustomobject]@{
                predator=$predatorRun; herbivore=$herbivoreRun; seed=$seed; report=$report.FullName
                initialHerbivores=$data.initial_herbivores; initialPredators=$data.initial_predators
                finalHerbivores=$data.final_herbivores; finalPredators=$data.final_predators
                births=$data.new_births; kills=$data.predation_deaths; hits=$data.successful_attack_interactions
                starvationDeaths=$data.starvation_deaths; dehydrationDeaths=$data.dehydration_deaths
                crowding=$data.crowding_agent_fraction; waterViolation=$data.water_violation_agent_fraction
                stalled=$data.stalled_navigation_agent_fraction; closePrey=$data.prey_close_to_predator_fraction
                calmClosePrey=$data.prey_calm_close_to_predator_fraction
                huntSuccess=$data.hunt_success_fraction; packParticipation=$data.mean_pack_hunt_participation
                plannerAuthority=$data.mean_planner_authority
            }
        }
    }
}

$csv = Join-Path $summaryDirectory 'pair-sweep.csv'
$json = Join-Path $summaryDirectory 'pair-sweep.json'
$rows | Export-Csv -LiteralPath $csv -NoTypeInformation
$rows | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $json -Encoding UTF8

$ranked = $rows | Group-Object predator,herbivore | ForEach-Object {
    $g = $_.Group
    $meanSurvival = (($g | ForEach-Object {
        ($_.finalHerbivores / [math]::Max(1,$_.initialHerbivores) + $_.finalPredators / [math]::Max(1,$_.initialPredators)) * 0.5
    }) | Measure-Object -Average).Average
    $hardFailures = @($g | Where-Object {
        $_.finalHerbivores -le 0 -or $_.finalPredators -le 0 -or $_.waterViolation -gt 0.001 -or $_.stalled -gt 0.001
    }).Count
    [pscustomobject]@{
        predator=$g[0].predator; herbivore=$g[0].herbivore; hardFailures=$hardFailures
        survival=[math]::Round($meanSurvival,4)
        hits=[math]::Round(($g.hits | Measure-Object -Average).Average,3)
        kills=[math]::Round(($g.kills | Measure-Object -Average).Average,3)
        births=[math]::Round(($g.births | Measure-Object -Average).Average,3)
        crowding=[math]::Round(($g.crowding | Measure-Object -Average).Average,4)
        closePrey=[math]::Round(($g.closePrey | Measure-Object -Average).Average,4)
        authority=[math]::Round(($g.plannerAuthority | Measure-Object -Average).Average,4)
        score=[math]::Round($meanSurvival * 100 + ($g.hits | Measure-Object -Average).Average * 0.35 `
            + ($g.births | Measure-Object -Average).Average * 0.5 - ($g.crowding | Measure-Object -Average).Average * 40 `
            - ($g.closePrey | Measure-Object -Average).Average * 25 - $hardFailures * 30, 3)
    }
} | Sort-Object hardFailures,@{Expression='score';Descending=$true}
$ranking = Join-Path $summaryDirectory 'pair-ranking.csv'
$ranked | Export-Csv -LiteralPath $ranking -NoTypeInformation
$ranked | Format-Table -AutoSize
Write-Host "Pair sweep: $csv"
Write-Host "Domain ranking: $ranking"
