# PinVol (Ltek): install on the cabinet. Run it from the unzipped release folder:
#
#   powershell -ExecutionPolicy Bypass -File .\install-pinvol.ps1
#
# What it does (it asks before each change):
#   1. Makes C:\vPinball\PinVol-Ltek (or -Target) and copies PinVol.exe and PinVol.exe.config there.
#      Not into VPin Studio's resources folder: VPin Studio puts its own PinVol.exe back there on every start.
#   2. The first time, copies your PinVolTables.ini, PinVolVol.ini and PinVolSettings.ini from VPin Studio's
#      resources folder (your levels and keys come along; the originals stay where they are).
#   3. Copies the PinVolLink plugin into VPX's plugins folder, if you give -VpxFolder or it finds VPX.
# Then you point VPin Studio at the new folder (it says how) and switch the plugin on in VPinballX.ini.
param(
    [string]$Target = 'C:\vPinball\PinVol-Ltek',
    [string]$StudioResources = 'C:\vPinball\VPin-Studio\resources',
    [string]$VpxFolder = ''
)
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path

function Ask($q) { (Read-Host "$q [y/n]") -match '^(y|yes|j|ja)$' }

$exe = Join-Path $here 'PinVol\PinVol.exe'
if (-not (Test-Path $exe)) { throw "PinVol\PinVol.exe not found next to this script ($here)" }

Write-Host "PinVol (Ltek) goes to: $Target"
if (-not (Ask 'Go on?')) { exit 0 }

# PinVol must not be running while its files are copied (it saves its levels when it closes)
$running = Get-Process -Name PinVol -ErrorAction SilentlyContinue
if ($running) {
    Write-Host 'PinVol is running. Closing it (it saves its levels first)...'
    foreach ($p in $running) { [void]$p.CloseMainWindow() }
    Start-Sleep -Seconds 3
    Get-Process -Name PinVol -ErrorAction SilentlyContinue | Stop-Process -Force
}

New-Item -ItemType Directory -Force $Target | Out-Null
Copy-Item $exe $Target -Force
$cfg = Join-Path $here 'PinVol\PinVol.exe.config'
if (Test-Path $cfg) { Copy-Item $cfg $Target -Force }
Copy-Item (Join-Path $here 'PinVol\LICENSE.txt') $Target -Force -ErrorAction SilentlyContinue
Copy-Item (Join-Path $here 'send-msg.ps1') $Target -Force -ErrorAction SilentlyContinue
Copy-Item (Join-Path $here 'update-pinvol.ps1') $Target -Force -ErrorAction SilentlyContinue
Write-Host "Copied PinVol.exe to $Target"

foreach ($n in 'PinVolTables.ini', 'PinVolVol.ini', 'PinVolSettings.ini') {
    $dst = Join-Path $Target $n
    $src = Join-Path $StudioResources $n
    if (Test-Path $dst) { Write-Host "  $n is already there: kept" }
    elseif (Test-Path $src) { Copy-Item $src $dst; Write-Host "  copied $n from $StudioResources" }
    else { Write-Host "  $n not found in $StudioResources (PinVol starts with defaults)" }
}

# the VPX plugin
if (-not $VpxFolder) {
    foreach ($c in 'C:\vPinball\VisualPinball', 'C:\vPinball\VPinballX', 'C:\Visual Pinball') {
        if (Test-Path (Join-Path $c 'plugins')) { $VpxFolder = $c; break }
    }
}
$plugin = Join-Path $here 'pinvollink'
if ($VpxFolder -and (Test-Path (Join-Path $VpxFolder 'plugins')) -and (Test-Path $plugin)) {
    if (Ask "Copy the PinVolLink plugin into $VpxFolder\plugins\pinvollink?") {
        Copy-Item $plugin (Join-Path $VpxFolder 'plugins') -Recurse -Force
        Set-Content -Path (Join-Path $Target 'vpx-folder.txt') -Value $VpxFolder    # for update-pinvol.ps1
        Write-Host '  copied. Switch it on in VPinballX.ini:'
        Write-Host '      [Plugin.PinVolLink]'
        Write-Host '      Enable = 1'
    }
}
else {
    Write-Host 'VPX plugins folder not found: copy the pinvollink folder into VPX''s plugins folder yourself (or run again with -VpxFolder).'
}

Write-Host ''
Write-Host 'Last step, in VPin Studio: Preferences > PinVol > installation folder:' -ForegroundColor Yellow
Write-Host "    $Target" -ForegroundColor Yellow
Write-Host 'VPin Studio then starts this PinVol and edits the levels in this folder.'
if (Ask 'Start PinVol (Ltek) now?') { Start-Process -FilePath (Join-Path $Target 'PinVol.exe') -WorkingDirectory $Target }
