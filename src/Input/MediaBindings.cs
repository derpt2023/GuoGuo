using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Forms;

namespace GuoGuo
{
    // Shared by the launcher and the optional elevated game receiver.
    // A colon separates actions; a comma separates chords for one action.
    // Append actions only: each receiver supports a prefix of this list.
    internal static class MediaBindings
    {
        internal static readonly string[] Names = {
            "toggle", "immersive", "chatToggle", "back", "forward", "speed", "visibility", "mute",
            "dialog", "stop"
        };
        internal const int FullVersion = 10;
        const int MaxGroup = 512;

        internal static string EventName(string action)
        {
            // The existing "stop" event shuts down the receiver itself.
            return action == "stop" ? "emergency" : action;
        }

        internal static bool Handles(string action, int version = Int32.MaxValue)
        {
            int group = Array.IndexOf(Names, action);
            return group >= 0 && group < version;
        }

        private static bool Valid(Hotkeys.Chord chord)
        {
            if (chord.Pad != 0)
            {
                // XInput buttons (bits 10 and 11 reserved) plus LT and RT.
                const int buttons = 0x3f3ff;
                return chord.Key == 0 && chord.Modifiers == 0 && (chord.Pad & ~buttons) == 0 &&
                    (chord.Pad & 3) != 3 && (chord.Pad & 12) != 12;
            }
            if (chord.Key < 5 || chord.Key > 254 || (chord.Modifiers & ~7) != 0) return false;
            var parsed = Hotkeys.Chord.Parse(chord.Action, ((Keys)chord.Key).ToString());
            return parsed != null && parsed.Key == chord.Key;
        }

        internal static string Encode(List<Hotkeys.Chord> bindings, int version = FullVersion)
        {
            var groups = new string[Math.Min(Names.Length, Math.Max(1, version))];
            var seen = new HashSet<int>();
            foreach (var chord in bindings)
            {
                if (chord == null || !Valid(chord) || !seen.Add(chord.Identity)) return "";
                int group = Array.IndexOf(Names, chord.Action);
                if (group < 0) return "";
                if (group >= groups.Length || (version < FullVersion && chord.Key <= 6)) continue;
                if (groups[group] != null) groups[group] += ",";
                groups[group] += chord.Identity.ToString(CultureInfo.InvariantCulture);
                if (groups[group].Length > MaxGroup) return "";
            }
            return String.Join(":", groups).TrimEnd(':');
        }

        internal static string ForVersion(string text, int version)
        {
            var bindings = Decode(text);
            return bindings == null ? "" : Encode(bindings, version);
        }

        internal static List<Hotkeys.Chord> Decode(string text)
        {
            if (String.IsNullOrEmpty(text) || text.Length > (MaxGroup+1)*Names.Length-1) return null;
            var groups = text.Split(':');
            if (groups.Length > Names.Length) return null;
            var bindings = new List<Hotkeys.Chord>();
            var seen = new HashSet<int>();
            for (int group=0; group<groups.Length; group++)
            {
                if (groups[group].Length > MaxGroup) return null;
                if (groups[group].Length == 0) continue;
                foreach (string part in groups[group].Split(','))
                {
                    int id;
                    if (!Int32.TryParse(part, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out id) ||
                        id == Int32.MinValue || part != id.ToString(CultureInfo.InvariantCulture) || !seen.Add(id)) return null;
                    var chord = new Hotkeys.Chord { Action = Names[group] };
                    if (id < 0) chord.Pad = -id;
                    else { chord.Key = id & 255; chord.Modifiers = id >> 8; }
                    if (!Valid(chord)) return null;
                    bindings.Add(chord);
                }
            }
            return bindings.Count == 0 ? null : bindings;
        }
    }
}
