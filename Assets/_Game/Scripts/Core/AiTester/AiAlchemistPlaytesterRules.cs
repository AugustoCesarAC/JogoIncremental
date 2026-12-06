using System;
using System.Collections.Generic;

namespace JogoIncremental.Core
{
    /// <summary>
    /// Guarda pura para travar o áudio 100% mudo em qualquer execução automatizada (batchmode, -ai-persona, -ai-mute 1, -mute, -nographics).
    /// </summary>
    public static class AutomatedRunAudioRules
    {
        public static bool ShouldForceMuteForCommandLine(IReadOnlyList<string> args, bool isBatchMode)
        {
            if (isBatchMode)
                return true;
            if (args == null || args.Count == 0)
                return false;

            for (int i = 0; i < args.Count; i++)
            {
                string raw = args[i];
                if (string.IsNullOrWhiteSpace(raw))
                    continue;
                string t = raw.Trim();
                if (string.Equals(t, "-mute", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(t, "-noaudio", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(t, "-nographics", StringComparison.OrdinalIgnoreCase)
                    || t.StartsWith("-ai-persona", StringComparison.OrdinalIgnoreCase)
                    || t.StartsWith("-ai-visual-tour", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                if (string.Equals(t, "-ai-mute", StringComparison.OrdinalIgnoreCase))
                {
                    if (i + 1 >= args.Count)
                        return true;
                    string next = (args[i + 1] ?? string.Empty).Trim();
                    if (!string.Equals(next, "0", StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(next, "false", StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }

                if (t.StartsWith("-ai-mute=", StringComparison.OrdinalIgnoreCase))
                {
                    string val = t.Substring("-ai-mute=".Length).Trim();
                    if (!string.Equals(val, "0", StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(val, "false", StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }

    /// <summary>
    /// Regras puras de isolamento da build do AI Tester versus build comercial Release (inspiradas no Loud Money).
    /// </summary>
    public static class AiTesterBuildRules
    {
        public const string AiTesterDefine = "ALQUIMISTA_AI_TESTER";
        public const string McpExcludeDefine = "UNITY_MCP_EXCLUDE_FROM_COMPILATION";
        public const string OutputFolder = "Builds/AiTester";
        public const string ExeName = "JogoIncremental_AiTester.exe";
        public const string ProductName = "JogoIncremental_AiTester";
        public const string BootSceneName = "Boot";

        public static string[] AiTesterExtraDefines() =>
            new[] { AiTesterDefine, McpExcludeDefine };

        public static string[] ReleaseExtraDefines() =>
            new[] { McpExcludeDefine };

        public static bool IsEditorOnlyMcpAssemblyPath(string assemblyPath)
        {
            if (string.IsNullOrEmpty(assemblyPath))
                return false;

            string norm = assemblyPath.Replace('\\', '/');
            if (norm.IndexOf("/Plugins/NuGet/", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;

            string file = System.IO.Path.GetFileName(norm);
            return file.StartsWith("McpPlugin", StringComparison.OrdinalIgnoreCase)
                   || file.StartsWith("Microsoft.CodeAnalysis", StringComparison.OrdinalIgnoreCase)
                   || file.StartsWith("Microsoft.AspNetCore", StringComparison.OrdinalIgnoreCase)
                   || file.StartsWith("ReflectorNet", StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// As 5 Personas Evolutivas da IA Jogadora do Alquimista Urbano Lo-Fi.
    /// </summary>
    public enum AiAlchemistPersona : byte
    {
        Novato = 0,
        Artesao = 1,
        Magnata = 2,
        Ganancioso = 3,
        Caotico = 4,
    }

    public readonly struct AiPersonaProfile
    {
        public readonly AiAlchemistPersona Persona;
        public readonly float ActionIntervalSeconds;
        public readonly float BaseMiniGameAccuracy01;
        public readonly float AccuracyJitter01;
        public readonly bool PrioritizesQualityStations;
        public readonly bool PrioritizesAutomation;
        public readonly bool OverloadsWattsAndSmellFirst;
        public readonly float ChaosFuzzRate01;
        public readonly string Description;

        public AiPersonaProfile(
            AiAlchemistPersona persona,
            float actionIntervalSeconds,
            float baseMiniGameAccuracy01,
            float accuracyJitter01,
            bool prioritizesQualityStations,
            bool prioritizesAutomation,
            bool overloadsWattsAndSmellFirst,
            float chaosFuzzRate01,
            string description)
        {
            Persona = persona;
            ActionIntervalSeconds = actionIntervalSeconds;
            BaseMiniGameAccuracy01 = baseMiniGameAccuracy01;
            AccuracyJitter01 = accuracyJitter01;
            PrioritizesQualityStations = prioritizesQualityStations;
            PrioritizesAutomation = prioritizesAutomation;
            OverloadsWattsAndSmellFirst = overloadsWattsAndSmellFirst;
            ChaosFuzzRate01 = chaosFuzzRate01;
            Description = description;
        }
    }

    /// <summary>
    /// Catálogo evolutivo de mecânicas auditadas pela IA Playtester.
    /// Conforme novos marcos entram (Comestíveis, Novos Mundos, Prestígio), novas constantes entram aqui
    /// para medir a Amplitude Mecânica exercitada pelas 5 personas em background!
    /// </summary>
    public static class AiMechanicCatalog
    {
        public const string BuyGridItem = "BuyGridItem";
        public const string RotatePlacement = "RotatePlacement";
        public const string InvalidGridGuardTested = "InvalidGridGuardTested";
        public const string MiniScenePlant = "MiniScenePlant";
        public const string MiniSceneWater = "MiniSceneWater";
        public const string MiniSceneHarvest = "MiniSceneHarvest";
        public const string MiniSceneCureA = "MiniSceneCureA";
        public const string MiniSceneInfuseS = "MiniSceneInfuseS";
        public const string MiniScenePackZip = "MiniScenePackZip";
        public const string PhoneDeliverOrder = "PhoneDeliverOrder";
        public const string HireOperator = "HireOperator";
        public const string LampSynergyActive = "LampSynergyActive";
        public const string RadioBoostActive = "RadioBoostActive";
        public const string RiskMitigated = "RiskMitigated";
        public const string ReachedGradeSPlus = "ReachedGradeSPlus";
        public const string VisitAlleyScreen = "VisitAlleyScreen";
        public const string AlleyHandoffMiniScene = "AlleyHandoffMiniScene";
        public const string ExecutePrestigeReset = "ExecutePrestigeReset";
        public const string UnlockGrimoireTalent = "UnlockGrimoireTalent";
        public const string OperatorUsesAlchemistTemplate = "OperatorUsesAlchemistTemplate";

        public static readonly string[] Marco1RequiredMechanics =
        {
            BuyGridItem,
            RotatePlacement,
            InvalidGridGuardTested,
            MiniScenePlant,
            MiniSceneWater,
            MiniSceneHarvest,
            MiniSceneCureA,
            MiniSceneInfuseS,
            MiniScenePackZip,
            PhoneDeliverOrder,
            HireOperator,
            LampSynergyActive,
            RadioBoostActive,
            RiskMitigated,
            ReachedGradeSPlus,
            VisitAlleyScreen,
            AlleyHandoffMiniScene,
            ExecutePrestigeReset,
            UnlockGrimoireTalent,
            OperatorUsesAlchemistTemplate,
        };
    }

    public enum AiHighLevelActionKind : byte
    {
        WaitGrowth = 0,
        ResetTrippedBreaker = 1,
        BuyAndPlaceItem = 2,
        PlantEmptyPot = 3,
        WaterHalfGrownPot = 4,
        HarvestReadyPot = 5,
        CureRawBatch = 6,
        InfuseCuredBatch = 7,
        PackReadyBatch = 8,
        DeliverPhoneOrder = 9,
        HireBotanistOperator = 10,
        FuzzInvalidGridPlacement = 11,
        FuzzOpenCloseModal = 12,
        DeliverInAlleyScreen = 13,
        ExecutePrestigeAndUnlockTalents = 14,
    }

    public readonly struct AiDecision
    {
        public readonly AiHighLevelActionKind Action;
        public readonly BasementItemKind ItemToBuy;
        public readonly int TargetPotInstanceId;
        public readonly int TargetBatchId;
        public readonly int TargetOrderIndex;

        public AiDecision(
            AiHighLevelActionKind action,
            BasementItemKind itemToBuy = BasementItemKind.ClayPot,
            int targetPotInstanceId = 0,
            int targetBatchId = 0,
            int targetOrderIndex = 0)
        {
            Action = action;
            ItemToBuy = itemToBuy;
            TargetPotInstanceId = targetPotInstanceId;
            TargetBatchId = targetBatchId;
            TargetOrderIndex = targetOrderIndex;
        }
    }

    /// <summary>
    /// Cérebro evolutivo de Utility AI + avaliador de saúde de sessão (zero UnityEngine).
    /// </summary>
    public static class AiAlchemistPlaytesterRules
    {
        static readonly AiPersonaProfile[] Profiles =
        {
            new AiPersonaProfile(
                AiAlchemistPersona.Novato,
                actionIntervalSeconds: 0.55f,
                baseMiniGameAccuracy01: 0.62f,
                accuracyJitter01: 0.14f,
                prioritizesQualityStations: false,
                prioritizesAutomation: false,
                overloadsWattsAndSmellFirst: false,
                chaosFuzzRate01: 0.04f,
                description: "Iniciante lento: erra um pouco nas mini-cenas (graus C/B), compra vasos simples e valida se a economia inicial nunca trava."),
            new AiPersonaProfile(
                AiAlchemistPersona.Artesao,
                actionIntervalSeconds: 0.28f,
                baseMiniGameAccuracy01: 0.98f,
                accuracyJitter01: 0.02f,
                prioritizesQualityStations: true,
                prioritizesAutomation: false,
                overloadsWattsAndSmellFirst: false,
                chaosFuzzRate01: 0.0f,
                description: "Mestre da escada D->B->A->S->S+: compra Varal de Cura + Infusor + Luz UV e executa mini-games perfeitos até S+."),
            new AiPersonaProfile(
                AiAlchemistPersona.Magnata,
                actionIntervalSeconds: 0.25f,
                baseMiniGameAccuracy01: 0.85f,
                accuracyJitter01: 0.06f,
                prioritizesQualityStations: true,
                prioritizesAutomation: true,
                overloadsWattsAndSmellFirst: false,
                chaosFuzzRate01: 0.0f,
                description: "Foco em escala: compra Rádio Lo-Fi, múltiplos vasos, contrata logo o Operador Téo e maximiza lucro por minuto."),
            new AiPersonaProfile(
                AiAlchemistPersona.Ganancioso,
                actionIntervalSeconds: 0.26f,
                baseMiniGameAccuracy01: 0.82f,
                accuracyJitter01: 0.08f,
                prioritizesQualityStations: false,
                prioritizesAutomation: true,
                overloadsWattsAndSmellFirst: true,
                chaosFuzzRate01: 0.05f,
                description: "Estressador de Riscos Cozy: empilha Luzes UV e Vasos para forçar queda de disjuntor e alerta de cheiro, e depois mitiga com Filtro."),
            new AiPersonaProfile(
                AiAlchemistPersona.Caotico,
                actionIntervalSeconds: 0.22f,
                baseMiniGameAccuracy01: 0.76f,
                accuracyJitter01: 0.22f,
                prioritizesQualityStations: true,
                prioritizesAutomation: true,
                overloadsWattsAndSmellFirst: false,
                chaosFuzzRate01: 0.24f,
                description: "Fuzzer de borda: testa colocações inválidas na porta/frente de estações, gira móveis 90° e abre/fecha modais com Esc."),
        };

        public static AiPersonaProfile GetProfile(AiAlchemistPersona persona)
        {
            int idx = (int)persona;
            if (idx < 0 || idx >= Profiles.Length)
                return Profiles[0];
            return Profiles[idx];
        }

        public static bool TryParsePersona(string raw, out AiAlchemistPersona persona)
        {
            persona = AiAlchemistPersona.Artesao;
            if (string.IsNullOrWhiteSpace(raw))
                return false;

            string clean = raw.Trim().ToLowerInvariant();
            switch (clean)
            {
                case "novato":
                    persona = AiAlchemistPersona.Novato;
                    return true;
                case "artesao":
                case "artesão":
                case "tatico":
                    persona = AiAlchemistPersona.Artesao;
                    return true;
                case "magnata":
                case "imperio":
                    persona = AiAlchemistPersona.Magnata;
                    return true;
                case "ganancioso":
                case "risco":
                    persona = AiAlchemistPersona.Ganancioso;
                    return true;
                case "caotico":
                case "caótico":
                case "caos":
                    persona = AiAlchemistPersona.Caotico;
                    return true;
                default:
                    return Enum.TryParse(raw.Trim(), ignoreCase: true, out persona);
            }
        }

        public static uint NextXorShift32(ref uint rngState)
        {
            uint x = rngState == 0u ? 0x9E3779B9u : rngState;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            rngState = x;
            return x;
        }

        public static float NextFloat01(ref uint rngState) =>
            (NextXorShift32(ref rngState) & 0x00FFFFFFu) / 16777215f;

        public static float SampleMiniGameAccuracy01(in AiPersonaProfile profile, ref uint rngState)
        {
            float centered = (NextFloat01(ref rngState) * 2f) - 1f;
            return Math.Clamp(profile.BaseMiniGameAccuracy01 + centered * profile.AccuracyJitter01, 0.25f, 1.0f);
        }

        /// <summary>
        /// Cérebro principal: decide a próxima ação do jogador simulado a partir do estado real do Porão.
        /// </summary>
        public static AiDecision DecideNextAction(
            in AiPersonaProfile profile,
            BasementWorldState world,
            in RoomRiskSnapshot currentRisk,
            bool breakerCurrentlyTripped,
            ref uint rngState)
        {
            if (world == null)
                return new AiDecision(AiHighLevelActionKind.WaitGrowth);

            // 1. Se o disjuntor caiu, religa imediatamente para não travar crescimento!
            if (breakerCurrentlyTripped || currentRisk.ActiveAlert == CozyRiskAlert.BreakerTripped)
                return new AiDecision(AiHighLevelActionKind.ResetTrippedBreaker);

            // 2. Fuzzing controlado na persona Caótico (testa guarda de grid e cancelamento de modal sem quebrar progresso).
            if (profile.ChaosFuzzRate01 > 0f && NextFloat01(ref rngState) < profile.ChaosFuzzRate01)
            {
                return NextFloat01(ref rngState) < 0.55f
                    ? new AiDecision(AiHighLevelActionKind.FuzzInvalidGridPlacement)
                    : new AiDecision(AiHighLevelActionKind.FuzzOpenCloseModal);
            }

            // 3. Se houver alerta de cheiro (Síndico curioso) e dinheiro para Filtro de Carvão, mitiga!
            int filterCost = BasementCatalog.GetSpec(BasementItemKind.CarbonFilter).CostDollars;
            if (currentRisk.ActiveAlert == CozyRiskAlert.NeighborCurious && world.MoneyDollars >= filterCost)
                return new AiDecision(AiHighLevelActionKind.BuyAndPlaceItem, itemToBuy: BasementItemKind.CarbonFilter);

            // 3.5. Se atingiu o marco de Prestígio pela 1ª vez na sessão (Magnata ou Artesão), executa Prestígio e compra talentos no Grimório!
            if ((profile.PrioritizesAutomation || profile.PrioritizesQualityStations)
                && world.PrestigeCount == 0
                && GrimoirePrestigeRules.CanPrestige(world.RunNetWorthEarnedDollars, discoveredRecipesCount: 1, world.PrestigeCount))
            {
                return new AiDecision(AiHighLevelActionKind.ExecutePrestigeAndUnlockTalents);
            }

            // 4. Entregar pedidos prontos (alternando entre Entrega Rápida no Celular e Entrega Presencial no Beco +30%!)
            int packagedCount = CountBatchesInStage(world.Batches, BatchStage.Packaged);
            if (packagedCount > 0 && world.ActiveOrders != null)
            {
                for (int i = 0; i < world.ActiveOrders.Count; i++)
                {
                    ClientPhoneOrder order = world.ActiveOrders[i];
                    if (order != null && packagedCount >= order.RequiredCount)
                    {
                        bool goAlley = NextFloat01(ref rngState) < 0.55f;
                        return new AiDecision(
                            goAlley ? AiHighLevelActionKind.DeliverInAlleyScreen : AiHighLevelActionKind.DeliverPhoneOrder,
                            targetOrderIndex: i);
                    }
                }
            }

            // 5. Investimentos estratégicos conforme a Persona!
            if (TryDecideStrategicPurchase(in profile, world, out AiDecision buyDecision))
                return buyDecision;

            bool hasCuringRack = CountPlacedKind(world.PlacedItems, "curing_rack") > 0;
            bool hasInfuser = CountPlacedKind(world.PlacedItems, "terpene_infuser") > 0;
            bool hasBench = CountPlacedKind(world.PlacedItems, "packing_bench") > 0;

            // 6. Pipeline de Refinamento & Embalagem (B -> A -> S/S+ -> Pacote)!
            if (world.Batches != null)
            {
                if (hasCuringRack)
                {
                    for (int i = 0; i < world.Batches.Count; i++)
                    {
                        if (world.Batches[i].Stage == BatchStage.RawHarvest)
                            return new AiDecision(AiHighLevelActionKind.CureRawBatch, targetBatchId: world.Batches[i].BatchId);
                    }
                }

                if (hasInfuser)
                {
                    for (int i = 0; i < world.Batches.Count; i++)
                    {
                        if (world.Batches[i].Stage == BatchStage.Cured)
                            return new AiDecision(AiHighLevelActionKind.InfuseCuredBatch, targetBatchId: world.Batches[i].BatchId);
                    }
                }

                if (hasBench)
                {
                    for (int i = 0; i < world.Batches.Count; i++)
                    {
                        BatchStage st = world.Batches[i].Stage;
                        if (st == BatchStage.Packaged)
                            continue;
                        if (st == BatchStage.Infused
                            || (st == BatchStage.Cured && !hasInfuser)
                            || (st == BatchStage.RawHarvest && !hasCuringRack))
                        {
                            return new AiDecision(AiHighLevelActionKind.PackReadyBatch, targetBatchId: world.Batches[i].BatchId);
                        }
                    }
                }
            }

            // 7. Cuidar dos Vasos (Colher -> Regar -> Plantar)
            if (world.Pots != null)
            {
                for (int i = 0; i < world.Pots.Count; i++)
                {
                    if (world.Pots[i].Phase == PotPhase.ReadyToHarvest)
                        return new AiDecision(AiHighLevelActionKind.HarvestReadyPot, targetPotInstanceId: world.Pots[i].InstanceId);
                }

                for (int i = 0; i < world.Pots.Count; i++)
                {
                    if (world.Pots[i].IsWaitingForWater)
                        return new AiDecision(AiHighLevelActionKind.WaterHalfGrownPot, targetPotInstanceId: world.Pots[i].InstanceId);
                }

                for (int i = 0; i < world.Pots.Count; i++)
                {
                    if (world.Pots[i].Phase == PotPhase.Empty)
                        return new AiDecision(AiHighLevelActionKind.PlantEmptyPot, targetPotInstanceId: world.Pots[i].InstanceId);
                }
            }

            return new AiDecision(AiHighLevelActionKind.WaitGrowth);
        }

        static bool TryDecideStrategicPurchase(
            in AiPersonaProfile profile,
            BasementWorldState world,
            out AiDecision decision)
        {
            int money = world.MoneyDollars;
            int pots = CountPlacedKind(world.PlacedItems, "pot_clay");
            int lamps = CountPlacedKind(world.PlacedItems, "grow_lamp_uv");
            int racks = CountPlacedKind(world.PlacedItems, "curing_rack");
            int infusers = CountPlacedKind(world.PlacedItems, "terpene_infuser");
            int radios = CountPlacedKind(world.PlacedItems, "lofi_radio");
            int benches = CountPlacedKind(world.PlacedItems, "packing_bench");

            if (benches == 0 && money >= BasementCatalog.GetSpec(BasementItemKind.PackingBench).CostDollars)
            {
                decision = new AiDecision(AiHighLevelActionKind.BuyAndPlaceItem, BasementItemKind.PackingBench);
                return true;
            }

            if (pots == 0 && money >= BasementCatalog.GetSpec(BasementItemKind.ClayPot).CostDollars)
            {
                decision = new AiDecision(AiHighLevelActionKind.BuyAndPlaceItem, BasementItemKind.ClayPot);
                return true;
            }

            // Garante que TODO vaso no cômodo tenha uma Luminária UV diretamente em cima (sem UV em cima a planta não cresce!)
            if (lamps < pots && money >= 65)
            {
                decision = new AiDecision(AiHighLevelActionKind.BuyAndPlaceItem, BasementItemKind.UvGrowLamp);
                return true;
            }

            // Ganancioso força carga de luzes/vasos cedo para testar os alertas de Watts e Cheiro!
            if (profile.OverloadsWattsAndSmellFirst)
            {
                if (pots < 4 && money >= 40)
                {
                    decision = new AiDecision(AiHighLevelActionKind.BuyAndPlaceItem, BasementItemKind.ClayPot);
                    return true;
                }
                if (lamps < 4 && money >= 65)
                {
                    decision = new AiDecision(AiHighLevelActionKind.BuyAndPlaceItem, BasementItemKind.UvGrowLamp);
                    return true;
                }
            }

            if (lamps == 0 && money >= 65)
            {
                decision = new AiDecision(AiHighLevelActionKind.BuyAndPlaceItem, BasementItemKind.UvGrowLamp);
                return true;
            }

            if (radios == 0 && (profile.PrioritizesAutomation || money >= 140) && money >= 45)
            {
                decision = new AiDecision(AiHighLevelActionKind.BuyAndPlaceItem, BasementItemKind.LoFiRadio);
                return true;
            }

            if (profile.PrioritizesAutomation && !world.HasHiredOperator && money >= BasementSliceRules.HireCostDollars)
            {
                decision = new AiDecision(AiHighLevelActionKind.HireBotanistOperator);
                return true;
            }

            if (profile.PrioritizesQualityStations)
            {
                if (racks == 0 && money >= 110)
                {
                    decision = new AiDecision(AiHighLevelActionKind.BuyAndPlaceItem, BasementItemKind.CuringRack);
                    return true;
                }
                if (infusers == 0 && racks > 0 && money >= 190)
                {
                    decision = new AiDecision(AiHighLevelActionKind.BuyAndPlaceItem, BasementItemKind.TerpeneInfuser);
                    return true;
                }
            }

            if (pots < 2 && money >= 85)
            {
                decision = new AiDecision(AiHighLevelActionKind.BuyAndPlaceItem, BasementItemKind.ClayPot);
                return true;
            }

            if (!world.HasHiredOperator && money >= BasementSliceRules.HireCostDollars + 60)
            {
                decision = new AiDecision(AiHighLevelActionKind.HireBotanistOperator);
                return true;
            }

            decision = default;
            return false;
        }

        /// <summary>
        /// Procura determinística de célula livre (e rotação 0..3) na matriz do cômodo que respeite todas as regras de RoomGridRules,
        /// priorizando ficar perto de vasos existentes quando for Luz UV!
        /// </summary>
        public static bool TryFindValidPlacementOnGrid(
            int roomWidth,
            int roomDepth,
            GridCoord doorCell,
            BasementItemKind kind,
            int nextInstanceId,
            IReadOnlyList<PlacedFurnitureItem> existingItems,
            bool preferRotated,
            out PlacedFurnitureItem validPlacement)
        {
            BasementItemSpec spec = BasementCatalog.GetSpec(kind);
            int startRot = preferRotated ? 1 : 0;

            GridCoord anchor = new GridCoord(roomWidth / 2, roomDepth / 2);
            if (kind == BasementItemKind.UvGrowLamp && existingItems != null)
            {
                // Prioriza encaixar a Luminária UV diretamente sobre um Vaso que ainda esteja sem UV!
                bool foundUnlitPot = false;
                for (int i = 0; i < existingItems.Count; i++)
                {
                    if (existingItems[i].ItemId == "pot_clay"
                        && !BasementSliceRules.HasDirectOverheadUvLamp(existingItems[i].Origin, existingItems))
                    {
                        anchor = existingItems[i].Origin;
                        foundUnlitPot = true;
                        break;
                    }
                }
                if (!foundUnlitPot)
                {
                    for (int i = 0; i < existingItems.Count; i++)
                    {
                        if (existingItems[i].ItemId == "pot_clay")
                        {
                            anchor = existingItems[i].Origin;
                            break;
                        }
                    }
                }
            }

            bool found = false;
            int bestDist = int.MaxValue;
            PlacedFurnitureItem best = default;

            for (int rStep = 0; rStep < 4; rStep++)
            {
                int rot = (startRot + rStep) % 4;
                for (int z = 0; z < roomDepth; z++)
                {
                    for (int x = 0; x < roomWidth; x++)
                    {
                        var coord = new GridCoord(x, z);
                        PlacedFurnitureItem cand = spec.ToPlacedItem(nextInstanceId, coord, rot);
                        if (!RoomGridRules.CanPlaceItem(roomWidth, roomDepth, doorCell, in cand, existingItems, out _))
                            continue;

                        int dist = coord.ManhattanDistanceTo(anchor);
                        if (!found || dist < bestDist)
                        {
                            found = true;
                            bestDist = dist;
                            best = cand;
                        }
                    }
                }

                if (found)
                    break;
            }

            validPlacement = best;
            return found;
        }

        public static float ComputeMechanicCoverage01(ISet<string> observedMechanics)
        {
            if (observedMechanics == null || observedMechanics.Count == 0)
                return 0f;

            int hit = 0;
            string[] req = AiMechanicCatalog.Marco1RequiredMechanics;
            for (int i = 0; i < req.Length; i++)
            {
                if (observedMechanics.Contains(req[i]))
                    hit++;
            }

            return (float)hit / req.Length;
        }

        static int CountPlacedKind(IReadOnlyList<PlacedFurnitureItem> items, string itemId)
        {
            if (items == null) return 0;
            int c = 0;
            for (int i = 0; i < items.Count; i++)
            {
                if (string.Equals(items[i].ItemId, itemId, StringComparison.Ordinal))
                    c++;
            }
            return c;
        }

        static int CountBatchesInStage(IReadOnlyList<ProductBatch> batches, BatchStage stage)
        {
            if (batches == null) return 0;
            int c = 0;
            for (int i = 0; i < batches.Count; i++)
            {
                if (batches[i].Stage == stage)
                    c++;
            }
            return c;
        }
    }
}
