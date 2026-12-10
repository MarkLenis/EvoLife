[CmdletBinding()]
param(
    [ValidateSet('combined', 'herbivore', 'prey', 'predator')]
    [string]$Role = 'combined',

    [ValidateRange(1, 5)]
    [int[]]$Stages = @(1, 2, 3, 4, 5),

    [string]$RunIdPrefix,
    [ValidateRange(1, 32)]
    [int]$NumEnvs = 1,
    [int]$Seed = 42,
    [ValidateSet(2, 3, 4)]
    [int]$SchemaVersion = 4,
    [string]$EnvironmentPath,
    [string]$UnityPath,
    [string]$BuildPath,
    [string]$ConfigPath,
    [string]$InitializeFrom,
    [switch]$Rebuild,
    [switch]$SkipBuild,
    [switch]$Resume,
    [switch]$Force,
    [switch]$SmokeTest,
    [switch]$QuickTest,
    [switch]$AllowCpu,
    [ValidateRange(5, 60)]
    [int]$QuickMaxMinutes = 55,
    [ValidateRange(0.0, 0.5)]
    [double]$AuthorityBoost = 0.0,
    [switch]$UseEmbeddedOpponent,
    [switch]$ProductionWorld,
    [ValidateRange(0.0, 1.0)]
    [double]$HuntRecoveryScale = 1.0,
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'
$env:PYTHONUTF8 = '1'
$env:PYTHONIOENCODING = 'utf-8'
if ([string]::IsNullOrWhiteSpace($env:PYTHONWARNINGS)) {
    $env:PYTHONWARNINGS = 'ignore:pkg_resources is deprecated as an API:UserWarning'
}
try {
    [Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
}
catch {
    # Output encoding is cosmetic; training must still run on restricted hosts.
}
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
if ($Role -eq 'prey') {
    $Role = 'herbivore'
}
if ([string]::IsNullOrWhiteSpace($RunIdPrefix)) {
    $RunIdPrefix = "evolife_$Role"
}
if ($Resume -and $Force) {
    throw '-Resume and -Force are mutually exclusive.'
}
if ($SmokeTest -and $QuickTest) {
    throw '-SmokeTest and -QuickTest are mutually exclusive.'
}
if ($SmokeTest -and -not $PSBoundParameters.ContainsKey('Stages')) {
    $Stages = @(1)
}
if ($QuickTest -and -not $PSBoundParameters.ContainsKey('Stages')) {
    # Stage 3 exercises food, water, evasion, attacks, kills, and both populations.
    $Stages = @(3)
}
if ($QuickTest -and @($Stages).Count -ne 1) {
    throw '-QuickTest accepts exactly one stage so it remains bounded to one short run.'
}

if ([string]::IsNullOrWhiteSpace($EnvironmentPath)) {
    $EnvironmentPath = Join-Path $root 'Training\.conda'
}
if ([string]::IsNullOrWhiteSpace($BuildPath)) {
    $BuildPath = Join-Path $root 'Training\build\EvoLifeTraining.exe'
}
$EnvironmentPath = [System.IO.Path]::GetFullPath($EnvironmentPath)
$BuildPath = [System.IO.Path]::GetFullPath($BuildPath)
$results = Join-Path $root 'Training\results'
New-Item -ItemType Directory -Path $results -Force | Out-Null

$windowsTrainer = Join-Path $EnvironmentPath 'Scripts\mlagents-learn.exe'
$unixTrainer = Join-Path $EnvironmentPath 'bin\mlagents-learn'
$trainer = $windowsTrainer
if (-not (Test-Path -LiteralPath $windowsTrainer -PathType Leaf) -and
    (Test-Path -LiteralPath $unixTrainer -PathType Leaf)) {
    $trainer = $unixTrainer
}
if (-not $DryRun -and -not (Test-Path -LiteralPath $trainer -PathType Leaf)) {
    throw "mlagents-learn was not found in $EnvironmentPath. Run Training\scripts\setup_training_env.ps1 first."
}

if (-not $DryRun) {
    # Conda places python.exe at the environment root on Windows. A regular
    # venv uses Scripts, while Unix environments use bin.
    $pythonCandidates = @(
        (Join-Path $EnvironmentPath 'python.exe'),
        (Join-Path $EnvironmentPath 'Scripts\python.exe'),
        (Join-Path $EnvironmentPath 'bin\python')
    )
    $python = $pythonCandidates |
        Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } |
        Select-Object -First 1
    if ([string]::IsNullOrWhiteSpace($python)) {
        throw "Python was not found in the training environment: $EnvironmentPath"
    }
    $gpuProbe = & $python -c "import torch; print(torch.cuda.get_device_name(0) if torch.cuda.is_available() else '')" 2>$null
    $gpuReady = $LASTEXITCODE -eq 0 -and -not [string]::IsNullOrWhiteSpace(($gpuProbe | Select-Object -First 1))
    if (-not $gpuReady -and -not $AllowCpu) {
        throw 'CUDA is unavailable. Training was stopped to avoid silently falling back to CPU. Pass -AllowCpu only if CPU training is intentional.'
    }
    if ($gpuReady) { Write-Host "GPU training device: $($gpuProbe | Select-Object -First 1)" }
    else { Write-Warning 'CUDA is unavailable; CPU training was explicitly allowed.' }
}

$buildExists = Test-Path -LiteralPath $BuildPath -PathType Leaf
$buildIsStale = $false
if ($buildExists) {
    # Unity's small Windows launcher exe is reused by incremental builds and
    # can retain its original timestamp. Use generated game data/assemblies as
    # the freshness signal so a successful rebuild is not considered stale.
    $buildDataPath = Join-Path (
        Split-Path -Parent $BuildPath
    ) (([System.IO.Path]::GetFileNameWithoutExtension($BuildPath)) + '_Data')
    $buildArtifacts = @((Get-Item -LiteralPath $BuildPath))
    if (Test-Path -LiteralPath $buildDataPath -PathType Container) {
        $buildArtifacts += Get-ChildItem -LiteralPath $buildDataPath -Recurse -File -ErrorAction SilentlyContinue |
            Where-Object {
                $_.Name -eq 'globalgamemanagers' -or
                ($_.DirectoryName -like '*Managed*' -and $_.Name -like 'EvoLife.*.dll')
            }
    }
    $buildWriteTime = ($buildArtifacts | Measure-Object LastWriteTimeUtc -Maximum).Maximum
    $newerSource = Get-ChildItem -LiteralPath (Join-Path $root 'Assets\EvoLife') -Recurse -File -ErrorAction SilentlyContinue |
        Where-Object {
            $_.LastWriteTimeUtc -gt $buildWriteTime -and
            ($_.Extension -in @('.cs', '.asmdef', '.asmref', '.unity', '.prefab'))
        } |
        Select-Object -First 1
    $buildIsStale = $null -ne $newerSource
}
if ($SkipBuild -and $buildIsStale) {
    Write-Warning 'The training player is older than project sources, but -SkipBuild was explicitly selected.'
}
if (-not $SkipBuild -and ($Rebuild -or -not $buildExists -or $buildIsStale)) {
    if ($DryRun) {
        $reason = if ($Rebuild) { 'requested' } elseif (-not $buildExists) { 'missing' } else { 'stale' }
        Write-Host "DRY RUN: would build $BuildPath ($reason)"
    }
    else {
        if ($buildIsStale -and -not $Rebuild) {
            Write-Host 'Training player is older than project sources; rebuilding automatically.'
        }
        & (Join-Path $PSScriptRoot 'build_training_environment.ps1') -UnityPath $UnityPath -OutputPath $BuildPath
    }
}
if (-not $DryRun -and -not (Test-Path -LiteralPath $BuildPath -PathType Leaf)) {
    throw "Training player does not exist: $BuildPath"
}

if (-not [string]::IsNullOrWhiteSpace($ConfigPath)) {
    $config = [System.IO.Path]::GetFullPath($ConfigPath)
}
elseif ($SmokeTest) {
    $config = Join-Path $root "Training\configs\smoke\$Role.yaml"
}
elseif ($QuickTest) {
    $config = Join-Path $root "Training\configs\quick\$Role.yaml"
}
elseif ($Role -eq 'combined') {
    $configFolder = if ($SchemaVersion -ge 4) { 'retrain_v4' } elseif ($SchemaVersion -ge 3) { 'curriculum_v3' } else { 'curriculum' }
    $config = Join-Path $root "Training\configs\$configFolder\combined.yaml"
}
else {
    $configFolder = if ($SchemaVersion -ge 4) { 'retrain_v4' } elseif ($SchemaVersion -ge 3) { 'curriculum_v3' } else { 'curriculum' }
    $config = Join-Path $root "Training\configs\$configFolder\$Role.yaml"
}
if (-not (Test-Path -LiteralPath $config -PathType Leaf)) {
    throw "Trainer config does not exist: $config"
}

$orderedStages = @($Stages | Sort-Object -Unique)
$previousRun = $null
foreach ($stage in $orderedStages) {
    $runId = if ($SmokeTest) {
        "${RunIdPrefix}_smoke_stage$stage"
    }
    elseif ($QuickTest) {
        "${RunIdPrefix}_quick_stage$stage"
    }
    else {
        "${RunIdPrefix}_stage$stage"
    }
    $runDirectory = Join-Path $results $runId
    $arguments = @(
        $config,
        "--env=$BuildPath",
        "--run-id=$runId",
        "--results-dir=$results",
        "--num-envs=$NumEnvs",
        "--seed=$Seed",
        '--time-scale=20',
        '--no-graphics'
    )

    if (Test-Path -LiteralPath $runDirectory) {
        if ($Force) {
            $arguments += '--force'
        }
        elseif ($Resume) {
            $arguments += '--resume'
        }
        else {
            throw "Run $runId already exists. Use -Resume to continue or -Force to overwrite it."
        }
    }
    if ($Resume) {
        # Resume owns its existing optimizer/model state; never also initialize it.
    }
    elseif ($null -ne $previousRun) {
        $arguments += "--initialize-from=$previousRun"
    }
    elseif (-not [string]::IsNullOrWhiteSpace($InitializeFrom)) {
        $arguments += "--initialize-from=$InitializeFrom"
    }
    elseif ($stage -gt 1) {
        $candidate = if ($SmokeTest) {
            "${RunIdPrefix}_smoke_stage$($stage - 1)"
        }
        elseif ($QuickTest) {
            "${RunIdPrefix}_quick_stage$($stage - 1)"
        }
        else {
            "${RunIdPrefix}_stage$($stage - 1)"
        }
        if (Test-Path -LiteralPath (Join-Path $results $candidate)) {
            $arguments += "--initialize-from=$candidate"
        }
    }

    $arguments += '--env-args'
    $arguments += "--evolife-stage=$stage"
    $arguments += "--evolife-focus=$Role"
    $arguments += "--evolife-seed=$Seed"
    $arguments += "--evolife-schema-version=$SchemaVersion"
    $arguments += "--evolife-authority-boost=$AuthorityBoost"
    $arguments += "--evolife-use-embedded-opponent=$($UseEmbeddedOpponent.IsPresent.ToString().ToLowerInvariant())"
    $arguments += "--evolife-production-world=$($ProductionWorld.IsPresent.ToString().ToLowerInvariant())"
    $arguments += "--evolife-hunt-recovery-scale=$HuntRecoveryScale"

    Write-Host "Training $Role curriculum stage $stage (run $runId)"
    if ($DryRun) {
        Write-Host "DRY RUN: $trainer $($arguments -join ' ')"
    }
    elseif ($QuickTest) {
        # Start-Process gives the quick profile a real wall-clock ceiling. Quoting
        # keeps project/build paths with spaces as one native argument on Windows.
        $nativeArguments = $arguments | ForEach-Object {
            if ($_ -match '[\s"]') {
                '"' + ($_ -replace '"', '\"') + '"'
            }
            else {
                $_
            }
        }
        # Start-Process -PassThru on Windows PowerShell 5.1 can leave ExitCode
        # unset even for a completed native process. Starting it through .NET
        # preserves the exit status while still allowing a timed wait.
        $processStartInfo = New-Object System.Diagnostics.ProcessStartInfo
        $processStartInfo.FileName = $trainer
        $processStartInfo.Arguments = $nativeArguments -join ' '
        $processStartInfo.UseShellExecute = $false
        $processStartInfo.CreateNoWindow = $true
        $trainerProcess = New-Object System.Diagnostics.Process
        $trainerProcess.StartInfo = $processStartInfo
        [void]$trainerProcess.Start()
        $completed = $trainerProcess.WaitForExit($QuickMaxMinutes * 60 * 1000)
        if (-not $completed) {
            Stop-Process -Id $trainerProcess.Id -Force -ErrorAction SilentlyContinue
            $playerName = [System.IO.Path]::GetFileNameWithoutExtension($BuildPath)
            Get-Process -Name $playerName -ErrorAction SilentlyContinue |
                Where-Object { $_.Path -eq $BuildPath } |
                Stop-Process -Force -ErrorAction SilentlyContinue
            throw "Quick training reached its $QuickMaxMinutes minute safety cutoff. Checkpoints remain in $runDirectory."
        }
        $trainerProcess.WaitForExit()
        $trainerExitCode = $trainerProcess.ExitCode
        if ($trainerExitCode -ne 0) {
            throw "Training stage $stage failed with exit code $trainerExitCode."
        }
    }
    else {
        & $trainer @arguments
        if ($LASTEXITCODE -ne 0) {
            throw "Training stage $stage failed with exit code $LASTEXITCODE."
        }
    }

    $previousRun = $runId
}

if (-not $DryRun) {
    $models = Get-ChildItem -LiteralPath (Join-Path $results $previousRun) -Recurse -Filter '*.onnx' -ErrorAction SilentlyContinue
    if ($null -eq $models -or $models.Count -eq 0) {
        throw "Training finished but no ONNX model was exported under $previousRun."
    }
    Write-Host 'Exported models:'
    $models | ForEach-Object { Write-Host "  $($_.FullName)" }
}
