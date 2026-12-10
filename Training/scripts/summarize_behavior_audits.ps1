[CmdletBinding()]
param(
    [string]$InputDirectory,
    [string]$Pattern = '*.json',
    [string]$OutputCsv
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
if ([string]::IsNullOrWhiteSpace($InputDirectory)) {
    $InputDirectory = Join-Path $root 'Logs\BehaviorAudits'
}
$InputDirectory = [System.IO.Path]::GetFullPath($InputDirectory)
if (-not (Test-Path -LiteralPath $InputDirectory -PathType Container)) {
    throw "Behavior audit directory does not exist: $InputDirectory"
}

function Get-IntentFraction {
    param($Role, [string]$Intent)
    if ($null -eq $Role -or $null -eq $Role.intents) { return 0.0 }
    $metric = @($Role.intents | Where-Object { $_.intent -eq $Intent } | Select-Object -First 1)
    if ($metric.Count -eq 0) { return 0.0 }
    return [double]$metric[0].fraction
}

$rows = foreach ($file in Get-ChildItem -LiteralPath $InputDirectory -Filter $Pattern -File | Sort-Object Name) {
    $report = Get-Content -LiteralPath $file.FullName -Raw | ConvertFrom-Json
    if ($report.schema -notin @('evolife.behavior-audit.v1', 'evolife.behavior-audit.v2')) { continue }
    $wolfHunt = (Get-IntentFraction $report.predators 'Stalk') `
        + (Get-IntentFraction $report.predators 'Chase') `
        + (Get-IntentFraction $report.predators 'Attack')
    [pscustomobject]@{
        File = $file.Name
        Policy = $report.policy
        Seed = [int]$report.seed
        SimulatedDays = [math]::Round([double]$report.simulated_days, 3)
        EndingDeer = [int]$report.ending_herbivores
        EndingWolves = [int]$report.ending_predators
        Births = [int]$report.births
        Deaths = [int]$report.deaths
        DeerSleep = [math]::Round([double]$report.herbivores.scheduled_sleep_fraction, 4)
        DeerSleepBouts = [int]$report.herbivores.sleep_bouts
        DeerSleepCompleted = [int]$report.herbivores.completed_sleep_bouts
        DeerSleepInterrupted = [int]$report.herbivores.interrupted_sleep_bouts
        PeakDeerProne = [int]$report.herbivores.peak_prone_visible
        DeerForage = [math]::Round((Get-IntentFraction $report.herbivores 'Forage'), 4)
        DeerFlee = [math]::Round((Get-IntentFraction $report.herbivores 'Flee'), 4)
        WolfSleep = [math]::Round([double]$report.predators.scheduled_sleep_fraction, 4)
        WolfSleepBouts = [int]$report.predators.sleep_bouts
        WolfSleepCompleted = [int]$report.predators.completed_sleep_bouts
        WolfSleepInterrupted = [int]$report.predators.interrupted_sleep_bouts
        PeakWolfProne = [int]$report.predators.peak_prone_visible
        WolfHunt = [math]::Round($wolfHunt, 4)
        WolfFeed = [math]::Round((Get-IntentFraction $report.predators 'Feed'), 4)
        WolfWithPackmate = [math]::Round([double]$report.predators.with_groupmate_fraction, 4)
        WolfPackCohesion = [math]::Round([double]$report.predators.within_group_cohesion_fraction, 4)
        PackHuntStarts = [int]$report.pack_hunt_starts
        PackParticipation = [math]::Round([double]$report.mean_pack_hunt_participation, 4)
        Attacks = [int]$report.attacks
        Kills = [int]$report.kills
        KillsPerDay = [math]::Round([double]$report.kills_per_simulated_day, 3)
        KillPerAttack = [math]::Round([double]$report.kill_per_attack_fraction, 4)
        InteractionFailure = [math]::Round([double]$report.interaction_failure_fraction, 4)
        PlannerIntervention = [math]::Round([double]$report.planner_intervention_fraction, 4)
        MeanPlannerAuthority = [math]::Round([double]$report.mean_planner_authority, 4)
    }
}

if (@($rows).Count -eq 0) {
    throw "No supported behavior-audit reports matched '$Pattern' in $InputDirectory"
}

$rows | Format-Table -AutoSize
Write-Host ''
Write-Host 'POLICY MEANS'
$rows | Group-Object Policy | ForEach-Object {
    $group = $_.Group
    [pscustomobject]@{
        Policy = $_.Name
        Runs = $group.Count
        DeerSleep = [math]::Round(($group | Measure-Object DeerSleep -Average).Average, 4)
        DeerSleepCompleted = [math]::Round(($group | Measure-Object DeerSleepCompleted -Average).Average, 2)
        PeakDeerProne = [math]::Round(($group | Measure-Object PeakDeerProne -Average).Average, 2)
        WolfSleep = [math]::Round(($group | Measure-Object WolfSleep -Average).Average, 4)
        WolfSleepCompleted = [math]::Round(($group | Measure-Object WolfSleepCompleted -Average).Average, 2)
        PeakWolfProne = [math]::Round(($group | Measure-Object PeakWolfProne -Average).Average, 2)
        WolfHunt = [math]::Round(($group | Measure-Object WolfHunt -Average).Average, 4)
        WolfWithPackmate = [math]::Round(($group | Measure-Object WolfWithPackmate -Average).Average, 4)
        PackParticipation = [math]::Round(($group | Measure-Object PackParticipation -Average).Average, 4)
        Attacks = [math]::Round(($group | Measure-Object Attacks -Average).Average, 2)
        Kills = [math]::Round(($group | Measure-Object Kills -Average).Average, 2)
        InteractionFailure = [math]::Round(($group | Measure-Object InteractionFailure -Average).Average, 4)
    }
} | Format-Table -AutoSize

if (-not [string]::IsNullOrWhiteSpace($OutputCsv)) {
    $OutputCsv = [System.IO.Path]::GetFullPath($OutputCsv)
    $directory = Split-Path -Parent $OutputCsv
    if (-not [string]::IsNullOrWhiteSpace($directory)) {
        New-Item -ItemType Directory -Path $directory -Force | Out-Null
    }
    $rows | Export-Csv -LiteralPath $OutputCsv -NoTypeInformation -Encoding utf8
    Write-Host "Wrote $OutputCsv"
}

$rows
