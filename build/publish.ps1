<#
.SYNOPSIS
  Builds the portable release: publish/Spruce.exe (single file, self-contained, win-x64) and the download
  package dist/Spruce_v.<version>.zip (Spruce.exe, LICENSE.txt, NOTICE.txt,
  THIRD-PARTY-NOTICES.txt in the ZIP root).
.DESCRIPTION
  Run from anywhere: pwsh build/publish.ps1
  All publish settings (single file, self-contained, compression, RID, version, license files) live in
  src/Spruce.App/Spruce.App.csproj.
#>
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'src/Spruce.App/Spruce.App.csproj'
$out = Join-Path $root 'publish'

# Remove only the previous build output. SpruceData next to the EXE holds the user's captures and settings
# (whoever runs Spruce from this folder) and must survive every rebuild.
if (Test-Path $out) {
    Get-ChildItem $out -Force | Where-Object { $_.Name -ne 'SpruceData' } | Remove-Item -Recurse -Force
}

dotnet publish $project -c Release -r win-x64 -o $out --nologo
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }

$exe = Join-Path $out 'Spruce.exe'
if (-not (Test-Path $exe)) { throw "Expected $exe was not produced." }

# SkiaSharp's NuGet package ships a 95 MB libSkiaSharp.pdb that publish copies next to the exe; the portable release is the EXE alone.
Get-ChildItem $out -Filter *.pdb | Remove-Item -Force

# The license texts are copied next to the EXE by the csproj (CopyToPublishDirectory, ExcludeFromSingleFile).
$packageFiles = @('Spruce.exe', 'LICENSE.txt', 'NOTICE.txt', 'THIRD-PARTY-NOTICES.txt') | ForEach-Object { Join-Path $out $_ }
foreach ($file in $packageFiles) {
    if (-not (Test-Path $file)) { throw "Expected $file was not produced." }
}

# Release rule (CLAUDE.md, docs/RELEASE.md): NOTICE.txt and THIRD-PARTY-NOTICES.txt must name exactly the SkiaSharp
# and .NET runtime versions this build bundles. Both come from the restore that publish just ran.
$assets = Get-Content (Join-Path $root 'src/Spruce.App/obj/project.assets.json') -Raw | ConvertFrom-Json
$skia = (($assets.libraries.PSObject.Properties.Name | Where-Object { $_ -like 'SkiaSharp/*' }) -split '/')[1]
$runtime = ($assets.project.frameworks.PSObject.Properties.Value.downloadDependencies |
    Where-Object { $_.name -eq 'Microsoft.NETCore.App.Runtime.win-x64' } | Select-Object -First 1).version -replace '[\[\]\s]', '' -replace ',.*$', ''
$notice = Get-Content (Join-Path $root 'NOTICE.txt') -Raw -Encoding utf8
# only the Windows part: the Linux block names the same components and must not satisfy the checks below
$windowsNotice = ($notice -split 'Linux-AppImage')[0]
$notices = Get-Content (Join-Path $root 'THIRD-PARTY-NOTICES.txt') -Raw -Encoding utf8
$stale = @()
if (-not $skia -or -not $runtime) { $stale += "could not read the SkiaSharp/.NET versions from project.assets.json" }
if (-not $windowsNotice.Contains("SkiaSharp $skia")) { $stale += "NOTICE.txt does not name SkiaSharp $skia" }
if (-not $windowsNotice.Contains("Microsoft .NET $runtime ")) { $stale += "NOTICE.txt does not name Microsoft .NET $runtime" }
if (-not $notices.Contains("SkiaSharp.NativeAssets.Win32 $skia")) { $stale += "THIRD-PARTY-NOTICES.txt is not from SkiaSharp $skia" }
if (-not $notices.Contains("Microsoft.NETCore.App.Runtime.win-x64 $runtime")) { $stale += "THIRD-PARTY-NOTICES.txt is not from .NET runtime $runtime" }
if ($stale) {
    throw ("License files are out of date (see docs/RELEASE.md, step 2):`n  " + ($stale -join "`n  "))
}
"License files match SkiaSharp $skia and .NET runtime $runtime."

# Download package: the four files in the ZIP root, never SpruceData. Version from the EXE (without the +commit suffix).
$version = (Get-Item $exe).VersionInfo.ProductVersion -replace '\+.*$', ''
$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null
$zip = Join-Path $dist "Spruce_v.$version.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path $packageFiles -DestinationPath $zip -CompressionLevel Optimal

$size = (Get-Item $exe).Length
'{0}  {1:N1} MB' -f $exe, ($size / 1MB)
Get-ChildItem $out | Select-Object Name, @{n='MB'; e={ [math]::Round($_.Length / 1MB, 1) }} | Format-Table -AutoSize
'{0}  {1:N1} MB' -f $zip, ((Get-Item $zip).Length / 1MB)
