# PinVol (Ltek): update to the newest version from GitHub.
#
# PinVol's "Update" button runs this for you. By hand, in PinVol's folder:
#
#   powershell -ExecutionPolicy Bypass -File .\update-pinvol.ps1
#
# It looks on GitHub (release-files branch of Ltek/pinvol) for a newer PinVol-Ltek-<version>.zip, checks the
# download against GitHub's hash, closes PinVol, keeps the old PinVol.exe in _previous\<old version>\,
# copies the new one in, updates the PinVolLink plugin in VPX's plugins folder (unless VPX is running), and
# starts PinVol again if it was running. Your .ini files are never touched. Log: pinvol-update.log.
#
#   -Source <folder>   install from an unzipped release instead of downloading (PinVol's button uses this)
#   -Zip <file>        install from a downloaded ZIP
#   -WaitPid <pid>     wait for that PinVol to close first
#   -Restart           start PinVol afterwards
#   -VpxFolder <path>  VPX's folder (the one holding plugins\); otherwise from vpx-folder.txt or the usual places
param(
    [string]$Target = '',
    [string]$Source = '',
    [string]$Zip = '',
    [int]$WaitPid = 0,
    [switch]$Restart,
    [string]$VpxFolder = ''
)
$ErrorActionPreference = 'Stop'
if (-not $Target) { $Target = Split-Path -Parent $MyInvocation.MyCommand.Path }
if ($Source -and -not $PSBoundParameters.ContainsKey('Target')) {
    # run from the unzipped update folder: PinVol's folder is two levels up (<PinVol>\_update\<version>\)
    $Target = Split-Path -Parent (Split-Path -Parent $Source)
}
$log = Join-Path $Target 'pinvol-update.log'
function Say($t) { $line = (Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + ' ' + $t; Add-Content -Path $log -Value $line; Write-Host $t }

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

$tmp = $null
try {
    Say "---- PinVol update into $Target"
    $exe = Join-Path $Target 'PinVol.exe'
    $current = if (Test-Path $exe) { (Get-Item $exe).VersionInfo.FileVersion } else { '0.0' }
    Say "installed: $current"

    if (-not $Source) {
        if (-not $Zip) {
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
            if (-not $best) { throw 'no release found on GitHub' }
            if ($best.v -le [version]$current) { Say "The newest version is installed ($current)."; exit 0 }
            Say "downloading $($best.f.name)"
            $tmp = Join-Path $env:TEMP ('pinvol-update-' + [guid]::NewGuid())
            New-Item -ItemType Directory $tmp | Out-Null
            $Zip = Join-Path $tmp $best.f.name
            Invoke-WebRequest -Uri $best.f.download_url -OutFile $Zip -UseBasicParsing -Headers @{ 'User-Agent' = 'PinVol-Ltek' }
            $bytes = [IO.File]::ReadAllBytes($Zip)
            $sha1 = [Security.Cryptography.SHA1]::Create()
            $head = [Text.Encoding]::ASCII.GetBytes("blob $($bytes.Length)`0")
            [void]$sha1.TransformBlock($head, 0, $head.Length, $null, 0)
            [void]$sha1.TransformFinalBlock($bytes, 0, $bytes.Length)
            $hash = -join ($sha1.Hash | ForEach-Object { $_.ToString('x2') })
            if ($hash -ne $best.f.sha) { throw "the download doesn't match GitHub's hash ($hash, expected $($best.f.sha))" }
            Say 'download checked'
        }
        if (-not $tmp) { $tmp = Join-Path $env:TEMP ('pinvol-update-' + [guid]::NewGuid()); New-Item -ItemType Directory $tmp | Out-Null }
        $Source = Join-Path $tmp 'unzipped'
        Expand-Archive -Path $Zip -DestinationPath $Source -Force
    }

    $newExe = Join-Path $Source 'PinVol\PinVol.exe'
    if (-not (Test-Path $newExe)) { throw "PinVol\PinVol.exe not found in $Source" }
    $newVersion = (Get-Item $newExe).VersionInfo.FileVersion
    Say "new: $newVersion"

    # PinVol must be closed: it saves its levels when it closes
    if ($WaitPid -gt 0) {
        Say "waiting for PinVol (process $WaitPid) to close"
        $p = Get-Process -Id $WaitPid -ErrorAction SilentlyContinue
        if ($p -and -not $p.WaitForExit(30000)) { Say 'it did not close in 30 s: stopping it'; Stop-Process -Id $WaitPid -Force }
        $Restart = $true
    }
    $closed = @(Stop-PinVol $exe)
    if ($closed.Count) { Say 'closed PinVol'; $Restart = $true }

    # keep the old build
    if (Test-Path $exe) {
        $keep = Join-Path $Target ('_previous\' + $current)
        New-Item -ItemType Directory -Force $keep | Out-Null
        Copy-Item $exe $keep -Force
        $oldCfg = Join-Path $Target 'PinVol.exe.config'
        if (Test-Path $oldCfg) { Copy-Item $oldCfg $keep -Force }
        Say "kept the old PinVol.exe in $keep"
    }

    Copy-Item $newExe $Target -Force
    $newCfg = Join-Path $Source 'PinVol\PinVol.exe.config'
    if (Test-Path $newCfg) { Copy-Item $newCfg $Target -Force }
    foreach ($n in 'PinVol\LICENSE.txt', 'send-msg.ps1', 'update-pinvol.ps1', 'install-pinvol.ps1', 'README.md', 'CHANGELOG.md') {
        $f = Join-Path $Source $n
        if (Test-Path $f) { Copy-Item $f $Target -Force }
    }
    Say "installed PinVol $newVersion"

    # the plugin
    if (-not $VpxFolder) {
        $saved = Join-Path $Target 'vpx-folder.txt'
        if (Test-Path $saved) { $VpxFolder = (Get-Content $saved -TotalCount 1).Trim() }
    }
    if (-not $VpxFolder) {
        foreach ($c in 'C:\vPinball\VisualPinball', 'C:\vPinball\VPinballX', 'C:\Visual Pinball') {
            if (Test-Path (Join-Path $c 'plugins\pinvollink')) { $VpxFolder = $c; break }
        }
    }
    $newPlugin = Join-Path $Source 'pinvollink'
    $plugDir = if ($VpxFolder) { Join-Path $VpxFolder 'plugins\pinvollink' } else { '' }
    if ($plugDir -and (Test-Path $plugDir) -and (Test-Path $newPlugin)) {
        if (Get-Process -Name 'VPinballX*' -ErrorAction SilentlyContinue) {
            Say 'VPX is running: the PinVolLink plugin was not updated. Run update-pinvol.ps1 again with VPX closed.'
        }
        else {
            Copy-Item (Join-Path $newPlugin '*') $plugDir -Recurse -Force
            Say "updated the PinVolLink plugin in $plugDir"
        }
    }
    else { Say 'PinVolLink plugin folder not found: plugin not updated' }

    if ($Restart) {
        Start-Process -FilePath $exe -WorkingDirectory $Target
        Say 'started PinVol'
    }
    Say 'done'
}
catch {
    Say ('UPDATE FAILED: ' + $_.Exception.Message)
    if ($Restart -and (Test-Path (Join-Path $Target 'PinVol.exe')) -and -not (Get-Process -Name PinVol -ErrorAction SilentlyContinue)) {
        Start-Process -FilePath (Join-Path $Target 'PinVol.exe') -WorkingDirectory $Target
    }
    exit 1
}
finally {
    if ($tmp -and (Test-Path $tmp)) { Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue }
}
