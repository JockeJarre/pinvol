# Settings in detail

[Back to the README](../README.md)

The settings button (the gear panel, top right of the window) shows and hides the tabs.

## Master, Table and System

**Windows volume = Master x Table.** **Master** applies to every table and program, **Table** to the current one.
The **System** slider shows the result and can be moved: it changes Master (or Table, with *Apply external volume
changes to the current table only* ticked), and the other one too when it has to.

**Should Master stay at 100%?** For most cabinets, yes. Set the overall loudness on your amplifier, leave Master
at 100%, and let each table's level do the balancing.

**System volume on PinVol Reborn start** sets Windows' volume when PinVol Reborn starts. It is kept as the desktop's level, so
tables are not changed unless the value is above Master.

**New & Not-set Table Default** is the level of a table that has none yet.

## Tabs

| Tab | What is on it |
|---|---|
| Master Keys, Table Keys, SSF Keys | Keys and buttons. A warning shows when VPX 10.9 uses the same key (keyboard keys only) |
| Options | Secondary sound cards, joystick buttons, outside volume changes |
| Screen Overlay | When the overlay shows, its look, and its place on each screen |
| Sound | Equalizer APO check, clipping protection, jack swap, low cuts, speaker check, volume mixer guard |
| Limits | Fade, night schedule, measuring new tables, SSF slider limit, night level |
| App Config | Updates, text size, theme, sound cards, VPin Studio, PinVolLink, export and import |

## Screen overlay

The tab has three sections, each switched on or off by a chip under the tab buttons: **Visibility**, **Locations**
and **Style**. A section that is on shows in a box. PinVol remembers which are on (`OverlaySectionsOpen`, e.g.
`Visibility,Style`).

Text size, opacity, outline (on by default), shadow, a backing plate with its own color and opacity, how long it
shows after a key press and after a table switch, and a color for each kind of level. The play buttons show each one. Every screen has a checkbox, a **Placement** button (drag, size and
rotate with the mouse, then **Done**) and its position, size and rotation as numbers.

## Sound and SSF

VPX's SSF sound modes use these sound card channels:

| Speakers | Sound card channels |
|---|---|
| Backbox | front |
| Exciters near the backbox (rear) | side (side surround) |
| Exciters near the flippers (front) | rear (rear surround) |

- **Equalizer APO** must be installed, switched on for the sound card, with Windows audio enhancements on, and
  `PinVolSSF.txt` included by its `config.txt`. The Sound tab checks each and offers to add the `Include:` line
  (`config.txt` is backed up first).
- **Clipping protection:** the largest SSF boost is taken off all three channel pairs.
- **Jack swap:** for sound cards that exchange the side and rear jacks.
- **Low cuts:** a high-pass filter for the backbox, front and rear exciters.
- **Volume mixer guard:** keeps VPX and Future Pinball at 100 % and unmuted in Windows' volume mixer.

## Measured level for new tables

When a table with no saved level starts, it plays at the Default level while PinVol Reborn listens for 45 s
(starting 10 s in, after loading) to what the main sound card plays: the table, PuP and B2S together. The
loudness is measured as in ITU-R BS.1770 / EBU R128. PinVol Reborn then fades to the level that brings the table to
the loudness of the tables you set by ear, and marks it *measured*. Once you change a table's level yourself
(keys, slider, VPin Studio), PinVol Reborn never changes it again.

To learn what "right" means on your cabinet, PinVol Reborn also measures, once and without changing anything, each
table whose level you set. Until 5 of those are measured, new tables keep the Default level. Tables still at
the Default level don't count: their level was never chosen.

Before relying on it, run **Check sound capture** once from the tray menu while something plays steadily
(a front-end video is fine). It finds out whether Windows hands PinVol Reborn the sound before or after the volume
control, which the maths needs. Every measurement is written to PinVol Reborn's log.

## What PinVol Reborn saw

PinVol Reborn's log (main window, **View log**, or `PinVol.log` next to `PinVol.exe`) has a line for every table that
starts and ends and where PinVol Reborn got it from, for example:

```
Message: table start VP.TRON_NEON-3.0 (VPX process 8124)
Now: VP.TRON_NEON-3.0 (VPX plugin), level 16%; was PinUP Popper
Message: table end VP.TRON_NEON-3.0
Now: PinUP Popper (window title), level 12%; was VP.TRON_NEON-3.0
```

With the **Debug overlay** on, the same shows on screen as it happens. The plugin writes what it sends to
VPX's `vpinball.log` too.

## Tray menu

Right-click the tray icon: **Show PinVol Reborn Window**, **Measure this table again**, **Check sound capture**, **Reset
measurements**, **Reload the .ini files**, **Check for update**, **Close PinVol Reborn**.

## PinVolExtras.ini

The new settings are under `[Settings]` in `PinVolExtras.ini`, next to `PinVol.exe`. PinVol Reborn writes them for you.

| Name | Default | Meaning |
|---|---|---|
| `FadeMs` | 400 | Fade when the table changes, 0 = off |
| `NightSchedule`, `NightFrom`, `NightTo` | False, 22:00, 08:00 | Night mode on a schedule |
| `MeasureNewTables` | False | Set the level of new tables by measuring them |
| `DebugOverlay` | False | Show each detected table on screen |
| `TextSize` | 100 | Window and menu text, 100 to 200 % |
| `Theme` | Follow | Follow, Light or Dark |
| `ColorTheme` | True | False: plain grey in Light |
| `UpdateCheck` | True | Look for a new version at start |
| `PluginAutoRepair` | True | Install or update PinVolLink at start (a plugin you switched off stays off) |
| `SystemStart`, `SystemStartVolume` | False, 50 | System volume on PinVol Reborn start |
| `OverlayTextSize`, `OverlayOpacity` | 24, 100 | Overlay text (pt) and opacity (%) |
| `OverlayHotkeySeconds`, `OverlaySwitchSeconds` | 2, 4 | How long the overlay shows |
| `OverlayColorTable`, `...Secondary`, `...Global`, `...Night`, `...Ssf` | | Overlay colors, `#RRGGBB` |
| `OverlayOutline`, `OverlayOutlineWidth`, `OverlayColorOutline` | True, 2, #000000 | Outline of the overlay |
| `OverlayShadow` | False | 1 px shadow behind the text (used when the outline is off) |
| `OverlayPlate`, `OverlayColorPlate`, `OverlayPlateOpacity` | False, #000000, 60 | Backing plate behind the overlay, opacity 10 to 100 % |
| `OverlayScreen.<name>`, `OverlayMain` | | The overlay's place on each screen |
| `SsfClippingProtection`, `SsfJacksSwapped` | False | Sound tab |
| `SsfLowCutBackbox`, `SsfLowCutFront`, `SsfLowCutRear` | 0 | Low cut in Hz, 0 = off |
| `MixerGuard` | False | Volume mixer guard |
