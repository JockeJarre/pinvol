using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using PinVol.Core;

namespace PinVol
{
    // PinVol (Ltek): the Sound tab (Equalizer APO check, SSF clipping protection, jack swap, low cuts, speaker
    // check, volume mixer guard) and the warnings for PinVol hotkeys that VPX uses too.
    public partial class UIWin
    {
        TabPage tabSoundFx;
        Control[][] soundRows = new Control[0][];
        Label lblApoState, lblSsfState, lblSpeakerState;
        Button btnApoFix;
        CheckBox ckClip, ckSwap, ckMixer;
        NumericUpDown numCutBack, numCutFront, numCutRear;
        bool soundReady, soundUiLoading;
        Timer soundTimer;
        ApoState apoState = ApoState.NotInstalled;
        SpeakerMap mapSsf, mapSound;            // the diagram in the SSF box and the one by the test buttons
        Timer speakerLightOff;

        SpeakerMap NewSpeakerMap()
        {
            return new SpeakerMap
            {
                Dark = () => darkTheme,
                Accent = () => palette != null ? Rgb(palette.Accent) : Color.FromArgb(0x2B, 0x7B, 0xC4)
            };
        }

        void LightSpeaker(int channel)
        {
            if (mapSsf != null) mapSsf.Lit = channel;
            if (mapSound != null) mapSound.Lit = channel;
        }

        SsfOptions SsfOptionsNow()
        {
            return new SsfOptions
            {
                ClippingProtection = extras.GetBool("SsfClippingProtection", false),
                JacksSwapped = extras.GetBool("SsfJacksSwapped", false),
                LowCutBackbox = extras.GetInt("SsfLowCutBackbox", 0, 0, 200),
                LowCutFront = extras.GetInt("SsfLowCutFront", 0, 0, 200),
                LowCutRear = extras.GetInt("SsfLowCutRear", 0, 0, 200)
            };
        }

        void BuildSoundTab()
        {
            float f = Math.Max(1f, textScale);
            Func<int, int> S = v => (int)Math.Round(v * f);
            tabSoundFx = new TabPage("Sound") { Padding = new Padding(3) };
            int x0 = S(12), y = S(8);
            Func<string, int, int, Label> text = (t, x, yy) => new Label { Text = t, AutoSize = true, Location = new Point(x, yy) };
            Func<int, int, NumericUpDown> cut = (x, yy) => new NumericUpDown { Minimum = 0, Maximum = 200, Increment = 10, Width = S(56), Location = new Point(x, yy) };

            lblApoState = new Label { AutoSize = false, Width = S(430), Height = S(34), Location = new Point(x0, y), UseMnemonic = false };
            btnApoFix = new Button { Width = S(140), Height = S(28), Location = new Point(S(450), y + S(2)), Visible = false };
            btnApoFix.Click += (s, e) => ApoFixClicked();

            y += S(46);
            ckClip = new CheckBox { Text = "Clipping protection: boosts lower the other SSF channels instead (no distortion)", AutoSize = true, Location = new Point(x0, y) };
            y += S(26);
            ckSwap = new CheckBox { Text = "My sound card swaps the side and rear jacks (see the speaker check)", AutoSize = true, Location = new Point(x0, y) };

            y += S(36);
            var c0 = text("Low cut (Hz, 0 = off):   Backbox", x0, y + S(3));
            numCutBack = cut(S(230), y);
            var c1 = text("Front exciters", S(300), y + S(3));
            numCutFront = cut(S(394), y);
            var c2 = text("Rear exciters", S(462), y + S(3));
            numCutRear = cut(S(552), y);

            y += S(40);
            var sp = text("Speaker check (play a sound on one speaker):", x0, y);
            y += S(22);
            // one row per pair, in the diagram's order (backbox, rear of the cabinet, front), each with the sound card
            // channels it plays on. VPX's SSF modes: backbox = front channels, the exciters near the backbox = side
            // channels, the exciters near the player = rear channels.
            string[] names = { "Backbox left", "Backbox right", "Rear left", "Rear right", "Front left", "Front right" };
            int[] channels = { 0, 1, 6, 7, 4, 5 };
            string[] card = { "Sound card: front channels", "Sound card: side channels (side surround)", "Sound card: rear channels (rear surround)" };
            var speakers = new List<Control>();
            for (int i = 0; i < names.Length; i++)
            {
                int channel = channels[i];
                string name = names[i];
                // the diagram is on the left; each pair's buttons and its sound card channels are on one row
                var b = new Button { Text = name, Width = S(106), Height = S(30), Location = new Point(x0 + S(96) + i % 2 * S(112), y + i / 2 * S(42)) };
                b.Click += (s2, e) => PlaySpeaker(channel, name);
                speakers.Add(b);
                if (i % 2 == 0)
                    speakers.Add(new Label { Text = card[i / 2], AutoSize = true, ForeColor = Color.FromArgb(0x60, 0x60, 0x60), Location = new Point(x0 + S(324), y + i / 2 * S(42) + S(8)) });
            }
            mapSound = NewSpeakerMap();
            mapSound.Bounds = new Rectangle(x0, y, S(78), S(116));
            // under the diagram: what is playing, or why it can't
            lblSpeakerState = new Label { AutoSize = false, Width = S(590), Height = S(34), Location = new Point(x0, y + S(122)), UseMnemonic = false,
                Text = "Front = the exciters near you (flippers), rear = near the backbox. If front and rear are exchanged, tick the jack swap above." };

            y += S(166);
            ckMixer = new CheckBox { Text = "Keep VPX and Future Pinball at 100 % in Windows' volume mixer (and unmuted)", AutoSize = true, Location = new Point(x0, y) };

            var all = new List<Control> { lblApoState, btnApoFix, ckClip, ckSwap, c0, numCutBack, c1, numCutFront, c2, numCutRear, sp, lblSpeakerState, ckMixer };
            all.AddRange(speakers);
            all.Add(mapSound);
            tabSoundFx.Controls.AddRange(all.ToArray());
            var speakerRow = new List<Control> { sp, lblSpeakerState };
            speakerRow.AddRange(speakers);
            speakerRow.Add(mapSound);
            soundRows = new[]
            {
                new Control[] { lblApoState, btnApoFix },
                new Control[] { ckClip, ckSwap },
                new Control[] { c0, numCutBack, c1, numCutFront, c2, numCutRear },
                speakerRow.ToArray(),
                new Control[] { ckMixer },
            };
            tabControl1.TabPages.Add(tabSoundFx);

            SoundUiToControls();
            EventHandler changed = (s, e) =>
            {
                if (soundUiLoading) return;
                extras.Set("SsfClippingProtection", ckClip.Checked);
                extras.Set("SsfJacksSwapped", ckSwap.Checked);
                extras.Set("SsfLowCutBackbox", (int)numCutBack.Value);
                extras.Set("SsfLowCutFront", (int)numCutFront.Value);
                extras.Set("SsfLowCutRear", (int)numCutRear.Value);
                extras.Set("MixerGuard", ckMixer.Checked);
                MarkExtrasDirty();
                UpdateSSFVolume();
                GuardMixer();
            };
            ckClip.CheckedChanged += changed;
            ckSwap.CheckedChanged += changed;
            ckMixer.CheckedChanged += changed;
            numCutBack.ValueChanged += changed;
            numCutFront.ValueChanged += changed;
            numCutRear.ValueChanged += changed;
        }

        // once the window is built: the SSF file with the options, and the checks every few seconds
        void StartSoundChecks()
        {
            soundReady = true;
            UpdateSSFVolume();
            BuildKeyWarnings();
            soundTimer = new Timer { Interval = 3000 };
            soundTimer.Tick += (s, e) => SoundTick();
            soundTimer.Start();
            SoundTick();
            Log.Info("Equalizer APO: " + apoState);
        }

        void StopSoundChecks()
        {
            if (soundTimer != null)
                soundTimer.Stop();
            StopSpeaker();
        }

        void SoundTick()
        {
            try { UpdateApoState(); }
            catch (Exception exc) { LogSoundOnce("Equalizer APO check: " + exc.Message); }
            try { GuardMixer(); }
            catch (Exception exc) { LogSoundOnce("Volume mixer guard: " + exc.Message); }
            try { CheckKeyConflicts(); }
            catch (Exception exc) { LogSoundOnce("Hotkey check: " + exc.Message); }
        }

        readonly HashSet<string> soundLogged = new HashSet<string>();
        void LogSoundOnce(string message)
        {
            if (soundLogged.Add(message))
                Log.Info(message);
        }

        void SoundUiToControls()
        {
            if (ckClip == null) return;
            soundUiLoading = true;
            try
            {
                SsfOptions o = SsfOptionsNow();
                ckClip.Checked = o.ClippingProtection;
                ckSwap.Checked = o.JacksSwapped;
                numCutBack.Value = o.LowCutBackbox;
                numCutFront.Value = o.LowCutFront;
                numCutRear.Value = o.LowCutRear;
                ckMixer.Checked = extras.GetBool("MixerGuard", false);
            }
            finally { soundUiLoading = false; }
        }

        // ---- Equalizer APO: installed, on the sound card, enhancements on, and our file included

        static string ReadText(string path)
        {
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }

        void UpdateApoState()
        {
            bool installed = eqAPOPAth != null;
            bool cardKnown = false, included = false;
            var fx = (Dictionary<string, object>)null;
            if (installed)
            {
                string id = defaultDevice != null ? defaultDevice.id : null;
                int dot = id == null ? -1 : id.LastIndexOf('{');
                if (dot >= 0)
                {
                    using (var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                    using (var card = hklm.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render\" + id.Substring(dot)))
                    {
                        if (card != null)
                        {
                            cardKnown = true;
                            using (var key = card.OpenSubKey("FxProperties"))
                                if (key != null)
                                    fx = key.GetValueNames().Distinct(StringComparer.OrdinalIgnoreCase)
                                        .ToDictionary(n => n, n => key.GetValue(n), StringComparer.OrdinalIgnoreCase);
                        }
                    }
                }
                string config = ReadText(Path.Combine(eqAPOPAth, "config.txt"));
                included = ApoConfig.Includes(config, SsfFile.Name, name => ReadText(Path.IsPathRooted(name) ? name : Path.Combine(eqAPOPAth, name)));
            }
            apoState = ApoHealth.State(installed, cardKnown, fx, included);
            ShowApoState();
        }

        void ShowApoState()
        {
            string longText, shortText, button = null;
            switch (apoState)
            {
                case ApoState.Active:
                    longText = "Equalizer APO is working: installed, on the sound card, and PinVol Reborn's file is included.";
                    shortText = "Installed and working"; break;
                case ApoState.NotIncluded:
                    longText = "The SSF sliders do nothing yet: Equalizer APO's config.txt doesn't include PinVolSSF.txt.";
                    shortText = "Not in config.txt (Sound tab)"; button = "Add it"; break;
                case ApoState.NotOnDevice:
                    longText = "Equalizer APO isn't active on the current sound card. Tick the card in its Configurator, then restart Windows.";
                    shortText = "Not on this sound card (Sound tab)"; button = "Configurator"; break;
                case ApoState.EnhancementsOff:
                    longText = "Windows has audio enhancements switched off for this sound card: set \"Device Default Effects\".";
                    shortText = "Audio enhancements are off (Sound tab)"; button = "Sound settings"; break;
                default:
                    longText = "Equalizer APO isn't installed. Install opens the official download page; install it, then restart PinVol Reborn.";
                    shortText = "Not installed (Sound tab)"; button = "Install"; break;
            }
            if (lblApoState != null)
            {
                lblApoState.Text = longText;
                btnApoFix.Visible = button != null;
                btnApoFix.Text = button ?? "";
            }
            if (lblSsfState != null)
            {
                lblSsfState.Text = shortText;
                SSFGroupBox.Text = "Surround Sound Feedback (SSF) " + (apoState == ApoState.Active ? "enabled" : "not enabled");
            }
        }

        void ApoFixClicked()
        {
            try
            {
                if (apoState == ApoState.NotInstalled)
                    OpenUrl(EqualizerApoDownload);
                else if (apoState == ApoState.EnhancementsOff)
                    OpenUrl("ms-settings:sound");
                else if (apoState == ApoState.NotOnDevice)
                {
                    string dir = Path.GetDirectoryName(eqAPOPAth.TrimEnd('\\'));
                    Process.Start(new ProcessStartInfo(Path.Combine(dir, "Configurator.exe")) { UseShellExecute = true });
                }
                else if (apoState == ApoState.NotIncluded)
                    AddInclude();
            }
            catch (Exception exc)
            {
                MessageBox.Show("That didn't work: " + exc.Message, "PinVol Reborn");
            }
        }

        void AddInclude()
        {
            string config = Path.Combine(eqAPOPAth, "config.txt");
            string line = "Include: " + SsfFile.Name;
            if (MessageBox.Show("Add this line to the end of Equalizer APO's config.txt?\n\n    " + line + "\n\nThe file is backed up first. Nothing else in it changes.\n\n" + config,
                    "PinVol Reborn", MessageBoxButtons.OKCancel) != DialogResult.OK)
                return;
            try
            {
                string old = ReadText(config) ?? "";
                byte[] bytes = File.Exists(config) ? File.ReadAllBytes(config) : new byte[0];
                Encoding enc = bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE ? Encoding.Unicode : Encoding.ASCII;
                if (bytes.Length > 0)
                    File.Copy(config, config + ".bak-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"), true);
                byte[] add = enc.GetBytes(ApoConfig.Addition(old, SsfFile.Name));
                using (var stream = new FileStream(config, FileMode.Append, FileAccess.Write))
                    stream.Write(add, 0, add.Length);
                Log.Info("Added \"" + line + "\" to " + config);
            }
            catch (Exception exc)
            {
                MessageBox.Show("PinVol Reborn couldn't write config.txt (" + exc.Message + ").\n\nAdd this line to it yourself:\n\n    " + line, "PinVol Reborn");
            }
            UpdateApoState();
        }

        // ---- the volume mixer guard

        void GuardMixer()
        {
            if (!soundReady || !extras.GetBool("MixerGuard", false))
                return;
            using (var all = new NAudio.CoreAudioApi.MMDeviceEnumerator())
                foreach (var device in all.EnumerateAudioEndPoints(DataFlow.Render, NAudio.CoreAudioApi.DeviceState.Active))
                    using (device)
                    {
                        var sessions = device.AudioSessionManager.Sessions;
                        for (int i = 0; i < sessions.Count; i++)
                        {
                            var session = sessions[i];
                            string name;
                            try
                            {
                                using (var p = Process.GetProcessById((int)session.GetProcessID))
                                    name = p.ProcessName;
                            }
                            catch { continue; }
                            if (!MixerGuard.IsGuarded(name))
                                continue;
                            var v = session.SimpleAudioVolume;
                            if (!v.Mute && v.Volume >= 0.995f)
                                continue;
                            Log.Info("Volume mixer: " + name + " was at " + Math.Round(v.Volume * 100) + " %" + (v.Mute ? " (muted)" : "") + ", set back to 100 %");
                            v.Volume = 1f;
                            v.Mute = false;
                        }
                    }
        }

        // ---- the speaker check

        // a short test sound on one channel of the sound card's own format: a tone, 440 Hz for the backbox,
        // 120 Hz for the exciters
        sealed class ToneOnChannel : IWaveProvider
        {
            readonly int channel;
            readonly double hz;
            long frame;
            public WaveFormat WaveFormat { get; private set; }

            public ToneOnChannel(WaveFormat format, int channel, double hz)
            {
                WaveFormat = format;
                this.channel = channel;
                this.hz = hz;
            }

            public int Read(byte[] buffer, int offset, int count)
            {
                int channels = WaveFormat.Channels, rate = WaveFormat.SampleRate, block = channels * 4;
                long total = rate * 3L / 2;
                int frames = (int)Math.Min(count / block, total - frame);
                if (frames <= 0)
                    return 0;
                Array.Clear(buffer, offset, frames * block);
                for (int i = 0; i < frames; i++, frame++)
                {
                    double t = (double)frame / rate, inBurst = t % 0.5;
                    if (inBurst > 0.35)
                        continue;
                    double fade = Math.Min(1.0, Math.Min(inBurst, 0.35 - inBurst) / 0.02);
                    float v = (float)(0.25 * fade * Math.Sin(2 * Math.PI * hz * t));
                    Buffer.BlockCopy(BitConverter.GetBytes(v), 0, buffer, offset + i * block + channel * 4, 4);
                }
                return frames * block;
            }
        }

        WasapiOut speakerOut;
        MMDevice speakerDevice;

        void StopSpeaker()
        {
            if (speakerLightOff != null)
                speakerLightOff.Stop();
            LightSpeaker(-1);
            if (speakerOut != null)
            {
                try { speakerOut.Dispose(); }
                catch { }
                speakerOut = null;
            }
            if (speakerDevice != null)
            {
                speakerDevice.Dispose();
                speakerDevice = null;
            }
        }

        void PlaySpeaker(int channel, string name)
        {
            try
            {
                StopSpeaker();
                using (var all = new NAudio.CoreAudioApi.MMDeviceEnumerator())
                    speakerDevice = all.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                WaveFormat format = speakerDevice.AudioClient.MixFormat;
                if (format.BitsPerSample != 32)
                {
                    lblSpeakerState.Text = "This sound card's format can't be used for the test (" + format.BitsPerSample + " bit).";
                    return;
                }
                if (channel >= format.Channels)
                {
                    lblSpeakerState.Text = name + ": Windows has this card set to " + format.Channels + " channels. Set it to 7.1 in the Windows sound settings.";
                    return;
                }
                speakerOut = new WasapiOut(speakerDevice, AudioClientShareMode.Shared, false, 100);
                speakerOut.Init(new ToneOnChannel(format, channel, channel < 2 ? 440 : 120));
                speakerOut.Play();
                lblSpeakerState.Text = "Playing on: " + name;
                LightSpeaker(channel);
                if (speakerLightOff == null)
                {
                    speakerLightOff = new Timer { Interval = 1600 };        // the sound is 1.5 s long
                    speakerLightOff.Tick += (s, e) => { speakerLightOff.Stop(); LightSpeaker(-1); };
                }
                speakerLightOff.Start();
                Log.Info("Speaker check: " + name);
            }
            catch (Exception exc)
            {
                lblSpeakerState.Text = "Can't play the test: " + exc.Message;
                Log.Info("Speaker check failed: " + exc.Message);
            }
        }

        // ---- hotkeys VPX uses too

        readonly List<Label> keyWarnings = new List<Label>();
        List<KeyValuePair<TextBox, string>> keyBoxes;
        string vpxIniPath;
        DateTime vpxIniRead = DateTime.MinValue;
        Dictionary<int, string> vpxUsed = new Dictionary<int, string>();
        string keyWarningLogged = "";

        void BuildKeyWarnings()
        {
            Func<TextBox, string, KeyValuePair<TextBox, string>> k = (box, key) => new KeyValuePair<TextBox, string>(box, key);
            keyBoxes = new List<KeyValuePair<TextBox, string>>
            {
                k(txtGlobalUp, "globalVolUp"), k(txtGlobalDown, "globalVolDown"), k(txtMute, "mute"), k(txtNightMode, "nightMode"),
                k(txtLocalUp, "localVolUp"), k(txtLocalDown, "localVolDown"), k(txtLocal2Up, "local2VolUp"), k(txtLocal2Down, "local2VolDown"),
                k(txtSSFBGUp, "SSFBGVolUp"), k(txtSSFBGDown, "SSFBGVolDown"), k(txtSSFRSUp, "SSFRSVolUp"), k(txtSSFRSDown, "SSFRSVolDown"),
                k(txtSSFFSUp, "SSFFSVolUp"), k(txtSSFFSDown, "SSFFSVolDown"),
            };
            float s = Math.Max(1f, textScale);
            foreach (TabPage page in new[] { tabPage3, tabPage1, tabPage2 })
            {
                int y = page.Controls.Cast<Control>().Max(c => c.Bottom) + (int)Math.Round(8 * s);
                var l = new Label
                {
                    AutoSize = false,
                    UseMnemonic = false,
                    Location = new Point((int)Math.Round(8 * s), y),
                    Size = new Size((int)Math.Round(590 * s), (int)Math.Round(60 * s)),
                    ForeColor = Color.FromArgb(0xB3, 0x4B, 0x00),
                    BackColor = Color.Transparent,
                    Visible = false
                };
                page.Controls.Add(l);
                keyWarnings.Add(l);
            }
        }

        void CheckKeyConflicts()
        {
            if (keyBoxes == null)
                return;
            PluginStatus status = ReadPluginStatus();
            string ini = status.IniOn.Concat(status.IniOff).OrderByDescending(p => File.GetLastWriteTime(p)).FirstOrDefault();
            if (ini == null)
                return;
            DateTime written = File.GetLastWriteTime(ini);
            if (ini != vpxIniPath || written != vpxIniRead)
            {
                vpxUsed = VpxKeys.Used(File.ReadAllText(ini));
                vpxIniPath = ini;
                vpxIniRead = written;
            }

            var byPage = new Dictionary<Control, List<string>>();
            foreach (var box in keyBoxes)
            {
                Config.KeyInfo info;
                if (!cfg.keys.TryGetValue(box.Value, out info) || info.key == Keys.None)
                    continue;
                int vk = (int)(info.key & Keys.KeyCode);
                int[] codes = vk == 0x10 ? new[] { 0xA0, 0xA1 } : vk == 0x11 ? new[] { 0xA2, 0xA3 } : vk == 0x12 ? new[] { 0xA4, 0xA5 } : new[] { vk };
                string action = codes.Where(vpxUsed.ContainsKey).Select(c => vpxUsed[c]).FirstOrDefault();
                if (action == null)
                    continue;
                List<string> list;
                if (!byPage.TryGetValue(box.Key.Parent, out list))
                    byPage[box.Key.Parent] = list = new List<string>();
                list.Add((info.key & Keys.KeyCode) + " (" + action + ")");
            }

            TabPage[] pages = { tabPage3, tabPage1, tabPage2 };
            for (int i = 0; i < pages.Length; i++)
            {
                List<string> list;
                bool any = byPage.TryGetValue(pages[i], out list);
                string text = any ? "Warning: VPX uses these keys too, so a press does both: " + string.Join(", ", list.Distinct()) : "";
                if (keyWarnings[i].Text != text)
                {
                    keyWarnings[i].Text = text;
                    FitTabArea();
                }
                keyWarnings[i].Visible = any;
            }
            string all = string.Join("; ", byPage.Values.SelectMany(v => v).Distinct());
            if (all != keyWarningLogged)
            {
                keyWarningLogged = all;
                if (all.Length > 0)
                    Log.Info("Hotkeys VPX uses too: " + all);
            }
        }
    }
}
