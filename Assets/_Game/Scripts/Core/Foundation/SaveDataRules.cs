using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace JogoIncremental.Core
{
    public sealed class SaveGameData
    {
        public int Version { get; set; } = SaveDataRules.CurrentVersion;
        public string ProfileId { get; set; } = "default";
        public long MoneyDollars { get; set; } = 150;
        public long LifetimeNetWorthDollars { get; set; } = 150;
        public int PrestigeCount { get; set; } = 0;
        public int AlchemySeals { get; set; } = 0;
        public string ActiveRoomId { get; set; } = "porao_inicial";
        public List<string> UnlockedTalentIds { get; set; } = new List<string>();
        public List<string> DiscoveredRecipeIds { get; set; } = new List<string> { "erva_artesanal_v1" };
    }

    public readonly struct SaveUpgradeReport
    {
        public readonly int OriginalVersion;
        public readonly int FinalVersion;
        public readonly bool WasMigrated;

        public SaveUpgradeReport(int originalVersion, int finalVersion, bool wasMigrated)
        {
            OriginalVersion = originalVersion;
            FinalVersion = finalVersion;
            WasMigrated = wasMigrated;
        }
    }

    /// <summary>
    /// Persistência versionada determinística em C# puro (zero UnityEngine), pronta para rodar em testes offline.
    /// </summary>
    public static class SaveDataRules
    {
        public const int CurrentVersion = 1;

        public static SaveGameData CreateDefault(string profileId = "default")
        {
            return new SaveGameData
            {
                Version = CurrentVersion,
                ProfileId = string.IsNullOrWhiteSpace(profileId) ? "default" : profileId.Trim(),
                MoneyDollars = 150,
                LifetimeNetWorthDollars = 150,
                PrestigeCount = 0,
                AlchemySeals = 0,
                ActiveRoomId = "porao_inicial",
                UnlockedTalentIds = new List<string>(),
                DiscoveredRecipeIds = new List<string> { "erva_artesanal_v1" },
            };
        }

        public static SaveGameData Upgrade(SaveGameData data)
        {
            if (data == null)
                return CreateDefault();

            if (data.Version < 1)
                data.Version = 1;
            if (string.IsNullOrWhiteSpace(data.ProfileId))
                data.ProfileId = "default";
            if (string.IsNullOrWhiteSpace(data.ActiveRoomId))
                data.ActiveRoomId = "porao_inicial";
            if (data.UnlockedTalentIds == null)
                data.UnlockedTalentIds = new List<string>();
            if (data.DiscoveredRecipeIds == null || data.DiscoveredRecipeIds.Count == 0)
                data.DiscoveredRecipeIds = new List<string> { "erva_artesanal_v1" };
            if (data.MoneyDollars < 0)
                data.MoneyDollars = 0;
            if (data.LifetimeNetWorthDollars < data.MoneyDollars)
                data.LifetimeNetWorthDollars = data.MoneyDollars;

            data.Version = CurrentVersion;
            return data;
        }

        public static string SerializeJson(SaveGameData data)
        {
            SaveGameData clean = Upgrade(data);
            var sb = new StringBuilder(512);
            sb.Append("{\n");
            sb.AppendFormat(CultureInfo.InvariantCulture, "  \"version\": {0},\n", clean.Version);
            sb.AppendFormat("  \"profileId\": \"{0}\",\n", EscapeJson(clean.ProfileId));
            sb.AppendFormat(CultureInfo.InvariantCulture, "  \"moneyDollars\": {0},\n", clean.MoneyDollars);
            sb.AppendFormat(CultureInfo.InvariantCulture, "  \"lifetimeNetWorthDollars\": {0},\n", clean.LifetimeNetWorthDollars);
            sb.AppendFormat(CultureInfo.InvariantCulture, "  \"prestigeCount\": {0},\n", clean.PrestigeCount);
            sb.AppendFormat(CultureInfo.InvariantCulture, "  \"alchemySeals\": {0},\n", clean.AlchemySeals);
            sb.AppendFormat("  \"activeRoomId\": \"{0}\",\n", EscapeJson(clean.ActiveRoomId));
            sb.AppendFormat("  \"unlockedTalentIds\": [{0}],\n", JoinStringArray(clean.UnlockedTalentIds));
            sb.AppendFormat("  \"discoveredRecipeIds\": [{0}]\n", JoinStringArray(clean.DiscoveredRecipeIds));
            sb.Append("}\n");
            return sb.ToString();
        }

        public static SaveGameData DeserializeJson(string json, out SaveUpgradeReport report)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                report = new SaveUpgradeReport(CurrentVersion, CurrentVersion, false);
                return CreateDefault();
            }

            var data = new SaveGameData
            {
                Version = ReadInt(json, "version", 1),
                ProfileId = ReadString(json, "profileId", "default"),
                MoneyDollars = ReadLong(json, "moneyDollars", 150),
                LifetimeNetWorthDollars = ReadLong(json, "lifetimeNetWorthDollars", 150),
                PrestigeCount = ReadInt(json, "prestigeCount", 0),
                AlchemySeals = ReadInt(json, "alchemySeals", 0),
                ActiveRoomId = ReadString(json, "activeRoomId", "porao_inicial"),
                UnlockedTalentIds = ReadStringList(json, "unlockedTalentIds"),
                DiscoveredRecipeIds = ReadStringList(json, "discoveredRecipeIds"),
            };

            int origVersion = data.Version;
            data = Upgrade(data);
            report = new SaveUpgradeReport(origVersion, data.Version, origVersion != data.Version);
            return data;
        }

        static string EscapeJson(string s)
        {
            if (string.IsNullOrEmpty(s))
                return string.Empty;
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "");
        }

        static string JoinStringArray(IReadOnlyList<string> items)
        {
            if (items == null || items.Count == 0)
                return string.Empty;
            var sb = new StringBuilder();
            for (int i = 0; i < items.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append('"').Append(EscapeJson(items[i])).Append('"');
            }
            return sb.ToString();
        }

        static string ReadString(string json, string key, string fallback)
        {
            string pattern = "\"" + key + "\"";
            int idx = json.IndexOf(pattern, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) return fallback;
            int colon = json.IndexOf(':', idx + pattern.Length);
            if (colon < 0) return fallback;
            int q1 = json.IndexOf('"', colon + 1);
            if (q1 < 0) return fallback;
            int q2 = json.IndexOf('"', q1 + 1);
            if (q2 < 0) return fallback;
            return json.Substring(q1 + 1, q2 - q1 - 1);
        }

        static long ReadLong(string json, string key, long fallback)
        {
            string pattern = "\"" + key + "\"";
            int idx = json.IndexOf(pattern, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) return fallback;
            int colon = json.IndexOf(':', idx + pattern.Length);
            if (colon < 0) return fallback;
            int start = colon + 1;
            while (start < json.Length && char.IsWhiteSpace(json[start])) start++;
            int end = start;
            if (end < json.Length && json[end] == '-') end++;
            while (end < json.Length && char.IsDigit(json[end])) end++;
            if (end <= start) return fallback;
            return long.TryParse(json.Substring(start, end - start), NumberStyles.Integer, CultureInfo.InvariantCulture, out long v) ? v : fallback;
        }

        static int ReadInt(string json, string key, int fallback) =>
            (int)ReadLong(json, key, fallback);

        static List<string> ReadStringList(string json, string key)
        {
            var list = new List<string>();
            string pattern = "\"" + key + "\"";
            int idx = json.IndexOf(pattern, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) return list;
            int open = json.IndexOf('[', idx + pattern.Length);
            if (open < 0) return list;
            int close = json.IndexOf(']', open + 1);
            if (close < 0) return list;

            int pos = open + 1;
            while (pos < close)
            {
                int q1 = json.IndexOf('"', pos);
                if (q1 < 0 || q1 >= close) break;
                int q2 = json.IndexOf('"', q1 + 1);
                if (q2 < 0 || q2 >= close) break;
                list.Add(json.Substring(q1 + 1, q2 - q1 - 1));
                pos = q2 + 1;
            }
            return list;
        }
    }
}
