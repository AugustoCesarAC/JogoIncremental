using System;

namespace JogoIncremental.Core
{
    /// <summary>
    /// Os 7 gestos físicos universais desenhados pelo Carbon para compor qualquer estação do jogo
    /// (inspirados na tatilidade física de Schedule I + pontuação C..S do _BaseEstudio).
    /// </summary>
    public enum MiniSceneGestureKind : byte
    {
        SegmentedSnipTear = 0,
        TiltAndShakePour = 1,
        PopDropAndCover = 2,
        MovingBullseyePour = 3,
        TurntableTrim = 4,
        FunnelPackAndZip = 5,
        LeverPressAndShatter = 6,
    }

    /// <summary>
    /// Estado puro (zero UnityEngine) do gesto de cortar o topo do saco em segmentos + inclinar/sacudir para despejar.
    /// Especificação Carbon para implementação runtime pelo Neon no Marco 1 (Vaso de Cultivo).
    /// </summary>
    public struct PourBagStepState
    {
        public int TotalTopSegments;
        public int CutSegmentsCount;
        public float TiltAngleDegrees;
        public float ShakeVelocity01;
        public float ContainerFill01;
        public float SpilledOutside01;
        public bool IsCursorOverOpening;

        public bool IsBagOpened => TotalTopSegments <= 0 || CutSegmentsCount >= TotalTopSegments;
    }

    /// <summary>
    /// Contrato matemático puro dos gestos táteis do Vaso (Marco 1 — "O Brinquedo de 30 Segundos").
    /// </summary>
    public static class StationMiniGameContract
    {
        public const float MinPourTiltDegrees = 35f;
        public const float MaxPourTiltDegrees = 115f;
        public const float BasePourRatePerSec = 0.42f;
        public const float MaxShakeBoostMultiplier = 1.65f;

        public static bool TrySnipNextBagSegment(ref PourBagStepState state)
        {
            if (state.TotalTopSegments <= 0)
                state.TotalTopSegments = 4;
            if (state.CutSegmentsCount >= state.TotalTopSegments)
                return false;

            state.CutSegmentsCount++;
            return true;
        }

        /// <summary>
        /// Avança um frame de despejo físico (terra/água/insumo) considerando ângulo de inclinação,
        /// bônus de sacudida (Shake Boost) e derramamento caso o bico saia de cima do vaso.
        /// </summary>
        public static float StepTiltAndShakePour(ref PourBagStepState state, float dtSeconds)
        {
            if (!state.IsBagOpened || dtSeconds <= 0f)
                return 0f;

            if (state.TiltAngleDegrees < MinPourTiltDegrees)
                return 0f;

            float tilt01 = Math.Clamp(
                (state.TiltAngleDegrees - MinPourTiltDegrees) / (MaxPourTiltDegrees - MinPourTiltDegrees),
                0f,
                1f);

            float shakeClamped = Math.Clamp(state.ShakeVelocity01, 0f, 1f);
            float shakeMultiplier = 1.0f + shakeClamped * (MaxShakeBoostMultiplier - 1.0f);
            float deltaFlow = BasePourRatePerSec * (0.25f + 0.75f * tilt01) * shakeMultiplier * dtSeconds;

            if (state.IsCursorOverOpening)
            {
                float before = state.ContainerFill01;
                state.ContainerFill01 = Math.Clamp(before + deltaFlow, 0f, 1.20f);
                return state.ContainerFill01 - before;
            }

            state.SpilledOutside01 = Math.Clamp(state.SpilledOutside01 + deltaFlow, 0f, 1f);
            return 0f;
        }

        /// <summary>
        /// Calcula a precisão final [0..1] combinando o nível na faixa alvo e descontando sujeira derramada fora do vaso.
        /// </summary>
        public static float EvaluatePourStepScore01(in PourBagStepState state, float talentBandExpansion01 = 0f)
        {
            float fillScore = MiniSceneScoreRules.EvaluateBandAccuracy01(
                state.ContainerFill01,
                MiniSceneScoreRules.BaseTargetMin01,
                MiniSceneScoreRules.BaseTargetMax01,
                talentBandExpansion01);

            float spillPenalty = Math.Clamp(state.SpilledOutside01 * 0.50f, 0f, 0.35f);
            return Math.Clamp(fillScore - spillPenalty, 0f, 1f);
        }
    }
}
