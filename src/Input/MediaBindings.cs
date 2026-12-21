using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Forms;

namespace GuoGuo
{
    // Shared by the launcher and the optional elevated keyboard receiver.
    // A colon separates actions; a comma separates chords for one action.
    // Append actions only: old receivers understand the first one or two.
    internal static class MediaBindings
    {
        static readonly string[] Names = { "toggle", "immersive", "chatToggle" };
        const int MaxGroup = 512;

        internal static bool Handles(string action, int version = Int32.MaxValue)
        {
            int group = Array.IndexOf(Names, action);
            return group >= 0 && group < version;
        }

        internal static string Encode(List<Hotkeys.Chord> bindings)
        {
            var groups = new string[Names.Length];
            for (int i=0; i<groups.Length; i++)
                groups[i] = String.Join(",", bindings.FindAll(c => c.Action == Names[i] && c.Key > 6)
                    .ConvertAll(c => c.Identity.ToString(CultureInfo.InvariantCulture)));
            return String.Join(":", groups).TrimEnd(':');
        }

        internal static string ForVersion(string text, int version)
        {
            string[] groups = text.Split(':');
            return String.Join(":", groups, 0, Math.Min(groups.Length, Math.Max(1,version))).TrimEnd(':');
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
                    if (!Int32.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out id) ||
                        id < 0 || id > 0x7ff || !seen.Add(id)) return null;
                    int key = id & 255;
                    if (key <= 6) return null;
                    var chord = Hotkeys.Chord.Parse(Names[group], ((Keys)key).ToString());
                    if (chord == null || chord.Key != key) return null;
                    chord.Modifiers = id >> 8;
                    bindings.Add(chord);
                }
            }
            return bindings.Count == 0 ? null : bindings;
        }
    }
}
