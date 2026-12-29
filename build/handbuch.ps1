<#
.SYNOPSIS
  Builds the user manual as one self-contained HTML file and as a PDF from Website/anleitung.html.
.DESCRIPTION
  Run from anywhere: pwsh build/handbuch.ps1 [-OutDir <folder>]   (default: publish/)
  The HTML gets all styles and pictures embedded and needs no other file. The PDF is printed by Microsoft Edge without a
  window, twice: the first pass tells on which page each chapter starts, the second one prints these numbers into the
  table of contents.
#>
param([string]$OutDir)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$site = Join-Path $root 'Website'
if (-not $OutDir) { $OutDir = Join-Path $root 'publish' }
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$OutDir = (Resolve-Path -LiteralPath $OutDir).ProviderPath
$utf8 = New-Object System.Text.UTF8Encoding($false)
$latin1 = [Text.Encoding]::GetEncoding(28591)

function Read-Site([string]$name) { [IO.File]::ReadAllText((Join-Path $site $name), $utf8) }

# --- one file: styles and pictures inside, website-only links out -----------------------------------------------------
$html = Read-Site 'anleitung.html'
$html = [regex]::Replace($html, '(?s)\s*<!-- nur-website -->.*?<!-- /nur-website -->', '')
$html = $html.Replace('href="index.html"', 'href="#"')
$html = [regex]::Replace($html, '<link rel="icon" href="favicon.ico"[^>]*>\r?\n', '')
$html = [regex]::Replace($html, '<link rel="stylesheet" href="([^"]+)"( media="[^"]+")?>', {
    param($m) "<style$($m.Groups[2].Value)>`n$(Read-Site $m.Groups[1].Value)</style>" })
$html = [regex]::Replace($html, '(src|href)="([^"#:]+\.png)"', {
    param($m) '{0}="data:image/png;base64,{1}"' -f $m.Groups[1].Value, [Convert]::ToBase64String([IO.File]::ReadAllBytes((Join-Path $site $m.Groups[2].Value))) })
$left = [regex]::Matches($html, '(?:src|href)="(?!#|data:|https://)[^"]*"')
if ($left.Count) { throw "Not embedded: $($left.Value -join ', ')" }
$htmlOut = Join-Path $OutDir 'Spruce-Anwenderhandbuch.html'
[IO.File]::WriteAllText($htmlOut, $html, $utf8)

# --- PDF ---------------------------------------------------------------------------------------------------------------
$edge = @("${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe", "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe") |
    Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $edge) { throw 'Microsoft Edge was not found; the PDF cannot be printed.' }
$work = Join-Path ([IO.Path]::GetTempPath()) ('spruce-handbuch-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null

function Out-Pdf([string]$content, [string]$name) {
    $page = Join-Path $work "$name.html"; $pdf = Join-Path $work "$name.pdf"
    [IO.File]::WriteAllText($page, $content, $utf8)
    Start-Process $edge -Wait -ArgumentList '--headless', '--disable-gpu', '--no-first-run', '--no-pdf-header-footer',
        "--user-data-dir=`"$work\profil`"", "--print-to-pdf=`"$pdf`"", ([Uri]$page).AbsoluteUri
    if (-not (Test-Path $pdf)) { throw 'Microsoft Edge did not write a PDF.' }
    $pdf
}

# The page each link target sits on, read from the PDF's own (uncompressed) page tree and named destinations.
function Get-TargetPages([string]$pdf) {
    $text = $latin1.GetString([IO.File]::ReadAllBytes($pdf))
    $objects = @{}
    foreach ($m in [regex]::Matches($text, '(?s)(?:^|\n)(\d+) 0 obj\s*(.*?)\s*(?:endobj|stream)')) { $objects[$m.Groups[1].Value] = $m.Groups[2].Value }
    $order = New-Object System.Collections.Generic.List[string]
    function Add-Pages([string]$id) {
        $kids = [regex]::Match($objects[$id], '(?s)/Kids\s*\[(.*?)\]')
        if (-not $kids.Success) { $order.Add($id); return }
        foreach ($k in [regex]::Matches($kids.Groups[1].Value, '(\d+) 0 R')) { Add-Pages $k.Groups[1].Value }
    }
    Add-Pages ([regex]::Match(($objects.Values | Where-Object { $_ -match '/Type\s*/Catalog' }), '/Pages (\d+) 0 R').Groups[1].Value)
    $pages = @{}
    foreach ($m in [regex]::Matches($text, '/([\w-]+)\s*\[(\d+) 0 R\s*/XYZ')) { $pages[$m.Groups[1].Value] = $order.IndexOf($m.Groups[2].Value) + 1 }
    $pages
}

function Add-PageNumbers([string]$content, $pages) {
    [regex]::Replace($content, '<li><a href="#([\w-]+)">([^<]+)</a></li>', {
        param($m)
        $id = $m.Groups[1].Value
        if (-not $pages[$id]) { throw "No page found for chapter '$id'." }
        '<li><a href="#{0}">{1}</a><span class="seite">{2}</span></li>' -f $id, $m.Groups[2].Value, $pages[$id] })
}

try {
    $pages = Get-TargetPages (Out-Pdf $html 'erster')
    $final = Out-Pdf (Add-PageNumbers $html $pages) 'zweiter'
    $check = Get-TargetPages $final
    foreach ($id in $pages.Keys) { if ($pages[$id] -ne $check[$id]) { throw "The page numbers moved between the passes ('$id')." } }
    Copy-Item $final (Join-Path $OutDir 'Spruce-Anwenderhandbuch.pdf') -Force
}
finally { Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue }

Get-ChildItem $OutDir -Filter 'Spruce-Anwenderhandbuch.*' | ForEach-Object { '{0}  {1:N2} MB' -f $_.FullName, ($_.Length / 1MB) }
