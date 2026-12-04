using System;
using System.Collections.Generic;

namespace JogoIncremental.Core
{
    /// <summary>
    /// Regras puras para decidir quando o salvamento da campanha pode gravar em thread de fundo
    /// (retrato JSON imutável capturado na thread principal + escrita atômica em background via <c>SaveWriteQueue</c>)
    /// versus gravação síncrona bloqueante (<c>Flush</c> / <c>WaitIdle</c>).
    /// </summary>
    public static class SaveFlushRules
    {
        public static bool ShouldFlushInBackground(
            bool requestedBackground,
            bool isExitOrCritical,
            bool isBotScenarioActive,
            bool isPlaying)
        {
            if (!isPlaying || isExitOrCritical || isBotScenarioActive)
                return false;
            return requestedBackground;
        }

        public static bool IsLiveGameplayBackgroundReason(string reason)
        {
            if (string.IsNullOrWhiteSpace(reason))
                return false;

            string trimmed = reason.Trim();
            if (EqualsIgnoreCase(trimmed, "autosave")
                || EqualsIgnoreCase(trimmed, "heist_start")
                || EqualsIgnoreCase(trimmed, "heist_end")
                || EqualsIgnoreCase(trimmed, "extraction")
                || EqualsIgnoreCase(trimmed, "skill_buy")
                || EqualsIgnoreCase(trimmed, "skill_refund")
                || EqualsIgnoreCase(trimmed, "crew_level_up")
                || EqualsIgnoreCase(trimmed, "squad_updated")
                || EqualsIgnoreCase(trimmed, "começo do heist")
                || EqualsIgnoreCase(trimmed, "fim do heist")
                || EqualsIgnoreCase(trimmed, "fuga")
                || EqualsIgnoreCase(trimmed, "virada do dia"))
            {
                return true;
            }

            return trimmed.StartsWith("virada do período", StringComparison.OrdinalIgnoreCase)
                   || trimmed.StartsWith("period_", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsExitOrCriticalReason(string reason, bool fromSaveForExit = false)
        {
            if (fromSaveForExit)
                return true;
            if (string.IsNullOrWhiteSpace(reason))
                return false;

            string trimmed = reason.Trim();
            if (EqualsIgnoreCase(trimmed, "quit")
                || EqualsIgnoreCase(trimmed, "application_quit")
                || EqualsIgnoreCase(trimmed, "menu")
                || EqualsIgnoreCase(trimmed, "jogo fechado")
                || EqualsIgnoreCase(trimmed, "campaign_reset")
                || EqualsIgnoreCase(trimmed, "scene_transition"))
            {
                return true;
            }

            return trimmed.StartsWith("save de teste", StringComparison.OrdinalIgnoreCase)
                   || trimmed.StartsWith("test_save", StringComparison.OrdinalIgnoreCase);
        }

        public static bool HasBotScenarioCliArg(IReadOnlyList<string> args)
        {
            if (args == null || args.Count == 0)
                return false;

            for (int i = 0; i < args.Count; i++)
            {
                string raw = args[i];
                if (string.IsNullOrWhiteSpace(raw))
                    continue;

                string arg = raw.Trim();
                if (EqualsIgnoreCase(arg, "-cenario")
                    || EqualsIgnoreCase(arg, "--cenario")
                    || EqualsIgnoreCase(arg, "-scenario")
                    || EqualsIgnoreCase(arg, "--scenario")
                    || EqualsIgnoreCase(arg, "-bot-scenario")
                    || EqualsIgnoreCase(arg, "-bot-queue")
                    || arg.StartsWith("-cenario=", StringComparison.OrdinalIgnoreCase)
                    || arg.StartsWith("-scenario=", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        static bool EqualsIgnoreCase(string a, string b) =>
            string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
}
