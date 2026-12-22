
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace JingDeng.Core
{
    /// 跨趟存档：默认值 + key=value 文本读写（每行一条，不依赖任何 JSON 库）。
    public static class Save
    {
        private const string VersionText = "1";

        /// 全新存档（灯灵名字默认「阿灯」）。
        public static SaveData CreateDefault()
        {
            var save = new SaveData();
            if (save.WickDelivered == null || save.WickDelivered.Length != Tuning.LevelCount)
                save.WickDelivered = new bool[Tuning.LevelCount];
            if (save.Shelf == null) save.Shelf = new List<string>();
            if (save.Keybinds == null) save.Keybinds = new Dictionary<string, string>();
            return save;
        }

        /// SaveData -> key=value 文本。值里的换行、=、反斜杠做转义。
        public static string ToText(SaveData save)
        {
            var s = save ?? CreateDefault();
            var sb = new StringBuilder();
            Line(sb, "version", VersionText);
            Line(sb, "spirit_name", Escape(string.IsNullOrEmpty(s.SpiritName) ? "阿灯" : s.SpiritName));
            Line(sb, "spirit_mood", string.IsNullOrEmpty(s.SpiritMood) ? "calm" : Escape(s.SpiritMood));
            Line(sb, "m1", s.M1 ? "true" : "false");
            Line(sb, "m2", s.M2 ? "true" : "false");
            Line(sb, "m3", s.M3 ? "true" : "false");
            Line(sb, "lamp_lit", s.LampLit ? "true" : "false");

            var shelf = s.Shelf ?? new List<string>();
            var shelfIds = new List<string>();
            for (var i = 0; i < shelf.Count; i++)
            {
                if (!string.IsNullOrEmpty(shelf[i])) shelfIds.Add(shelf[i]);
            }
            Line(sb, "shelf", Escape(string.Join(",", shelfIds)));

            var wick = s.WickDelivered ?? new bool[Tuning.LevelCount];
            var wickParts = new List<string>();
            for (var i = 0; i < Tuning.LevelCount; i++)
            {
                wickParts.Add(i < wick.Length && wick[i] ? "true" : "false");
            }
            Line(sb, "wick_delivered", string.Join(",", wickParts));

            Line(sb, "box", s.Box != null ? Escape(s.Box.Id) : "");
            Line(sb, "spirit_freq", string.IsNullOrEmpty(s.SpiritFreq) ? "normal" : Escape(s.SpiritFreq));
            Line(sb, "tutorial", s.TutorialOn ? "true" : "false");
            Line(sb, "trips", s.Trips.ToString(CultureInfo.InvariantCulture));
            Line(sb, "failures", s.Failures.ToString(CultureInfo.InvariantCulture));
            Line(sb, "last_fail_reason", s.LastFailReason != null ? Escape(s.LastFailReason) : "");

            if (s.Keybinds != null)
            {
                var keys = new List<string>(s.Keybinds.Keys);
                keys.Sort(StringComparer.Ordinal);
                for (var i = 0; i < keys.Count; i++)
                {
                    var action = keys[i];
                    if (string.IsNullOrEmpty(action)) continue;
                    Line(sb, "keybind." + Escape(action), Escape(s.Keybinds[action] ?? ""));
                }
            }
            return sb.ToString();
        }

        /// key=value 文本 -> SaveData；坏数据一律返回 CreateDefault()。
        public static SaveData FromText(string text)
        {
            if (string.IsNullOrEmpty(text)) return CreateDefault();
            var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            var map = new Dictionary<string, string>();
            var version = "";
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                if (i == 0 && line.Length > 0 && line[0] == '\uFEFF') line = line.Substring(1);
                if (line.Length == 0) continue;
                var eq = FindSeparator(line);
                if (eq < 0) continue;
                var key = line.Substring(0, eq).Trim();
                if (key.Length == 0) continue;
                var value = Unescape(line.Substring(eq + 1));
                if (key == "version") version = value.Trim();
                map[key] = value;
            }
            if (version != VersionText) return CreateDefault();

            var save = CreateDefault();

            if (map.TryGetValue("spirit_name", out var spiritName) && !string.IsNullOrEmpty(spiritName))
                save.SpiritName = spiritName;

            if (map.TryGetValue("spirit_mood", out var mood) && (mood == "calm" || mood == "wary" || mood == "glad"))
                save.SpiritMood = mood;

            save.M1 = ParseBool(map, "m1", false);
            save.M2 = ParseBool(map, "m2", false);
            save.M3 = ParseBool(map, "m3", false);
            save.LampLit = ParseBool(map, "lamp_lit", false);

            if (map.TryGetValue("shelf", out var shelfText) && !string.IsNullOrEmpty(shelfText))
            {
                var ids = shelfText.Split(',');
                save.Shelf = new List<string>();
                for (var i = 0; i < ids.Length; i++)
                {
                    var id = ids[i];
                    if (!string.IsNullOrEmpty(id) && ItemCatalog.All.ContainsKey(id) && !save.Shelf.Contains(id))
                        save.Shelf.Add(id);
                }
            }

            if (map.TryGetValue("wick_delivered", out var wickText))
            {
                var parts = wickText.Split(',');
                if (parts.Length == Tuning.LevelCount)
                {
                    for (var i = 0; i < Tuning.LevelCount; i++)
                    {
                        save.WickDelivered[i] = parts[i].Trim() == "true" || parts[i].Trim() == "1";
                    }
                }
            }

            if (map.TryGetValue("box", out var boxId) && !string.IsNullOrEmpty(boxId))
            {
                save.Box = ItemCatalog.All.ContainsKey(boxId) ? ItemCatalog.Make(boxId) : null;
            }

            if (map.TryGetValue("spirit_freq", out var freq) && (freq == "quiet" || freq == "normal" || freq == "chatty"))
                save.SpiritFreq = freq;

            save.TutorialOn = ParseBool(map, "tutorial", true);

            if (map.TryGetValue("trips", out var tripsText) &&
                int.TryParse(tripsText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var trips) && trips >= 0)
                save.Trips = trips;

            if (map.TryGetValue("failures", out var failuresText) &&
                int.TryParse(failuresText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var failures) && failures >= 0)
                save.Failures = failures;

            if (map.TryGetValue("last_fail_reason", out var lastReason))
                save.LastFailReason = string.IsNullOrEmpty(lastReason) ? null : lastReason;

            save.Keybinds = new Dictionary<string, string>();
            foreach (var pair in map)
            {
                if (!pair.Key.StartsWith("keybind.", StringComparison.Ordinal)) continue;
                var action = Unescape(pair.Key.Substring("keybind.".Length));
                if (action.Length == 0) continue;
                save.Keybinds[action] = pair.Value;
            }
            return save;
        }

        /// 找到行里第一个未转义的 '='（键里的 '=' 写成 "\="）。
        private static int FindSeparator(string line)
        {
            for (var i = 0; i < line.Length; i++)
            {
                var ch = line[i];
                if (ch == '\\') { i++; continue; }
                if (ch == '=') return i;
            }
            return -1;
        }

        private static bool ParseBool(Dictionary<string, string> map, string key, bool fallback)
        {
            if (!map.TryGetValue(key, out var raw)) return fallback;
            if (raw == "true" || raw == "1") return true;
            if (raw == "false" || raw == "0") return false;
            return fallback;
        }

        private static void Line(StringBuilder sb, string key, string value)
        {
            sb.Append(key).Append('=').Append(value).Append('\n');
        }

        private static string Escape(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            return value.Replace("\\", "\\\\").Replace("\n", "\\n").Replace("\r", "\\r").Replace("=", "\\=");
        }

        private static string Unescape(string value)
        {
            if (string.IsNullOrEmpty(value) || value.IndexOf('\\') < 0) return value ?? "";
            var sb = new StringBuilder(value.Length);
            for (var i = 0; i < value.Length; i++)
            {
                var ch = value[i];
                if (ch == '\\' && i + 1 < value.Length)
                {
                    var next = value[i + 1];
                    if (next == 'n') { sb.Append('\n'); i++; }
                    else if (next == 'r') { sb.Append('\r'); i++; }
                    else if (next == '=') { sb.Append('='); i++; }
                    else if (next == '\\') { sb.Append('\\'); i++; }
                    else { sb.Append(next); i++; }
                }
                else
                {
                    sb.Append(ch);
                }
            }
            return sb.ToString();
        }
    }
}
