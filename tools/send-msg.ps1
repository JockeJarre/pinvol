# PinVol (Ltek): send a test message to PinVol's mailslot, as the VPX plugin or VPin Studio would.
#
#   .\send-msg.ps1 start "C:\vPinball\VisualPinball\Tables\Some Table.vpx"      # table start, no process ID
#   .\send-msg.ps1 start "C:\...\Some Table.vpx" -ProcessId 1234 -Title "Some Table"
#   .\send-msg.ps1 end                                                           # table end
#   .\send-msg.ps1 reload
#   .\send-msg.ps1 quit                                                          # close PinVol (it saves first)
#   .\send-msg.ps1 raw "any text"
#
# Then look at PinVol's log (main window, "View log"): every message is listed there.
param(
    [Parameter(Mandatory = $true, Position = 0)][ValidateSet('start', 'end', 'reload', 'quit', 'raw')][string]$What,
    [Parameter(Position = 1)][string]$Arg = '',
    [int]$ProcessId = 0,
    [string]$Title = ''
)

Add-Type -Namespace PinVolLtek -Name Slot -MemberDefinition @'
[DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
public static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr tmpl);
[DllImport("kernel32.dll", SetLastError = true)]
public static extern bool WriteFile(IntPtr h, byte[] buf, int len, out int written, IntPtr ov);
[DllImport("kernel32.dll")]
public static extern bool CloseHandle(IntPtr h);
'@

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
    Write-Host 'PinVol is not running (its mailslot is not there).' -ForegroundColor Red
    exit 1
}
$bytes = [System.Text.Encoding]::Unicode.GetBytes($msg)
$written = 0
$ok = [PinVolLtek.Slot]::WriteFile($h, $bytes, $bytes.Length, [ref]$written, [IntPtr]::Zero)
[void][PinVolLtek.Slot]::CloseHandle($h)
if ($ok) { Write-Host "Sent: $msg" } else { Write-Host "Sending failed: $msg" -ForegroundColor Red; exit 1 }
