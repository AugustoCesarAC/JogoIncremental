using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace JogoIncremental
{
    /// <summary>
    /// Tabela imutável de localização carregada de CSV RFC-4180 (<c>key,pt-BR,en,es</c>).
    /// </summary>
    public sealed class LocalizationTable
    {
        readonly List<string> _languages;
        readonly Dictionary<string, Dictionary<string, string>> _byLanguage;

        LocalizationTable(List<string> languages, Dictionary<string, Dictionary<string, string>> byLanguage)
        {
            _languages = languages;
            _byLanguage = byLanguage;
        }

        public IReadOnlyList<string> Languages => _languages;

        public int KeyCount
        {
            get
            {
                if (_languages.Count == 0)
                    return 0;
                return _byLanguage.TryGetValue(_languages[0], out Dictionary<string, string> map) ? map.Count : 0;
            }
        }

        public bool TryGet(string language, string key, out string value)
        {
            value = null;
            if (string.IsNullOrEmpty(language) || string.IsNullOrEmpty(key))
                return false;
            return _byLanguage.TryGetValue(language, out Dictionary<string, string> map)
                   && map.TryGetValue(key, out value)
                   && !string.IsNullOrEmpty(value);
        }

        public static LocalizationTable Parse(string csvText)
        {
            var languages = new List<string>();
            var byLang = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
            if (string.IsNullOrWhiteSpace(csvText))
                return new LocalizationTable(languages, byLang);

            string clean = csvText[0] == '\uFEFF' ? csvText.Substring(1) : csvText;
            List<List<string>> rows = ParseCsvRows(clean);
            if (rows.Count == 0 || rows[0].Count < 2)
                return new LocalizationTable(languages, byLang);

            List<string> header = rows[0];
            for (int col = 1; col < header.Count; col++)
            {
                string lang = (header[col] ?? string.Empty).Trim();
                if (lang.Length == 0)
                    continue;
                languages.Add(lang);
                if (!byLang.ContainsKey(lang))
                    byLang[lang] = new Dictionary<string, string>(StringComparer.Ordinal);
            }

            for (int r = 1; r < rows.Count; r++)
            {
                List<string> row = rows[r];
                if (row.Count == 0)
                    continue;
                string key = (row[0] ?? string.Empty).Trim();
                if (key.Length == 0 || key.StartsWith("#", StringComparison.Ordinal))
                    continue;

                for (int i = 0; i < languages.Count; i++)
                {
                    int col = i + 1;
                    string cell = col < row.Count ? (row[col] ?? string.Empty) : string.Empty;
                    byLang[languages[i]][key] = cell;
                }
            }

            return new LocalizationTable(languages, byLang);
        }

        static List<List<string>> ParseCsvRows(string text)
        {
            var rows = new List<List<string>>();
            var currentRow = new List<string>();
            var cell = new StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"')
                        {
                            cell.Append('"');
                            i++;
                        }
                        else
                        {
                            inQuotes = false;
                        }
                    }
                    else
                    {
                        cell.Append(c);
                    }
                    continue;
                }

                if (c == '"')
                {
                    inQuotes = true;
                }
                else if (c == ',')
                {
                    currentRow.Add(cell.ToString());
                    cell.Clear();
                }
                else if (c == '\r')
                {
                    continue;
                }
                else if (c == '\n')
                {
                    currentRow.Add(cell.ToString());
                    cell.Clear();
                    if (currentRow.Count > 1 || (currentRow.Count == 1 && currentRow[0].Length > 0))
                        rows.Add(currentRow);
                    currentRow = new List<string>();
                }
                else
                {
                    cell.Append(c);
                }
            }

            if (cell.Length > 0 || currentRow.Count > 0)
            {
                currentRow.Add(cell.ToString());
                if (currentRow.Count > 1 || (currentRow.Count == 1 && currentRow[0].Length > 0))
                    rows.Add(currentRow);
            }

            return rows;
        }
    }

    /// <summary>
    /// Consulta central de localização lendo <c>Resources/Localization/strings.csv</c> (<c>key,pt-BR,en,es</c>).
    /// Zero texto visível ao jogador fica hardcoded em C# ou UXML; chaves ausentes retornam <c>#chave</c>.
    /// </summary>
    public static class Loc
    {
        public const string Portuguese = "pt-BR";
        public const string English = "en";
        public const string Spanish = "es";
        public const string SimplifiedChinese = "zh-Hans";
        public const string ResourcePath = "Localization/strings";
        const string LanguagePref = "JogoIncremental.Language";

        static LocalizationTable _table;
        static string _language;
        static CultureInfo _culture;
        static readonly HashSet<string> WarnedMissing = new HashSet<string>(StringComparer.Ordinal);

        public static event Action LanguageChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _table = null;
            _language = null;
            _culture = null;
            WarnedMissing.Clear();
            LanguageChanged = null;
        }

        public static LocalizationTable Table
        {
            get
            {
                if (_table == null)
                {
                    TextAsset asset = Resources.Load<TextAsset>(ResourcePath);
                    _table = LocalizationTable.Parse(asset != null ? asset.text : string.Empty);
                }
                return _table;
            }
        }

        public static IReadOnlyList<string> Languages => Table.Languages;

        public static string Language
        {
            get
            {
                if (_language == null)
                    ApplyLanguage(PlayerPrefs.GetString(LanguagePref, DefaultLanguage()), save: false);
                return _language;
            }
        }

        public static CultureInfo Culture
        {
            get
            {
                _ = Language;
                return _culture ?? CultureInfo.InvariantCulture;
            }
        }

        public static void ReloadTable(string overrideCsvText = null)
        {
            if (overrideCsvText != null)
            {
                _table = LocalizationTable.Parse(overrideCsvText);
            }
            else
            {
                TextAsset asset = Resources.Load<TextAsset>(ResourcePath);
                _table = LocalizationTable.Parse(asset != null ? asset.text : string.Empty);
            }
            WarnedMissing.Clear();
            ApplyLanguage(_language ?? PlayerPrefs.GetString(LanguagePref, DefaultLanguage()), save: false);
            LanguageChanged?.Invoke();
        }

        public static void SetLanguage(string language)
        {
            if (string.Equals(language, _language, StringComparison.Ordinal))
                return;
            ApplyLanguage(language, save: true);
            LanguageChanged?.Invoke();
        }

        public static string Get(string key)
        {
            if (string.IsNullOrEmpty(key))
                return string.Empty;

            if (Table.TryGet(Language, key, out string text)
                || (Language != English && Language != Portuguese && Table.TryGet(English, key, out text))
                || Table.TryGet(Portuguese, key, out text))
            {
                return text;
            }

            if (WarnedMissing.Add(key))
                Debug.LogWarning($"[Loc] Chave sem tradução: '{key}' ({Language}).");
            return "#" + key;
        }

        public static string Format(string key, params object[] args)
        {
            string pattern = Get(key);
            if (args == null || args.Length == 0)
                return pattern;
            try
            {
                return string.Format(Culture, pattern, args);
            }
            catch (FormatException)
            {
                return pattern;
            }
        }

        public static string Money(long dollars) => "$" + dollars.ToString("N0", Culture);

        public static string Money(int dollars) => "$" + dollars.ToString("N0", Culture);

        public static string LanguageFor(SystemLanguage systemLanguage) => systemLanguage switch
        {
            SystemLanguage.Portuguese => Portuguese,
            SystemLanguage.Spanish => Spanish,
            SystemLanguage.Chinese => SimplifiedChinese,
            SystemLanguage.ChineseSimplified => SimplifiedChinese,
            SystemLanguage.ChineseTraditional => SimplifiedChinese,
            _ => Portuguese,
        };

        static string DefaultLanguage() => LanguageFor(Application.systemLanguage);

        static bool HasLanguage(string language)
        {
            if (string.IsNullOrEmpty(language))
                return false;
            IReadOnlyList<string> langs = Table.Languages;
            for (int i = 0; i < langs.Count; i++)
            {
                if (string.Equals(langs[i], language, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        static string CanonicalLanguage(string language)
        {
            if (string.IsNullOrWhiteSpace(language))
                return Portuguese;
            string t = language.Trim();
            if (t.StartsWith("pt", StringComparison.OrdinalIgnoreCase)) return Portuguese;
            if (t.StartsWith("es", StringComparison.OrdinalIgnoreCase)) return Spanish;
            if (t.StartsWith("en", StringComparison.OrdinalIgnoreCase)) return English;
            if (t.StartsWith("zh", StringComparison.OrdinalIgnoreCase)) return SimplifiedChinese;
            return t;
        }

        static void ApplyLanguage(string language, bool save)
        {
            string canonical = CanonicalLanguage(language);
            if (HasLanguage(canonical))
                _language = canonical;
            else if (HasLanguage(Portuguese))
                _language = Portuguese;
            else if (HasLanguage(English))
                _language = English;
            else
                _language = canonical;

            try
            {
                _culture = CultureInfo.GetCultureInfo(_language);
            }
            catch (CultureNotFoundException)
            {
                _culture = CultureInfo.InvariantCulture;
            }

            if (save)
            {
                PlayerPrefs.SetString(LanguagePref, _language);
                PlayerPrefs.Save();
            }
        }
    }
}
