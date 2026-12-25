# PinVol (Ltek): first install (or reinstall) straight from GitHub. Download this one file and run it:
#
#   powershell -ExecutionPolicy Bypass -File .\get-pinvol.ps1
#
# 1. Finds where PinVol is running from (or, if it isn't running, where it is installed) and installs there.
#    If that is VPin Studio's resources folder, it installs into C:\vPinball\PinVol-Ltek instead (VPin
#    Studio puts its own PinVol.exe back into resources every time it starts) and takes your levels along.
# 2. Downloads the newest PinVol-Ltek-<version>.zip from GitHub (release-files branch of Ltek/pinvol) and
#    checks it against GitHub's hash.
# 3. Runs the install-pinvol.ps1 from that ZIP: closes PinVol the normal way (it saves first), keeps the old
#    PinVol.exe in _previous\, copies PinVol (Ltek) in, keeps your .ini files, copies the PinVolLink plugin into
#    VPX's plugins folder, and starts PinVol again.
#
#   -Target <folder>   install here, no questions about where
#   -VpxFolder <path>  VPX's folder (the one holding plugins\)
param(
    [string]$Target = '',
    [string]$VpxFolder = '',
    [string]$StudioResources = 'C:\vPinball\VPin-Studio\resources'
)
$ErrorActionPreference = 'Stop'
$Default = 'C:\vPinball\PinVol-Ltek'

function Ask($q, $def = 'y') {
    $a = Read-Host "$q [$(if ($def -eq 'y') { 'Y/n' } else { 'y/N' })]"
    if (-not $a) { $a = $def }
    $a -match '^(y|yes|j|ja)$'
}

# a VPin Studio resources folder: "resources" next to VPin-Studio-Server.exe
function Test-StudioResources([string]$dir) {
    if (-not $dir) { return $false }
    if ((Split-Path -Leaf $dir) -ne 'resources') { return $false }
    $parent = Split-Path -Parent $dir
    return (Test-Path (Join-Path $parent 'VPin-Studio-Server.exe')) -or (Test-Path (Join-Path $parent 'VPin-Studio.exe'))
}

Write-Host 'PinVol (Ltek) install from GitHub' -ForegroundColor Cyan

# ---- where
$iniFrom = ''
if (-not $Target) {
    $running = @(Get-Process -Name PinVol -ErrorAction SilentlyContinue | Where-Object { $_.Path } | ForEach-Object { $_.Path } | Select-Object -Unique)
    $found = $null
    if ($running.Count -gt 1) {
        Write-Host 'PinVol is running from more than one place:'
        for ($i = 0; $i -lt $running.Count; $i++) { Write-Host "  $($i + 1). $($running[$i])" }
        $n = [int](Read-Host 'Which one? (number)')
        $found = $running[$n - 1]
    }
    elseif ($running.Count -eq 1) { $found = $running[0] }

    if ($found) {
        $dir = Split-Path -Parent $found
        $ver = (Get-Item $found).VersionInfo.FileVersion
        Write-Host "PinVol $ver is running from $dir"
    }
    else {
        # not running: an earlier PinVol (Ltek), else VPin Studio's, else a standalone one
        $dir = $null
        foreach ($c in $Default, $StudioResources, 'C:\vPinball\PinVol') {
            if (Test-Path (Join-Path $c 'PinVol.exe')) { $dir = $c; break }
        }
        if ($dir) { Write-Host "PinVol isn't running; found $(Join-Path $dir 'PinVol.exe')" }
        else { Write-Host "PinVol isn't running and wasn't found in the usual places." }
    }

    if ($dir -and (Test-StudioResources $dir)) {
        Write-Host ''
        Write-Host "That is VPin Studio's resources folder. VPin Studio puts its own PinVol.exe back there every time it" -ForegroundColor Yellow
        Write-Host "starts, so PinVol (Ltek) goes into a folder of its own, with your levels and settings copied from there." -ForegroundColor Yellow
        $iniFrom = $dir
        $Target = $Default
        if (-not (Ask "Install into $Target?")) {
            if (Ask "Install into VPin Studio's resources folder anyway? (it is replaced again when VPin Studio starts)" 'n') { $Target = $dir; $iniFrom = '' }
            else { $Target = Read-Host 'Folder to install into' }
        }
    }
    elseif ($dir) {
        $Target = $dir
        if (-not (Ask "Install into $Target?")) { $Target = Read-Host 'Folder to install into' }
    }
    else {
        $Target = $Default
        if (-not (Ask "Install into $Target?")) { $Target = Read-Host 'Folder to install into' }
        if (Test-Path (Join-Path $StudioResources 'PinVolTables.ini')) { $iniFrom = $StudioResources }
    }
}
if (-not $Target) { throw 'no folder given' }
Write-Host "Installing into $Target"

# ---- download
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
$prefix = 'https://raw.githubusercontent.com/Ltek/pinvol/release-files/'
$files = Invoke-RestMethod -Uri 'https://api.github.com/repos/Ltek/pinvol/contents/?ref=release-files' -Headers @{ 'User-Agent' = 'PinVol-Ltek' }
$best = $null
foreach ($f in $files) {
    if ($f.name -match '^PinVol-Ltek-(\d+(\.\d+){1,3})\.zip$' -and $f.download_url.StartsWith($prefix, 'OrdinalIgnoreCase')) {
        $v = [version]$Matches[1]
        if (-not $best -or $v -gt $best.v) { $best = @{ v = $v; f = $f } }
    }
}
if (-not $best) { throw 'no PinVol (Ltek) release found on GitHub' }

$tmp = Join-Path $env:TEMP ('pinvol-get-' + [guid]::NewGuid())
New-Item -ItemType Directory $tmp | Out-Null
try {
    $zip = Join-Path $tmp $best.f.name
    Write-Host "Downloading $($best.f.name)"
    Invoke-WebRequest -Uri $best.f.download_url -OutFile $zip -UseBasicParsing -Headers @{ 'User-Agent' = 'PinVol-Ltek' }
    $bytes = [IO.File]::ReadAllBytes($zip)
    $sha1 = [Security.Cryptography.SHA1]::Create()
    $head = [Text.Encoding]::ASCII.GetBytes("blob $($bytes.Length)`0")
    [void]$sha1.TransformBlock($head, 0, $head.Length, $null, 0)
    [void]$sha1.TransformFinalBlock($bytes, 0, $bytes.Length)
    $hash = -join ($sha1.Hash | ForEach-Object { $_.ToString('x2') })
    if ($hash -ne $best.f.sha) { throw "the download doesn't match GitHub's hash ($hash, expected $($best.f.sha))" }
    Write-Host 'Download checked'

    $src = Join-Path $tmp 'unzipped'
    Expand-Archive -Path $zip -DestinationPath $src -Force
    $installer = Join-Path $src 'install-pinvol.ps1'
    if (-not (Test-Path $installer)) { throw 'install-pinvol.ps1 is not in the download' }

    $inst = @{ Target = $Target; Yes = $true; StudioResources = $StudioResources }
    if ($iniFrom) { $inst.IniFrom = $iniFrom }
    if ($VpxFolder) { $inst.VpxFolder = $VpxFolder }
    & $installer @inst
}
finally {
    Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
}
