using System;
using JogoIncremental.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JogoIncremental
{
    /// <summary>
    /// Guarda automática de áudio para execuções sem humano (batchmode, -nographics, -ai-persona, -ai-mute, -mute).
    /// Garante som 100% mudo antes mesmo da primeira cena carregar para nunca vazar áudio em playtests automatizados.
    /// </summary>
    public static class AutomatedAudioMuteGuard
    {
        static bool _sceneHooked;

        public static bool IsForcedMuted { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void InitializeOnBeforeSceneLoad()
        {
            RefreshFromEnvironment();
        }

        public static void RefreshFromEnvironment()
        {
            string[] args = Environment.GetCommandLineArgs();
            IsForcedMuted = AutomatedRunAudioRules.ShouldForceMuteForCommandLine(args, Application.isBatchMode);
            ApplyMuteState();

            if (IsForcedMuted && !_sceneHooked)
            {
                _sceneHooked = true;
                SceneManager.sceneLoaded += OnSceneLoaded;
            }
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (IsForcedMuted)
                ApplyMuteState();
        }

        static void ApplyMuteState()
        {
            if (!IsForcedMuted)
                return;

            AudioListener.volume = 0f;
            Debug.developerConsoleVisible = false;
        }
    }
}
