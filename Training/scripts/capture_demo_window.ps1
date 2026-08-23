[CmdletBinding()]
param(
    [string]$OutputPath,
    [string]$ProcessName = 'EvoLifeTraining',
    [ValidateRange(1, 30)]
    [int]$WaitSeconds = 10
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
if ([string]::IsNullOrWhiteSpace($OutputPath)) {
    $stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
    $OutputPath = Join-Path $root "Training\evaluation\manual-$stamp.png"
}
$OutputPath = [System.IO.Path]::GetFullPath($OutputPath)

Add-Type -AssemblyName System.Drawing
if (-not ('EvoLifeWindowCapture' -as [type])) {
    Add-Type -ReferencedAssemblies 'System.Drawing.dll' -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public static class EvoLifeWindowCapture
{
    [StructLayout(LayoutKind.Sequential)]
    struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

    [DllImport("user32.dll")]
    static extern bool PrintWindow(IntPtr hWnd, IntPtr hdcBlt, uint flags);

    public static Bitmap Capture(IntPtr handle)
    {
        RECT rect;
        if (!GetWindowRect(handle, out rect))
            throw new InvalidOperationException("Could not read the Unity window bounds.");

        int width = Math.Max(1, rect.Right - rect.Left);
        int height = Math.Max(1, rect.Bottom - rect.Top);
        Bitmap bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            IntPtr hdc = graphics.GetHdc();
            try
            {
                if (!PrintWindow(handle, hdc, 2))
                    throw new InvalidOperationException("Windows could not capture the Unity window.");
            }
            finally
            {
                graphics.ReleaseHdc(hdc);
            }
        }
        return bitmap;
    }
}
'@
}

$deadline = (Get-Date).AddSeconds($WaitSeconds)
$player = $null
do {
    $player = Get-Process -Name $ProcessName -ErrorAction SilentlyContinue |
        Where-Object { $_.MainWindowHandle -ne [IntPtr]::Zero } |
        Select-Object -First 1
    if ($null -eq $player) {
        Start-Sleep -Milliseconds 250
    }
} while ($null -eq $player -and (Get-Date) -lt $deadline)

if ($null -eq $player) {
    throw "No visible $ProcessName window was found within $WaitSeconds seconds."
}

$directory = Split-Path -Parent $OutputPath
if (-not [string]::IsNullOrWhiteSpace($directory)) {
    New-Item -ItemType Directory -Path $directory -Force | Out-Null
}

$bitmap = [EvoLifeWindowCapture]::Capture($player.MainWindowHandle)
try {
    $bitmap.Save($OutputPath, [System.Drawing.Imaging.ImageFormat]::Png)
}
finally {
    $bitmap.Dispose()
}

Write-Host "Captured EvoLife demo window: $OutputPath"
Write-Output $OutputPath
