using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;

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
                }
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr id, IntPtr detail);

        // Use a dedicated message-only window and a rarely assigned test chord.
        // Only WM_HOTKEY is sent, to our own window. No keyboard input is injected.
        private static void CheckMediaKeys()
        {
            var key = Hotkeys.Chord.Parse("toggle", "Ctrl+Alt+Shift+F22");
            var bindings = new List<Hotkeys.Chord>
            {
                key, Hotkeys.Chord.Parse("toggle", "X1"), Hotkeys.Chord.Parse("dialog", "-")
            };
            IntPtr target = new IntPtr(42);
            int count = 0;
            using (var a = new GameMediaKeys(() => target, () => count++))
            using (var b = new GameMediaKeys(() => target, () => count++))
            {
                a.Sync(target, bindings);
                Require(!a.Owns(bindings[1]) && !a.Owns(bindings[2]), "only playback keys registered");
                if (!a.Owns(key))
                {
                    Console.WriteLine("Test hotkey occupied, using polling fallback");
                    Require(key.KeyEdge(true, 7) && !key.KeyEdge(true, 7), "fallback edge");
                    return;
                }
                b.Sync(target, bindings);
                Require(!b.Owns(key), "collision fallback");
                IntPtr detail = new IntPtr((key.Key << 16) | 7);
                SendMessage(a.Handle, 0x0312, (IntPtr)key.Identity, detail);
                Require(count == 1, "playback shortcut delivered once");
                target = IntPtr.Zero;
                SendMessage(a.Handle, 0x0312, (IntPtr)key.Identity, detail);
                Require(count == 1 && !a.Owns(key), "stale shortcut after focus change");
                b.Sync(target, bindings);
                target = new IntPtr(43);
                b.Sync(target, bindings);
                Require(b.Owns(key), "registration released");
            }
        }

        // Synthetic patches only. No game, desktop capture, input hooks or clicks.
        private static void AssertFrame(bool rail, int height, bool caption, bool marker, bool choice,
                                        bool enabled, DialogKind expected)
        {
            float scale = height / 720f;
            using (var image = new Bitmap(height * 16 / 9, height))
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
                var kind = new DialogReader(new Rectangle(Point.Empty, image.Size), rail).Detect(image, enabled, out hit);
                Require(kind == expected, string.Format("dialog rail={0} height={1} expected {2}, got {3}",
                                                        rail, height, expected, kind));
                if (kind == DialogKind.Option) Require(Math.Abs(hit.X / scale - 884) < 7, "option center");
                if (kind == DialogKind.Next) Require(Math.Abs(hit.Y / scale - 670) < 7, "marker center");
            }
        }

        private static void Require(bool value, string label)
        {
            if (!value) throw new InvalidOperationException("InputTests: " + label);
        }
    }
}
