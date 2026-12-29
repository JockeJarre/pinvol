# Messages, other emulators, building

[Back to the README](../README.md)

## Messages

PinVol Reborn listens on its mailslot `\\.\mailslot\Pinscape.PinVol Reborn` (UTF-16LE, one message per write). mjr's
PinVol Reborn ignores messages it doesn't know, so a sender works with either version.

| Message | Meaning |
|---|---|
| `table start <pid>\|<path>\|<title>` | This table is running now. `<pid>`: VPX's process ID, empty if the sender doesn't know it. `<path>`: the full `.vpx` path. `<title>`: for the display, may be empty. |
| `table end <pid>` | That table ended (`<pid>` may be empty). |
| `quit` | Close PinVol Reborn the normal way (it saves first). The install and update scripts send it. |
| `reload` | Read `PinVolTables.ini`, `PinVolVol.ini` and `PinVolExtras.ini` again and apply the current table's level. Settings in `PinVolSettings.ini` (keys, sound cards) still need a restart. |

The key is `VP.` + the file name without `.vpx`, with trailing `]` and `*` removed: the key PinVol Reborn has always
made from VPX's window title, and the one VPin Studio uses. A repeated `table start` for the same table changes
nothing (the plugin repeats it every 5 s, in case PinVol Reborn was restarted). A table ends on `table end`, when its
process is gone, or, without a process ID, when no process of that emulator has run for 5 s (`VPinball*` for
a `.vpx` table, `FPLoader` or `Future Pinball` for a `.fpt` table).

To try it without VPX: `.\pinvol-send-msg.ps1 start "C:\Tables\Some Table.vpx"`, `.\pinvol-send-msg.ps1 end`,
`.\pinvol-send-msg.ps1 reload`. Each message shows in PinVol Reborn's log.

## Other emulators (PinUP Popper launch scripts)

For VPX nothing is needed: PinVolLink reports every table. Future Pinball, Pinball FX, MAME and other
emulators have no plugin, and PinVol Reborn finds their tables from the window title (as mjr's PinVol does), once the
game window is in front. To tell PinVol Reborn the table as Popper starts it, add a line to the emulator's launch and
close scripts in PinUP Popper (Popper Setup > Emulators > the emulator > Launch Setup), next to VPin Studio's
`curl` lines (keep those: they tell VPin Studio, not PinVol Reborn).

Launch script, before the line that starts the emulator:

```bat
powershell -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File "C:\vPinball\PinVol-Ltek\pinvol-send-msg.ps1" start "[GAMEFULLNAME]" -Title "[GAMENAME]" -ProcessName "Future Pinball,FPLoader" -Quiet
```

`-ProcessName` is the emulator's process, without `.exe` (several names with commas, the one that lives as long
as the table first). The line tells PinVol Reborn the table at once, so its level is right while the table loads. A
hidden copy of the script then waits up to 90 s for that process and sends the start again with its process ID,
so PinVol Reborn knows the moment the emulator closes. The launch itself isn't held up. Future Pinball starts as
`FPLoader.exe` (BAM), which starts `Future Pinball.exe`. Leave `-ProcessName` out and PinVol Reborn ends the table
when no `FPLoader` or `Future Pinball` process has run for 5 s (for a `.vpx` table: no `VPinball*` process).

Close script:

```bat
powershell -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File "C:\vPinball\PinVol-Ltek\pinvol-send-msg.ps1" end -Quiet
```

- `-Quiet`: no output and no error, also when PinVol Reborn isn't running, so it never holds up the launch.
- The level is saved under `FP.<file name>` for a `.fpt` file and `VP.<file name>` for anything else, a
  different key from the one the window title gives (for example `FX3.<table>`): set the level once more for
  each table started this way.
- PowerShell takes about a second to start.
- If VPin Studio one day passes its game launch and exit on to PinVol Reborn, these lines aren't needed.

## Building

On Linux or Windows with the .NET 8 SDK (PinVol Reborn itself targets .NET Framework 4.8):

```bash
dotnet test PinVol.Tests/PinVol.Tests.csproj        # the logic in PinVol.Core
dotnet build PinVol.Ltek.csproj -c Release           # bin/Release/PinVol.exe (one file, libraries embedded)
tools/build-plugin.sh                                # the plugin, cross-compiled with Zig
tools/package.sh                                     # all of it, into release/PinVol-Ltek-<version>.zip
```

`PinVol Reborn.Ltek.csproj` builds mjr's sources plus the new files; his `PinVol/PinVol.csproj` is unchanged and
doesn't know them. New code lives in `PinVol Reborn.Core/` (no Windows calls, tested here) and `PinVol/Ltek/`; mjr's
files only get small hooks marked `PinVol Reborn`, so his updates merge cleanly.

