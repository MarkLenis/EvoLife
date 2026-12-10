[CmdletBinding()]
param(
    [ValidateRange(1,8)][int]$NumEnvs = 4,
    [int]$Seed = 18625,
    [ValidateRange(60,600)][int]$EvaluationSeconds = 600,
    [string]$UnityPath
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$started = Get-Date
$logRoot = Join-Path $root ('Training\logs\hunt-recovery-v4-' + $started.ToString('yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $logRoot -Force | Out-Null
$statusPath = Join-Path $logRoot 'status.json'
$results = Join-Path $root 'Training\results'
$candidateRun = 'hunt_recovery_v4_predator_quick_stage5'
$pairRun = 'hunt_recovery_v4_candidate_pair'
$baselineRun = 'bounded_v4_learned_pair'
$herbivoreRun = 'bounded_v4_herbivore_needs_quick_stage5'
$baselinePredatorRun = 'bounded_v4_predator_tactics_quick_stage5'

function Status([string]$phase,[string]$message,[bool]$complete=$false) {
    [pscustomobject]@{phase=$phase;message=$message;complete=$complete;started=$started.ToString('o');updated=(Get-Date).ToString('o');log=$logRoot} |
        ConvertTo-Json | Set-Content -LiteralPath $statusPath -Encoding UTF8
}
function Pair([string]$run,[string]$predatorSource) {
    $rootPair=Join-Path $results $run
    New-Item -ItemType Directory -Path $rootPair -Force | Out-Null
    foreach($entry in @(
        @{source=(Join-Path $results "$herbivoreRun\EvoLifeHerbivore");name='EvoLifeHerbivore'},
        @{source=$predatorSource;name='EvoLifePredator'})) {
        $destination=Join-Path $rootPair $entry.name
        if(Test-Path $destination){Remove-Item -LiteralPath $destination -Recurse -Force}
        Copy-Item -LiteralPath $entry.source -Destination $destination -Recurse
    }
}
function LatestReport([int]$evaluationSeed,[string]$predatorModel) {
    Get-ChildItem (Join-Path $root 'Training\evaluation') -Recurse -Filter result.json |
        Where-Object { try { $d=Get-Content $_.FullName -Raw|ConvertFrom-Json; $d.seed -eq $evaluationSeed -and $d.predator_model -eq $predatorModel -and $d.status -eq 'complete' } catch {$false} } |
        Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1
}
function EvaluatePair([string]$run,[string]$predatorModel) {
    $rows=@()
    foreach($evaluationSeed in @(42,1337,2025)) {
        & (Join-Path $PSScriptRoot 'evaluate.ps1') -Role combined -RunId $run -Stage 5 -Seed $evaluationSeed `
            -SimulationSeconds $EvaluationSeconds -SchemaVersion 4 -ProductionWorld `
            -HerbivoreModelId $herbivoreRun -PredatorModelId $predatorModel
        $report=LatestReport $evaluationSeed $predatorModel
        if($null -eq $report){throw "Evaluation report missing for $predatorModel seed $evaluationSeed"}
        $d=Get-Content $report.FullName -Raw|ConvertFrom-Json
        $rows += [pscustomobject]@{
            seed=$evaluationSeed; predator=$predatorModel; report=$report.FullName
            hits=[int]$d.successful_attack_interactions; kills=[int]$d.predation_deaths
            huntSuccess=[double]$d.hunt_success_fraction; starvation=[int]$d.starvation_deaths
            survival=(($d.final_herbivores/[math]::Max(1,$d.initial_herbivores))+($d.final_predators/[math]::Max(1,$d.initial_predators)))*0.5
            recovery=[double]$d.hunt_recovery_fraction; chaseError=[double]$d.predator_chase_mean_raw_applied_error
        }
    }
    return $rows
}
function Mean($values) { return ($values|Measure-Object -Average).Average }
function ResolveUnity {
    if($UnityPath -and (Test-Path $UnityPath)){return (Resolve-Path $UnityPath).Path}
    $version=((Get-Content (Join-Path $root 'ProjectSettings\ProjectVersion.txt')|Where-Object{$_ -like 'm_EditorVersion:*'}|Select-Object -First 1)-split ':',2)[1].Trim()
    return Join-Path ${env:ProgramFiles} "Unity\Hub\Editor\$version\Editor\Unity.exe"
}

try {
    Status 'train' 'Fine-tuning predator raw tactical control with reduced planner recovery.'
    & (Join-Path $PSScriptRoot 'train.ps1') -Role predator -Stages 5 -RunIdPrefix 'hunt_recovery_v4_predator' `
        -NumEnvs $NumEnvs -Seed $Seed -SchemaVersion 4 `
        -ConfigPath (Join-Path $root 'Training\configs\bounded_v4\predator.yaml') `
        -InitializeFrom $baselinePredatorRun -SkipBuild -Force -QuickTest -QuickMaxMinutes 30 `
        -UseEmbeddedOpponent -ProductionWorld -HuntRecoveryScale 0.45

    $candidateBehavior=Join-Path $results "$candidateRun\EvoLifePredator"
    $candidateOnnx=Join-Path $results "$candidateRun\EvoLifePredator.onnx"
    if(-not(Test-Path $candidateOnnx)){throw "Candidate ONNX missing: $candidateOnnx"}
    Pair $pairRun $candidateBehavior

    Status 'baseline-evaluation' 'Evaluating current predator under the corrected hunt contract.'
    $baseline=EvaluatePair $baselineRun $baselinePredatorRun
    Status 'candidate-evaluation' 'Evaluating the adapted predator over the same fixed seeds.'
    $candidate=EvaluatePair $pairRun $candidateRun

    $baselineSummary=[pscustomobject]@{hits=Mean $baseline.hits;kills=Mean $baseline.kills;survival=Mean $baseline.survival;starvation=Mean $baseline.starvation;recovery=Mean $baseline.recovery;chaseError=Mean $baseline.chaseError}
    $candidateSummary=[pscustomobject]@{hits=Mean $candidate.hits;kills=Mean $candidate.kills;survival=Mean $candidate.survival;starvation=Mean $candidate.starvation;recovery=Mean $candidate.recovery;chaseError=Mean $candidate.chaseError}
    $promote = $candidateSummary.hits -ge $baselineSummary.hits*0.9 `
        -and $candidateSummary.kills -ge $baselineSummary.kills*0.9 `
        -and $candidateSummary.survival -ge $baselineSummary.survival*0.9 `
        -and $candidateSummary.starvation -le [math]::Max(1,$baselineSummary.starvation*1.1) `
        -and ($candidateSummary.chaseError -le $baselineSummary.chaseError*0.9 `
            -or $candidateSummary.recovery -le $baselineSummary.recovery*0.8)
    $comparison=[pscustomobject]@{promote=$promote;baseline=$baselineSummary;candidate=$candidateSummary;baselineSeeds=$baseline;candidateSeeds=$candidate}
    $comparison|ConvertTo-Json -Depth 8|Set-Content (Join-Path $logRoot 'comparison.json') -Encoding UTF8

    if($promote) {
        Status 'promote' 'Candidate passed tactical gates; embedding it and rebuilding the demo.'
        $presentation=Join-Path $root 'Assets\EvoLife\Resources\Presentation\Models'
        Copy-Item $candidateOnnx (Join-Path $presentation 'EvoLifePredator.onnx') -Force
        $herb=Join-Path $presentation 'EvoLifeHerbivore.onnx'
        $herbHash=(Get-FileHash $herb -Algorithm SHA256).Hash.ToLowerInvariant()
        $predHash=(Get-FileHash $candidateOnnx -Algorithm SHA256).Hash.ToLowerInvariant()
        $unity=ResolveUnity
        $buildPath=Join-Path $root 'Build\EvoLifeDemo.exe'
        $unityLog=Join-Path $logRoot 'unity-presentation-build.log'
        $args=@('-batchmode','-nographics','-quit','-projectPath',"`"$root`"",'-executeMethod','EvoLife.EditorTools.BoundedV4PresentationCli.PromoteAndBuild','-evolifeBuildPath',"`"$buildPath`"",'-evolifeRunId',$pairRun,'-evolifeCheckpointStep','100000','-evolifeHerbivoreSha256',$herbHash,'-evolifePredatorSha256',$predHash,'-logFile',"`"$unityLog`"")
        $p=Start-Process $unity -ArgumentList $args -WindowStyle Hidden -Wait -PassThru
        if($p.ExitCode -ne 0){throw "Presentation build failed: $($p.ExitCode)"}
        Status 'complete' 'Candidate passed, was promoted, and the demo was rebuilt.' $true
    } else {
        Status 'complete' 'Candidate did not beat the corrected baseline; current demo/model were preserved.' $true
    }
} catch {
    Status 'failed' $_.Exception.Message $true
    throw
}
