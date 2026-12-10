[CmdletBinding()]
param(
    [ValidateRange(1, 8)][int]$NumEnvs = 4,
    [int]$Seed = 8625,
    [ValidateRange(60, 600)][int]$EvaluationSeconds = 600,
    [string]$UnityPath
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$started = Get-Date
$logRoot = Join-Path $root ('Training\logs\bounded-v4-' + $started.ToString('yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $logRoot -Force | Out-Null
$statusPath = Join-Path $logRoot 'status.json'

$herbRun = 'bounded_v4_herbivore_needs_quick_stage5'
$predRun = 'bounded_v4_predator_tactics_quick_stage5'
$pairRun = 'bounded_v4_learned_pair'
$results = Join-Path $root 'Training\results'
$train = Join-Path $PSScriptRoot 'train.ps1'
$evaluate = Join-Path $PSScriptRoot 'evaluate.ps1'
$buildTraining = Join-Path $PSScriptRoot 'build_training_environment.ps1'
$trainingModels = Join-Path $root 'Assets\EvoLife\Resources\Training'
$presentationModels = Join-Path $root 'Assets\EvoLife\Resources\Presentation\Models'

function Write-Status([string]$phase, [string]$message, [bool]$complete = $false) {
    [pscustomobject]@{ phase=$phase; message=$message; complete=$complete; started=$started.ToString('o'); updated=(Get-Date).ToString('o'); log=$logRoot } |
        ConvertTo-Json | Set-Content -LiteralPath $statusPath -Encoding UTF8
}

function Resolve-Unity([string]$requested) {
    if ($requested -and (Test-Path -LiteralPath $requested -PathType Leaf)) { return (Resolve-Path $requested).Path }
    if ($env:EVOLIFE_UNITY_PATH -and (Test-Path -LiteralPath $env:EVOLIFE_UNITY_PATH -PathType Leaf)) { return $env:EVOLIFE_UNITY_PATH }
    $version = ((Get-Content (Join-Path $root 'ProjectSettings\ProjectVersion.txt') | Where-Object { $_ -like 'm_EditorVersion:*' } | Select-Object -First 1) -split ':',2)[1].Trim()
    $candidate = Join-Path ${env:ProgramFiles} "Unity\Hub\Editor\$version\Editor\Unity.exe"
    if (Test-Path -LiteralPath $candidate -PathType Leaf) { return $candidate }
    throw 'Unity executable was not found.'
}

try {
    New-Item -ItemType Directory -Path $trainingModels,$presentationModels -Force | Out-Null
    $initialPredator = Join-Path $results 'retrain_v4_robustness_stage5\EvoLifePredator.onnx'
    if (-not (Test-Path -LiteralPath $initialPredator)) { throw "Missing predator initializer: $initialPredator" }
    Copy-Item -LiteralPath $initialPredator -Destination (Join-Path $trainingModels 'FrozenPredator.onnx') -Force

    Write-Status 'build-prey-world' 'Embedding the frozen learned predator and rebuilding the trainer.'
    & $buildTraining -UnityPath $UnityPath

    Write-Status 'fine-tune-prey' 'Fine-tuning prey for 100k steps against the learned predator.'
    & $train -Role herbivore -Stages 5 -RunIdPrefix 'bounded_v4_herbivore_needs' -NumEnvs $NumEnvs `
        -Seed $Seed -SchemaVersion 4 -ConfigPath (Join-Path $root 'Training\configs\bounded_v4\herbivore.yaml') `
        -InitializeFrom 'retrain_v4_encounter_stage3' -SkipBuild -Force -QuickTest -QuickMaxMinutes 30 `
        -UseEmbeddedOpponent -ProductionWorld

    $fineHerbivore = Join-Path $results "$herbRun\EvoLifeHerbivore.onnx"
    if (-not (Test-Path -LiteralPath $fineHerbivore)) { throw "Fine-tuned prey ONNX is missing: $fineHerbivore" }
    Copy-Item -LiteralPath $fineHerbivore -Destination (Join-Path $trainingModels 'FrozenHerbivore.onnx') -Force

    Write-Status 'build-predator-world' 'Embedding fine-tuned learned prey and rebuilding the trainer.'
    & $buildTraining -UnityPath $UnityPath

    Write-Status 'fine-tune-predator' 'Fine-tuning predators for 100k steps against learned prey.'
    & $train -Role predator -Stages 5 -RunIdPrefix 'bounded_v4_predator_tactics' -NumEnvs $NumEnvs `
        -Seed ($Seed + 10000) -SchemaVersion 4 -ConfigPath (Join-Path $root 'Training\configs\bounded_v4\predator.yaml') `
        -InitializeFrom 'retrain_v4_robustness_stage5' -SkipBuild -Force -QuickTest -QuickMaxMinutes 30 `
        -UseEmbeddedOpponent -ProductionWorld

    $finePredator = Join-Path $results "$predRun\EvoLifePredator.onnx"
    if (-not (Test-Path -LiteralPath $finePredator)) { throw "Fine-tuned predator ONNX is missing: $finePredator" }

    Write-Status 'evaluate' 'Running three fixed-seed learned-versus-learned evaluations.'
    $pairRoot = Join-Path $results $pairRun
    New-Item -ItemType Directory -Path $pairRoot -Force | Out-Null
    foreach ($entry in @(
        @{ source=(Join-Path $results "$herbRun\EvoLifeHerbivore"); name='EvoLifeHerbivore' },
        @{ source=(Join-Path $results "$predRun\EvoLifePredator"); name='EvoLifePredator' })) {
        $destination = Join-Path $pairRoot $entry.name
        if (Test-Path -LiteralPath $destination) { Remove-Item -LiteralPath $destination -Recurse -Force }
        Copy-Item -LiteralPath $entry.source -Destination $destination -Recurse
    }
    foreach ($evaluationSeed in @(42,1337,2025)) {
        & $evaluate -Role combined -RunId $pairRun -Stage 5 -Seed $evaluationSeed -SimulationSeconds $EvaluationSeconds `
            -SchemaVersion 4 -ProductionWorld -HerbivoreModelId $herbRun -PredatorModelId $predRun
    }

    Write-Status 'promote-and-build' 'Installing the pair as Experimental PPO and building the Windows demo.'
    Copy-Item -LiteralPath $fineHerbivore -Destination (Join-Path $presentationModels 'EvoLifeHerbivore.onnx') -Force
    Copy-Item -LiteralPath $finePredator -Destination (Join-Path $presentationModels 'EvoLifePredator.onnx') -Force
    $herbHash = (Get-FileHash -LiteralPath $fineHerbivore -Algorithm SHA256).Hash.ToLowerInvariant()
    $predHash = (Get-FileHash -LiteralPath $finePredator -Algorithm SHA256).Hash.ToLowerInvariant()
    $unity = Resolve-Unity $UnityPath
    $unityLog = Join-Path $logRoot 'unity-presentation-build.log'
    $arguments = @('-batchmode','-nographics','-quit','-projectPath',"`"$root`"",'-executeMethod','EvoLife.EditorTools.BoundedV4PresentationCli.PromoteAndBuild',
        '-evolifeBuildPath',"`"$(Join-Path $root 'Build\EvoLifeDemo.exe')`"",'-evolifeRunId',$pairRun,'-evolifeCheckpointStep','100000',
        '-evolifeHerbivoreSha256',$herbHash,'-evolifePredatorSha256',$predHash,'-logFile',"`"$unityLog`"")
    $build = Start-Process -FilePath $unity -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
    if ($build.ExitCode -ne 0 -or -not (Test-Path -LiteralPath (Join-Path $root 'Build\EvoLifeDemo.exe'))) {
        throw "Presentation build failed with exit code $($build.ExitCode). See $unityLog"
    }
    Write-Status 'complete' 'Fine-tune, evaluation, PPO installation, and demo build completed.' $true
}
catch {
    Write-Status 'failed' $_.Exception.Message $true
    throw
}
