# Changelog

## v2026.12.30.57

- The Screen Overlay tab's sections are **chips** now: a row of **Visibility**, **Locations** and **Style** buttons
  under the tab buttons. A chip that is on (filled with the accent color) shows its settings in a box with a thin
  border, like the SSF box; a chip that is off hides them. PinVol remembers which are on (only Style at first).

## v2026.12.30.56

- Without Equalizer APO, the Sound tab has an **Install** button. It opens the official download page of the
  Equalizer APO guide. PinVol doesn't download or install anything itself. The SSF box says "Not installed
  (Sound tab)" instead of pointing at the logo (the logo still opens the guide).

## v2026.12.30.55

- The Screen Overlay tab is in three sections you can open and close: **Visibility** (when the overlay shows),
  **Locations** (each screen's place, size and rotation) and **Style** (text, colors, outline, shadow, plate).
  Closed sections take no room. PinVol remembers which are open (only Style at first).

## v2026.12.30.54

- **The overlay text is readable on any background.** The outline is now on by default (2 px, black), so a bright
  or busy picture behind the letters no longer swallows them. Turn it off on the Screen Overlay tab if you
  prefer. If you never touched the setting, you get the new default.
- The color fringes on the letters (ClearType, worst on rotated text) are gone: the overlay uses plain
  anti-aliasing. The see-through color is next to the outline's, so the soft edges leave no light halo.
- The 1 px black shadow behind the text, which could not be switched off, is now an option (**Shadow behind the
  text**, off by default, used when the outline is off).
- New option **Backing plate**: a see-through colored plate behind the whole overlay area, with its own color and
  opacity. Off by default.

## v2026.12.29.53

- The update button asks GitHub for the newest version again before it downloads. It failed with "404 Not Found"
  when a newer version had come out since PinVol last looked.

## v2026.12.29.52

- The volume overlay shows the running table's name. With a table named by PinVolLink (or a launch script), it
  showed **Desktop** (before: "System"), the window it had last looked at.

## v2026.12.29.51

- The app is called **PinVol Reborn**: window title, tray icon and menu, dialogs and the App Config version line.
  Program, file, folder and plugin names are unchanged.

## v2026.12.29.50

- Speaker check layout: the cabinet diagram on the left with "Playing on" under it, and each pair on one row:
  two buttons, then its sound card channels.

## v2026.12.29.49

- Tray menu: the items PinVol (Ltek) adds were black on the dark menu; they are readable now.
- The tray menu (and the key fields' menu) follows the **Text size** setting.

## v2026.12.29.48

- **Export and import settings** (App Config tab): all of PinVol's settings files in one ZIP. Import keeps the
  current files in `_previous\settings-<time>` and restarts PinVol.

## v2026.12.29.47

- The SSF gains and the speaker check say which sound card channels each pair is: backbox = **front** channels,
  the exciters near the backbox = **side** channels, the exciters near the flippers = **rear** channels.
- The speaker check's buttons are in rows of pairs, in the order of the diagram. What they play on is unchanged.

## v2026.12.29.46

- The speaker diagram uses the original black and silver speakers again, with a thin grey ring in Dark so their
  rims show.

## v2026.12.29.45

- The speaker diagram is redrawn: thicker cabinet lines, a rounded backbox, flippers to show the player end, the
  four exciters inside the cabinet, and no lines on the left.

## v2026.12.29.44

- **Audio Device Setup** on App Config is a button like the others, with the current device named on its left.
- **A new speaker diagram,** drawn to match light or dark, in the SSF box and next to the speaker check buttons on
  the Sound tab. The speaker being tested lights up.

## v2026.12.29.43

- The window is only as tall as the selected tab needs (no more empty space under short tabs).
- The divider and the empty band under the SSF box are gone.
- Dark: a greyed-out button (such as **Apply**) is readable, and the scroll bars are dark.
- The keyboard picture on the Master Keys tab is gone.

## v2026.12.29.42

- **Light and dark.** PinVol follows Windows' app theme, or choose **Theme** on the App Config tab (Follow
  Windows, Light, Dark; `Theme` in `PinVolExtras.ini`). It changes right away, for the window, the title bar, the
  log and audio device windows and the tray menu. Message boxes and the color picker stay light (Windows draws
  them), the volume overlay keeps its own colors, and Windows high contrast is left alone.
- The night mode times are plain HH:mm fields with up / down arrows.
- **Master (Default = 100%)** with an information button that explains whether Master should stay at 100%.

## v2026.12.29.41

- When no table or program is in front, the window and the overlay say **Desktop** instead of "System", so it
  isn't confused with the System volume. Saved levels keep their name.

## v2026.12.29.40

- **System** row at the top: Windows' volume, shown as a slider you can move, with what it is made of
  (`= Master x Table`). Moving it changes the Master level (or the Table level, with "Apply external volume changes
  to the current table only"); the other one changes too when it has to.
- **System volume on PinVol start** (off by default): sets Windows' volume when PinVol starts, without changing the
  tables' levels unless it is above the Master level.
- **Clearer names:** "Global volume" is now **Master**, "Table volume" **Table**, and the default for new tables is
  **New & Not-set Table Default**. The same words are used on the Master Keys tab, the night level and the overlay.
  Settings files and hotkeys are unchanged.

## v2026.12.29.39

- The tray icon and the main window's title bar (and taskbar) icon are a pinball with sound waves, which stays
  readable at small sizes. The logo in the window, the program file's icon and the other windows are unchanged.

## v2026.12.29.38

- **Sound tab** (new).
  - **Equalizer APO check:** installed, active on the current sound card, Windows audio enhancements on, and
    `PinVolSSF.txt` included by `config.txt`. When the include is missing PinVol offers to add the line (the file
    is backed up first). The SSF box says **enabled** only when all of that is right.
  - **Clipping protection** (off by default): the largest SSF boost is taken off all three channel pairs.
  - **Side / rear jack swap**, and **low cuts** for the backbox, front and rear exciters.
  - **Speaker check:** a test sound on one speaker at a time (needs a 7.1 output for the exciters).
  - **Volume mixer guard** (off by default): VPX and Future Pinball stay at 100 % and unmuted in Windows' volume
    mixer.
- **Hotkey warnings:** the Global, Table and SSF Keys tabs warn when a PinVol hotkey is also a key VPX 10.9 uses
  (read from `VPinballX.ini`; keyboard keys only).
- New settings in `PinVolExtras.ini`: `SsfClippingProtection`, `SsfJacksSwapped`, `SsfLowCutBackbox`,
  `SsfLowCutFront`, `SsfLowCutRear`, `MixerGuard`. With all of them off the SSF file is as before.

## v2026.12.29.37

- **New logo and icon.** The window shows the PinVol Reborn logo; the program, window and tray icons are the
  same emblem without the name.

## v2026.12.29.36

- **Settings button.** An icon in the upper right corner shows and hides the settings (in the accent color when
  they show, grey when hidden), instead of the "Settings" / "Hide Settings" links.
- **Window size.** Hiding the settings while the window was scrolled cut the window short and left it scrolling.
  The height is now worked out from what is shown, and the window never gets taller than the screen.

## v2026.12.29.35

- **Placement / Done.** Each screen's **Placement** button turns into **Done** while its overlay is being placed;
  press it (or Done on the overlay) to finish.
- The SSF box is titled **Surround Sound Feedback (SSF) enabled** (or **not enabled**). Under the Equalizer APO
  logo (still a link to the install guide) it says **Installed**, or **Click logo for install guide**. The
  Sourceforge link is gone.

## v2026.12.29.34

- **Any or all screens.** Each screen has a check box; the overlay shows on every screen that is checked
  (at least one stays checked).
- **Each screen has its own place.** X, Y, width, height and rotation, its own **Placement** button (drag and size
  it with the mouse on that screen) and a test button. Saved in `PinVolExtras.ini` (`OverlayScreen.<name>`);
  `OSDPos` / `OSDRotation` in `PinVolSettings.ini` stay the place of the first checked screen, and a change made
  there by another program is taken over.
- The sample picture next to the old Placement button is gone.

## v2026.12.29.33

- **Which screen.** The Screen Overlay tab lists your screens: pick the one the overlay shows on (it moves to the
  same relative place on that screen, same size, cut down if the screen is smaller), and a play button next to each
  shows the overlay on that screen for a moment without moving it. The list follows monitors being connected or
  removed, and an overlay left on a screen that is gone is brought back to the main screen.
- **Position and size as numbers.** X, Y, width, height and rotation can be typed on the tab (the numbers that
  Placement sets with the mouse; both stay in step).
- The color buttons are smaller, and the test buttons are play icons next to each of them.

## v2026.12.29.32

- **SSF gain bars.** The overlay filled the whole bar for any gain above 0 dB, because the dB value was used as a
  fraction. The bar now shows the gain against the SSF slider dB limit: with a limit of 16 dB, 8 dB fills half the
  bars. A gain at or below 0 dB fills none (the title still shows the dB value).

## v2026.12.29.31

- **Big overlay text stays inside the window.** The text is made smaller for the moment when the title and
  the bar don't fit the window (the narrow side when it is rotated), or the title is wider than it. The bar
  follows the text size.
- **Outline** around the text and the bars: on or off, 1 to 6 px wide, any color (`OverlayOutline`,
  `OverlayOutlineWidth`, `OverlayColorOutline`). Off by default (the original look).
- **Test** buttons on the Screen Overlay tab show each kind of level (table, secondary, global, night, SSF)
  with the colors as they are now.
- **Customize** is now a button, labeled **Placement**.
- The tick bars were drawn with a height that ran past the bottom of the window; they have their real height now
  (they looked the same, but an outline would have shown the cut).

## v2026.12.29.30

- **Overlay look.** The **Screen Overlay** tab now sets how the on-screen volume display looks: text size
  (10 to 72 pt), opacity (20 to 100 %), how long it stays after a key press and after a table switch
  (0.5 to 15 s), and a color for each kind of level (table, secondary, global, night, SSF). Every change shows the
  overlay right away. **Reset overlay look** goes back to the original look. Stored in `PinVolExtras.ini`
  (`OverlayTextSize`, `OverlayOpacity`, `OverlayHotkeySeconds`, `OverlaySwitchSeconds`, `OverlayColorTable`,
  `OverlayColorSecondary`, `OverlayColorGlobal`, `OverlayColorNight`, `OverlayColorSsf`); only values that differ
  from the original look are written. **Customize** still sets the position, size and rotation.

## v2026.12.29.29

- **Equalizer APO help in the SSF box.** The SSF box now always shows (with or without Equalizer APO): the
  Equalizer APO logo (a link to its install guide, equalizerapoguide.com), "Click logo for the install guide..."
  above it and a small grey "Sourceforge" link under it. Without Equalizer APO the sliders are switched off
  instead of the whole box being hidden (the SSF Keys tab still goes). This replaces the large SSF picture and
  the "About SSF" link.
- A shorter introduction above the tabs, and the space it no longer needs is given back.

## v2026.12.29.28

- The PinVol logo is back; the large SSF picture left of the SSF sliders is gone instead.
- **App Config:** Text size has its own row, and **Audio Device Setup** (with the name of the device) is a row
  of this tab.
- The page starts below the tab buttons with a little space, so their bottom edges are no longer cut off.

## v2026.12.29.27

- **Tabs are buttons now.** Each tab is a bordered, rounded button with space between them; the selected one is
  filled with the accent color, the one under the mouse is tinted. No 3-D look, and the line above them is gone.
- **Limits.** The **Advanced** tab is renamed **Limits** and also holds the **SSF slider dB limit** and the
  **Night Volume (Global)** settings (with its lock). The Locks tab had only the night volume on it, so it is gone.
- **Screen Overlay.** **Sound & overlay** is renamed **Screen Overlay** (the SSF limit moved to Limits).
- **App Config** rows have more room: each row is on its own card with space for two lines of text.
- The logo left of the volume controls is gone.
- **Audio Device Setup.** "Select audio devices" is renamed, and the name of the audio device PinVol controls is
  shown next to it (with "(+N more)" when other devices are switched on).

## v2026.12.29.26

- Flat tabs: the page now fills the whole area under the tab row (the frame of v2026.12.29.25 was still
  there, and the page was shorter than the tab area, cutting off the last rows).
- The tab pages keep the plain grey: the accent tint also colored the buttons and made the text look odd. The
  accent is on the tabs and the cards.

## v2026.12.29.25

- **Flat tabs.** The 3-D frame around the tab pages is gone (with `ColorTheme` on, the default): the page
  fills everything under the tab row, so choosing a tab just changes the settings shown below it.
- **The general settings are in tabs too.** The long list under the tabs is now two tabs, **Options**
  (secondary-device volume, joystick buttons, external volume changes) and **Sound & overlay** (SSF slider limit,
  volume overlay). The window is shorter by the height of that list. Nothing about the settings changes.

## v2026.12.29.24

- **Colors that follow Windows' accent color.** The selected tab is white with an accent bar and accent text,
  the other tabs are a tint of the accent, each tab page has a light accent background, and each group of
  settings (on App Config, Advanced and below the tabs) sits on its own white card with an accent edge.
  Text colors are darkened until they read on their background. PinVol picks up a change of the accent color
  while it runs. `ColorTheme = False` in `PinVolExtras.ini` turns it off.

## v2026.12.29.23

Fixes from VPin Studio's author, who added support for PinVol (Ltek) (syd711/vpin-studio#1149).

- **Future Pinball through Popper.** A table announced without a process ID ended after 5 s, because only
  `VPinball*` counted as running. A `.fpt` table now lives while `FPLoader` or `Future Pinball` runs.
- `pinvol-send-msg.ps1 start` has `-ProcessName` (and `-WaitSeconds`): the table is announced at once, and a
  hidden copy of the script finds the emulator's process and sends the start again with its process ID.
- **Table names with characters outside the Windows code page.** VPX writes `_` for them in the path it gives
  the plugin, so PinVol saw a second table (`VP.Caf_` after `VP.Café`) and switched to another level. The
  plugin keeps the command-line spelling when the names differ only at those `_`, and PinVol treats the two as
  one table for the same process, keeping the real spelling (so older plugins are covered too).
- **A plugin you switched off stays off.** PinVol's repair at start no longer installs or switches on
  PinVolLink when a `VPinballX.ini` says `Enable = 0` (VPX's plugin list, VPin Studio); it logs that it left it
  alone. The button on the App Config tab still switches it on. `PluginAutoRepair = 0` is still honoured.

## v2026.12.26.22

- `send-msg.ps1` is now `pinvol-send-msg.ps1`, with `-Quiet` for front-end launch scripts (no output, never
  fails). The README's new "Other emulators" section has the PinUP Popper launch and close lines for
  emulators without the plugin.

## v2026.12.26.21

- PinVolLink reports the table as soon as VPX starts, from VPX's command line (`-play "<table>.vpx"`, as Popper
  and VPin Studio start it), instead of only when the game starts after loading. PinVol sets the table's level
  4 to 7 s sooner, while the table loads (its loading video and sounds play at the table's level). The game
  start that follows is the same table, so nothing changes then. Tables opened from VPX's own menu are still
  reported at game start.
- PinVol updates the plugin itself at its next start (it's older than PinVol).

## v2026.12.26.20

- Text size takes any value from 100 to 200 % (arrows in steps of 5, or type it), and **Apply** restarts
  PinVol with it.

## v2026.12.26.19

- New: **Text size** on the App Config tab (100, 125, 150, 175 or 200 %). It scales the whole main window,
  text and controls; PinVol offers to restart to apply it. Saved in PinVolExtras.ini (`TextSize`).

## v2026.12.26.18

- New: **Reset measurements...** (Advanced tab and tray menu). Clears every table's measured loudness, the
  sound capture check's answer (it runs again during the next table) and the sound card's volume curve, so
  measuring starts over. Levels you set yourself are never changed. The levels PinVol set by measuring are
  kept, or, if you answer Yes, measured and set again.

## v2026.12.26.17

- The sound capture check runs by itself during a table, so it works with tables in full screen: 20 s after a
  table starts, once while it isn't known yet whether Windows hands PinVol the sound before or after the
  volume (with measuring on). The tray item is now **Check sound capture (during the next table)**. The sound
  dips 6 dB for 3 s; the result goes to PinVol's log, with the device it used. A measurement it interrupts
  starts over.
- The measuring log line names the sound device it listens to.
- After an update (or the VPin Studio switch) begun while PinVol was in the tray, PinVol starts in the tray
  again (`PinVol.exe /tray`).

## v2026.12.26.16

- Every line in PinVol's log starts with the time (HH:mm:ss.fff), so the delay between a table starting and
  PinVol switching its level can be measured.

## v2026.12.26.15

- Fix: the debug overlay's box for a table start could be hidden behind VPX, which puts its window on top as
  the table starts; only the boxes for Popper and the desktop (grey, window title) were seen. The box now
  takes the top again every 250 ms while it shows.
- Each box shown is also written to the log ("Debug overlay: PinVol: <table> (red, VPX plugin)").

## v2026.12.26.14

- Only one PinVol at a time: a second start (VPin Studio, a script, a double-click) exits at once and writes
  "PinVol start ... skipped: another PinVol is already running (<which>)" to the log. Before, it stopped
  after its first log line, because only one PinVol can open the mailslot.
- `use-with-vpin-studio.ps1` waits 15 s (was 5) for VPin Studio to start PinVol before starting it itself.

## v2026.12.26.13

- PinVolLink is checked 5 s after every start (logged: installed or not, switched on or not, older or not).
  If it's missing, switched off in a VPinballX.ini, or older than this PinVol, PinVol repairs it in the
  background with `install-plugin.ps1` (not while VPX runs; the next start tries again). Off with **Repair
  PinVolLink when PinVol starts** on the App Config tab, for example if you switched the plugin off on purpose.
- The App Config tab is laid out to fit its area (the plugin row was below the bottom).

## v2026.12.26.12

- New: the App Config tab checks the PinVolLink plugin every 10 s: not installed, installed but not switched
  on (and in which VPinballX.ini), or installed and on, with its version and when PinVol last heard from it.
  The button next to it (**Install / Switch on / Update / Reinstall PinVolLink**) runs `install-plugin.ps1`,
  which finds VPX 10.9, copies the plugin into its `plugins` folder and switches it on in each VPinballX.ini
  (backed up first). Not while VPX runs.
- The install and updates keep a copy of the plugin (`pinvollink\`) next to PinVol.exe, for that button.

## v2026.12.26.11

- The new settings are on two tabs: **Advanced** (fade, night schedule, measuring) and **App Config**
  (version, Check for update, VPin Studio, debug overlay).

## v2026.12.26.10

- New: a VPin Studio button (App Config tab). It asks VPin Studio's server which PinVol it uses. **Use
  with VPin Studio** moves Studio's PinVol levels and settings here and points Studio at this PinVol (the same
  as run-me.bat, choice 3); when Studio already uses this one, **Studio: back to its own** switches it back.
  PinVol closes first and starts again at the end; a window shows each step. "VPin Studio: not running" when
  Studio's server doesn't answer.

## v2026.12.25.9

- Fix: the install's question "Install into <folder>?" showed no folder (PowerShell read `$Target?` as one
  variable name).
- VPin Studio's own PinVol is closed by asking VPin Studio (as Studio does it, saving first) instead of being
  force-stopped: it doesn't know the `quit` message and its window is hidden in the tray.

## v2026.12.25.8

- The report (`run-me.bat`, choice 1) is saved next to `run-me.bat` instead of on the Desktop.

## v2026.12.25.7

- New: `use-with-vpin-studio.ps1` (run-me.bat, choice 3) makes VPin Studio use PinVol (Ltek). With Studio
  running, it asks Studio to stop its PinVol, backs up PinVol (Ltek)'s .ini files, copies Studio's
  `PinVolTables.ini`, `PinVolVol.ini` and `PinVolSettings.ini` over (every table level; global, night and
  default levels; keys and sound cards), sets Studio's PinVol installation folder through Studio's own
  settings interface, starts PinVol (Ltek) and checks Studio reads the same number of levels. `-Undo` puts
  Studio back on its own PinVol.

## v2026.12.25.6

- Fix: the VPX search took a VPX 10.8 folder (10.8 has a `plugins` folder too, for B2S and DOF) and could have
  put the plugin there. Only folders whose `VPinballX*.exe` is 10.9 or newer count now (an EXE whose version
  can't be read counts only with a `Settings\10.9` folder).
- New: `run-me.bat`. Double-click it: it fetches the newest `get-pinvol.ps1` from GitHub (or uses the one next
  to it when offline) and runs it, which asks Report or Install. It's in the ZIP and on its own on the
  release-files branch.

## v2026.12.25.5

- The install finds VPX 10.9 by itself: a running VPX, the folder saved last time, else a scan of the fixed
  drives (3 folders deep) for `<folder>\Settings\10.9\VPinballX.ini` or `VPinballX*.exe` next to a `plugins`
  folder. With more than one, it asks.
- It copies PinVolLink into that VPX's `plugins` folder (an older copy goes to `<VPX>\_previous`) and
  switches it on (`[Plugin.PinVolLink] Enable = 1`) in each `VPinballX.ini` that VPX may read: the Unified
  layout's `Settings\10.9` and `%APPDATA%\VPinballX\10.9`. Each file is backed up first
  (`VPinballX.ini.bak-<time>`). Not while VPX runs, since VPX writes its settings when it exits.
- Updates do the same for the plugin where it is installed.
- `get-pinvol.ps1` run without options asks: **1. Report** or **2. Install or update**. The report
  (`-Report`) changes nothing and writes `pinvol-report-<time>.txt` on the Desktop: which PinVol runs,
  where it would install and why, which `.ini` files are kept or copied from where, which VPX folder gets the
  plugin, which `VPinballX.ini` files would be changed, and VPin Studio's folder.
- The scripts share `pinvol-common.ps1`, with tests (`tools/test-scripts.ps1`).

## v2026.12.25.4

- New: `get-pinvol.ps1`, a one-file first install from GitHub. It finds where PinVol is running from (or
  installed) and installs PinVol (Ltek) there; if that is VPin Studio's resources folder, it installs into
  `C:\vPinball\PinVol-Ltek` instead and copies the levels and settings along. It downloads the newest ZIP,
  checks it against GitHub's hash and runs the ZIP's `install-pinvol.ps1`.
- New: a `quit` message on the mailslot closes PinVol the normal way, saving first. The install and update
  scripts use it instead of closing the window (which did nothing while PinVol sat in the tray, so it was
  force-stopped and could lose the last 5 s of level changes).
- `install-pinvol.ps1` closes every running PinVol first (two would fight over the volume), keeps an old
  `PinVol.exe` in `_previous\<version>`, takes the levels from the running PinVol's folder, doesn't copy the
  plugin while VPX runs, says whether the plugin still needs switching on, and logs to `pinvol-update.log`.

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
