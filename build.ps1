# Buduje dist\PrawoKlik-Claude-Code-Setup.exe. Wymaga PowerShell 7; kompilator Zig pobiera sam, jeśli go nie wskażesz.
param([string]$Zig)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
Set-Location $PSScriptRoot
New-Item build, dist -ItemType Directory -Force | Out-Null

if (-not $Zig) {
    $name = 'zig-x86_64-windows-0.17.1'
    $Zig = "$PSScriptRoot\build\$name\zig.exe"
    if (-not (Test-Path $Zig)) {
        Invoke-WebRequest "https://ziglang.org/download/0.17.1/$name.zip" -OutFile build\zig.zip
        if ((Get-FileHash build\zig.zip).Hash -ne 'b03f477a1943673e02aca0f570e8030dffd536ce1f45cbc4d3326ec31159562e') { throw 'Zła suma kontrolna Zig' }
        Expand-Archive build\zig.zip build -Force
    }
}

& $Zig cc -target x86_64-windows-gnu -shared -O2 -Wall -s -o build\menu.dll src\menu.c -lole32 -lshell32 -luser32 -lgdi32 -ladvapi32 -luuid
if ($LASTEXITCODE) { throw 'Błąd kompilacji menu.dll' }

# Zapasowa kopia terminala Noctty. Adres i suma kontrolna są w Setup.cs.
$source = [regex]::Match((Get-Content src\Setup.cs -Raw), '(?s)BundledTerminal = new Package.*?Url = "(.+?)".*?Sha256 = "(.+?)"')
if (-not (Test-Path build\terminal.zip) -or (Get-FileHash build\terminal.zip).Hash -ne $source.Groups[2].Value) {
    Invoke-WebRequest $source.Groups[1].Value -OutFile build\terminal.zip
    if ((Get-FileHash build\terminal.zip).Hash -ne $source.Groups[2].Value) { throw 'Zła suma kontrolna Noctty' }
}

# Ikona instalatora: znak zachęty ">_" na pomarańczowym tle
Add-Type -AssemblyName System.Drawing
$bmp = [Drawing.Bitmap]::new(256, 256)
$g = [Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = 'AntiAlias'
$path = [Drawing.Drawing2D.GraphicsPath]::new()
foreach ($a in @(8, 8, 180), @(192, 8, 270), @(192, 192, 0), @(8, 192, 90)) { $path.AddArc($a[0], $a[1], 56, 56, $a[2], 90) }
$path.CloseFigure()
$g.FillPath([Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(217, 119, 87)), $path)
$pen = [Drawing.Pen]::new([Drawing.Color]::White, 24)
$pen.StartCap = $pen.EndCap = $pen.LineJoin = 'Round'
$g.DrawLines($pen, [Drawing.Point[]]@([Drawing.Point]::new(68, 80), [Drawing.Point]::new(116, 128), [Drawing.Point]::new(68, 176)))
$g.DrawLine($pen, 136, 176, 190, 176)
$g.Dispose()
$png = [IO.MemoryStream]::new()
$bmp.Save($png, [Drawing.Imaging.ImageFormat]::Png)
$w = [IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot\build\setup.ico"))
$w.Write([byte[]]@(0, 0, 1, 0, 1, 0))
$w.Write([byte[]]@(0, 0, 0, 0, 1, 0, 32, 0))
$w.Write([uint32]$png.Length); $w.Write([uint32]22); $w.Write($png.ToArray()); $w.Dispose()

& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ `
    /win32manifest:src\app.manifest /win32icon:build\setup.ico /resource:build\menu.dll,menu.dll /resource:build\terminal.zip,terminal.zip /resource:src\start.ps1,start.ps1 /resource:src\configure.ps1,configure.ps1 `
    /resource:src\obrazy\.claude-plugin\plugin.json,plugin.json /resource:src\obrazy\hooks\hooks.json,hooks.json /resource:src\obrazy\hooks\register.tsx,register.tsx /resource:src\obrazy\types\index.d.ts,index.d.ts `
    /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:dist\PrawoKlik-Claude-Code-Setup.exe src\Setup.cs src\SetupForm.cs
if ($LASTEXITCODE) { throw 'Błąd kompilacji instalatora' }
Get-Item dist\PrawoKlik-Claude-Code-Setup.exe | Select-Object FullName, Length
