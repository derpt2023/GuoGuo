using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using Channel = GuoGuo.GameMediaKeys.Source;

namespace GuoGuo
{
    internal static class InputTests
    {
        internal static void Run()
        {
            var defaults = Hotkeys.Defaults;
            Require(Hotkeys.Validate(defaults) == null, "defaults");
            foreach (string alias in new[] { "~", "\u0060", "～", "·", "｀", "Tilde", "Backquote", "Oemtilde" })
                Require(Hotkeys.Chord.Parse("toggle", alias).Key == 192, "grave key " + alias);
            defaults["toggle"] = "~, Shift+~";
            Require(Hotkeys.Validate(defaults) == null, "explicit shifted grave");
            defaults["toggle"] = "~, ·";
            Require(Hotkeys.Validate(defaults) != null, "alias collision");
            Require(GameMediaKeys.NativeModifiers(1) == 2 && GameMediaKeys.NativeModifiers(2) == 4 &&
                    GameMediaKeys.NativeModifiers(4) == 1 && GameMediaKeys.NativeModifiers(7) == 7,
                    "Win32 modifier order");
            CheckMediaKeys();
            CheckChatBindings();
            CheckRawKeys();
            CheckPresses();
            CheckDialogCadence();
            CheckOptionRetries();
            CheckNarrationCadence();
            foreach (int height in new[] { 720, 1080, 1440 }) CheckNarrationFrame(height);
            CheckDialogInput();
            defaults["toggle"] = "Ctrl+Alt+F6，X1, Pad:LT+RS";
            Require(Hotkeys.Validate(defaults) == null, "combined bindings");
            defaults["toggle"] = "";
            Require(Hotkeys.Validate(defaults) == null, "optional unbind");
            foreach (string bad in new[] { "D5", "pad:Up+lb", "XButton2", "M+Ctrl", "Pad:Left+Right",
                                            "Shift+Shift+W", "Ctrl", ",", "Pad:Foo", "99", "F2+F3", "1,,2" })
            {
                defaults["toggle"] = bad;
                Require(Hotkeys.Validate(defaults) != null, "invalid or duplicate " + bad);
            }
            Require(Hotkeys.Validate(new Dictionary<string, string>()) != null, "missing emergency key");
            Require(Hotkeys.Validate(Hotkeys.Defaults) == null, "defaults copied");
            var chord = Hotkeys.Chord.Parse("back", "5");
            Require(!chord.KeyEdge(true, 1) && !chord.KeyEdge(true, 0), "released modifier");
            Require(!chord.KeyEdge(false, 0) && chord.KeyEdge(true, 0) && !chord.KeyEdge(true, 0), "hold");
            var stop = Hotkeys.Chord.Parse("stop", "Ctrl+Shift+F12");
            Require(stop.KeyEdge(true, 7), "stop with extra modifier");

            foreach (bool rail in new[] { false, true })
                foreach (int height in new[] { 720, 1080 })
                {
                    AssertFrame(rail, height, false, true, true, true, DialogKind.None);
                    AssertFrame(rail, height, true, false, false, true, DialogKind.None);
                    AssertFrame(rail, height, true, false, true, false, DialogKind.None);
                    AssertFrame(rail, height, true, false, true, true, DialogKind.Option);
                    AssertFrame(rail, height, true, true, false, false, DialogKind.Next);
                    AssertFrame(rail, height, true, true, false, true, DialogKind.Next);
                    AssertFrame(rail, height, true, true, true, true, DialogKind.Option);
                    AssertFrame(rail, height, true, true, true, false, DialogKind.Next);
                }
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr id, IntPtr detail);

        private static void CheckChatBindings()
        {
            var defaults = Hotkeys.Defaults;
            Require(defaults["chatToggle"] == "8", "chat shortcut");
            defaults.Remove("chatToggle");
            var legacy = Store.ParseLibrary(Store.Json.Serialize(new { prefs = new { keys = defaults } }));
            Require(legacy.prefs.keys["chatToggle"] == "8", "add chat shortcut to an older library");
            defaults["mute"] = "D8";
            legacy = Store.ParseLibrary(Store.Json.Serialize(new { prefs = new { keys = defaults } }));
            Require(legacy.prefs.keys["chatToggle"] == "" && legacy.prefs.keys["mute"] == "D8",
                "do not replace an existing custom binding");
            legacy.prefs.keys["mute"] = "Ctrl+M";
            legacy.prefs.Validate();
            Require(legacy.prefs.keys["chatToggle"] == "", "do not restore disabled chat key");

            var chords = new List<Hotkeys.Chord> {
                Hotkeys.Chord.Parse("chatToggle","8"), Hotkeys.Chord.Parse("chatToggle","Ctrl+8"),
                Hotkeys.Chord.Parse("toggle","~"), Hotkeys.Chord.Parse("immersive","0"),
                Hotkeys.Chord.Parse("chatToggle","Pad:LB+RS"), Hotkeys.Chord.Parse("mute","Ctrl+M")
            };
            string encoded = MediaBindings.Encode(chords);
            Require(encoded == "192:48:56,312", "keyboard-only media bindings");
            Require(MediaBindings.ForVersion(encoded,0) == "192" &&
                MediaBindings.ForVersion(encoded,2) == "192:48" && MediaBindings.ForVersion(encoded,3) == encoded,
                "older receiver compatibility");
            var decoded = MediaBindings.Decode(encoded);
            Require(decoded.Count == 4 && decoded[0].Action == "toggle" && decoded[1].Action == "immersive" &&
                decoded[2].Action == "chatToggle" && decoded[3].Modifiers == 1, "decode chat and modifiers");
            Require(MediaBindings.Decode("::56")[0].Action == "chatToggle" &&
                MediaBindings.ForVersion("::56",2) == "", "chat-only keyboard configuration");
            foreach (string bad in new[] { "192::192", "192:48:56:42", "192::5", "1", "192::xyz", "::" })
                Require(MediaBindings.Decode(bad) == null, "invalid media binding " + bad);
        }

        private static void CheckRawKeys()
        {
            var keys = new RawMediaKeys();
            int plain = Hotkeys.Chord.Parse("toggle", "~").Identity;
            int shifted = Hotkeys.Chord.Parse("toggle", "Shift+~").Identity;
            keys.Bind(plain);
            Require(keys.Edge(0x29, 0, 229) == plain, "physical grave under IME");
            Require(keys.Edge(0x29, 0, 192) == 0, "IME repeat");
            Require(keys.Edge(0x29, 1, 192) == 0, "grave break");
            Require(keys.Edge(0x29, 2, 229) == 0 && keys.Edge(0x29, 4, 229) == 0,
                "extended scan codes are not grave");
            keys.Edge(0x2a, 0, 16);
            Require(keys.Edge(0x29, 0, 192) == 0, "explicit non-play shifted binding");
            keys.Edge(0x29, 1, 192);
            keys.Bind(shifted);
            keys.Edge(0x36, 0, 16);
            keys.Edge(0x2a, 1, 16);
            Require(keys.Edge(0x29, 0, 223) == shifted, "right Shift still held");
            keys.Edge(0x36, 1, 16);
            Require(keys.Edge(0x29, 0, 192) == 0, "modifier release while held");
            keys.Edge(0x29, 1, 192);
            Require(keys.Edge(0x29, 0, 192) == plain, "second physical press");
            keys.Reset();
            Require(keys.Edge(0x29, 0, 192) == 0, "removed playback binding");
            var combo = Hotkeys.Chord.Parse("toggle", "Ctrl+Alt+F6");
            keys.Bind(combo.Identity);
            keys.Edge(0x1d, 2, 17);
            keys.Edge(0x38, 0, 18);
            Require(keys.Edge(0x40, 0, combo.Key) == combo.Identity, "custom raw combo");
            keys.Edge(0x40, 1, combo.Key);
            keys.Edge(0x1d, 3, 17);
            Require(keys.Edge(0x40, 0, combo.Key) == 0, "released right Ctrl");
        }

        private static void CheckPresses()
        {
            var presses = new GameMediaKeys.Presses();
            const int key = 192;
            foreach (Channel first in new[] { Channel.Raw, Channel.Hotkey, Channel.Poll })
            {
                presses.Clear();
                Require(presses.Accept(key, first, 50), "first channel " + first);
                foreach (Channel other in new[] { Channel.Raw, Channel.Hotkey, Channel.Poll })
                    if (other != first)
                        Require(!presses.Accept(key, other, 42), "duplicate " + other);
                Require(presses.Accept(key, first, 75), "quick second press");
                Require(presses.Accept(117, Channel.Raw, 76), "independent key");
            }
            presses.Clear();
            Require(presses.Accept(key, Channel.Hotkey, 0) && presses.Accept(key, Channel.Hotkey, 56)
                && !presses.Accept(key, Channel.Raw, 1) && !presses.Accept(key, Channel.Raw, 57),
                "queued system hotkeys before raw packets");
            Require(presses.Accept(key, Channel.Poll, 400), "poll fallback");
            Require(presses.Accept(key, Channel.Raw, Int32.MaxValue - 5)
                && !presses.Accept(key, Channel.Hotkey, Int32.MinValue + 2), "tick wrap");
        }

        // Use a dedicated message-only window and a rarely assigned test chord.
        // Only WM_HOTKEY is sent, to our own window. No keyboard input is injected.
        private static void CheckMediaKeys()
        {
            var key = Hotkeys.Chord.Parse("toggle", "Ctrl+Alt+Shift+F22");
            var chat = Hotkeys.Chord.Parse("chatToggle", "Ctrl+Alt+Shift+F21");
            var bindings = new List<Hotkeys.Chord>
            {
                key, Hotkeys.Chord.Parse("toggle", "X1"), Hotkeys.Chord.Parse("dialog", "-"), chat
            };
            IntPtr target = new IntPtr(42);
            int count = 0, fallback = 0, chats = 0;
            using (var a = new GameMediaKeys(() => target, action => {
                if (action == "chatToggle") chats++; else count++;
            }))
            using (var b = new GameMediaKeys(() => target, action => fallback++))
            {
                a.Sync(target, bindings);
                Require(!a.Owns(bindings[1]) && !a.Owns(bindings[2]), "only playback keys registered");
                if (a.Owns(chat))
                    SendMessage(a.Handle, 0x0312, (IntPtr)chat.Identity, new IntPtr((chat.Key << 16) | 7));
                else a.Poll(chat);
                Require(chats == 1 && count == 0, "chat shortcut independent of playback");
                if (!a.Owns(key))
                {
                    Console.WriteLine("Test hotkey occupied, using polling fallback");
                    a.Poll(key);
                    Require(count == 1, "occupied key fallback");
                    return;
                }
                b.Sync(target, bindings);
                Require(!b.Owns(key), "collision fallback");
                if (key.KeyEdge(true, 7)) b.Poll(key);
                if (key.KeyEdge(true, 7)) b.Poll(key);
                Require(fallback == 1, "fallback edge delivered once");
                IntPtr detail = new IntPtr((key.Key << 16) | 7);
                SendMessage(a.Handle, 0x0312, (IntPtr)key.Identity, detail);
                Require(count == 1, "playback shortcut delivered once");
                target = IntPtr.Zero;
                SendMessage(a.Handle, 0x0312, (IntPtr)key.Identity, detail);
                Require(count == 1 && !a.Owns(key), "stale shortcut after focus change");
                b.Poll(key);
                Require(fallback == 1, "stale poll after focus change");
                b.Sync(target, bindings);
                target = new IntPtr(43);
                b.Sync(target, bindings);
                Require(b.Owns(key), "registration released");
            }
        }

        private static void CheckDialogCadence()
        {
            var marker = new Point(960, 1005);
            var bubble = new Point(1326, 675);
            var next = new DialogCadence(1080);
            long last = -100;
            int clicks = 0;
            for (long now = 0; now < 1000; now += 15)
            {
                if (!next.Due(now) || !next.Observe(now, DialogKind.Next, marker)) continue;
                Require(now - last >= 70, "minimum real time between clicks");
                clicks++;
                last = now;
                next.Sent(now);
            }
            Require(clicks >= 12 && clicks <= 14, "sustained dialogue speed");
            Require(!next.Observe(1500, DialogKind.Next, marker), "no catch-up after a stall");
            Require(!next.Observe(1505, DialogKind.Next, marker), "require separate frames");
            Require(!next.Observe(1800, DialogKind.Next, marker), "discard stale confirmation");
            next.Interrupt(1810);
            Require(!next.Observe(1850, DialogKind.Next, marker), "discard interrupted confirmation");
            Require(!next.Observe(1880, DialogKind.None, Point.Empty), "stop when marker vanishes");
            Require(!next.Observe(1980, DialogKind.Next, marker), "fresh pair after missing marker");
            Require(!next.Observe(2010, DialogKind.Next, bubble), "moving target");
            Require(!next.Observe(2040, DialogKind.Option, bubble), "changed action");
            Require(next.Observe(2070, DialogKind.Option, bubble), "confirmed choice");
            next.Sent(2070);
            Require(!next.Observe(2200, DialogKind.None, Point.Empty), "one missed option frame");
            Require(!next.Observe(2300, DialogKind.Option, bubble) &&
                    !next.Observe(2500, DialogKind.Option, bubble), "recheck after option cooldown");
            var other = new Point(bubble.X, bubble.Y + 70);
            Require(!next.Observe(2700, DialogKind.Option, other) &&
                    next.Observe(2730, DialogKind.Option, other), "allow different confirmed choice");
            next.Sent(2730);
            Require(!next.Observe(2770, DialogKind.Next, marker) &&
                    next.Observe(2800, DialogKind.Next, marker), "resume regular dialogue immediately");
            next.Sent(2800);
            Require(!next.Observe(2840, DialogKind.Option, other) &&
                    !next.Observe(2940, DialogKind.Option, other), "enforce separate option cooldown");
            Require(!next.Observe(3140, DialogKind.Option, other) &&
                    next.Observe(3170, DialogKind.Option, other), "rearm after choice disappears");
        }

        private static void CheckOptionRetries()
        {
            var cadence = new DialogCadence(1080);
            var option = new Point(1326, 675);
            var marker = new Point(960, 1005);
            // The game ignores early F presses. The same option stays on screen.
            int presses = 0;
            long last = -400;
            for (long now = 0; now < 2000; now += 15)
            {
                if (!cadence.Observe(now, DialogKind.Option, option)) continue;
                Require(now - last >= 400, "no rapid F presses");
                presses++;
                last = now;
                cadence.Sent(now);
            }
            Require(presses >= 4 && presses <= 5, "retry a persistent choice without toggling dialogue");

            Require(!cadence.Observe(3000, DialogKind.Option, option), "no queued F after a stall");
            Require(!cadence.Observe(3030, DialogKind.None, Point.Empty), "option vanished before retry");
            Require(!cadence.Observe(3130, DialogKind.Option, option), "require a fresh pair");
            cadence.Interrupt(3140);
            Require(!cadence.Observe(3170, DialogKind.Option, option) &&
                    cadence.Observe(3200, DialogKind.Option, option), "recheck after manual input");
            cadence.Sent(3200);
            Require(!cadence.Observe(3240, DialogKind.Next, marker) &&
                    cadence.Observe(3270, DialogKind.Next, marker), "return to clicks during F cooldown");
            cadence.Sent(3270);
            Require(!cadence.Observe(3550, DialogKind.Option, option) &&
                    !cadence.Observe(3650, DialogKind.Option, option) &&
                    !cadence.Observe(3680, DialogKind.Next, marker) &&
                    cadence.Observe(3710, DialogKind.Next, marker), "cancel retry on return to dialogue");
        }

        private static void CheckNarrationCadence()
        {
            var prompt = new Point(960, 1023);
            var cadence = new DialogCadence(1080);
            const DialogKind narration = DialogKind.Narration;
            Require(!cadence.Observe(0, DialogKind.Next, prompt) &&
                    !cadence.Observe(30, narration, prompt), "regular marker cannot confirm narration");
            cadence.Interrupt(35);
            Require(!cadence.Observe(60, narration, prompt) &&
                    cadence.Observe(90, narration, prompt), "two fresh narration frames after interruption");
            cadence.Sent(90);
            var moved = new Point(prompt.X, prompt.Y + 25);
            Require(!cadence.Observe(130, narration, prompt) &&
                    !cadence.Observe(230, DialogKind.None, Point.Empty) &&
                    !cadence.Observe(500, narration, moved) &&
                    !cadence.Observe(600, narration, moved), "no repeat on flickering or moving narration");
            Require(!cadence.Observe(700, DialogKind.None, Point.Empty) &&
                    !cadence.Observe(800, DialogKind.None, Point.Empty) &&
                    !cadence.Observe(900, narration, prompt) &&
                    cadence.Observe(930, narration, prompt), "rearm when narration disappears");
            cadence.Sent(930);
            Require(!cadence.Observe(970, DialogKind.None, Point.Empty) &&
                    !cadence.Observe(1070, DialogKind.None, Point.Empty) &&
                    !cadence.Observe(1170, narration, prompt) &&
                    !cadence.Observe(1270, narration, prompt), "independent narration cooldown");
            Require(!cadence.Observe(1370, narration, prompt) && cadence.Observe(1400, narration, prompt),
                    "fresh pair after narration cooldown");
            cadence.Sent(1400);
            Require(!cadence.Observe(1440, DialogKind.Next, prompt) &&
                    cadence.Observe(1470, DialogKind.Next, prompt), "regular dialogue after narration");
        }

        // Use synthetic strokes instead of a game screenshot or a specific font.
        private static void CheckNarrationFrame(int height)
        {
            float scale = height / 720f;
            var bounds = new Rectangle(37, 19, height * 16 / 9, height);
            using (var image = new Bitmap(bounds.Right, bounds.Bottom))
            using (var reader = new DialogReader(bounds, false))
            using (var gold = new SolidBrush(Color.FromArgb(255, 199, 0)))
            {
                Point hit;
                using (var g = Graphics.FromImage(image))
                {
                    g.Clear(Color.Black);
                    g.TranslateTransform(bounds.Left, bounds.Top);
                    g.ScaleTransform(scale, scale);
                    // An unrelated overlay at the lower left must not hide the prompt.
                    g.FillRectangle(Brushes.SkyBlue, 8, 500, 320, 210);
                    for (int x = 520; x < 760; x += 9) g.FillRectangle(Brushes.White, x, 336, 4, 22);
                    for (int x = 601; x < 680; x += 6) g.FillRectangle(gold, x, 638, 3, 14);
                }
                Require(reader.Detect(image, true, out hit) == DialogKind.None, "intertitle without marker");
                using (var g = Graphics.FromImage(image))
                {
                    g.TranslateTransform(bounds.Left, bounds.Top);
                    g.ScaleTransform(scale, scale);
                    g.FillPolygon(gold, new[] { new Point(635, 681), new Point(645, 681), new Point(640, 687) });
                }
                foreach (bool options in new[] { false, true })
                {
                    Require(reader.Detect(image, options, out hit) == DialogKind.Narration,
                            "narration independent of option setting at " + height);
                    Require(hit.X == bounds.Left + bounds.Width / 2 &&
                        Math.Abs((hit.Y - bounds.Top) / scale - 682) < 4, "intertitle marker in screen coordinates");
                }
                using (var rail = new DialogReader(bounds, true))
                    Require(rail.Detect(image, true, out hit) == DialogKind.None, "Genshin only");
                foreach (var region in new[] { new Rectangle(490, 300, 300, 120),
                    new Rectangle(580, 630, 120, 32), new Rectangle(490, 510, 300, 80) })
                using (var masked = (Bitmap)image.Clone())
                {
                    using (var g = Graphics.FromImage(masked))
                    {
                        g.TranslateTransform(bounds.Left, bounds.Top);
                        g.ScaleTransform(scale, scale);
                        g.FillRectangle(region.Y == 510 ? Brushes.Gray : Brushes.Black, region);
                    }
                    Require(reader.Detect(masked, true, out hit) == DialogKind.None && hit.IsEmpty,
                        "incomplete or non-black narration scene " + region);
                }
            }
        }

        // Inspect the actual Win32 input packets without injecting any events.
        private static void CheckDialogInput()
        {
            using (var dialog = new AutoDialog())
            {
                int checks = 0;
                dialog.Permitted = option => { checks++; return false; };
                dialog.Enabled = true;
                Require(checks == 1 && !dialog.Enabled, "no dialogue without live permission");
            }
            Require(Marshal.OffsetOf(typeof(DialogInput.Input), "Event").ToInt32() == IntPtr.Size,
                "Win32 INPUT union alignment");
            var events = new List<DialogInput.Input>();
            DialogInput.Sender record = (count, input, size) => {
                Require(size == (IntPtr.Size == 8 ? 40 : 28) && count == input.Length, "Win32 INPUT layout");
                events.AddRange(input);
                return count;
            };
            Require(!DialogInput.Send(DialogKind.None, record) && events.Count == 0, "no dialogue input");
            Require(!DialogInput.UsesMouse(DialogKind.Option) &&
                DialogInput.Send(DialogKind.Option, record) && events.Count == 2 &&
                events[0].Type == 1 && events[1].Type == 1, "one keyboard pair for default option");
            var down = events[0].Event.Keyboard;
            var up = events[1].Event.Keyboard;
            Require(down.Key == 'F' && up.Key == 'F' && down.Scan == up.Scan &&
                down.Flags == (down.Scan == 0 ? 0u : 8u) && up.Flags == (down.Flags | 2), "F down then up");
            foreach (var kind in new[] { DialogKind.Next, DialogKind.Narration })
            {
                events.Clear();
                Require(DialogInput.UsesMouse(kind) && DialogInput.Send(kind, record) && events.Count == 2 &&
                    events[0].Type == 0 && events[1].Type == 0 && events[0].Event.Mouse.Flags == 2 &&
                    events[1].Event.Mouse.Flags == 4, "one left click for " + kind);
            }

            events.Clear();
            Require(!DialogInput.Send(DialogKind.Option, (count, input, size) => {
                events.Add(input[0]);
                return 1;
            }) && events.Count == 2 && events[1].Event.Keyboard.Key == 'F' &&
                events[1].Event.Keyboard.Flags == up.Flags, "release F and stop on partial send");
            int attempts = 0;
            Require(!DialogInput.Send(DialogKind.Option, (count, input, size) => {
                attempts++;
                return 0;
            }) && attempts == 1, "no retry or mouse fallback on rejected key");
        }

        // Synthetic patches only. No game, desktop capture, input hooks or clicks.
        private static void AssertFrame(bool rail, int height, bool caption, bool marker, bool choice,
                                        bool enabled, DialogKind expected)
        {
            float scale = height / 720f;
            using (var image = new Bitmap(height * 16 / 9, height))
            using (var reader = new DialogReader(new Rectangle(Point.Empty, image.Size), rail))
            using (var gold = new SolidBrush(rail ? Color.FromArgb(220, 197, 155) : Color.FromArgb(251, 194, 26)))
            {
                using (var g = Graphics.FromImage(image))
                {
                    g.Clear(Color.FromArgb(53, 57, 63));
                    g.ScaleTransform(scale, scale);
                    if (caption)
                    {
                        int y = rail ? 546 : 558;
                        for (int x = 615; x < 664; x += 8) g.FillRectangle(gold, x, y, 3, 14);
                        for (int x = 550; x < 730; x += 8) g.FillRectangle(Brushes.White, x, y + 38, 4, 15);
                    }
                    if (marker)
                        g.FillPolygon(gold, new[] { new Point(634, 669), new Point(646, 669), new Point(640, 675) });
                    if (choice)
                    {
                        if (rail)
                        {
                            g.FillRectangle(Brushes.White, 873, 447, 16, 6);
                            g.FillPolygon(Brushes.White, new[] { new Point(882, 438), new Point(895, 450), new Point(882, 462) });
                        }
                        else
                        {
                            g.FillEllipse(Brushes.White, 873, 441, 22, 18);
                            for (int x = 876; x < 891; x += 6) g.FillRectangle(Brushes.Black, x, 448, 4, 4);
                        }
                        for (int x = 906; x < 992; x += 8) g.FillRectangle(Brushes.White, x, 443, 4, 14);
                    }
                }
                Point hit;
                var kind = reader.Detect(image, enabled, out hit);
                Require(kind == expected, string.Format("dialog rail={0} height={1} expected {2}, got {3}",
                                                        rail, height, expected, kind));
                if (kind == DialogKind.Option) Require(Math.Abs(hit.X / scale - 884) < 7, "option center");
                if (kind == DialogKind.Next) Require(Math.Abs(hit.Y / scale - 670) < 7, "marker center");
                Require(reader.Detect(image, enabled, out hit) == expected, "reusable capture buffers");
                using (var g = Graphics.FromImage(image)) g.Clear(Color.Black);
                Require(reader.Detect(image, enabled, out hit) == DialogKind.None, "no stale capture");
            }
        }

        private static void Require(bool value, string label)
        {
            if (!value) throw new InvalidOperationException("InputTests: " + label);
        }
    }
}
