[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$manifest = Get-Content -LiteralPath (Join-Path $root 'Packages\manifest.json') -Raw | ConvertFrom-Json
$packageVersion = $manifest.dependencies.'com.unity.ml-agents'
if ($packageVersion -notlike '4.0.*') {
    throw "Expected com.unity.ml-agents 4.0.x, found $packageVersion."
}

$required = @(
    'Assets\EvoLife\Scripts\Training\EvoLifeTrainingBootstrap.cs',
    'Assets\EvoLife\Scripts\Training\EvoLifeInferenceEvaluationReporter.cs',
    'Assets\EvoLife\Scripts\Training\EvoLifeVisualEvaluationPresenter.cs',
    'Assets\EvoLife\Editor\TrainingBuildCli.cs',
    'Training\configs\curriculum\combined.yaml',
    'Training\configs\curriculum\herbivore.yaml',
    'Training\configs\curriculum\predator.yaml',
    'Training\configs\smoke\combined.yaml',
    'Training\configs\smoke\herbivore.yaml',
    'Training\configs\smoke\predator.yaml',
    'Training\configs\quick\combined.yaml',
    'Training\configs\quick\herbivore.yaml',
    'Training\configs\quick\predator.yaml',
    'Training\requirements.txt',
    'Training\requirements-gpu.txt',
    'Training\scripts\evaluate.ps1',
    'Assets\EvoLife\Scripts\AI\CreatureObservationSchemaV4.cs',
    'Assets\EvoLife\Scripts\AI\TacticalObservationSourceV4.cs',
    'Training\configs\retrain_v4\encounter.yaml',
    'Training\configs\retrain_v4\ecosystem.yaml',
    'Training\configs\retrain_v4\robustness.yaml',
    'Training\configs\retrain_v4\evaluation.yaml',
    'Training\scripts\retrain_v4.ps1',
    'Training\scripts\evaluate_v4_pairs.ps1'
)
foreach ($relative in $required) {
    if (-not (Test-Path -LiteralPath (Join-Path $root $relative) -PathType Leaf)) {
        throw "Missing training pipeline file: $relative"
    }
}

$combined = Get-Content -LiteralPath (Join-Path $root 'Training\configs\curriculum\combined.yaml') -Raw
foreach ($behavior in @('EvoLifeHerbivore', 'EvoLifePredator')) {
    if ($combined -notmatch [regex]::Escape($behavior)) {
        throw "Combined config is missing behavior $behavior."
    }
}

$schema = Get-Content -LiteralPath (Join-Path $root 'Assets\EvoLife\Scripts\AI\CreatureObservationSchema.cs') -Raw
if ($schema -notmatch 'if\s*\(Size\s*!=\s*31\)') {
    throw 'Expected a 31-float CreatureObservationSchema contract.'
}

$actions = Get-Content -LiteralPath (Join-Path $root 'Assets\EvoLife\Scripts\AI\CreatureActionSchema.cs') -Raw
if ($actions -notmatch 'public const int ContinuousCount\s*=\s*3\s*;' -or
    $actions -notmatch 'public const int InteractionBranchSize\s*=\s*6\s*;') {
    throw 'Expected three continuous actions and one six-value interaction branch.'
}

$schemaV4 = Get-Content -LiteralPath (Join-Path $root 'Assets\EvoLife\Scripts\AI\CreatureObservationSchemaV4.cs') -Raw
if ($schemaV4 -notmatch 'public const int Version\s*=\s*4\s*;' -or
    $schemaV4 -notmatch 'public const int OpponentCount\s*=\s*3\s*;' -or
    $schemaV4 -notmatch 'public const int Size\s*=\s*IndexHuntCooldown\s*\+\s*1\s*;') {
    throw 'Expected the semantic-v4 96-value tactical observation contract.'
}

foreach ($v4ConfigName in @('encounter.yaml','ecosystem.yaml','robustness.yaml','evaluation.yaml')) {
    $v4Config = Get-Content -LiteralPath (Join-Path $root "Training\configs\retrain_v4\$v4ConfigName") -Raw
    foreach ($behavior in @('EvoLifeHerbivore','EvoLifePredator')) {
        if ($v4Config -notmatch [regex]::Escape($behavior)) {
            throw "$v4ConfigName is missing learned behavior $behavior."
        }
    }
    if ($v4Config -match 'behavioral_cloning|demo_path|initialize_from') {
        throw "$v4ConfigName must not reuse incompatible v3 demonstrations or checkpoints."
    }
}

$requirements = Get-Content -LiteralPath (Join-Path $root 'Training\requirements.txt')
if ($requirements -notcontains 'mlagents==1.1.0') {
    throw 'Training requirements must pin mlagents==1.1.0.'
}
if ($requirements -notcontains 'setuptools==80.9.0') {
    throw 'Training requirements must pin setuptools==80.9.0 for ML-Agents pkg_resources compatibility.'
}
if ($requirements -notcontains 'torch==2.1.1') {
    throw 'Training requirements must pin torch==2.1.1 for the ML-Agents 1.1 ONNX exporter.'
}
$gpuRequirements = Get-Content -LiteralPath (Join-Path $root 'Training\requirements-gpu.txt')
if ($gpuRequirements -notcontains 'mlagents==1.1.0' -or
    $gpuRequirements -notcontains 'setuptools==80.9.0' -or
    $gpuRequirements -notcontains 'torch==2.7.1+cu128') {
    throw 'GPU requirements must pin ML-Agents 1.1 and the CUDA 12.8 PyTorch 2.7.1 exporter stack.'
}

$quick = Get-Content -LiteralPath (Join-Path $root 'Training\configs\quick\combined.yaml') -Raw
if ($quick -notmatch 'EvoLifeHerbivore' -or
    $quick -notmatch 'EvoLifePredator' -or
    ([regex]::Matches($quick, 'max_steps:\s*15000')).Count -ne 2) {
    throw 'Quick combined training must contain both behaviors capped at 15,000 steps.'
}

Write-Host 'Training pipeline static validation passed.'
Write-Host "Unity ML-Agents package: $packageVersion | Python mlagents: 1.1.0"
