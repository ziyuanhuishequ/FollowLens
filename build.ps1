param([string]$OutputDirectory = (Join-Path $PSScriptRoot 'dist'))
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { throw '需要 Windows 自带的 .NET Framework 4.x 编译器。' }
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
Add-Type -AssemblyName System.Drawing
$bitmap = New-Object System.Drawing.Bitmap 64,64
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
$graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$graphics.Clear([System.Drawing.Color]::Transparent)
$brush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(21,40,54))
$graphics.FillEllipse($brush, 1, 1, 62, 62)
$pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(43,209,172)),5
$graphics.DrawEllipse($pen, 13, 13, 32, 32)
$graphics.DrawLine($pen, 41, 41, 52, 52)
$pen.Width = 2
$graphics.DrawLine($pen, 29, 21, 29, 37)
$graphics.DrawLine($pen, 21, 29, 37, 29)
$png = New-Object System.IO.MemoryStream
$bitmap.Save($png, [System.Drawing.Imaging.ImageFormat]::Png)
$iconPath = Join-Path ([IO.Path]::GetTempPath()) ("FollowLens-" + [guid]::NewGuid() + ".ico")
$licensePath = "$iconPath.gz"
try {
$stream = [System.IO.File]::Create($iconPath)
$writer = New-Object System.IO.BinaryWriter $stream
$writer.Write([UInt16]0); $writer.Write([UInt16]1); $writer.Write([UInt16]1)
$writer.Write([byte]64); $writer.Write([byte]64); $writer.Write([byte]0); $writer.Write([byte]0)
$writer.Write([UInt16]1); $writer.Write([UInt16]32); $writer.Write([UInt32]$png.Length); $writer.Write([UInt32]22)
$writer.Write($png.ToArray()); $writer.Dispose(); $png.Dispose()
$pen.Dispose(); $brush.Dispose(); $graphics.Dispose(); $bitmap.Dispose()
$zip = [IO.Compression.GZipStream]::new([IO.File]::Create($licensePath), [IO.Compression.CompressionMode]::Compress)
try {
    $bytes = [IO.File]::ReadAllBytes((Join-Path $PSScriptRoot 'LICENSE'))
    $zip.Write($bytes,0,$bytes.Length)
} finally { $zip.Dispose() }
$exe = Join-Path $OutputDirectory 'FollowLens.exe'
& $compiler /nologo "/resource:$licensePath,GPL.gz" /unsafe+ /target:winexe /platform:x64 /optimize+ /deterministic+ /codepage:65001 "/out:$exe" "/win32manifest:$PSScriptRoot\app.manifest" "/win32icon:$iconPath" /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll "$PSScriptRoot\FollowLens.cs" "$PSScriptRoot\Rendering.cs" "$PSScriptRoot\SettingsForm.cs" "$PSScriptRoot\Raster.cs" "$PSScriptRoot\Capture.cs" "$PSScriptRoot\Checks.cs" "$PSScriptRoot\EffectsForm.cs" "$PSScriptRoot\LoginStart.cs"
if ($LASTEXITCODE -ne 0) { throw '编译失败。' }
Get-Item -LiteralPath $exe | Select-Object FullName,Length
} finally {
    Remove-Item -LiteralPath $iconPath,$licensePath -ErrorAction SilentlyContinue
}
