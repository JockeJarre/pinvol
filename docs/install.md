# Install and update

[Back to the README](../README.md)

## Install

Download **[run-me.bat](https://github.com/Ltek/pinvol/raw/release-files/run-me.bat)** (right-click, *Save link
as*) into any folder and double-click it. It fetches the newest `get-pinvol.ps1` from GitHub and runs it.

Or in PowerShell:

```powershell
irm https://raw.githubusercontent.com/Ltek/pinvol/main/tools/get-pinvol.ps1 -OutFile get-pinvol.ps1
powershell -ExecutionPolicy Bypass -File .\get-pinvol.ps1
```

Run without options, it asks: **1. Report** (lists every folder and file an install would use, in
`pinvol-report-<time>.txt` next to `run-me.bat`, and changes nothing) or **2. Install or update**. `-Report` and
`-Install` skip the question.

The install finds where PinVol Reborn is running from (or, if it isn't running, where it is installed) and
installs PinVol Reborn there, after asking. It downloads the newest ZIP from GitHub, checks it against GitHub's
hash, closes PinVol Reborn the normal way (it saves first), keeps the old `PinVol.exe` in `_previous\<version>`, keeps
your `.ini` files, copies the PinVolLink plugin into VPX's `plugins` folder and starts PinVol Reborn again. Options:
`-Target <folder>`, `-VpxFolder <VPX folder>`.

**With VPin Studio:** VPin Studio runs its own copy of PinVol Reborn from its `resources` folder and puts that
`PinVol.exe` back every time it starts. So when PinVol Reborn runs from there, the script installs into
`C:\vPinball\PinVol-Ltek` instead and copies your levels, keys and sound cards along (the originals stay).
Then:

1. With VPin Studio running, press **Use with VPin Studio** on PinVol Reborn's App Config tab (or run `run-me.bat`
   again and choose **3**). It
   moves Studio's PinVol levels and settings over and sets Studio's **Preferences > PinVol Reborn > installation
   folder** to `C:\vPinball\PinVol-Ltek`. `use-with-vpin-studio.ps1 -Undo` switches Studio back.

The script also finds VPX 10.9 (a running VPX, else a scan of the drives for `Settings\10.9\VPinballX.ini`),
copies the PinVolLink plugin into its `plugins` folder and switches it on (`[Plugin.PinVolLink] Enable = 1`)
in each `VPinballX.ini` VPX may read, after backing each one up. Close VPX first.

From a ZIP you downloaded yourself: unzip it and run `install-pinvol.ps1` in that folder (default target
`C:\vPinball\PinVol-Ltek`; `-Target` for another).

To go back to mjr's PinVol, clear the folder in VPin Studio's preferences. `PinVolExtras.ini` is the only new
file; mjr's PinVol ignores it.

## Updates

PinVol Reborn looks for a newer version on GitHub 30 s after it starts. When there is one, the button on the App Config tab says **Update to &lt;version&gt;**; otherwise **Check for update** looks now. The
download is checked against GitHub's hash, PinVol Reborn closes, `update-pinvol.ps1` installs the new `PinVol.exe`
(the old one is kept in `_previous\<version>`), updates the PinVolLink plugin unless VPX is running, and starts
PinVol Reborn again. Your `.ini` files are not touched. The same script works by hand, in PinVol Reborn's folder:

```powershell
powershell -ExecutionPolicy Bypass -File .\update-pinvol.ps1
```

It writes `pinvol-update.log`. To stop the check at start, add `UpdateCheck = False` under `[Settings]` in
`PinVolExtras.ini`.

