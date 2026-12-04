using System;

namespace JogoIncremental.Core
{
    /// <summary>
    /// Os 7 gestos físicos universais desenhados pelo Carbon para compor qualquer estação do jogo
    /// (inspirados na tatilidade física de Schedule I + escada de qualidade D..B-&gt;A-&gt;S-&gt;S+).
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

    public struct PourBagStepState
    {
        public int TotalTopSegments;
        public int CutSegmentsCount;
        public float TearDragProgress01;
        public float SignedTiltDegrees;
        public float TiltAngleDegrees;
        public float ShakeVelocity01;
        public float ContainerFill01;
        public float SpilledOutside01;
        public bool IsCursorOverOpening;

        public bool IsBagOpened => TotalTopSegments <= 0 || CutSegmentsCount >= TotalTopSegments;
    }

    public struct SeedSowStepState
    {
        public bool CapPopped;
        public bool SeedReleased;
        public bool SeedDroppedInHole;
        public float VialSignedTiltDegrees;
        public float SeedRadialOffset01; // 1.0 = caiu na borda da terra -> escorre até 0.0 (covinha central!)
        public int CoveredChunksMask;    // bits 0, 1, 2 = 3 montinhos de terra ("terrinhas") ao redor da covinha
        public int MissedDropsCount;

        public bool AllChunksCovered => (CoveredChunksMask & 0b111) == 0b111;
        public bool IsComplete => CapPopped && SeedDroppedInHole && AllChunksCovered;
    }

    public struct WaterBullseyeStepState
    {
        public int TotalTargets;
        public int CompletedTargets;
        public float CurrentTargetHoldSeconds;
        public float OverwaterSpillSeconds;
        public bool IsPouring;
        public bool IsHittingActiveBullseye;

        public bool IsComplete => TotalTargets > 0 && CompletedTargets >= TotalTargets;
    }

    public struct TurntableHarvestStepState
    {
        public float PotYawDegrees;
        public int TotalBranches;
        public int CutBranchesMask;
        public int CleanSnipsCount;
        public int RoughSnipsCount;

        public bool IsComplete
        {
            get
            {
                int total = Math.Clamp(TotalBranches, 1, 8);
                int fullMask = (1 << total) - 1;
                return (CutBranchesMask & fullMask) == fullMask;
            }
        }
    }

    public struct CuringRackStepState
    {
        public int TotalHooks;
        public int HungHooksCount;
        public float AirflowDial01;
        public float HoldInSweetSpotSeconds;

        public bool AllHung => TotalHooks > 0 && HungHooksCount >= TotalHooks;
    }

    public struct ZipPackStepState
    {
        public int TotalBudsOnTable;
        public int RequiredBuds;
        public int LoadedBudsCount;
        public float ZipProgress01;
        public int ZipReverseJamsCount;
        public int CompletedPacksInTrayCount;
        public bool SentToOutputTray;

        public bool AllBudsLoaded => LoadedBudsCount >= Math.Max(1, RequiredBuds);
        public bool IsSealed => AllBudsLoaded && ZipProgress01 >= 0.98f;
        public bool IsComplete => TotalBudsOnTable > 0
            ? CompletedPacksInTrayCount >= TotalBudsOnTable
            : (IsSealed && SentToOutputTray);
    }

    public struct AlleyHandoffStepState
    {
        public int TotalBillsToVerify;
        public int VerifiedBillsCount;
        public float PouchSlideProgress01;

        public bool CashVerified => TotalBillsToVerify > 0 && VerifiedBillsCount >= TotalBillsToVerify;
        public bool IsComplete => CashVerified && PouchSlideProgress01 >= 0.95f;
    }

    /// <summary>
    /// Contrato matemático puro (zero UnityEngine) dos mini-games especiais das estações do Marco 1:
    /// 1) Vaso (Cortar Saco + Despejar Terra c/ Shake + Semear Tubinho/3 Montinhos + Regar Alvos + Poda Giratória),
    /// 2) Varal de Cura (Pendurar Ramos + Ajustar Fluxo de Ar p/ elevar teto de B para A),
    /// 3) Bancada de Embalagem (Funil + Trilho Ziplock + Bandeja).
    /// </summary>
    public static class StationMiniGameContract
    {
        public const float MinPourTiltDegrees = 35f;
        public const float MaxPourTiltDegrees = 115f;
        public const float SeedDropMinTiltDegrees = 82f;
        public const float KeyboardTiltSpeedDegPerSec = 175f;
        public const float KeyboardUntiltSpeedDegPerSec = 185f;
        public const float SeedSlideToCenterSpeedPerSec = 2.6f;
        public const float BasePourRatePerSec = 0.44f;
        public const float MaxShakeBoostMultiplier = 1.65f;
        public const float BullseyeHoldSecondsRequired = 0.55f;
        public const float BranchVisibleHalfAngleDeg = 45f;
        public const float CuringSweetSpotMin01 = 0.42f;
        public const float CuringSweetSpotMax01 = 0.62f;
        public const float CuringRequiredHoldSeconds = 1.10f;

        public static bool TrySnipNextBagSegment(ref PourBagStepState state)
        {
            if (state.TotalTopSegments <= 0)
                state.TotalTopSegments = 4;
            if (state.CutSegmentsCount >= state.TotalTopSegments)
                return false;

            state.CutSegmentsCount++;
            state.TearDragProgress01 = Math.Clamp((float)state.CutSegmentsCount / state.TotalTopSegments, 0f, 1f);
            return true;
        }

        /// <summary>
        /// Rasga o topo do saquinho continuamente conforme o jogador arrasta de uma ponta à outra (sem exigir cliques repetidos).
        /// </summary>
        public static int StepDragTearBagTop(ref PourBagStepState state, float dragDistanceDelta01)
        {
            if (state.TotalTopSegments <= 0)
                state.TotalTopSegments = 4;
            if (state.IsBagOpened || dragDistanceDelta01 <= 0f)
                return 0;

            state.TearDragProgress01 = Math.Clamp(state.TearDragProgress01 + dragDistanceDelta01, 0f, 1f);
            int targetCut = Math.Min(state.TotalTopSegments, (int)MathF.Floor(state.TearDragProgress01 * state.TotalTopSegments + 0.001f));
            int newlyTorn = Math.Max(0, targetCut - state.CutSegmentsCount);
            state.CutSegmentsCount = Math.Max(state.CutSegmentsCount, targetCut);
            return newlyTorn;
        }

        /// <summary>
        /// Inclina saquinho ou pote de semente exclusivamente pelas teclas A (-1) e D (+1);
        /// ao soltar A/D, retorna suavemente à posição vertical para parar o fluxo na hora exata!
        /// </summary>
        public static float StepSignedTiltInput(
            float currentSignedTiltDeg,
            float horizontalKeyAxis,
            float dtSeconds,
            float maxAbsTiltDeg = 108f)
        {
            if (dtSeconds <= 0f)
                return currentSignedTiltDeg;

            if (MathF.Abs(horizontalKeyAxis) > 0.01f)
            {
                float dir = MathF.Sign(horizontalKeyAxis);
                float next = currentSignedTiltDeg + dir * KeyboardTiltSpeedDegPerSec * dtSeconds;
                return Math.Clamp(next, -maxAbsTiltDeg, maxAbsTiltDeg);
            }

            // Soltou A e D: endireita suavemente até 0°
            float step = KeyboardUntiltSpeedDegPerSec * dtSeconds;
            if (MathF.Abs(currentSignedTiltDeg) <= step)
                return 0f;
            return currentSignedTiltDeg - MathF.Sign(currentSignedTiltDeg) * step;
        }

        public static float StepTiltAndShakePour(ref PourBagStepState state, float dtSeconds)
        {
            if (!state.IsBagOpened || dtSeconds <= 0f)
                return 0f;

            float absTilt = MathF.Max(MathF.Abs(state.SignedTiltDegrees), state.TiltAngleDegrees);
            if (absTilt < MinPourTiltDegrees)
                return 0f;

            float tilt01 = Math.Clamp(
                (absTilt - MinPourTiltDegrees) / (MaxPourTiltDegrees - MinPourTiltDegrees),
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

        public static bool TryPopSeedVialCap(ref SeedSowStepState state)
        {
            if (state.CapPopped)
                return false;
            state.CapPopped = true;
            return true;
        }

        /// <summary>
        /// Após tirar a tampa do potinho (CapPopped = true), vira com A/D: quando passa do ângulo de queda sobre o vaso,
        /// a semente cai na terra e escorre fisicamente até o centro da covinha (SeedDroppedInHole = true).
        /// </summary>
        public static bool StepSeedVialTiltAndSlide(
            ref SeedSowStepState state,
            float horizontalKeyAxis,
            bool isOverPotOpening,
            float landingRadialDist01,
            float dtSeconds)
        {
            if (dtSeconds <= 0f || !state.CapPopped)
                return false;

            state.VialSignedTiltDegrees = StepSignedTiltInput(state.VialSignedTiltDegrees, horizontalKeyAxis, dtSeconds, maxAbsTiltDeg: 122f);

            if (!state.SeedReleased && MathF.Abs(state.VialSignedTiltDegrees) >= SeedDropMinTiltDegrees)
            {
                if (isOverPotOpening)
                {
                    state.SeedReleased = true;
                    state.SeedRadialOffset01 = Math.Clamp(landingRadialDist01, 0f, 1f);
                    if (state.SeedRadialOffset01 <= 0.02f)
                    {
                        state.SeedRadialOffset01 = 0f;
                        state.SeedDroppedInHole = true;
                        return true;
                    }
                }
                else
                {
                    state.MissedDropsCount++;
                    state.VialSignedTiltDegrees = 0f;
                }
            }

            if (state.SeedReleased && !state.SeedDroppedInHole)
            {
                state.SeedRadialOffset01 = Math.Max(0f, state.SeedRadialOffset01 - SeedSlideToCenterSpeedPerSec * dtSeconds);
                if (state.SeedRadialOffset01 <= 0.01f)
                {
                    state.SeedRadialOffset01 = 0f;
                    state.SeedDroppedInHole = true;
                    return true;
                }
            }

            return false;
        }

        public static bool TryCoverSoilChunk(ref SeedSowStepState state, int chunkIndex)
        {
            if (!state.CapPopped || !state.SeedDroppedInHole || chunkIndex < 0 || chunkIndex > 2)
                return false;
            int bit = 1 << chunkIndex;
            if ((state.CoveredChunksMask & bit) != 0)
                return false;
            state.CoveredChunksMask |= bit;
            return true;
        }

        public static float EvaluateSeedSowScore01(in SeedSowStepState state)
        {
            if (!state.IsComplete)
                return 0.25f;
            float penalty = Math.Clamp(state.MissedDropsCount * 0.12f, 0f, 0.40f);
            return Math.Clamp(1.0f - penalty, 0.40f, 1.0f);
        }

        public static bool StepWaterBullseye(ref WaterBullseyeStepState state, float dtSeconds)
        {
            if (state.TotalTargets <= 0)
                state.TotalTargets = 3;
            if (state.IsComplete || !state.IsPouring || dtSeconds <= 0f)
                return false;

            if (state.IsHittingActiveBullseye)
            {
                state.CurrentTargetHoldSeconds += dtSeconds;
                if (state.CurrentTargetHoldSeconds >= BullseyeHoldSecondsRequired)
                {
                    state.CompletedTargets++;
                    state.CurrentTargetHoldSeconds = 0f;
                    return true;
                }
            }
            else
            {
                state.OverwaterSpillSeconds += dtSeconds;
            }

            return false;
        }

        public static float EvaluateWaterStepScore01(in WaterBullseyeStepState state)
        {
            int total = Math.Max(1, state.TotalTargets);
            float completion01 = Math.Clamp((float)state.CompletedTargets / total, 0f, 1f);
            float spillPenalty = Math.Clamp(state.OverwaterSpillSeconds * 0.14f, 0f, 0.45f);
            return Math.Clamp(completion01 - spillPenalty, 0.20f, 1.0f);
        }

        public static bool IsBranchAlignedForCut(float potYawDegrees, int branchIndex, int totalBranches = 4)
        {
            int count = Math.Clamp(totalBranches, 1, 8);
            float branchWorldAngle = potYawDegrees + branchIndex * (360f / count);
            float deltaToFront = MathF.Abs(TacticalPrimitives.WrapAngleSignedDeg(branchWorldAngle));
            return deltaToFront <= BranchVisibleHalfAngleDeg;
        }

        public static bool TrySnipBranch(ref TurntableHarvestStepState state, int branchIndex)
        {
            if (state.TotalBranches <= 0)
                state.TotalBranches = 4;
            if (branchIndex < 0 || branchIndex >= state.TotalBranches)
                return false;

            int bit = 1 << branchIndex;
            if ((state.CutBranchesMask & bit) != 0)
                return false;

            bool aligned = IsBranchAlignedForCut(state.PotYawDegrees, branchIndex, state.TotalBranches);
            state.CutBranchesMask |= bit;
            if (aligned)
                state.CleanSnipsCount++;
            else
                state.RoughSnipsCount++;
            return true;
        }

        public static float EvaluateHarvestTrimScore01(in TurntableHarvestStepState state)
        {
            int total = Math.Max(1, state.TotalBranches);
            float cleanRatio = Math.Clamp((float)state.CleanSnipsCount / total, 0f, 1f);
            float roughRatio = Math.Clamp((float)state.RoughSnipsCount / total, 0f, 1f);
            return Math.Clamp(0.45f + cleanRatio * 0.55f - roughRatio * 0.18f, 0.25f, 1.0f);
        }

        public static bool StepCuringAirflow(ref CuringRackStepState state, float dtSeconds)
        {
            if (!state.AllHung || dtSeconds <= 0f)
                return false;

            if (state.AirflowDial01 >= CuringSweetSpotMin01 && state.AirflowDial01 <= CuringSweetSpotMax01)
            {
                state.HoldInSweetSpotSeconds += dtSeconds;
                return state.HoldInSweetSpotSeconds >= CuringRequiredHoldSeconds;
            }

            return false;
        }

        public static float EvaluateCuringStepScore01(in CuringRackStepState state)
        {
            if (!state.AllHung)
                return 0.20f;
            float center = (CuringSweetSpotMin01 + CuringSweetSpotMax01) * 0.5f;
            float halfBand = (CuringSweetSpotMax01 - CuringSweetSpotMin01) * 0.5f;
            float dist01 = MathF.Abs(state.AirflowDial01 - center) / Math.Max(0.01f, halfBand);
            return Math.Clamp(1.0f - dist01 * 0.25f, 0.30f, 1.0f);
        }

        public static bool TryDropSingleBudIntoPouch(ref ZipPackStepState state)
        {
            if (state.RequiredBuds <= 0)
                state.RequiredBuds = 1;
            if (state.AllBudsLoaded)
                return false;
            if (state.TotalBudsOnTable > 0 && state.CompletedPacksInTrayCount >= state.TotalBudsOnTable)
                return false;

            state.LoadedBudsCount++;
            return true;
        }

        public static void StepZipSlider(ref ZipPackStepState state, float targetSlider01)
        {
            if (!state.AllBudsLoaded)
                return;

            float clamped = Math.Clamp(targetSlider01, 0f, 1f);
            if (clamped < state.ZipProgress01 - 0.12f)
                state.ZipReverseJamsCount++;
            if (clamped > state.ZipProgress01)
                state.ZipProgress01 = clamped;
        }

        public static bool TryTossSealedPouchToSideTray(ref ZipPackStepState state, out float completedPackScore01)
        {
            if (!state.IsSealed)
            {
                completedPackScore01 = 0f;
                return false;
            }

            completedPackScore01 = EvaluateZipPackScore01(in state);
            state.CompletedPacksInTrayCount++;

            int targetTotal = Math.Max(1, state.TotalBudsOnTable);
            if (state.CompletedPacksInTrayCount >= targetTotal)
            {
                state.SentToOutputTray = true;
            }
            else
            {
                // Prepara nova embalagem vazia para o próximo broto da mesa!
                state.LoadedBudsCount = 0;
                state.ZipProgress01 = 0f;
                state.ZipReverseJamsCount = 0;
            }

            return true;
        }

        public static float EvaluateZipPackScore01(in ZipPackStepState state)
        {
            if (!state.IsSealed)
                return 0.30f;
            float jamPenalty = Math.Clamp(state.ZipReverseJamsCount * 0.12f, 0f, 0.36f);
            return Math.Clamp(1.0f - jamPenalty, 0.45f, 1.0f);
        }

        public static HudOverlayVisibility ComputeHudOverlayVisibility(
            bool isModalOpen,
            bool isPhoneOpen,
            bool isGrimoireOpen,
            bool isBuildMode)
        {
            if (isModalOpen)
            {
                return new HudOverlayVisibility(
                    showModalWindow: true,
                    showPhoneDrawer: false,
                    showGrimoireDrawer: false,
                    showBuildToolbar: false);
            }

            return new HudOverlayVisibility(
                showModalWindow: false,
                showPhoneDrawer: isPhoneOpen,
                showGrimoireDrawer: isGrimoireOpen,
                showBuildToolbar: isBuildMode);
        }
    }

    public readonly struct HudOverlayVisibility
    {
        public readonly bool ShowModalWindow;
        public readonly bool ShowPhoneDrawer;
        public readonly bool ShowGrimoireDrawer;
        public readonly bool ShowBuildToolbar;

        public HudOverlayVisibility(
            bool showModalWindow,
            bool showPhoneDrawer,
            bool showGrimoireDrawer,
            bool showBuildToolbar)
        {
            ShowModalWindow = showModalWindow;
            ShowPhoneDrawer = showPhoneDrawer;
            ShowGrimoireDrawer = showGrimoireDrawer;
            ShowBuildToolbar = showBuildToolbar;
        }
    }
}
