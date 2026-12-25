# PinVol (Ltek): install from an unzipped release. get-pinvol.ps1 downloads the release and runs this for
# you; by hand, in the unzipped folder:
#
#   powershell -ExecutionPolicy Bypass -File .\install-pinvol.ps1 [-Target <folder>]
#
#   -Target     where PinVol (Ltek) goes (default C:\vPinball\PinVol-Ltek)
#   -IniFrom    where to take PinVolTables.ini, PinVolVol.ini and PinVolSettings.ini from the first time
#               (default: the folder of a running PinVol, else VPin Studio's resources folder)
#   -VpxFolder  VPX's folder (the one holding plugins\), for the PinVolLink plugin
#   -Restart    start PinVol afterwards without asking
#   -Yes        don't ask (for get-pinvol.ps1)
#
# Every running PinVol is closed first (they would fight over the volume); each saves its levels as it
# closes. The .ini files already in -Target are never replaced; an old PinVol.exe there is kept in
# _previous\<version>\. Log: pinvol-update.log in -Target.
param(
    [string]$Target = 'C:\vPinball\PinVol-Ltek',
    [string]$IniFrom = '',
    [string]$StudioResources = 'C:\vPinball\VPin-Studio\resources',
    [string]$VpxFolder = '',
    [switch]$Restart,
    [switch]$Yes
)
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path

function Ask($q) { if ($Yes) { return $true }; (Read-Host "$q [y/n]") -match '^(y|yes|j|ja)$' }
New-Item -ItemType Directory -Force $Target | Out-Null
$log = Join-Path $Target 'pinvol-update.log'
function Say($t) { Add-Content -Path $log -Value ((Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + ' ' + $t); Write-Host $t }

# Close PinVol the normal way, so it saves its levels: PinVol (Ltek) gets a "quit" message on its mailslot;
# mjr's PinVol (which ignores it) is asked to close its window. Force-stopped only if still running after that.
# $OnlyPath: close only the PinVol running from this PinVol.exe. Returns the paths that were running.
function Stop-PinVol([string]$OnlyPath = '') {
    $all = @(Get-Process -Name PinVol -ErrorAction SilentlyContinue)
    $mine = @($all | Where-Object { -not $OnlyPath -or $_.Path -eq $OnlyPath })
    if (-not $mine.Count) { return @() }
    $paths = @($mine | ForEach-Object { $_.Path })
    # only one PinVol can own the mailslot; with others running, "quit" might reach the wrong one
    if ($all.Count -eq $mine.Count) {
        if (-not ('PinVolLtek.Slot' -as [type])) {
            Add-Type -Namespace PinVolLtek -Name Slot -MemberDefinition @'
[DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
public static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr tmpl);
[DllImport("kernel32.dll", SetLastError = true)]
public static extern bool WriteFile(IntPtr h, byte[] buf, int len, out int written, IntPtr ov);
[DllImport("kernel32.dll")]
public static extern bool CloseHandle(IntPtr h);
'@
        }
        $h = [PinVolLtek.Slot]::CreateFileW('\\.\mailslot\Pinscape.PinVol', 0x40000000, 1, [IntPtr]::Zero, 3, 0x80, [IntPtr]::Zero)
        if ($h -ne [IntPtr](-1)) {
            $b = [Text.Encoding]::Unicode.GetBytes('quit'); $n = 0
            [void][PinVolLtek.Slot]::WriteFile($h, $b, $b.Length, [ref]$n, [IntPtr]::Zero)
            [void][PinVolLtek.Slot]::CloseHandle($h)
        }
        foreach ($p in $mine) { [void]$p.WaitForExit(15000) }
    }
    foreach ($p in $mine) {
        $p.Refresh()
        if (-not $p.HasExited) { [void]$p.CloseMainWindow(); [void]$p.WaitForExit(3000) }
        $p.Refresh()
        if (-not $p.HasExited) { Write-Host "PinVol ($($p.Path)) didn't close: stopping it"; Stop-Process -Id $p.Id -Force }
    }
    return $paths
}

$exe = Join-Path $here 'PinVol\PinVol.exe'
if (-not (Test-Path $exe)) { throw "PinVol\PinVol.exe not found next to this script ($here)" }
$newVersion = (Get-Item $exe).VersionInfo.FileVersion
$targetExe = Join-Path $Target 'PinVol.exe'

Say "---- install PinVol (Ltek) $newVersion into $Target"
if (-not (Ask "Install PinVol (Ltek) $newVersion into $Target?")) { exit 0 }

# where the levels come from the first time: a running PinVol's folder, else VPin Studio's
$running = @(Get-Process -Name PinVol -ErrorAction SilentlyContinue | ForEach-Object { $_.Path } | Where-Object { $_ })
if (-not $IniFrom) {
    $other = @($running | Where-Object { $_ -ne $targetExe })
    $IniFrom = if ($other.Count) { Split-Path -Parent $other[0] } else { $StudioResources }
}

$closed = @(Stop-PinVol)
foreach ($p in $closed) { Say "closed PinVol ($p)" }

if (Test-Path $targetExe) {
    $old = (Get-Item $targetExe).VersionInfo.FileVersion
    $keep = Join-Path $Target ('_previous\' + $old)
    New-Item -ItemType Directory -Force $keep | Out-Null
    Copy-Item $targetExe $keep -Force
    $oldCfg = Join-Path $Target 'PinVol.exe.config'
    if (Test-Path $oldCfg) { Copy-Item $oldCfg $keep -Force }
    Say "kept the old PinVol.exe ($old) in $keep"
}
Copy-Item $exe $Target -Force
$cfg = Join-Path $here 'PinVol\PinVol.exe.config'
if (Test-Path $cfg) { Copy-Item $cfg $Target -Force }
foreach ($n in 'PinVol\LICENSE.txt', 'send-msg.ps1', 'update-pinvol.ps1', 'install-pinvol.ps1', 'get-pinvol.ps1', 'README.md', 'CHANGELOG.md') {
    $f = Join-Path $here $n
    if ((Test-Path $f) -and ((Split-Path -Parent (Resolve-Path $f)) -ne (Resolve-Path $Target).Path)) { Copy-Item $f $Target -Force }
}
Say "installed PinVol.exe $newVersion"

foreach ($n in 'PinVolTables.ini', 'PinVolVol.ini', 'PinVolSettings.ini') {
    $dst = Join-Path $Target $n
    $src = Join-Path $IniFrom $n
    if (Test-Path $dst) { Say "  $n is already there: kept" }
    elseif (Test-Path $src) { Copy-Item $src $dst; Say "  copied $n from $IniFrom" }
    else { Say "  $n not found in $IniFrom (PinVol starts with defaults)" }
}

# the VPX plugin
if (-not $VpxFolder) {
    $saved = Join-Path $Target 'vpx-folder.txt'
    if (Test-Path $saved) { $VpxFolder = (Get-Content $saved -TotalCount 1).Trim() }
}
if (-not $VpxFolder) {
    foreach ($c in 'C:\vPinball\VisualPinball', 'C:\vPinball\VPinballX', 'C:\Visual Pinball') {
        if (Test-Path (Join-Path $c 'plugins')) { $VpxFolder = $c; break }
    }
}
$plugin = Join-Path $here 'pinvollink'
if ($VpxFolder -and (Test-Path (Join-Path $VpxFolder 'plugins')) -and (Test-Path $plugin)) {
    Set-Content -Path (Join-Path $Target 'vpx-folder.txt') -Value $VpxFolder
    if (Get-Process -Name 'VPinballX*' -ErrorAction SilentlyContinue) {
        Say "VPX is running: the PinVolLink plugin was not copied. Close VPX and run install-pinvol.ps1 (or update-pinvol.ps1) again."
    }
    elseif (Ask "Copy the PinVolLink plugin into $VpxFolder\plugins\pinvollink?") {
        Copy-Item $plugin (Join-Path $VpxFolder 'plugins') -Recurse -Force
        Say "copied the PinVolLink plugin into $VpxFolder\plugins\pinvollink"
        $ini = @(Get-ChildItem -Path $VpxFolder, "$env:APPDATA\VPinballX" -Filter 'VPinballX*.ini' -ErrorAction SilentlyContinue)
        $on = $ini | Where-Object { (Get-Content $_.FullName -Raw) -match '(?ms)^\[Plugin\.PinVolLink\][^\[]*^Enable\s*=\s*1' }
        if (-not $on) {
            Write-Host '  Switch it on in VPinballX.ini:' -ForegroundColor Yellow
            Write-Host '      [Plugin.PinVolLink]' -ForegroundColor Yellow
            Write-Host '      Enable = 1' -ForegroundColor Yellow
        }
    }
}
else { Say "VPX plugins folder not found: copy the pinvollink folder into VPX's plugins folder yourself (or run again with -VpxFolder)." }

# VPin Studio
$studioRes = (Test-Path $StudioResources) -and ((Resolve-Path $Target).Path -eq (Resolve-Path $StudioResources).Path)
if ($studioRes) {
    Write-Host ''
    Write-Host "Note: this is VPin Studio's resources folder. VPin Studio puts its own PinVol.exe back here every time it starts." -ForegroundColor Yellow
}
elseif (Test-Path $StudioResources) {
    Write-Host ''
    Write-Host 'In VPin Studio: Preferences > PinVol > installation folder:' -ForegroundColor Yellow
    Write-Host "    $Target" -ForegroundColor Yellow
    Write-Host 'so VPin Studio starts this PinVol and edits the levels in this folder.'
}

if ($Restart -or $closed.Count -or (Ask 'Start PinVol (Ltek) now?')) {
    Start-Process -FilePath $targetExe -WorkingDirectory $Target
    Say 'started PinVol'
}
Say 'done'
