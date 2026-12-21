using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GuoGuo
{
    // Keep polling edges even if Windows accepted the hotkey registration.
    // Some exclusive games suppress WM_HOTKEY without reporting an error.
    internal sealed class Hotkeys : IDisposable
    {
        private readonly Timer timer = new Timer { Interval = 25 };
        private readonly Action<string> callback;
        private readonly Func<bool> hasPlayer;
        private readonly GameMediaKeys media;
        private readonly Controllers controllers = new Controllers();
        private List<Chord> chords = new List<Chord>();
        private bool hasPad, hasToggle, prime;
        private bool externalPlayback;
        internal bool ExternalPlayback
        {
            get { return externalPlayback; }
            set { if (value) media.Release(); externalPlayback = value; }
        }
        internal bool ExternalImmersive { get; set; }
        internal string PlaybackBindings
        {
            get
            {
                string playback = KeyboardBindings("toggle");
                string immersive = KeyboardBindings("immersive");
                return playback.Length + immersive.Length == 0 ? "" : playback + ":" + immersive;
            }
        }

        private string KeyboardBindings(string action)
        {
            return String.Join(",", chords.FindAll(c => c.Action == action && c.Key > 6)
                .ConvertAll(c => c.Identity.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }

        public static Dictionary<string, string> Defaults
        {
            get
            {
                return new Dictionary<string, string>
                {
                    { "toggle",     "~, X1, Pad:LB+A" },
                    { "back",       "5, Pad:LB+Left" },
                    { "forward",    "6, Pad:LB+Right" },
                    { "speed",      "=, Pad:LB+Up" },
                    { "visibility", "9, X2, Pad:LB+Y" },
                    { "immersive",  "0, Pad:LB+X" },
                    { "dialog",     "-, Pad:LB+Down" },
                    { "mute",       "Ctrl+M, Pad:LB+B" },
                    { "stop",       "Ctrl+Shift+F12, Pad:Back+Start" }
                };
            }
        }

        public Hotkeys(Action<string> callback) : this(callback, () => true) { }

        public Hotkeys(Action<string> callback, Func<bool> hasPlayer)
        {
            if (callback == null) throw new ArgumentNullException("callback");
            if (hasPlayer == null) throw new ArgumentNullException("hasPlayer");
            this.callback = callback;
            this.hasPlayer = hasPlayer;
            media = new GameMediaKeys(GameTarget, () => callback("toggle"));
            Configure(Defaults);
            timer.Tick += Poll;
            timer.Start();
        }

        public void Dispose()
        {
            timer.Stop();
            timer.Dispose();
            media.Dispose();
        }

        public static string Validate(Dictionary<string, string> bindings)
        {
            List<Chord> parsed;
            return Parse(bindings, out parsed);
        }

        public void Configure(Dictionary<string, string> bindings)
        {
            List<Chord> parsed;
            string error = Parse(bindings, out parsed);
            if (error != null) throw new ArgumentException(error, "bindings");
            media.Release();
            chords = parsed;
            hasPad = chords.Exists(c => c.Pad != 0);
            hasToggle = chords.Exists(c => c.Action == "toggle" && c.Key != 0);
            // The same physical key can be pressed alone or with Shift (e.g.
            // while sprinting). Explicitly bound Shift+grave always wins.
            if (chords.Exists(c => c.Action == "toggle" && c.Key == 192 && c.Modifiers == 0) &&
                !chords.Exists(c => c.Key == 192 && c.Modifiers == 2))
                chords.Add(Chord.Parse("toggle", "Shift+~"));
            prime = true;
        }

        private IntPtr GameTarget()
        {
            if (ExternalPlayback || !hasToggle || !hasPlayer()) return IntPtr.Zero;
            System.Drawing.Rectangle bounds;
            bool starRail;
            IntPtr game = GameWindow.ForegroundGame(out bounds, out starRail);
            return game != IntPtr.Zero && !GameWindow.EditingInGame(game) ? game : IntPtr.Zero;
        }

        private static string Parse(Dictionary<string, string> bindings, out List<Chord> parsed)
        {
            parsed = new List<Chord>();
            string stop;
            if (bindings == null || !bindings.TryGetValue("stop", out stop) || string.IsNullOrWhiteSpace(stop))
                return "请保留紧急停止快捷键。";
            var known = Defaults;
            var seen = new HashSet<int>();
            foreach (var entry in bindings)
            {
                if (!known.ContainsKey(entry.Key)) return "存在未知快捷键动作 " + entry.Key;
                if (string.IsNullOrWhiteSpace(entry.Value)) continue;
                if (entry.Value.Length > 180) return "单个动作的快捷键设置过长。";
                foreach (var raw in entry.Value.Split(',', '，'))
                {
                    var text = raw.Trim();
                    if (text.Length == 0) return "快捷键之间只需一个逗号。";
                    Chord chord = Chord.Parse(entry.Key, text);
                    if (chord == null) return "无法识别快捷键 " + text;
                    if (!seen.Add(chord.Identity)) return "快捷键重复 " + text;
                    parsed.Add(chord);
                }
            }
            if (!parsed.Exists(c => c.Action == "stop" && c.Key != 0 && c.Key != 5 && c.Key != 6))
                return "请为紧急停止保留至少一个键盘快捷键。";
            return null;
        }

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int key);

        internal static bool IsDown(int key)
        {
            return (GetAsyncKeyState(key) & 0x8000) != 0;
        }

        private void Poll(object sender, EventArgs args)
        {
            IntPtr game = GameTarget();
            media.Sync(game, chords);
            int modifiers = (IsDown(17) ? 1 : 0) | (IsDown(16) ? 2 : 0) |
                            (IsDown(18) ? 4 : 0) | (IsDown(91) || IsDown(92) ? 8 : 0);
            if (hasPad) controllers.Update();
            Chord pending = null;
            foreach (Chord chord in chords)
            {
                bool hit = chord.Pad == 0
                    ? chord.KeyEdge(IsDown(chord.Key), modifiers)
                    : controllers.Pressed(chord.Pad, chord.Action == "stop");
                if (hit && (pending == null || chord.Action == "stop")) pending = chord;
            }
            bool armed = !prime;
            prime = false;
            if (!armed || pending == null) return;
            bool external = pending.Action == "toggle" && ExternalPlayback ||
                            pending.Action == "immersive" && ExternalImmersive;
            if (external && pending.Key > 6 && !GameWindow.ForegroundBounds().IsEmpty) return;
            if (pending.Action == "toggle" && game != IntPtr.Zero && pending.Key > 6)
                media.Poll(pending);
            else if (pending.Action == "stop" || (pending.Action == "toggle" && game != IntPtr.Zero)
                || !GameWindow.HasTextCaret())
                callback(pending.Action);
        }

        internal sealed class Chord
        {
            internal string Action;
            internal int Key, Modifiers, Pad;
            private bool held;
            internal int Identity { get { return Pad != 0 ? -Pad : Key | (Modifiers << 8); } }

            private static readonly Dictionary<string, int> Aliases =
                new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { "~", 192 }, { "\u0060", 192 }, { "～", 192 }, { "·", 192 }, { "｀", 192 },
                    { "Tilde", 192 }, { "Backquote", 192 }, { "=", 187 }, { "-", 189 },
                    { "[", 219 }, { "]", 221 }, { "\\", 220 }, { ";", 186 },
                    { "'", 222 }, { ".", 190 }, { "/", 191 },
                    { "X1", 5 }, { "X2", 6 }, { "Esc", 27 }, { "PgUp", 33 }, { "PgDn", 34 }
                };

            private static readonly Dictionary<string, int> Buttons =
                new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    { "Up", 1 }, { "Down", 2 }, { "Left", 4 }, { "Right", 8 },
                    { "Start", 16 }, { "Back", 32 }, { "LS", 64 }, { "RS", 128 },
                    { "LB", 256 }, { "RB", 512 }, { "A", 4096 }, { "B", 8192 },
                    { "X", 16384 }, { "Y", 32768 }, { "LT", 65536 }, { "RT", 131072 }
                };

            private static int VirtualKey(string name)
            {
                int key;
                if (Aliases.TryGetValue(name, out key)) return key;
                if (name.Length == 1 && name[0] >= '0' && name[0] <= '9') return name[0];
                Keys value;
                if (name.Length == 0 || !char.IsLetter(name[0]) ||
                    !Enum.TryParse(name, true, out value) || !Enum.IsDefined(typeof(Keys), value)) return 0;
                key = (int)value;
                if (key < 5 || key > 254 || (key >= 16 && key <= 18) ||
                    (key >= 160 && key <= 165) || key == 91 || key == 92) return 0;
                return key;
            }

            internal static Chord Parse(string action, string text)
            {
                var result = new Chord { Action = action };
                bool pad = text.StartsWith("Pad:", StringComparison.OrdinalIgnoreCase);
                foreach (string part in (pad ? text.Substring(4) : text).Split('+'))
                {
                    string name = part.Trim();
                    if (pad)
                    {
                        int mask;
                        if (!Buttons.TryGetValue(name, out mask) || (result.Pad & mask) != 0) return null;
                        result.Pad |= mask;
                    }
                    else
                    {
                        int mod;
                        switch (name.ToLowerInvariant())
                        {
                            case "ctrl": case "control": mod = 1; break;
                            case "shift": mod = 2; break;
                            case "alt": mod = 4; break;
                            default:
                                if (result.Key != 0 || (result.Key = VirtualKey(name)) == 0) return null;
                                continue;
                        }
                        if ((result.Modifiers & mod) != 0) return null;
                        result.Modifiers |= mod;
                    }
                }
                if ((result.Pad & 3) == 3 || (result.Pad & 12) == 12) return null;
                return result.Key == 0 && result.Pad == 0 ? null : result;
            }

            internal bool KeyEdge(bool down, int modifiers)
            {
                bool fresh = down && !held;
                held = down;
                return fresh && (Action == "stop" ? (modifiers & Modifiers) == Modifiers : modifiers == Modifiers);
            }
        }

        private sealed class Controllers
        {
            [StructLayout(LayoutKind.Sequential)]
            private struct State
            {
                internal uint Packet;
                internal ushort Buttons;
                internal byte LeftTrigger, RightTrigger;
                internal short LX, LY, RX, RY;
            }

            [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
            [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
            private static extern uint GetState(int index, out State state);

            private readonly int[] current = new int[4], previous = new int[4];
            private readonly long[] retry = new long[4];
            private bool unavailable;

            internal void Update()
            {
                if (unavailable) return;
                long now = DateTime.UtcNow.Ticks;
                for (int i = 0; i < 4; i++)
                {
                    previous[i] = current[i];
                    if (now < retry[i]) continue;
                    State state;
                    uint error;
                    try { error = GetState(i, out state); }
                    catch (DllNotFoundException) { unavailable = true; return; }
                    catch (EntryPointNotFoundException) { unavailable = true; return; }
                    if (error != 0)
                    {
                        current[i] = 0;
                        retry[i] = now + 2 * TimeSpan.TicksPerSecond;
                        continue;
                    }
                    current[i] = state.Buttons | (state.LeftTrigger > 128 ? 65536 : 0)
                                               | (state.RightTrigger > 128 ? 131072 : 0);
                    if (retry[i] != 0) previous[i] = current[i]; // Ignore a held button on reconnect.
                    retry[i] = 0;
                }
            }

            internal bool Pressed(int buttons, bool emergency)
            {
                if (!unavailable)
                    for (int i = 0; i < 4; i++)
                        if ((previous[i] & buttons) != buttons &&
                            (emergency ? (current[i] & buttons) == buttons : current[i] == buttons)) return true;
                return false;
            }
        }
    }
}
