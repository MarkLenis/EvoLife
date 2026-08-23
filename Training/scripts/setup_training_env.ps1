[CmdletBinding()]
param(
    [string]$EnvironmentPath,
    [string]$CondaPath,
    [switch]$Gpu,
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
if ([string]::IsNullOrWhiteSpace($EnvironmentPath)) {
    $EnvironmentPath = Join-Path $root 'Training\.conda'
}
$EnvironmentPath = [System.IO.Path]::GetFullPath($EnvironmentPath)
$requirementsName = if ($Gpu) { 'requirements-gpu.txt' } else { 'requirements.txt' }
$requirements = Join-Path $root "Training\$requirementsName"

function Resolve-CondaExecutable {
    param([string]$Requested)

    if (-not [string]::IsNullOrWhiteSpace($Requested)) {
        if (-not (Test-Path -LiteralPath $Requested -PathType Leaf)) {
            throw "Conda executable does not exist: $Requested"
        }
        return (Resolve-Path -LiteralPath $Requested).Path
    }

    if (-not [string]::IsNullOrWhiteSpace($env:CONDA_EXE) -and
        (Test-Path -LiteralPath $env:CONDA_EXE -PathType Leaf)) {
        return $env:CONDA_EXE
    }

    $standardInstalls = @(
        (Join-Path $env:USERPROFILE 'miniconda3\Scripts\conda.exe'),
        (Join-Path $env:LOCALAPPDATA 'miniconda3\Scripts\conda.exe'),
        (Join-Path $env:USERPROFILE 'anaconda3\Scripts\conda.exe'),
        (Join-Path $env:LOCALAPPDATA 'anaconda3\Scripts\conda.exe')
    )
    foreach ($candidate in $standardInstalls) {
        if (Test-Path -LiteralPath $candidate -PathType Leaf) {
            return $candidate
        }
    }

    foreach ($name in @('mamba', 'conda')) {
        $command = Get-Command $name -ErrorAction SilentlyContinue
        if ($null -ne $command) {
            return $command.Source
        }
    }

    throw 'Conda or Mamba is required. Install Miniconda, then rerun this script (or pass -CondaPath).'
}

$conda = Resolve-CondaExecutable -Requested $CondaPath
$python = Join-Path $EnvironmentPath 'python.exe'
if (-not (Test-Path -LiteralPath $python -PathType Leaf)) {
    $python = Join-Path $EnvironmentPath 'bin\python'
}

if ($Force -or -not (Test-Path -LiteralPath $python -PathType Leaf)) {
    Write-Host "Creating Python 3.10.12 environment at $EnvironmentPath"
    # Use conda-forge explicitly so automated setup does not depend on or prompt for
    # acceptance of Anaconda's default-channel Terms of Service.
    & $conda create `
        --yes `
        --override-channels `
        --channel conda-forge `
        --prefix $EnvironmentPath `
        'python=3.10.12' `
        pip
    if ($LASTEXITCODE -ne 0) {
        throw "Conda environment creation failed with exit code $LASTEXITCODE."
    }
}

& $conda run --prefix $EnvironmentPath python -m pip install --upgrade pip
if ($LASTEXITCODE -ne 0) {
    throw "pip upgrade failed with exit code $LASTEXITCODE."
}
if ($Gpu) {
    # CUDA 12.8 is the first official PyTorch wheel family with Blackwell
    # support. Keep PyPI as the primary index for ML-Agents and its dependencies.
    & $conda run --prefix $EnvironmentPath python -m pip install `
        --requirement $requirements `
        --extra-index-url 'https://download.pytorch.org/whl/cu128'
}
else {
    & $conda run --prefix $EnvironmentPath python -m pip install --requirement $requirements
}
if ($LASTEXITCODE -ne 0) {
    throw "ML-Agents installation failed with exit code $LASTEXITCODE."
}
if ($Gpu) {
    $gpuProbe = "import torch; assert torch.cuda.is_available(), 'CUDA is not available'; print('GPU ready: ' + torch.cuda.get_device_name(0) + ' | torch ' + torch.__version__)"
    & $conda run --prefix $EnvironmentPath python -c $gpuProbe
    if ($LASTEXITCODE -ne 0) {
        throw 'CUDA PyTorch was installed, but the GPU validation failed. Check the NVIDIA driver.'
    }
}
$validationErrorPreference = $ErrorActionPreference
$ErrorActionPreference = 'Continue'
try {
    # ML-Agents 1.1 emits a pkg_resources deprecation warning on stderr even
    # when startup succeeds. Validate the native exit code, not empty stderr.
    & $conda run --prefix $EnvironmentPath mlagents-learn --help *> $null
    $trainerExitCode = $LASTEXITCODE
}
finally {
    $ErrorActionPreference = $validationErrorPreference
}
if ($trainerExitCode -ne 0) {
    throw 'mlagents-learn was installed but could not start.'
}

Write-Host "Training environment ready: $EnvironmentPath"
Write-Host "Compute profile: $(if ($Gpu) { 'CUDA GPU' } else { 'CPU' })"
Write-Host 'Next: .\Training\scripts\train.ps1 -Role combined -SmokeTest'
