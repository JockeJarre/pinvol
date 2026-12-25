# Changelog

## v2026.12.25.3

- New: updates from GitHub. PinVol looks for a newer version 30 s after it starts (once) and the Automatic
  tab's button then says "Update to <version>"; "Check for update" looks now (also in the tray menu). The
  download is checked against GitHub's hash; PinVol closes, `update-pinvol.ps1` installs it (the old
  PinVol.exe is kept in `_previous\<version>`), updates the PinVolLink plugin if VPX isn't running, and starts
  PinVol again. Levels and settings are not touched. The script also works by hand. Log: `pinvol-update.log`.
- The install script saves VPX's folder in `vpx-folder.txt`, for the plugin update.

## v2026.12.25.2

- New: debug overlay (Automatic tab, off by default). Each change of the current table or program shows a
  box for 6 s on the screen of PinVol's volume display, turned the same way: the table, where PinVol got it
  from and its level. Red with a white border = the VPX plugin, orange = a table message without a process
  ID, grey = the window title, dark yellow = an ignored message. A table that just ended is named in the
  next box.
- The log's "Now:" line also says what was current before ("; was VP.<table>").

## v2026.12.25.1

First PinVol (Ltek) build, based on mjr's PinVol 2.3 (commit 1c0aa8f).

- New: "table start / table end / reload" messages on PinVol's mailslot. While a table is announced, its level
  applies whichever window is in front. The main window shows where the table came from.
- New: the PinVolLink VPX 10.9 plugin sends those messages (repeats "table start" every 5 s).
- New: fade between levels when the table changes (Automatic tab, 400 ms by default).
- New: night mode on a schedule (Automatic tab, off by default).
- New: a measured starting level for new tables (Automatic tab, off by default), with "Measure this table
  again" and "Check sound capture" in the tray menu.
- New: PinVolTables.ini changed by another program (VPin Studio) while PinVol runs is merged before PinVol
  saves, so neither side's edits are lost. The file is written in one step.
- New settings and per-table data go into PinVolExtras.ini.
- Fix: a PinVolTables.ini line with one level is no longer dropped (its secondary level is the primary one).
- Fix: " (Not Responding)" in a window title no longer makes a separate table entry.
- Fix: PinVolSSF.txt ends with "Channel: all", is written in one step and only when it changes; a write
  error is logged instead of stopping PinVol.
- PinVol's log keeps up to 1 MB across starts (was 10 KB).
