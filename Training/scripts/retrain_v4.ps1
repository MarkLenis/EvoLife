[CmdletBinding()]
param(
    [ValidateRange(1, 8)][int]$NumEnvs = 4,
    [int]$Seed = 4204,
    [ValidateSet('encounter','ecosystem','robustness')][string]$StartAt = 'encounter',
    [switch]$ResumeExisting,
    [switch]$Force,
    [switch]$SkipEvaluation,
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$train = Join-Path $PSScriptRoot 'train.ps1'
$evaluatePairs = Join-Path $PSScriptRoot 'evaluate_v4_pairs.ps1'
$configs = Join-Path $root 'Training\configs\retrain_v4'

$stages = @(
    [pscustomobject]@{Name='encounter'; Stage=3; Config='encounter.yaml'; Prefix='retrain_v4_encounter'; Initialize=''; Boost=0.20; SeedOffset=0},
    [pscustomobject]@{Name='ecosystem'; Stage=5; Config='ecosystem.yaml'; Prefix='retrain_v4_ecosystem'; Initialize='retrain_v4_encounter_stage3'; Boost=0.0; SeedOffset=10000},
    [pscustomobject]@{Name='robustness'; Stage=5; Config='robustness.yaml'; Prefix='retrain_v4_robustness'; Initialize='retrain_v4_ecosystem_stage5'; Boost=0.0; SeedOffset=20000}
)

Write-Host 'Schema v4 full recurrent PPO retrain: both learned roles, no scripted opponent.'
Write-Host 'Contract: 96 observations, 3 continuous actions, one 6-way discrete branch.'
$startIndex = -1
for ($candidateIndex = 0; $candidateIndex -lt $stages.Count; $candidateIndex++) {
    if ($stages[$candidateIndex].Name -eq $StartAt) { $startIndex = $candidateIndex; break }
}
if ($startIndex -lt 0) { throw "Unknown start stage: $StartAt" }
for ($i = $startIndex; $i -lt $stages.Count; $i++) {
    $stage = $stages[$i]
    $runId = "$($stage.Prefix)_stage$($stage.Stage)"
    $runDirectory = Join-Path $root "Training\results\$runId"
    $resumeThisStage = $ResumeExisting -and (Test-Path -LiteralPath $runDirectory -PathType Container)
    $arguments = @{
        Role='combined'; Stages=@($stage.Stage); RunIdPrefix=$stage.Prefix; NumEnvs=$NumEnvs
        Seed=$Seed + $stage.SeedOffset; SchemaVersion=4
        ConfigPath=(Join-Path $configs $stage.Config); AuthorityBoost=$stage.Boost
        Rebuild=($i -eq $startIndex -and -not $resumeThisStage)
        SkipBuild=($i -ne $startIndex -or $resumeThisStage)
        Resume=$resumeThisStage; Force=($Force -and -not $resumeThisStage); DryRun=$DryRun
    }
    if (-not $resumeThisStage -and -not [string]::IsNullOrWhiteSpace($stage.Initialize)) {
        $arguments.InitializeFrom = $stage.Initialize
    }
    Write-Host "[$($i + 1)/$($stages.Count)] $($stage.Name) resume=$resumeThisStage"
    & $train @arguments
}

if (-not $SkipEvaluation) {
    if ($DryRun) { Write-Host "DRY RUN: would run $evaluatePairs" }
    else { & $evaluatePairs }
}
