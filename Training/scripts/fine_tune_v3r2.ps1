[CmdletBinding()]
param(
    [string]$PredatorInitializer = 'evolife_v3_spacing_stage5',
    [string]$HerbivoreInitializer = 'evolife_v3_spacing_stage5',
    [ValidateRange(1, 4)][int]$NumEnvs = 4,
    [int]$Seed = 42,
    [ValidateSet('predator-adapt', 'predator-ecosystem', 'herbivore-adapt', 'herbivore-ecosystem', 'deficit')]
    [string]$StartAt = 'predator-adapt',
    [ValidateSet('predator', 'herbivore')][string]$DeficitRole = 'predator',
    [switch]$ContinueWithoutEvaluation,
    [switch]$Force,
    [switch]$Rebuild,
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$train = Join-Path $PSScriptRoot 'train.ps1'
$configs = Join-Path $root 'Training\configs\fine_tune_v3r2'
$results = Join-Path $root 'Training\results'

foreach ($initializer in @($PredatorInitializer, $HerbivoreInitializer)) {
    if (-not (Test-Path -LiteralPath (Join-Path $results $initializer) -PathType Container)) {
        throw "Initializer run was not found: $initializer"
    }
}

$steps = @(
    [pscustomobject]@{ Name='predator-adapt'; Role='predator'; Stage=3; Config='predator_adaptation.yaml'; Prefix='finetune_v3r2_predator_adapt'; Initialize=$PredatorInitializer; Boost=0.25 },
    [pscustomobject]@{ Name='predator-ecosystem'; Role='predator'; Stage=5; Config='predator_shipping.yaml'; Prefix='finetune_v3r2_predator_ecosystem'; Initialize='finetune_v3r2_predator_adapt_stage3'; Boost=0.0 },
    [pscustomobject]@{ Name='herbivore-adapt'; Role='herbivore'; Stage=3; Config='herbivore_adaptation.yaml'; Prefix='finetune_v3r2_herbivore_adapt'; Initialize=$HerbivoreInitializer; Boost=0.25 },
    [pscustomobject]@{ Name='herbivore-ecosystem'; Role='herbivore'; Stage=5; Config='herbivore_shipping.yaml'; Prefix='finetune_v3r2_herbivore_ecosystem'; Initialize='finetune_v3r2_herbivore_adapt_stage3'; Boost=0.0 },
    [pscustomobject]@{ Name='deficit'; Role=$DeficitRole; Stage=5; Config="${DeficitRole}_shipping.yaml"; Prefix="finetune_v3r2_${DeficitRole}_deficit"; Initialize="finetune_v3r2_${DeficitRole}_ecosystem_stage5"; Boost=0.0 }
)

$startIndex = -1
for ($search = 0; $search -lt $steps.Count; $search++) {
    if ($steps[$search].Name -eq $StartAt) { $startIndex = $search; break }
}
if ($startIndex -lt 0) { throw "Unknown start step: $StartAt" }

Write-Host 'Semantic revision 2 fine-tuning: maximum 5 x 50k steps.'
Write-Host 'Evaluate each produced checkpoint before continuing; stop early once every domain gate passes.'
for ($i = $startIndex; $i -lt $steps.Count; $i++) {
    $step = $steps[$i]
    $config = Join-Path $configs $step.Config
    $useEmbeddedOpponent = $false
    $mustBuild = $Rebuild -and $i -eq $startIndex
    if ($step.Name -eq 'herbivore-ecosystem' -or ($step.Name -eq 'deficit' -and $step.Role -eq 'herbivore')) {
        $predatorModel = Join-Path $results 'finetune_v3r2_predator_ecosystem_stage5\EvoLifePredator.onnx'
        if (-not $DryRun -and -not (Test-Path -LiteralPath $predatorModel -PathType Leaf)) {
            throw "Frozen predator checkpoint is missing: $predatorModel"
        }
        $embeddedModel = Join-Path $root 'Assets\EvoLife\Resources\Training\FrozenPredator.onnx'
        if ($DryRun) { Write-Host "DRY RUN: would embed frozen opponent $predatorModel as $embeddedModel" }
        else { Copy-Item -LiteralPath $predatorModel -Destination $embeddedModel -Force }
        $useEmbeddedOpponent = $true
        $mustBuild = $step.Name -eq 'herbivore-ecosystem'
    }
    $arguments = @{
        Role = $step.Role
        Stages = @($step.Stage)
        RunIdPrefix = $step.Prefix
        NumEnvs = $NumEnvs
        Seed = $Seed + ($i * 997)
        SchemaVersion = 3
        ConfigPath = $config
        InitializeFrom = $step.Initialize
        AuthorityBoost = $step.Boost
        SkipBuild = -not $mustBuild
        Rebuild = $mustBuild
        UseEmbeddedOpponent = $useEmbeddedOpponent
        Force = $Force
        DryRun = $DryRun
    }
    Write-Host "[$($i + 1)/$($steps.Count)] $($step.Name): $($step.Role), stage $($step.Stage), authority boost $($step.Boost)"
    & $train @arguments
    Write-Host 'Checkpoint ready. Run the fixed-seed domain evaluation before starting the next increment.'
    if (-not $ContinueWithoutEvaluation -and $i + 1 -lt $steps.Count) {
        $next = $steps[$i + 1].Name
        Write-Host "Paused for domain evaluation. Continue with -StartAt $next after selecting this checkpoint."
        break
    }
}
