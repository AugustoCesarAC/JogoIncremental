using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using JogoIncremental.Core;
using NUnit.Framework;

namespace JogoIncremental.Tests
{
    /// <summary>
    /// Validação unitária pura (roda tanto em testes_core.py quanto na Unity) da tabela strings.csv.
    /// </summary>
    [TestFixture]
    public class LocalizationTests
    {
        static readonly string[] ExpectedLanguages = { "pt-BR", "en", "es", "zh-Hans" };

        static string CallerDir([CallerFilePath] string callerPath = "") =>
            string.IsNullOrEmpty(callerPath) ? string.Empty : Path.GetDirectoryName(callerPath);

        static string ResolveStringsCsvPath()
        {
            string[] candidates =
            {
                Path.Combine("Assets", "_Game", "Resources", "Localization", "strings.csv"),
                Path.Combine("JogoIncremental", "Assets", "_Game", "Resources", "Localization", "strings.csv"),
            };

            var startDirs = new List<string>
            {
                CallerDir(),
                Directory.GetCurrentDirectory(),
                TestContext.CurrentContext.WorkDirectory,
                @"C:\ProjetoGame\JogoIncrimental\JogoIncremental",
            };

            foreach (string start in startDirs)
            {
                string current = start;
                for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(current); depth++)
                {
                    foreach (string rel in candidates)
                    {
                        string path = Path.Combine(current, rel);
                        if (File.Exists(path))
                            return Path.GetFullPath(path);
                    }

                    DirectoryInfo parent = Directory.GetParent(current);
                    if (parent == null)
                        break;
                    current = parent.FullName;
                }
            }

            return Path.GetFullPath(candidates[0]);
        }

        [Test]
        public void StringsCsv_ExistsAndPassesStrictRfc4180Validator()
        {
            string path = ResolveStringsCsvPath();
            Assert.IsTrue(File.Exists(path), "Arquivo strings.csv não encontrado em: " + path);

            byte[] rawBytes = File.ReadAllBytes(path);
            bool hasBom = rawBytes.Length >= 3 && rawBytes[0] == 0xEF && rawBytes[1] == 0xBB && rawBytes[2] == 0xBF;
            Assert.IsFalse(hasBom, "strings.csv não pode conter BOM UTF-8.");

            string csvText = Encoding.UTF8.GetString(rawBytes);
            LocalizationCsvValidatorRules.ValidationReport report =
                LocalizationCsvValidatorRules.ValidateCsvText(csvText, ExpectedLanguages);

            Assert.IsTrue(
                report.IsValid,
                "Erros em strings.csv:\n" + string.Join("\n", report.Errors));
            Assert.GreaterOrEqual(report.TotalRows, 30, "Tabela inicial deve conter pelo menos as chaves base do Marco 0/1.");
        }
    }
}
