using System;

namespace JogoIncremental.Core
{
    public enum CozyRiskAlert : byte
    {
        Calm = 0,
        NeighborCurious = 1,
        BreakerTripped = 2,
        StreetSpotHot = 3,
    }

    public enum SmellTier : byte
    {
        Clean = 0,
        Tutorial30 = 1,
        Haze50 = 2,
        Intercom75 = 3,
        Lockdown90 = 4,
    }

    public readonly struct RoomRiskSnapshot
    {
        public readonly float NetSmell01;
        public readonly float PowerLoadRatio;
        public readonly float StreetHeat01;
        public readonly CozyRiskAlert ActiveAlert;
        public readonly SmellTier SmellTier;
        public readonly bool IsLowPowerMargin;

        public RoomRiskSnapshot(
            float netSmell01,
            float powerLoadRatio,
            float streetHeat01,
            CozyRiskAlert activeAlert)
            : this(
                netSmell01,
                powerLoadRatio,
                streetHeat01,
                activeAlert,
                CozyRiskRules.ResolveSmellTier(netSmell01),
                powerLoadRatio >= CozyRiskRules.LowPowerMarginThreshold01 && powerLoadRatio <= 1.0f)
        {
        }

        public RoomRiskSnapshot(
            float netSmell01,
            float powerLoadRatio,
            float streetHeat01,
            CozyRiskAlert activeAlert,
            SmellTier smellTier,
            bool isLowPowerMargin)
        {
            NetSmell01 = netSmell01;
            PowerLoadRatio = powerLoadRatio;
            StreetHeat01 = streetHeat01;
            ActiveAlert = activeAlert;
            SmellTier = smellTier;
            IsLowPowerMargin = isLowPowerMargin;
        }
    }

    /// <summary>
    /// Matemática pura dos 3 riscos cozy de equilíbrio do Alquimista Urbano Lo-Fi:
    /// 1) Aroma/Cheiro (Smell vs Filtros/Exaustores + escada 30%/50%/75%/90%),
    /// 2) Carga Elétrica (Watts consumidos vs Quadro de Disjuntores + margem amarela 80..100%),
    /// 3) Suspeita na Rua (StreetHeat de entregas repetidas vs Discrição).
    /// Nunca gera Game Over nem destrói móveis do jogador.
    /// </summary>
    public static class CozyRiskRules
    {
        public const float NeighborAlertThreshold01 = 0.80f;
        public const float StreetHotThreshold01 = 0.75f;

        public const float SmellTutorialThreshold01 = 0.30f;
        public const float SmellHazeThreshold01 = 0.50f;
        public const float SmellIntercomThreshold01 = 0.75f;
        public const float SmellLockdownThreshold01 = 0.90f;
        public const float LowPowerMarginThreshold01 = 0.80f;

        public static SmellTier ResolveSmellTier(float netSmell01)
        {
            if (netSmell01 >= SmellLockdownThreshold01)
                return SmellTier.Lockdown90;
            if (netSmell01 >= SmellIntercomThreshold01)
                return SmellTier.Intercom75;
            if (netSmell01 >= SmellHazeThreshold01)
                return SmellTier.Haze50;
            if (netSmell01 >= SmellTutorialThreshold01)
                return SmellTier.Tutorial30;
            return SmellTier.Clean;
        }

        public static float GetReputationGainMultiplierForSmell(SmellTier tier) => tier switch
        {
            SmellTier.Intercom75 => 0.50f,
            SmellTier.Lockdown90 => 0.25f,
            _ => 1.00f,
        };

        public static RoomRiskSnapshot EvaluateRoomEquilibrium(
            float rawSmellEmitted,
            float smellFiltrationCapacity,
            float wattsConsumed,
            float breakerMaxWatts,
            float currentStreetHeat01,
            float talentDiscretionReduction01 = 0f)
        {
            float reduction = Math.Clamp(talentDiscretionReduction01, 0f, 0.75f);
            float adjustedSmell = Math.Max(0f, rawSmellEmitted * (1f - reduction) - Math.Max(0f, smellFiltrationCapacity));
            float netSmell01 = Math.Clamp(adjustedSmell / 100f, 0f, 1f);

            float safeBreaker = Math.Max(100f, breakerMaxWatts);
            float powerRatio = Math.Max(0f, wattsConsumed) / safeBreaker;

            float street01 = Math.Clamp(currentStreetHeat01 * (1f - reduction * 0.5f), 0f, 1f);
            SmellTier smellTier = ResolveSmellTier(netSmell01);
            bool isLowPowerMargin = powerRatio >= LowPowerMarginThreshold01 && powerRatio <= 1.0f;

            CozyRiskAlert alert = CozyRiskAlert.Calm;
            if (powerRatio > 1.0f)
                alert = CozyRiskAlert.BreakerTripped;
            else if (netSmell01 >= NeighborAlertThreshold01)
                alert = CozyRiskAlert.NeighborCurious;
            else if (street01 >= StreetHotThreshold01)
                alert = CozyRiskAlert.StreetSpotHot;

            return new RoomRiskSnapshot(netSmell01, powerRatio, street01, alert, smellTier, isLowPowerMargin);
        }
    }
}
