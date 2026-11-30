$ErrorActionPreference = "Stop"

$projectRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$srcDir = Join-Path $projectRoot "src"
$distDir = Join-Path $projectRoot "dist"
$manifestPath = Join-Path $projectRoot "app.manifest"
$icoPath = Join-Path $projectRoot "PinNote.ico"
$outExe = Join-Path $distDir "PinNote.exe"

if (-not (Test-Path $distDir)) {
    New-Item -ItemType Directory -Path $distDir | Out-Null
}

# Generate a crisp multi-size (16x16, 32x32, 48x48, 64x64) PNG-encoded .ico file using System.Drawing
Add-Type -AssemblyName System.Drawing

function New-PinNoteBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $pad = [float]($size * 0.12)
    $w = [float]($size - $pad * 2)
    $h = [float]($size - $pad * 2 - $size * 0.04)
    $topY = [float]($pad + $size * 0.06)

    # Warm sticky note card with subtle gradient
    $rect = New-Object System.Drawing.RectangleF($pad, $topY, $w, $h)
    $grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        $rect,
        [System.Drawing.Color]::FromArgb(255, 255, 243, 156),
        [System.Drawing.Color]::FromArgb(255, 248, 213, 72),
        90.0)
    $g.FillRectangle($grad, $rect)

    # Crisp border
    $borderW = [Math]::Max(1.0, [float]($size * 0.045))
    $borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 198, 148, 16), $borderW)
    $g.DrawRectangle($borderPen, $pad, $topY, $w, $h)

    # Note lines
    if ($size -ge 24) {
        $linePen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(160, 130, 98, 20), [Math]::Max(1.0, [float]($size * 0.05)))
        $linePen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
        $linePen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
        $x1 = [float]($pad + $w * 0.22)
        $x2 = [float]($pad + $w * 0.78)
        $x3 = [float]($pad + $w * 0.60)
        $y1 = [float]($topY + $h * 0.44)
        $y2 = [float]($topY + $h * 0.68)
        $g.DrawLine($linePen, $x1, $y1, $x2, $y1)
        $g.DrawLine($linePen, $x1, $y2, $x3, $y2)
        $linePen.Dispose()
    }

    # Red thumbtack head at top center
    $pinR = [float]($size * 0.24)
    $pinX = [float](($size - $pinR) / 2.0)
    $pinY = [float]($size * 0.04)
    $pinBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 226, 62, 52))
    $g.FillEllipse($pinBrush, $pinX, $pinY, $pinR, $pinR)

    $highlightBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(140, 255, 255, 255))
    $g.FillEllipse($highlightBrush, [float]($pinX + $pinR * 0.22), [float]($pinY + $pinR * 0.18), [float]($pinR * 0.32), [float]($pinR * 0.32))

    $highlightBrush.Dispose()
    $pinBrush.Dispose()
    $borderPen.Dispose()
    $grad.Dispose()
    $g.Dispose()
    return $bmp
}

$sizes = @(16, 32, 48, 64)
$pngBuffers = @()
foreach ($s in $sizes) {
    $bmp = New-PinNoteBitmap $s
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngBuffers += ,($ms.ToArray())
    $ms.Dispose()
    $bmp.Dispose()
}

$icoStream = [System.IO.File]::Open($icoPath, [System.IO.FileMode]::Create)
$bw = New-Object System.IO.BinaryWriter($icoStream)
$bw.Write([uint16]0)              # Reserved
$bw.Write([uint16]1)              # Type 1 = ICO
$bw.Write([uint16]$sizes.Count)   # Image count

$dataOffset = 6 + (16 * $sizes.Count)
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $dim = [byte]$sizes[$i]
    $bytes = $pngBuffers[$i]
    $bw.Write($dim)               # Width
    $bw.Write($dim)               # Height
    $bw.Write([byte]0)            # Color palette
    $bw.Write([byte]0)            # Reserved
    $bw.Write([uint16]1)          # Color planes
    $bw.Write([uint16]32)         # Bits per pixel
    $bw.Write([uint32]$bytes.Length)
    $bw.Write([uint32]$dataOffset)
    $dataOffset += $bytes.Length
}
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $bw.Write($pngBuffers[$i])
}
$bw.Flush()
$bw.Dispose()
$icoStream.Dispose()

# Compile with Windows native 64-bit .NET Framework 4.8 C# compiler + WPF assemblies
$fwDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$wpfDir = Join-Path $fwDir "WPF"
$csc = Join-Path $fwDir "csc.exe"

$sources = @(
    (Join-Path $srcDir "Models.cs"),
    (Join-Path $srcDir "NativeMethods.cs"),
    (Join-Path $srcDir "HotKeyHelper.cs"),
    (Join-Path $srcDir "StorageService.cs"),
    (Join-Path $srcDir "ThemePalette.cs"),
    (Join-Path $srcDir "NoteWindow.cs"),
    (Join-Path $srcDir "SettingsWindow.cs"),
    (Join-Path $srcDir "AppController.cs"),
    (Join-Path $srcDir "Program.cs")
)

$cscArgs = @(
    "/nologo",
    "/target:winexe",
    "/platform:anycpu32bitpreferred",
    "/optimize+",
    "/warn:4",
    "/warnaserror+",
    "/out:$outExe",
    "/win32manifest:$manifestPath",
    "/win32icon:$icoPath",
    "/reference:$fwDir\System.dll",
    "/reference:$fwDir\System.Core.dll",
    "/reference:$fwDir\System.Drawing.dll",
    "/reference:$fwDir\System.Windows.Forms.dll",
    "/reference:$fwDir\System.Runtime.Serialization.dll",
    "/reference:$fwDir\System.Xml.dll",
    "/reference:$fwDir\System.Xaml.dll",
    "/reference:$wpfDir\WindowsBase.dll",
    "/reference:$wpfDir\PresentationCore.dll",
    "/reference:$wpfDir\PresentationFramework.dll"
) + $sources

Write-Host "Compiling PinNote.exe..."
& $csc @cscArgs
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

$fileInfo = Get-Item $outExe
Write-Host ("SUCCESS: Built {0} ({1:N1} KB)" -f $fileInfo.FullName, ($fileInfo.Length / 1KB))

# Optional Authenticode signing (SmartScreen / AV reputation).
# Local: set PINNOTE_SIGN_PFX to a .pfx path and PINNOTE_SIGN_PASSWORD (optional if PFX has no password).
# CI: release workflow decodes WINDOWS_CERT_PFX_BASE64 into a temp PFX and sets the same env vars.
function Find-SignTool {
    $cmd = Get-Command signtool.exe -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }

    $kitRoot = "${env:ProgramFiles(x86)}\Windows Kits\10\bin"
    if (-not (Test-Path $kitRoot)) { return $null }

    $candidates = Get-ChildItem -Path $kitRoot -Recurse -Filter signtool.exe -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -match '\\x64\\signtool\.exe$' } |
        Sort-Object FullName -Descending
    if ($candidates -and $candidates.Count -gt 0) {
        return $candidates[0].FullName
    }
    return $null
}

function Invoke-OptionalAuthenticodeSign([string]$exePath) {
    $pfxPath = $env:PINNOTE_SIGN_PFX
    if ([string]::IsNullOrWhiteSpace($pfxPath)) {
        Write-Host "Skipping Authenticode sign (PINNOTE_SIGN_PFX not set)."
        return
    }
    if (-not (Test-Path $pfxPath)) {
        throw "PINNOTE_SIGN_PFX points to missing file: $pfxPath"
    }

    $signtool = Find-SignTool
    if (-not $signtool) {
        throw "signtool.exe not found. Install Windows SDK Signing Tools, or run on windows-latest CI."
    }

    $timestampUrl = $env:PINNOTE_SIGN_TIMESTAMP_URL
    if ([string]::IsNullOrWhiteSpace($timestampUrl)) {
        $timestampUrl = "http://timestamp.digicert.com"
    }

    $signArgs = @(
        "sign",
        "/fd", "SHA256",
        "/td", "SHA256",
        "/tr", $timestampUrl,
        "/f", $pfxPath,
        "/d", "PinNote",
        "/du", "https://github.com/matteo-gz/PinNote"
    )
    if (-not [string]::IsNullOrEmpty($env:PINNOTE_SIGN_PASSWORD)) {
        $signArgs += @("/p", $env:PINNOTE_SIGN_PASSWORD)
    }
    $signArgs += $exePath

    Write-Host "Signing $exePath with Authenticode (SHA256)..."
    & $signtool @signArgs
    if ($LASTEXITCODE -ne 0) {
        throw "signtool failed with exit code $LASTEXITCODE"
    }

    & $signtool @("verify", "/pa", "/v", $exePath)
    if ($LASTEXITCODE -ne 0) {
        throw "signtool verify failed with exit code $LASTEXITCODE"
    }
    Write-Host "Authenticode signature OK."
}

Invoke-OptionalAuthenticodeSign -exePath $outExe
