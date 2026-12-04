using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace JogoIncremental.Core
{
    /// <summary>
    /// Validador universal RFC-4180 estrito para tabelas <c>strings.csv</c> (<c>Game.Core</c>, zero UnityEngine).
    /// Impede que vírgulas fora de aspas desloquem colunas silenciosamente (<c>row.Count != expectedColumns</c>),
    /// valida paridade de placeholders <c>{0}</c> entre todos os idiomas, chaves duplicadas, células vazias e vazamentos <c>#chave</c>.
    /// </summary>
    public static class LocalizationCsvValidatorRules
    {
        private static readonly Regex PlaceholderRegex = new Regex(@"\{(\d+)(?::[^}]*)?\}", RegexOptions.Compiled);

        public sealed class ValidationReport
        {
            public int TotalRows { get; set; }
            public int ExpectedColumnCount { get; set; }
            public List<string> Errors { get; } = new List<string>();
            public bool IsValid => Errors.Count == 0;
        }

        public static List<List<string>> ParseRfc4180Rows(string csvText, out bool hasUnclosedQuote)
        {
            hasUnclosedQuote = false;
            var rows = new List<List<string>>();
            if (string.IsNullOrEmpty(csvText))
                return rows;

            var row = new List<string>();
            var field = new StringBuilder();
            bool inQuotes = false;
            bool fieldStarted = false;

            int startIdx = (csvText.Length > 0 && csvText[0] == '\uFEFF') ? 1 : 0;

            for (int i = startIdx; i < csvText.Length; i++)
            {
                char c = csvText[i];
                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < csvText.Length && csvText[i + 1] == '"')
                        {
                            field.Append('"');
                            i++;
                        }
                        else
                        {
                            inQuotes = false;
                        }
                    }
                    else
                    {
                        field.Append(c);
                    }
                    continue;
                }

                switch (c)
                {
                    case '"' when !fieldStarted:
                        inQuotes = true;
                        fieldStarted = true;
                        break;
                    case ',':
                        row.Add(field.ToString());
                        field.Clear();
                        fieldStarted = false;
                        break;
                    case '\r':
                        break;
                    case '\n':
                        row.Add(field.ToString());
                        field.Clear();
                        fieldStarted = false;
                        if (row.Count > 1 || (row.Count == 1 && !string.IsNullOrWhiteSpace(row[0])))
                            rows.Add(row);
                        row = new List<string>();
                        break;
                    default:
                        field.Append(c);
                        fieldStarted = true;
                        break;
                }
            }

            if (inQuotes)
                hasUnclosedQuote = true;

            if (field.Length > 0 || row.Count > 0)
            {
                row.Add(field.ToString());
                if (row.Count > 1 || (row.Count == 1 && !string.IsNullOrWhiteSpace(row[0])))
                    rows.Add(row);
            }

            return rows;
        }

        public static ValidationReport ValidateCsvText(
            string csvText,
            IReadOnlyList<string> expectedLanguages)
        {
            var report = new ValidationReport();
            if (expectedLanguages == null || expectedLanguages.Count == 0)
            {
                report.Errors.Add("Lista de idiomas esperados vazia.");
                return report;
            }

            int expectedCols = 1 + expectedLanguages.Count;
            report.ExpectedColumnCount = expectedCols;

            if (!string.IsNullOrEmpty(csvText) && csvText[0] == '\uFEFF')
                report.Errors.Add("Arquivo CSV contem BOM UTF-8 (deve ser UTF-8 sem BOM).");

            List<List<string>> rows = ParseRfc4180Rows(csvText, out bool unclosedQuote);
            report.TotalRows = rows.Count;

            if (unclosedQuote)
                report.Errors.Add("Aspas duplas abertas sem fechamento no final do CSV.");

            if (rows.Count < 2)
            {
                report.Errors.Add("CSV deve conter cabecalho + pelo menos 1 linha de traducao.");
                return report;
            }

            List<string> header = rows[0];
            if (header.Count != expectedCols)
            {
                report.Errors.Add($"Cabecalho tem {header.Count} colunas; esperado exatamente {expectedCols}.");
                return report;
            }

            if (!string.Equals(header[0].Trim(), "key", StringComparison.Ordinal))
                report.Errors.Add($"Primeira coluna do cabecalho deve ser 'key' (encontrado '{header[0]}').");

            for (int langIdx = 0; langIdx < expectedLanguages.Count; langIdx++)
            {
                string actualLang = header[langIdx + 1].Trim();
                if (!string.Equals(actualLang, expectedLanguages[langIdx], StringComparison.Ordinal))
                    report.Errors.Add($"Coluna de idioma [{langIdx + 1}] esperada '{expectedLanguages[langIdx]}', encontrada '{actualLang}'.");
            }

            var seenKeys = new HashSet<string>(StringComparer.Ordinal);
            for (int r = 1; r < rows.Count; r++)
            {
                List<string> row = rows[r];
                string keyHint = row.Count > 0 ? row[0] : "<vazia>";

                if (row.Count != expectedCols)
                {
                    report.Errors.Add($"Linha {r + 1} ('{keyHint}'): possui {row.Count} colunas (esperado exatamente {expectedCols} — provavel virgula sem aspas).");
                    continue;
                }

                string key = row[0].Trim();
                if (string.IsNullOrEmpty(key))
                {
                    report.Errors.Add($"Linha {r + 1}: chave vazia.");
                    continue;
                }

                if (!seenKeys.Add(key))
                    report.Errors.Add($"Linha {r + 1}: chave duplicada '{key}'.");

                HashSet<string> basePlaceholders = ExtractPlaceholders(row[1]);
                for (int col = 1; col < expectedCols; col++)
                {
                    string val = row[col];
                    string lang = expectedLanguages[col - 1];
                    if (string.IsNullOrWhiteSpace(val))
                    {
                        report.Errors.Add($"Chave '{key}' vazia no idioma '{lang}'.");
                        continue;
                    }

                    if (val.StartsWith("#", StringComparison.Ordinal) && val.Length > 2 && val.Contains("."))
                        report.Errors.Add($"Chave '{key}' em '{lang}' parece conter vazamento de chave crua ('{val}').");

                    if (col > 1)
                    {
                        HashSet<string> targetPlaceholders = ExtractPlaceholders(val);
                        if (!basePlaceholders.SetEquals(targetPlaceholders))
                        {
                            report.Errors.Add(
                                $"Chave '{key}': placeholders em '{lang}' ({{{string.Join(",", targetPlaceholders)}}}) diferem do idioma base ({{{string.Join(",", basePlaceholders)}}}).");
                        }
                    }
                }
            }

            return report;
        }

        private static HashSet<string> ExtractPlaceholders(string text)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(text))
                return set;

            MatchCollection matches = PlaceholderRegex.Matches(text);
            for (int i = 0; i < matches.Count; i++)
                set.Add(matches[i].Groups[1].Value);
            return set;
        }
    }
}
