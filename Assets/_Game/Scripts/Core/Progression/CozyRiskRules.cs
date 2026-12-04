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

    public readonly struct RoomRiskSnapshot
    {
        public readonly float NetSmell01;
        public readonly float PowerLoadRatio;
        public readonly float StreetHeat01;
        public readonly CozyRiskAlert ActiveAlert;

        public RoomRiskSnapshot(
            float netSmell01,
            float powerLoadRatio,
            float streetHeat01,
            CozyRiskAlert activeAlert)
        {
            NetSmell01 = netSmell01;
            PowerLoadRatio = powerLoadRatio;
            StreetHeat01 = streetHeat01;
            ActiveAlert = activeAlert;
        }
    }

    /// <summary>
    /// Matemática pura dos 3 riscos cozy de equilíbrio do Alquimista Urbano Lo-Fi:
    /// 1) Aroma/Cheiro (Smell vs Filtros/Exaustores),
    /// 2) Carga Elétrica (Watts consumidos vs Quadro de Disjuntores),
    /// 3) Suspeita na Rua (StreetHeat de entregas repetidas vs Discrição).
    /// Nunca gera Game Over nem destrói móveis do jogador.
    /// </summary>
    public static class CozyRiskRules
    {
        public const float NeighborAlertThreshold01 = 0.80f;
        public const float StreetHotThreshold01 = 0.75f;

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

            CozyRiskAlert alert = CozyRiskAlert.Calm;
            if (powerRatio > 1.0f)
                alert = CozyRiskAlert.BreakerTripped;
            else if (netSmell01 >= NeighborAlertThreshold01)
                alert = CozyRiskAlert.NeighborCurious;
            else if (street01 >= StreetHotThreshold01)
                alert = CozyRiskAlert.StreetSpotHot;

            return new RoomRiskSnapshot(netSmell01, powerRatio, street01, alert);
        }
    }
}
