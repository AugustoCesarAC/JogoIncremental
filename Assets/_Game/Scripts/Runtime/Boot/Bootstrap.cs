using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using JogoIncremental.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JogoIncremental
{
    /// <summary>
    /// Ponto de entrada explícito de inicialização do <c>JogoIncremental</c> (sem singletons preguiçosos soltos).
    /// Inicializa em ordem conhecida: localização (<see cref="Loc"/>) -&gt; fila assíncrona de save (<see cref="SaveWriteQueue"/>)
    /// -&gt; carregamento/migração do <see cref="SaveGameData"/> e transição da Boot para PoraoMarco1.
    /// </summary>
    [DefaultExecutionOrder(-900)]
    public sealed class Bootstrap : MonoBehaviour
    {
        public const string DefaultGameplaySceneName = "PoraoMarco1";

        [SerializeField] string defaultSaveSlot = "slot_1";
        [SerializeField] string defaultProfileId = "default";
        [SerializeField] bool persistAcrossScenes = true;

        static Bootstrap _activeInstance;
        bool _initialized;
        bool _isBotScenario;

        public bool IsInitialized => _initialized;
        public string SaveSlot { get; private set; } = "slot_1";
        public string ProfileId { get; private set; } = "default";
        public string SaveFilePath { get; private set; }
        public SaveWriteQueue SaveQueue { get; private set; }
        public SaveGameData CurrentSave { get; private set; }

        public event Action<Bootstrap> Initialized;
        public event Action<SaveGameData> SaveUpdated;

        void Awake()
        {
            if (_activeInstance != null && _activeInstance != this)
            {
                Destroy(gameObject);
                return;
            }
            _activeInstance = this;

            if (!_initialized)
                InitializeFromEnvironment();
        }

        void Start()
        {
            if (Application.isPlaying && SceneManager.GetActiveScene().name == AiTesterBuildRules.BootSceneName)
            {
                SceneManager.LoadScene(DefaultGameplaySceneName);
            }
        }

        void OnApplicationQuit()
        {
            if (_initialized)
                SaveNow("jogo fechado", fromSaveForExit: true);
        }

        void OnDestroy()
        {
            SaveQueue?.Flush(3000);
        }

        public void InitializeFromEnvironment(string overrideSavesRoot = null)
        {
            string[] cliArgs = Environment.GetCommandLineArgs();
            string slot = ReadCliOption(cliArgs, "-save") ?? defaultSaveSlot;
            string profile = ReadCliOption(cliArgs, "-profile") ?? defaultProfileId;
            Initialize(slot, profile, cliArgs, overrideSavesRoot);
        }

        public void Initialize(
            string saveSlot,
            string profileId,
            IReadOnlyList<string> cliArgs = null,
            string overrideSavesRoot = null)
        {
            if (_initialized)
                return;

            if (persistAcrossScenes && Application.isPlaying && transform.parent == null)
                DontDestroyOnLoad(gameObject);

            _ = Loc.Language;

            SaveSlot = string.IsNullOrWhiteSpace(saveSlot) ? "slot_1" : saveSlot.Trim();
            ProfileId = string.IsNullOrWhiteSpace(profileId) ? "default" : profileId.Trim();
            _isBotScenario = SaveFlushRules.HasBotScenarioCliArg(cliArgs);

            string savesRoot = !string.IsNullOrWhiteSpace(overrideSavesRoot)
                ? overrideSavesRoot
                : Path.Combine(Application.persistentDataPath, "Saves");
            SaveFilePath = Path.Combine(savesRoot, SaveSlot, "alquimista_v1.json");
            SaveQueue = new SaveWriteQueue(onError: err => Debug.LogWarning("[Save] " + err));

            CurrentSave = LoadOrCreateSave(SaveFilePath, ProfileId, out SaveUpgradeReport upgradeReport);
            _initialized = true;

            Debug.Log($"[Boot] Bootstrap pronto | perfil={ProfileId} | save={SaveSlot} (migrado={upgradeReport.WasMigrated}) | idioma={Loc.Language}");
            Initialized?.Invoke(this);
        }

        public bool SaveNow(string reason = "autosave", bool fromSaveForExit = false)
        {
            if (CurrentSave == null || SaveQueue == null || string.IsNullOrEmpty(SaveFilePath))
                return false;

            CurrentSave = SaveDataRules.Upgrade(CurrentSave);
            string jsonSnapshot = SaveDataRules.SerializeJson(CurrentSave);

            bool isCritical = SaveFlushRules.IsExitOrCriticalReason(reason, fromSaveForExit);
            bool requestBg = !isCritical && (SaveFlushRules.IsLiveGameplayBackgroundReason(reason) || string.IsNullOrWhiteSpace(reason));
            bool useBackground = SaveFlushRules.ShouldFlushInBackground(
                requestedBackground: requestBg,
                isExitOrCritical: isCritical,
                isBotScenarioActive: _isBotScenario,
                isPlaying: Application.isPlaying);

            bool ok = useBackground
                ? SaveQueue.Enqueue(SaveFilePath, jsonSnapshot, critical: false)
                : SaveQueue.FlushSync(SaveFilePath, jsonSnapshot, timeoutMs: 5000);

            SaveUpdated?.Invoke(CurrentSave);
            return ok;
        }

        static SaveGameData LoadOrCreateSave(string path, string profileId, out SaveUpgradeReport report)
        {
            if (File.Exists(path))
            {
                try
                {
                    string raw = File.ReadAllText(path);
                    SaveGameData loaded = SaveDataRules.DeserializeJson(raw, out report);
                    if (string.IsNullOrWhiteSpace(loaded.ProfileId) || loaded.ProfileId == "default")
                        loaded.ProfileId = profileId;
                    return loaded;
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[Save] Falha ao ler {path} ({e.Message}); tentando backup .bak.");
                }
            }

            string bakPath = path + ".bak";
            if (File.Exists(bakPath))
            {
                try
                {
                    string rawBak = File.ReadAllText(bakPath);
                    return SaveDataRules.DeserializeJson(rawBak, out report);
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[Save] Falha ao recuperar backup {bakPath}: {e.Message}");
                }
            }

            report = new SaveUpgradeReport(SaveDataRules.CurrentVersion, SaveDataRules.CurrentVersion, false);
            return SaveDataRules.CreateDefault(profileId);
        }

        static string ReadCliOption(IReadOnlyList<string> args, string flag)
        {
            if (args == null)
                return null;
            string prefix = flag + "=";
            for (int i = 0; i < args.Count; i++)
            {
                string raw = args[i];
                if (string.IsNullOrWhiteSpace(raw))
                    continue;
                string trimmed = raw.Trim();
                if (string.Equals(trimmed, flag, StringComparison.OrdinalIgnoreCase))
                {
                    if (i + 1 < args.Count && !string.IsNullOrWhiteSpace(args[i + 1]) && !args[i + 1].StartsWith("-", StringComparison.Ordinal))
                        return args[i + 1].Trim();
                    return null;
                }
                if (trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return trimmed.Substring(prefix.Length).Trim();
            }
            return null;
        }
    }
}
