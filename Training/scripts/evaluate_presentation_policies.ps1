param(
    [string]$PlayerPath = "",
    [int[]]$Seeds = (41..50),
    [ValidateRange(1, 30)][int]$Days = 5,
    [ValidateRange(1, 50)][float]$TimeScale = 50,
    [ValidateRange(60, 7200)][int]$TimeoutSeconds = 1800,
    [string]$OutputDirectory = ""
)

$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
if ([string]::IsNullOrWhiteSpace($PlayerPath)) {
    $PlayerPath = Join-Path $root "Build\PresentationPolish\EvoLifeDemo.exe"
}
if (-not (Test-Path -LiteralPath $PlayerPath -PathType Leaf)) {
    throw "Presentation player not found: $PlayerPath"
}
if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    $stamp = Get-Date -Format "yyyyMMdd-HHmmss"
    $OutputDirectory = Join-Path $root "Training\evaluation\presentation-policy-$stamp"
}
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null

$runs = @()
foreach ($mode in @("scripted", "ppo")) {
    foreach ($seed in $Seeds) {
        $logPath = Join-Path $OutputDirectory "$mode-seed$seed.log"
        $arguments = @(
            "-batchmode", "-nographics",
            "-evolifeDemoPolicy", $mode,
            "-evolifeDemoSeed", $seed,
            "-evolifeSoakDays", $Days,
            "-evolifeSoakScale", $TimeScale,
            "-logFile", $logPath
        )
        Write-Host "Evaluating $mode seed $seed..."
        $process = Start-Process -FilePath $PlayerPath -ArgumentList $arguments -PassThru -WindowStyle Hidden
        $finished = $process.WaitForExit($TimeoutSeconds * 1000)
        if (-not $finished) {
            Stop-Process -Id $process.Id
            $process.WaitForExit()
        }
        $resultLine = $null
        if (Test-Path -LiteralPath $logPath) {
            $resultLine = (Select-String -Path $logPath -Pattern "EVOLIFE_SOAK_RESULT" | Select-Object -Last 1).Line
        }
        $metrics = [ordered]@{}
        if ($resultLine) {
            foreach ($token in ($resultLine -split " ")) {
                if ($token -match "^([^=]+)=(.*)$") { $metrics[$matches[1]] = $matches[2] }
            }
        }
        $runs += [pscustomobject]@{
            policy = $mode
            seed = $seed
            completed = $finished
            exitCode = $process.ExitCode
            passed = $finished -and $process.ExitCode -eq 0 -and $metrics.status -eq "PASS"
            metrics = $metrics
            log = $logPath
        }
    }
}

$report = [ordered]@{
    generatedUtc = [DateTime]::UtcNow.ToString("o")
    player = (Resolve-Path $PlayerPath).Path
    seeds = $Seeds
    simulatedSecondsPerRun = $Days * 120
    architecture = "recurrent PPO tactical control plus deterministic ecological planner"
    runs = $runs
    scriptedSoakPassed = @($runs | Where-Object { $_.policy -eq "scripted" -and $_.passed }).Count -eq $Seeds.Count
    ppoSoakPassed = @($runs | Where-Object { $_.policy -eq "ppo" -and $_.passed }).Count -eq $Seeds.Count
    note = "Soak PASS is necessary but not sufficient for promoting PPO; apply the survival, needs, tactical, crowding, and planner-intervention gates in Docs/PRESENTATION.md."
}
$reportPath = Join-Path $OutputDirectory "comparison-report.json"
$report | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $reportPath -Encoding UTF8
Write-Host "Policy evaluation report: $reportPath"
if (-not $report.scriptedSoakPassed -or -not $report.ppoSoakPassed) { exit 2 }
