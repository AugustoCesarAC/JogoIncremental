using System;
using System.Collections.Generic;

namespace JogoIncremental.Core
{
    public enum ConvenienceSnackKind : byte
    {
        InstantNoodles = 0,
        NightSandwich = 1,
        IcedLoFiCoffee = 2,
        CozyRamenCombo = 3,
    }

    public readonly struct ConvenienceSnackSpec
    {
        public readonly ConvenienceSnackKind Kind;
        public readonly string SnackId;
        public readonly string NameKey;
        public readonly string DescKey;
        public readonly int CostDollars;
        public readonly float HungerRestore01;
        public readonly float EnergyRestore01;
        public readonly float FunRestore01;

        public ConvenienceSnackSpec(
            ConvenienceSnackKind kind,
            string snackId,
            int costDollars,
            float hungerRestore01,
            float energyRestore01,
            float funRestore01)
        {
            Kind = kind;
            SnackId = snackId;
            NameKey = "snack." + snackId + ".name";
            DescKey = "snack." + snackId + ".desc";
            CostDollars = costDollars;
            HungerRestore01 = hungerRestore01;
            EnergyRestore01 = energyRestore01;
            FunRestore01 = funRestore01;
        }
    }

    public enum CozyMoodStatus : byte
    {
        InTheFlow = 0,
        Balanced = 1,
        NeedEnergy = 2,
        NeedFood = 3,
        NeedFun = 4,
    }

    public enum IdleLifeActionKind : byte
    {
        None = 0,
        EatAtFridge = 1,
        NapOnBed = 2,
        WatchTvOnSofa = 3,
        VibeByRadio = 4,
        LookOutRainWindow = 5,
        WanderAndStretch = 6,
    }

    public readonly struct IdleLifeDecision
    {
        public readonly IdleLifeActionKind Action;
        public readonly int TargetFurnitureInstanceId;
        public readonly GridCoord TargetWalkCell;
        public readonly float SuggestedDurationSeconds;

        public IdleLifeDecision(
            IdleLifeActionKind action,
            int targetFurnitureInstanceId,
            GridCoord targetWalkCell,
            float suggestedDurationSeconds)
        {
            Action = action;
            TargetFurnitureInstanceId = targetFurnitureInstanceId;
            TargetWalkCell = targetWalkCell;
            SuggestedDurationSeconds = suggestedDurationSeconds;
        }
    }

    /// <summary>
    /// Estado das 3 necessidades cozy do Alquimista (Energia, Fome e Diversão) + estoque de lanches na Geladeira.
    /// Sem Game Over punitivo: cuidar de si dá o bônus "No Fluxo"; negligenciar só desacelera o ritmo.
    /// </summary>
    public sealed class PlayerNeedsState
    {
        public float Energy01 { get; set; } = 0.85f;
        public float Hunger01 { get; set; } = 0.85f;
        public float Fun01 { get; set; } = 0.85f;
        public List<ConvenienceSnackKind> FridgeSnacks { get; set; } = new List<ConvenienceSnackKind>
        {
            ConvenienceSnackKind.InstantNoodles,
            ConvenienceSnackKind.IcedLoFiCoffee,
        };

        public int FridgeStockCount => FridgeSnacks != null ? FridgeSnacks.Count : 0;
    }

    public static class ConvenienceCatalog
    {
        static readonly ConvenienceSnackSpec[] Specs =
        {
            new ConvenienceSnackSpec(
                ConvenienceSnackKind.InstantNoodles,
                "noodles",
                costDollars: 12,
                hungerRestore01: 0.36f,
                energyRestore01: 0.06f,
                funRestore01: 0.06f),
            new ConvenienceSnackSpec(
                ConvenienceSnackKind.NightSandwich,
                "sandwich",
                costDollars: 20,
                hungerRestore01: 0.56f,
                energyRestore01: 0.14f,
                funRestore01: 0.10f),
            new ConvenienceSnackSpec(
                ConvenienceSnackKind.IcedLoFiCoffee,
                "coffee",
                costDollars: 15,
                hungerRestore01: 0.14f,
                energyRestore01: 0.46f,
                funRestore01: 0.12f),
            new ConvenienceSnackSpec(
                ConvenienceSnackKind.CozyRamenCombo,
                "ramen",
                costDollars: 30,
                hungerRestore01: 0.68f,
                energyRestore01: 0.24f,
                funRestore01: 0.28f),
        };

        public static IReadOnlyList<ConvenienceSnackSpec> AllSnacks => Specs;

        public static ConvenienceSnackSpec GetSpec(ConvenienceSnackKind kind)
        {
            int idx = (int)kind;
            if (idx < 0 || idx >= Specs.Length)
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "Lanche desconhecido.");
            return Specs[idx];
        }
    }

    /// <summary>
    /// Regras puras (zero UnityEngine) de Energia, Fome, Diversão, Loja de Conveniência e Vida Ociosa do boneco do jogador.
    /// </summary>
    public static class PlayerNeedsAndLifeRules
    {
        public const float EnergyDecayPerSec = 0.0042f;
        public const float HungerDecayPerSec = 0.0036f;
        public const float FunDecayPerSec = 0.0032f;

        public const float BedEnergyRestorePerSec = 0.26f;
        public const float SofaTvFunRestorePerSec = 0.24f;
        public const float SofaOnlyFunRestorePerSec = 0.14f;
        public const float RadioFunRestorePerSec = 0.08f;

        public const float LowNeedThreshold01 = 0.22f;
        public const float FlowNeedThreshold01 = 0.55f;
        public const int MaxFridgeCapacity = 12;

        public static void TickNeedsDecay(PlayerNeedsState state, float dtSeconds, bool isWorkingMiniGame, bool hasLoFiRadio)
        {
            if (state == null || dtSeconds <= 0f)
                return;

            float workMult = isWorkingMiniGame ? 1.35f : 1.0f;
            state.Energy01 = Math.Clamp(state.Energy01 - EnergyDecayPerSec * workMult * dtSeconds, 0f, 1f);
            state.Hunger01 = Math.Clamp(state.Hunger01 - HungerDecayPerSec * dtSeconds, 0f, 1f);

            float funRate = hasLoFiRadio ? FunDecayPerSec * 0.55f : FunDecayPerSec;
            state.Fun01 = Math.Clamp(state.Fun01 - funRate * dtSeconds, 0f, 1f);
        }

        public static void ApplyMiniGameEffort(PlayerNeedsState state)
        {
            if (state == null)
                return;
            state.Energy01 = Math.Clamp(state.Energy01 - 0.025f, 0f, 1f);
            state.Fun01 = Math.Clamp(state.Fun01 - 0.015f, 0f, 1f);
        }

        public static bool TryBuySnackToFridge(ref int moneyDollars, PlayerNeedsState state, ConvenienceSnackKind kind, out string refusalKey)
        {
            if (state == null)
            {
                refusalKey = "ui.not_enough_money";
                return false;
            }
            if (state.FridgeSnacks == null)
                state.FridgeSnacks = new List<ConvenienceSnackKind>();

            if (state.FridgeSnacks.Count >= MaxFridgeCapacity)
            {
                refusalKey = "convenience.fridge_full";
                return false;
            }

            ConvenienceSnackSpec spec = ConvenienceCatalog.GetSpec(kind);
            if (moneyDollars < spec.CostDollars)
            {
                refusalKey = "ui.not_enough_money";
                return false;
            }

            moneyDollars -= spec.CostDollars;
            state.FridgeSnacks.Add(kind);
            refusalKey = string.Empty;
            return true;
        }

        /// <summary>
        /// Consome da geladeira o lanche mais útil para o estado atual (café se energia baixa; comida mais nutritiva se fome baixa).
        /// </summary>
        public static bool TryConsumeBestSnackFromFridge(PlayerNeedsState state, out ConvenienceSnackKind consumed)
        {
            consumed = ConvenienceSnackKind.InstantNoodles;
            if (state == null || state.FridgeSnacks == null || state.FridgeSnacks.Count == 0)
                return false;

            int bestIdx = 0;
            float bestUtility = float.MinValue;
            float needHunger = 1f - state.Hunger01;
            float needEnergy = 1f - state.Energy01;
            float needFun = 1f - state.Fun01;

            for (int i = 0; i < state.FridgeSnacks.Count; i++)
            {
                ConvenienceSnackSpec spec = ConvenienceCatalog.GetSpec(state.FridgeSnacks[i]);
                float util = spec.HungerRestore01 * (0.4f + needHunger)
                             + spec.EnergyRestore01 * (0.3f + needEnergy)
                             + spec.FunRestore01 * (0.2f + needFun);
                if (util > bestUtility)
                {
                    bestUtility = util;
                    bestIdx = i;
                }
            }

            consumed = state.FridgeSnacks[bestIdx];
            state.FridgeSnacks.RemoveAt(bestIdx);
            ConvenienceSnackSpec chosen = ConvenienceCatalog.GetSpec(consumed);
            state.Hunger01 = Math.Clamp(state.Hunger01 + chosen.HungerRestore01, 0f, 1f);
            state.Energy01 = Math.Clamp(state.Energy01 + chosen.EnergyRestore01, 0f, 1f);
            state.Fun01 = Math.Clamp(state.Fun01 + chosen.FunRestore01, 0f, 1f);
            return true;
        }

        public static void TickBedRest(PlayerNeedsState state, float dtSeconds)
        {
            if (state == null || dtSeconds <= 0f)
                return;
            state.Energy01 = Math.Clamp(state.Energy01 + BedEnergyRestorePerSec * dtSeconds, 0f, 1f);
            state.Fun01 = Math.Clamp(state.Fun01 + 0.03f * dtSeconds, 0f, 1f);
        }

        public static void TickSofaRelax(PlayerNeedsState state, bool hasTvInRoom, float dtSeconds)
        {
            if (state == null || dtSeconds <= 0f)
                return;
            float rate = hasTvInRoom ? SofaTvFunRestorePerSec : SofaOnlyFunRestorePerSec;
            state.Fun01 = Math.Clamp(state.Fun01 + rate * dtSeconds, 0f, 1f);
            state.Energy01 = Math.Clamp(state.Energy01 + 0.04f * dtSeconds, 0f, 1f);
        }

        public static void TickRadioVibe(PlayerNeedsState state, float dtSeconds)
        {
            if (state == null || dtSeconds <= 0f)
                return;
            state.Fun01 = Math.Clamp(state.Fun01 + RadioFunRestorePerSec * dtSeconds, 0f, 1f);
        }

        public static CozyMoodStatus ComputeMoodStatus(PlayerNeedsState state)
        {
            if (state == null)
                return CozyMoodStatus.Balanced;

            if (state.Energy01 < LowNeedThreshold01 && state.Energy01 <= state.Hunger01 && state.Energy01 <= state.Fun01)
                return CozyMoodStatus.NeedEnergy;
            if (state.Hunger01 < LowNeedThreshold01 && state.Hunger01 <= state.Fun01)
                return CozyMoodStatus.NeedFood;
            if (state.Fun01 < LowNeedThreshold01)
                return CozyMoodStatus.NeedFun;

            if (state.Energy01 >= FlowNeedThreshold01
                && state.Hunger01 >= FlowNeedThreshold01
                && state.Fun01 >= FlowNeedThreshold01)
            {
                return CozyMoodStatus.InTheFlow;
            }

            return CozyMoodStatus.Balanced;
        }

        public static float ComputeMovementSpeedMultiplier(PlayerNeedsState state)
        {
            CozyMoodStatus mood = ComputeMoodStatus(state);
            return mood switch
            {
                CozyMoodStatus.InTheFlow => 1.18f,
                CozyMoodStatus.NeedEnergy => 0.72f,
                CozyMoodStatus.NeedFood => 0.78f,
                CozyMoodStatus.NeedFun => 0.84f,
                _ => 1.0f,
            };
        }

        /// <summary>
        /// Vida própria ociosa do boneco do jogador (estilo The Sims): quando o jogador não está clicando,
        /// o personagem vive a rotina dele (lanche na geladeira, cochilo na cama, assistir TV no sofá, curtir o rádio,
        /// olhar a chuva pela janela ou passear), NUNCA executando trabalho de produção do jogador!
        /// </summary>
        public static IdleLifeDecision DecideIdleLifeAction(
            PlayerNeedsState needs,
            IReadOnlyList<PlacedFurnitureItem> placedItems,
            int roomWidth,
            int roomDepth,
            ref uint rngState)
        {
            int fridgeId = FindFirstItemId(placedItems, "fridge", out PlacedFurnitureItem fridgeItem);
            int bedId = FindFirstItemId(placedItems, "bed", out PlacedFurnitureItem bedItem);
            int sofaId = FindFirstItemId(placedItems, "sofa", out PlacedFurnitureItem sofaItem);
            int radioId = FindFirstItemId(placedItems, "lofi_radio", out PlacedFurnitureItem radioItem);

            // 1. Atende necessidades baixas autonomamente se houver móvel correspondente no cômodo
            if (needs != null && needs.Hunger01 < 0.60f && fridgeId > 0 && needs.FridgeStockCount > 0)
            {
                return new IdleLifeDecision(
                    IdleLifeActionKind.EatAtFridge,
                    fridgeId,
                    RoomGridRules.ComputeInteractionCell(in fridgeItem),
                    suggestedDurationSeconds: 3.4f);
            }

            if (needs != null && needs.Energy01 < 0.55f && bedId > 0)
            {
                RoomGridRules.TryResolveInteractionCell(roomWidth, roomDepth, in bedItem, out GridCoord bedCell);
                return new IdleLifeDecision(
                    IdleLifeActionKind.NapOnBed,
                    bedId,
                    bedCell,
                    suggestedDurationSeconds: 5.5f);
            }

            if (needs != null && needs.Fun01 < 0.65f && sofaId > 0)
            {
                return new IdleLifeDecision(
                    IdleLifeActionKind.WatchTvOnSofa,
                    sofaId,
                    RoomGridRules.ComputeInteractionCell(in sofaItem),
                    suggestedDurationSeconds: 5.5f);
            }

            // 2. Quando já está bem, alterna atividades de "viver a vida" no porão (nunca trabalhando!)
            uint roll = NextRng(ref rngState) % 4u;
            if (roll == 0u && sofaId > 0)
            {
                return new IdleLifeDecision(
                    IdleLifeActionKind.WatchTvOnSofa,
                    sofaId,
                    RoomGridRules.ComputeInteractionCell(in sofaItem),
                    suggestedDurationSeconds: 5.0f);
            }

            if (roll == 1u && radioId > 0)
            {
                GridCoord nearRadio = new GridCoord(
                    Math.Clamp(radioItem.Origin.X, 0, Math.Max(0, roomWidth - 1)),
                    Math.Clamp(radioItem.Origin.Z > 0 ? radioItem.Origin.Z - 1 : radioItem.Origin.Z + 1, 0, Math.Max(0, roomDepth - 1)));
                return new IdleLifeDecision(
                    IdleLifeActionKind.VibeByRadio,
                    radioId,
                    nearRadio,
                    suggestedDurationSeconds: 4.5f);
            }

            if (roll == 2u)
            {
                // Olha a chuva pela janelinha norte do porão
                return new IdleLifeDecision(
                    IdleLifeActionKind.LookOutRainWindow,
                    targetFurnitureInstanceId: 0,
                    targetWalkCell: new GridCoord(Math.Max(0, roomWidth / 2), Math.Max(0, roomDepth - 2)),
                    suggestedDurationSeconds: 4.2f);
            }

            // Caminha casualmente por um quadrante livre do piso e alonga
            int wx = (int)(NextRng(ref rngState) % (uint)Math.Max(1, roomWidth - 2)) + 1;
            int wz = (int)(NextRng(ref rngState) % (uint)Math.Max(1, roomDepth - 2)) + 1;
            return new IdleLifeDecision(
                IdleLifeActionKind.WanderAndStretch,
                targetFurnitureInstanceId: 0,
                targetWalkCell: new GridCoord(wx, wz),
                suggestedDurationSeconds: 4.0f);
        }

        static int FindFirstItemId(IReadOnlyList<PlacedFurnitureItem> items, string itemId, out PlacedFurnitureItem found)
        {
            if (items != null)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    if (string.Equals(items[i].ItemId, itemId, StringComparison.Ordinal))
                    {
                        found = items[i];
                        return items[i].InstanceId;
                    }
                }
            }
            found = default;
            return 0;
        }

        static uint NextRng(ref uint state)
        {
            uint x = state == 0u ? 0xA341316Cu : state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            state = x;
            return x;
        }
    }
}
