<h1 align="center">PinVol Reborn (Ltek)</h1>

<p align="center">
  <img src="screenshots/logo.png" alt="PinVol Reborn" width="256">
</p>

<p align="center">
  <strong>PinVol Reborn makes it easy to control your vPin's volume levels.</strong><br>
  It is a background app that intercepts keys / buttons you assign and will use during game play to adjust the volume
  of any audio component, per table and/or system wide.
</p>

<p align="center">
  <a href="https://github.com/Ltek/pinvol/raw/release-files/PinVol-Ltek-latest.zip"><strong>⬇️ Download the Windows ZIP</strong></a>
  · <a href="https://github.com/Ltek/pinvol/tree/release-files">all files</a>
</p>

Based on  [mjr's PinVol 2.3](https://github.com/mjrgh/PinVol).  Installing Reborn automatically keeps your existing settings and then explore the huge new feature set that makes this app indispensable for your vPin!

---

### ✨ Highlights

What it adds to PinVol 2.3:

- 🎯 **Always the right table**: the PinVolLink plugin for VPX 10.9 names the running table, so a B2S, PuP or DMD window taking focus no longer switches the level.
- 🎚️ **Master, Table, System**: see the Windows volume and what it is made of, move it, and set it when PinVol Reborn starts.
- 🔊 **SSF tools**: a check that Equalizer APO really reaches your sound card, a speaker test with a cabinet diagram, clipping protection, jack swap and low cuts.
- 📺 **Your overlay, your way**: colors, size, outline and timing, on any or all screens, each with its own place.
- 🌙 **Fades and night schedule**: smooth changes between tables, and quiet hours that switch themselves.
- 📏 **Starting level for new tables**: measured to match the tables you already set by ear.
- 🖥️ **A modern window**: tabs, light or dark to match Windows, bigger text, the Windows accent color.
- ⚠️ **Hotkey warnings**: told when a PinVol Reborn key is also a VPX key.
- 💾 **Export and import**: all settings in one ZIP.
- 🔄 **Updates itself**: one button when a new version is out.
- 🛠️ **Fixes**: no lost edits when VPin Studio changes levels while PinVol Reborn runs, no junk "(Not Responding)" entries, no dropped table lines.

---

## 📚 Table of Contents

- [Quick install](#-quick-install-5-minutes)
- [Daily use](#️-daily-use)
- [Sound and SSF](#-sound-and-ssf)
- [VPin Studio and other front ends](#-vpin-studio-and-other-front-ends)
- [Safe by default](#️-safe-by-default)
- [What you need](#-what-you-need)
- [Notes](#-notes) · [Credits](#credits)

---

## 🚀 Quick install (5 minutes)

1. Download **[run-me.bat](https://github.com/Ltek/pinvol/raw/release-files/run-me.bat)** (right-click, *Save link as*) and double-click it.
2. Choose **2. Install or update** (**1** only reports what it would do).
3. Open PinVol Reborn, press the settings button at the top right, and assign your keys on the key tabs.

More ways to install, and updating: [docs/install.md](docs/install.md).

---

## 🎛️ Daily use

**Windows volume = Master x Table.** For most cabinets, set the loudness on the amplifier, leave Master at 100%,
and let each table's level do the balancing. Change a level while you play: PinVol Reborn remembers it for that table.

Every setting: [docs/settings.md](docs/settings.md).

---

## 🔊 Sound and SSF

With a 7.1 sound card and [Equalizer APO](https://equalizerapoguide.com/), PinVol Reborn sets backbox, rear exciter and
front exciter gains per table. The **Sound** tab tells you if something stops it from working, and tests each speaker.
[More](docs/settings.md#sound-and-ssf).

---

## 🕹️ VPin Studio and other front ends

- **VPin Studio**: PinVol Reborn keeps its files and table keys. **Use with VPin Studio** on App Config moves Studio over
  ([how](docs/install.md#install)).
- **PinUP Popper**: nothing needed for VPX. For other emulators, add two launch script lines
  ([how](docs/advanced.md#other-emulators-pinup-popper-launch-scripts)).

---

## 🛡️ Safe by default

- Your `.ini` files are kept on install and update, and the old `PinVol.exe` is saved in `_previous`.
- Downloads are checked against GitHub's hash.
- `VPinballX.ini` and Equalizer APO's `config.txt` are backed up before PinVol Reborn changes them.
- To go back, run mjr's PinVol again: it ignores the new settings file.

---

## 🧩 What you need

- Windows with .NET Framework 4.8.
- VPX 10.9 for the PinVolLink plugin. Without it, PinVol Reborn finds tables from the window title, as before.
- For SSF: a 7.1 sound card and Equalizer APO.

---

## 📝 Notes

History: [CHANGELOG.md](CHANGELOG.md). Messages, scripts and building: [docs/advanced.md](docs/advanced.md).

---

## Credits

PinVol is by Michael J Roberts (mjr), MIT licence ([LICENSE.txt](LICENSE.txt)); the Ltek changes are under the same
licence. [His README](docs/mjr-readme.md). The PinVolLink plugin (`plugin/`) is GPLv3, because VPX's plugin headers
are ([plugin/LICENSE](plugin/LICENSE)). Loudness measurement after ITU-R BS.1770-4; the K-weighting coefficients for
other sample rates are worked out the way libebur128 does. NAudio (MIT) captures the sound. The Sound tab's checks
follow ideas from [CabSound](https://github.com/OBMPINCAB/Cabsound) (MIT).
