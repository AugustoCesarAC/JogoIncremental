using System;
using System.IO;
using System.Text;
using JogoIncremental.Core;
using UnityEngine;

namespace JogoIncremental
{
    /// <summary>
    /// Serviço de persistência em disco do Porão (<c>slot1.json</c> em <see cref="Application.persistentDataPath"/>/Saves).
    /// Usa escrita atômica (<c>.tmp</c> -> <c>File.Copy(..., true)</c> -> <c>File.Delete(.tmp)</c>) e respeita flags de IA/headless.
    /// </summary>
    public static class BasementSaveService
    {
        const string SavesFolderName = "Saves";
        const string SlotFileName = "slot1.json";
        static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

        static string GetSaveFilePath() =>
            Path.Combine(Application.persistentDataPath, SavesFolderName, SlotFileName);

        /// <summary>
        /// Retorna <c>true</c> quando a linha de comando contém <c>-ai-playtest</c>, <c>-visual-tour</c> ou <c>-nosave</c>,
        /// evitando que sessões automatizadas da IA leiam, sobrescrevam ou apaguem o save humano.
        /// </summary>
        public static bool IsSaveDisabledByCli()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (args == null || args.Length == 0)
                return false;

            for (int i = 0; i < args.Length; i++)
            {
                string raw = args[i];
                if (string.IsNullOrWhiteSpace(raw))
                    continue;

                string arg = raw.Trim();
                if (MatchesDisableFlag(arg, "-ai-playtest")
                    || MatchesDisableFlag(arg, "-visual-tour")
                    || MatchesDisableFlag(arg, "-ai-visual-tour")
                    || MatchesDisableFlag(arg, "-nosave"))
                {
                    return true;
                }
            }

            return false;
        }

        public static bool HasSaveSlot()
        {
            if (IsSaveDisabledByCli())
                return false;

            string path = GetSaveFilePath();
            return !string.IsNullOrEmpty(path) && File.Exists(path);
        }

        public static bool TrySave(
            BasementWorldState world,
            string languageCode,
            float masterVol,
            float musicVol,
            float sfxVol,
            int tapeIdx)
        {
            if (IsSaveDisabledByCli() || world == null)
                return false;

            string path = GetSaveFilePath();
            if (string.IsNullOrEmpty(path))
                return false;

            string tmpPath = path + ".tmp";
            try
            {
                GameSaveSnapshot snapshot = GameSaveRules.CaptureSnapshot(
                    world,
                    languageCode,
                    masterVol,
                    musicVol,
                    sfxVol,
                    tapeIdx);

                string json = JsonUtility.ToJson(snapshot, true);
                if (string.IsNullOrWhiteSpace(json))
                    return false;

                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);

                File.WriteAllText(tmpPath, json, Utf8NoBom);
                File.Copy(tmpPath, path, overwrite: true);
                File.Delete(tmpPath);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[BasementSaveService] Falha ao gravar {SlotFileName}: {ex.Message}");
                TryDeleteQuietly(tmpPath);
                return false;
            }
        }

        public static bool TryLoadSnapshot(out GameSaveSnapshot snapshot)
        {
            snapshot = null;
            if (IsSaveDisabledByCli())
                return false;

            string path = GetSaveFilePath();
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return false;

            try
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json))
                    return false;

                GameSaveSnapshot loaded = JsonUtility.FromJson<GameSaveSnapshot>(json);
                if (loaded == null
                    || loaded.SchemaVersion <= 0
                    || loaded.SchemaVersion > GameSaveRules.CurrentSchemaVersion)
                {
                    return false;
                }

                snapshot = loaded;
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[BasementSaveService] Falha ao ler {SlotFileName}: {ex.Message}");
                snapshot = null;
                return false;
            }
        }

        public static void DeleteSaveSlot()
        {
            if (IsSaveDisabledByCli())
                return;

            string path = GetSaveFilePath();
            if (string.IsNullOrEmpty(path))
                return;

            TryDeleteQuietly(path);
            TryDeleteQuietly(path + ".tmp");
        }

        static bool MatchesDisableFlag(string arg, string flag)
        {
            return string.Equals(arg, flag, StringComparison.OrdinalIgnoreCase)
                   || arg.StartsWith(flag + "=", StringComparison.OrdinalIgnoreCase);
        }

        static void TryDeleteQuietly(string filePath)
        {
            try
            {
                if (!string.IsNullOrEmpty(filePath) && File.Exists(filePath))
                    File.Delete(filePath);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[BasementSaveService] Não foi possível apagar '{filePath}': {ex.Message}");
            }
        }
    }
}
