# Tests for pinvol-common.ps1, on fake folders (no Windows needed):  pwsh -File tools/test-scripts.ps1
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'pinvol-common.ps1')
$fail = 0
function Check($what, $got, $want) {
    if ("$got" -cne "$want") { $script:fail++; Write-Host "FAIL $what`n  got:  [$got]`n  want: [$want]" }
}

# ---- Set-IniText
$r = Set-IniText "[Player]`r`nX = 1`r`n" 'Plugin.PinVolLink' 'Enable' '1'
Check 'new section' $r.Text "[Player]`r`nX = 1`r`n`r`n[Plugin.PinVolLink]`r`nEnable = 1`r`n"
Check 'new section changed' $r.Changed $true

$r = Set-IniText "[Plugin.PinVolLink]`nEnable = 0`n[Other]`nA = 2`n" 'Plugin.PinVolLink' 'Enable' '1'
Check 'set existing' $r.Text "[Plugin.PinVolLink]`nEnable = 1`n[Other]`nA = 2`n"

$r = Set-IniText "[Plugin.PinVolLink]`r`nEnable=1`r`n" 'Plugin.PinVolLink' 'Enable' '1'
Check 'already on' $r.Changed $false
Check 'already on text' $r.Text "[Plugin.PinVolLink]`r`nEnable=1`r`n"

$r = Set-IniText "[plugin.pinvollink]`nFoo = x`n`n[B]`n" 'Plugin.PinVolLink' 'Enable' '1'
Check 'case, key added before blank' $r.Text "[plugin.pinvollink]`nFoo = x`nEnable = 1`n`n[B]`n"

$r = Set-IniText '' 'Plugin.PinVolLink' 'Enable' '1'
Check 'empty file' $r.Text "[Plugin.PinVolLink]`nEnable = 1`n"

$r = Set-IniText "[A]`nEnable = 0`n[Plugin.PinVolLink]`nX = 1" 'Plugin.PinVolLink' 'Enable' '1'
Check 'other section untouched, no final newline' $r.Text "[A]`nEnable = 0`n[Plugin.PinVolLink]`nX = 1`nEnable = 1"

# ---- Enable-PinVolLink keeps the BOM, backs up
$tmp = Join-Path ([IO.Path]::GetTempPath()) ('pvtest-' + [guid]::NewGuid())
New-Item -ItemType Directory $tmp | Out-Null
try {
    $ini = Join-Path $tmp 'VPinballX.ini'
    [IO.File]::WriteAllText($ini, "[Player]`r`nCafé = 1`r`n", (New-Object Text.UTF8Encoding($true)))
    $msg = Enable-PinVolLink $ini
    Check 'enable msg' ($msg -like 'switched PinVolLink on*') $true
    $b = [IO.File]::ReadAllBytes($ini)
    Check 'bom kept' ($b[0] -eq 0xEF -and $b[1] -eq 0xBB) $true
    Check 'content' ([IO.File]::ReadAllText($ini)) "[Player]`r`nCafé = 1`r`n`r`n[Plugin.PinVolLink]`r`nEnable = 1`r`n"
    Check 'backup' (@(Get-ChildItem $tmp -Filter 'VPinballX.ini.bak-*').Count) 1
    Check 'second time' ((Enable-PinVolLink $ini) -like 'PinVolLink is already on*') $true

    # ---- Find-VpxFolders on a fake drive
    $drive = Join-Path $tmp 'C'
    $unified = Join-Path (Join-Path $drive 'vPinball') 'VisualPinball'
    New-Item -ItemType Directory -Force (Join-Path $unified 'plugins'), (Join-Path (Join-Path $unified 'Settings') '10.9') | Out-Null
    Set-Content (Join-Path $unified 'VPinballX_BGFX64.exe') 'x'
    Set-Content (Join-Path (Join-Path (Join-Path $unified 'Settings') '10.9') 'VPinballX.ini') '[Player]'
    $default = Join-Path (Join-Path $drive 'Games') 'VPX'
    New-Item -ItemType Directory -Force (Join-Path $default 'Plugins') | Out-Null
    Set-Content (Join-Path $default 'VPinballX64.exe') 'x'
    $noPlugins = Join-Path $drive 'OldVPX'
    New-Item -ItemType Directory -Force $noPlugins | Out-Null
    Set-Content (Join-Path $noPlugins 'VPinballX.exe') 'x'
    $tooDeep = Join-Path (Join-Path (Join-Path (Join-Path (Join-Path $drive 'a') 'b') 'c') 'd') 'VPX'
    New-Item -ItemType Directory -Force (Join-Path $tooDeep 'plugins') | Out-Null
    Set-Content (Join-Path $tooDeep 'VPinballX64.exe') 'x'
    $win = Join-Path (Join-Path $drive 'Windows') 'VPX'
    New-Item -ItemType Directory -Force (Join-Path $win 'plugins') | Out-Null
    Set-Content (Join-Path $win 'VPinballX64.exe') 'x'

    # versions as the EXEs would report them: the VisualPinball folder is 10.9, Games\VPX unknown (no Settings: not used)
    $script:VpxVersionOf = { param($e) if ($e -like '*VisualPinball*') { [version]'10.9' } elseif ($e -like '*Old108*') { [version]'10.8' } else { $null } }
    $old108 = Join-Path (Join-Path $drive 'vPinball') 'Old108'
    New-Item -ItemType Directory -Force (Join-Path $old108 'plugins') | Out-Null
    Set-Content (Join-Path $old108 'VPinballX64.exe') 'x'
    $f = @(Find-VpxFolders -Roots @($drive) -Depth 3)
    Check 'found only 10.9' ($f -join '|') (Resolve-Path $unified).Path
    # an unknown version with Settings\10.9 counts
    New-Item -ItemType Directory -Force (Join-Path (Join-Path $default 'Settings') '10.9') | Out-Null
    $f = @(Find-VpxFolders -Roots @($drive) -Depth 3)
    Check 'found count' $f.Count 2
    Check '10.8 never' (@($f | Where-Object { $_ -like '*Old108*' }).Count) 0
    Check 'found unified' (@($f | Where-Object { $_ -like '*VisualPinball' }).Count) 1
    Check 'found default' (@($f | Where-Object { $_ -like '*Games*VPX' }).Count) 1

    $saved = Join-Path $tmp 'vpx-folder.txt'
    Set-Content $saved $default
    $f = @(Find-VpxFolders -SavedFile $saved -Roots @($drive))
    Check 'saved first' $f[0] (Resolve-Path $default).Path
    $f = @(Find-VpxFolders -Given $unified -SavedFile $saved -Roots @())
    Check 'given first, no scan' ($f -join '|') ((Resolve-Path $unified).Path + '|' + (Resolve-Path $default).Path)
    Check 'not a vpx folder' (@(Find-VpxFolders -Given $noPlugins -Roots @()).Count) 0

    # ---- Get-VpxInis
    $appdata = Join-Path $tmp 'AppData'
    New-Item -ItemType Directory -Force (Join-Path (Join-Path $appdata 'VPinballX') '10.9') | Out-Null
    Set-Content (Join-Path (Join-Path (Join-Path $appdata 'VPinballX') '10.9') 'VPinballX.ini') '[Player]'
    Check 'inis unified+appdata' (@(Get-VpxInis $unified $appdata).Count) 2
    Check 'inis default only' (@(Get-VpxInis $default $appdata).Count) 1

    # ---- Install-PinVolLink keeps the old copy outside plugins
    $src = Join-Path $tmp 'pinvollink'
    New-Item -ItemType Directory -Force $src | Out-Null
    Set-Content (Join-Path $src 'plugin.cfg') 'v2'
    Check 'install' ((Install-PinVolLink $unified $src) -like 'copied*') $true
    Check 'installed' (Get-Content (Join-Path (Join-Path (Join-Path $unified 'plugins') 'pinvollink') 'plugin.cfg')) 'v2'
    Set-Content (Join-Path $src 'plugin.cfg') 'v3'
    Start-Sleep -Milliseconds 1100
    [void](Install-PinVolLink $unified $src)
    Check 'updated' (Get-Content (Join-Path (Join-Path (Join-Path $unified 'plugins') 'pinvollink') 'plugin.cfg')) 'v3'
    Check 'old kept outside plugins' (@(Get-ChildItem (Join-Path $unified '_previous') -Directory).Count) 1
    Check 'nothing extra in plugins' (@(Get-ChildItem (Join-Path $unified 'plugins') -Directory).Count) 1
}
finally { Remove-Item $tmp -Recurse -Force }

if ($fail) { Write-Host "$fail failure(s)"; exit 1 }
Write-Host 'script tests: all passed'
