# PinVol (Ltek): send a message to PinVol's mailslot, as the VPX plugin or VPin Studio would.
#
# Tests, in PowerShell in PinVol's folder:
#   .\pinvol-send-msg.ps1 start "C:\vPinball\VisualPinball\Tables\Some Table.vpx"   # table start, no process ID
#   .\pinvol-send-msg.ps1 start "C:\...\Some Table.vpx" -ProcessId 1234 -Title "Some Table"
#   .\pinvol-send-msg.ps1 end                                                       # table end
#   .\pinvol-send-msg.ps1 reload
#   .\pinvol-send-msg.ps1 quit                                                      # close PinVol (it saves first)
#   .\pinvol-send-msg.ps1 raw "any text"
#
# In a PinUP Popper launch script, for emulators without the PinVolLink plugin (README, "Other emulators"):
#   powershell -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File "C:\vPinball\PinVol-Ltek\pinvol-send-msg.ps1" start "[GAMEFULLNAME]" -Title "[GAMENAME]" -Quiet
#   powershell -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File "C:\vPinball\PinVol-Ltek\pinvol-send-msg.ps1" end -Quiet
#
# With -ProcessName, `start` also finds the emulator's process and tells PinVol its process ID, so PinVol knows
# the moment the emulator closes. The first message goes out at once (the level is right while the table loads);
# a hidden copy of this script waits for the process (up to -WaitSeconds, 90 by default) and sends the start
# again with its ID, so a launch script never waits for it. Name(s) without .exe, comma separated, the process
# that lives as long as the table first:
#   ... pinvol-send-msg.ps1 start "[GAMEFULLNAME]" -Title "[GAMENAME]" -ProcessName "Future Pinball,FPLoader" -Quiet
#
# PinVol's log (main window, "View log") lists every message.
param(
    [Parameter(Mandatory = $true, Position = 0)][ValidateSet('start', 'end', 'reload', 'quit', 'raw')][string]$What,
    [Parameter(Position = 1)][string]$Arg = '',
    [int]$ProcessId = 0,
    [string]$Title = '',
    [string]$ProcessName = '',      # start: find this process (name without .exe, comma separated) and send its ID
    [int]$WaitSeconds = 90,         # ... for this long
    [switch]$Watch,                 # (used by this script itself) only do the waiting for the process
    [switch]$Quiet         # no output, never fails (for front-end launch scripts)
)

Add-Type -Namespace PinVolLtek -Name Slot -MemberDefinition @'
[DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
public static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr tmpl);
[DllImport("kernel32.dll", SetLastError = true)]
public static extern bool WriteFile(IntPtr h, byte[] buf, int len, out int written, IntPtr ov);
[DllImport("kernel32.dll")]
public static extern bool CloseHandle(IntPtr h);
'@

# The process that began last (and not before $Since) among the names given, in the order of the names
function Find-EmulatorProcess([string]$Names, [datetime]$Since) {
    foreach ($n in ($Names -split ',' | ForEach-Object { $_.Trim() } | Where-Object { $_ })) {
        $n = $n -replace '\.exe$', ''
        $found = @(Get-Process -Name $n -ErrorAction SilentlyContinue | Where-Object {
            try { $_.StartTime -ge $Since } catch { $false } } | Sort-Object StartTime -Descending)
        if ($found.Count) { return $found[0].Id }
    }
    return 0
}

if ($Watch) {
    # the hidden copy: wait for the emulator's process, then send the start again with its ID
    $since = (Get-Date).AddSeconds(-60)
    $deadline = (Get-Date).AddSeconds($WaitSeconds)
    $id = 0
    while ((Get-Date) -lt $deadline) {
        $id = Find-EmulatorProcess $ProcessName $since
        if ($id -gt 0) { break }
        Start-Sleep -Milliseconds 500
    }
    if ($id -le 0) { exit 0 }
    $What = 'start'
    $ProcessId = $id
    $Quiet = $true
}

switch ($What) {
    'start' {
        if (-not $Arg) { throw 'start needs the table path' }
        $p = if ($ProcessId -gt 0) { "$ProcessId" } else { '' }
        $msg = "table start $p|$Arg|$Title"
    }
    'end' { $msg = if ($ProcessId -gt 0) { "table end $ProcessId" } else { 'table end' } }
    'reload' { $msg = 'reload' }
    'quit' { $msg = 'quit' }
    'raw' { $msg = $Arg }
}

$h = [PinVolLtek.Slot]::CreateFileW('\\.\mailslot\Pinscape.PinVol', 0x40000000, 1, [IntPtr]::Zero, 3, 0x80, [IntPtr]::Zero)
if ($h -eq [IntPtr](-1)) {
    if ($Quiet) { exit 0 }
    Write-Host 'PinVol is not running (its mailslot is not there).' -ForegroundColor Red
    exit 1
}
$bytes = [System.Text.Encoding]::Unicode.GetBytes($msg)
$written = 0
$ok = [PinVolLtek.Slot]::WriteFile($h, $bytes, $bytes.Length, [ref]$written, [IntPtr]::Zero)
[void][PinVolLtek.Slot]::CloseHandle($h)

# -ProcessName: leave a hidden copy waiting for the emulator, so this call returns at once
if ($What -eq 'start' -and $ProcessName -and -not $Watch -and $ProcessId -le 0) {
    try {
        $argList = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-WindowStyle', 'Hidden', '-File', ('"' + $PSCommandPath + '"'),
            'start', ('"' + ($Arg -replace '"', '') + '"'), '-Title', ('"' + ($Title -replace '"', '') + '"'),
            '-ProcessName', ('"' + ($ProcessName -replace '"', '') + '"'), '-WaitSeconds', "$WaitSeconds", '-Watch')
        Start-Process -FilePath 'powershell.exe' -ArgumentList $argList -WindowStyle Hidden | Out-Null
    } catch { if (-not $Quiet) { Write-Host "Could not start the process watcher: $($_.Exception.Message)" -ForegroundColor Yellow } }
}
if ($Quiet) { exit 0 }
if ($ok) { Write-Host "Sent: $msg" } else { Write-Host "Sending failed: $msg" -ForegroundColor Red; exit 1 }
