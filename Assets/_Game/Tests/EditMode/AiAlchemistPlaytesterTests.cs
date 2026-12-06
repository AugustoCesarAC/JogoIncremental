using System;
using System.Collections.Generic;
using JogoIncremental.Core;
using NUnit.Framework;

namespace JogoIncremental.Tests
{
    [TestFixture]
    public class AiAlchemistPlaytesterTests
    {
        [Test]
        public void AutomatedRunAudioRules_MutesBatchModeAndAiFlags_AllowsNormalPlay()
        {
            Assert.IsFalse(AutomatedRunAudioRules.ShouldForceMuteForCommandLine(Array.Empty<string>(), isBatchMode: false));
            Assert.IsFalse(AutomatedRunAudioRules.ShouldForceMuteForCommandLine(new[] { "-save", "slot_1" }, isBatchMode: false));
            Assert.IsFalse(AutomatedRunAudioRules.ShouldForceMuteForCommandLine(new[] { "-ai-mute", "0" }, isBatchMode: false));
            Assert.IsFalse(AutomatedRunAudioRules.ShouldForceMuteForCommandLine(new[] { "-ai-mute=false" }, isBatchMode: false));

            Assert.IsTrue(AutomatedRunAudioRules.ShouldForceMuteForCommandLine(null, isBatchMode: true));
            Assert.IsTrue(AutomatedRunAudioRules.ShouldForceMuteForCommandLine(new[] { "-mute" }, isBatchMode: false));
            Assert.IsTrue(AutomatedRunAudioRules.ShouldForceMuteForCommandLine(new[] { "-noaudio" }, isBatchMode: false));
            Assert.IsTrue(AutomatedRunAudioRules.ShouldForceMuteForCommandLine(new[] { "-nographics" }, isBatchMode: false));
            Assert.IsTrue(AutomatedRunAudioRules.ShouldForceMuteForCommandLine(new[] { "-ai-persona", "Artesao" }, isBatchMode: false));
            Assert.IsTrue(AutomatedRunAudioRules.ShouldForceMuteForCommandLine(new[] { "-ai-persona=Novato" }, isBatchMode: false));
            Assert.IsTrue(AutomatedRunAudioRules.ShouldForceMuteForCommandLine(new[] { "-ai-mute", "1" }, isBatchMode: false));
            Assert.IsTrue(AutomatedRunAudioRules.ShouldForceMuteForCommandLine(new[] { "-ai-mute=true" }, isBatchMode: false));
        }

        [Test]
        public void AiTesterBuildRules_IsolatesAiDefineFromRelease_AndFiltersMcpNugetDlls()
        {
            string[] aiDefines = AiTesterBuildRules.AiTesterExtraDefines();
            string[] releaseDefines = AiTesterBuildRules.ReleaseExtraDefines();

            Assert.Contains(AiTesterBuildRules.AiTesterDefine, aiDefines);
            Assert.Contains(AiTesterBuildRules.McpExcludeDefine, aiDefines);

            CollectionAssert.DoesNotContain(releaseDefines, AiTesterBuildRules.AiTesterDefine);
            Assert.Contains(AiTesterBuildRules.McpExcludeDefine, releaseDefines);

            Assert.IsTrue(AiTesterBuildRules.IsEditorOnlyMcpAssemblyPath("Assets/Plugins/NuGet/Newtonsoft.Json.dll"));
            Assert.IsTrue(AiTesterBuildRules.IsEditorOnlyMcpAssemblyPath(@"C:\Proj\Library\ScriptAssemblies\McpPlugin.dll"));
            Assert.IsTrue(AiTesterBuildRules.IsEditorOnlyMcpAssemblyPath("Packages/mcp/Microsoft.CodeAnalysis.CSharp.dll"));
            Assert.IsTrue(AiTesterBuildRules.IsEditorOnlyMcpAssemblyPath("Packages/mcp/Microsoft.AspNetCore.Http.dll"));
            Assert.IsTrue(AiTesterBuildRules.IsEditorOnlyMcpAssemblyPath("Assets/Plugins/ReflectorNet.dll"));

            Assert.IsFalse(AiTesterBuildRules.IsEditorOnlyMcpAssemblyPath(null));
            Assert.IsFalse(AiTesterBuildRules.IsEditorOnlyMcpAssemblyPath(string.Empty));
            Assert.IsFalse(AiTesterBuildRules.IsEditorOnlyMcpAssemblyPath("Library/ScriptAssemblies/Game.Runtime.dll"));
            Assert.IsFalse(AiTesterBuildRules.IsEditorOnlyMcpAssemblyPath("Library/ScriptAssemblies/Game.Core.dll"));
        }

        [Test]
        public void AllFivePersonas_SimulateFullAutonomousSession_ZeroDeadlocks_AndFullMechanicCoverage()
        {
            var allObservedMechanics = new HashSet<string>(StringComparer.Ordinal);
            AiAlchemistPersona[] personas =
            {
                AiAlchemistPersona.Novato,
                AiAlchemistPersona.Artesao,
                AiAlchemistPersona.Magnata,
                AiAlchemistPersona.Ganancioso,
                AiAlchemistPersona.Caotico,
            };

            for (int p = 0; p < personas.Length; p++)
            {
                PersonaSimResult sim = SimulatePureSession(personas[p], steps: 350, seed: 260u + (uint)p * 37u);

                Assert.GreaterOrEqual(sim.MinMoneySeen, 0, $"Persona {personas[p]} ficou com dinheiro negativo.");
                Assert.GreaterOrEqual(sim.OrdersDelivered, 2, $"Persona {personas[p]} não entregou pedidos suficientes (possível deadlock).");
                Assert.Less(sim.MaxStallSteps, 60, $"Persona {personas[p]} ficou estagnada tempo demais ({sim.MaxStallSteps} passos).");

                if (personas[p] == AiAlchemistPersona.Artesao)
                {
                    Assert.GreaterOrEqual(
                        sim.HighestGrade,
                        CraftGrade.S,
                        "Artesão precisa alcançar pelo menos S/S+.");
                    Assert.AreEqual(CraftGrade.SPlus, sim.HighestGrade, "Artesão deve alcançar S+.");
                }

                if (personas[p] == AiAlchemistPersona.Magnata)
                {
                    Assert.IsTrue(sim.HasHiredOperator, "Magnata deve contratar o Operador Téo.");
                }

                if (personas[p] == AiAlchemistPersona.Ganancioso)
                {
                    Assert.IsTrue(sim.SawOverloadOrSmellAlert, "Ganancioso deve disparar sobrecarga de Watts ou alerta de cheiro.");
                    Assert.IsTrue(sim.MitigatedRisk, "Ganancioso deve mitigar risco com disjuntor ou Filtro de Carvão.");
                }

                foreach (string m in sim.MechanicsHit)
                    allObservedMechanics.Add(m);
            }

            float coverage = AiAlchemistPlaytesterRules.ComputeMechanicCoverage01(allObservedMechanics);
            Assert.AreEqual(1.0f, coverage, 1e-5f,
                $"Conjunto das 5 personas deve cobrir 100% das {AiMechanicCatalog.Marco1RequiredMechanics.Length} mecânicas do Marco 1. Cobertas: " +
                string.Join(", ", allObservedMechanics));
        }

        [Test]
        public void AiEvolutionAndFunRules_ScoresThirtySecondToy_AndDetectsMechanicRegression()
        {
            // Brinquedo de 30 Segundos: <= 28s = 100 pts, >= 65s = 25 pts, inválido <= 0s = 0 pts, intermediário decai linearmente
            Assert.AreEqual(0f, AiEvolutionAndFunRules.EvaluateThirtySecondToyScore(0f), 1e-4f);
            Assert.AreEqual(0f, AiEvolutionAndFunRules.EvaluateThirtySecondToyScore(float.NaN), 1e-4f);
            Assert.AreEqual(100f, AiEvolutionAndFunRules.EvaluateThirtySecondToyScore(24f), 1e-4f);
            Assert.AreEqual(100f, AiEvolutionAndFunRules.EvaluateThirtySecondToyScore(AiEvolutionAndFunRules.IdealFirstHarvestGameSeconds), 1e-4f);
            Assert.AreEqual(25f, AiEvolutionAndFunRules.EvaluateThirtySecondToyScore(AiEvolutionAndFunRules.SlowFirstHarvestGameSeconds), 1e-4f);
            float midToyScore = AiEvolutionAndFunRules.EvaluateThirtySecondToyScore(46.5f);
            Assert.Greater(midToyScore, 25f);
            Assert.Less(midToyScore, 100f);

            // Regressão evolutiva: quando todas as mecânicas anteriores permanecem, não há regressão
            var fullSet = new HashSet<string>(AiMechanicCatalog.Marco1RequiredMechanics, StringComparer.Ordinal);
            Assert.IsFalse(AiEvolutionAndFunRules.DetectEvolutionRegression(
                AiMechanicCatalog.Marco1RequiredMechanics,
                fullSet,
                out List<string> noRegression));
            Assert.IsEmpty(noRegression);

            // Se alguma mecânica antiga sumir, retorna true e lista exatamente o nome da mecânica perdida
            var brokenSet = new HashSet<string>(AiMechanicCatalog.Marco1RequiredMechanics, StringComparer.Ordinal);
            brokenSet.Remove(AiMechanicCatalog.MiniSceneCureA);
            brokenSet.Remove(AiMechanicCatalog.ExecutePrestigeReset);

            Assert.IsTrue(AiEvolutionAndFunRules.DetectEvolutionRegression(
                AiMechanicCatalog.Marco1RequiredMechanics,
                brokenSet,
                out List<string> regressed));
            CollectionAssert.AreEquivalent(
                new[] { AiMechanicCatalog.ExecutePrestigeReset, AiMechanicCatalog.MiniSceneCureA },
                regressed);

            // Saúde global da bateria: saudável = 100, com regressão perde 35 pts e sinaliza HasEvolutionRegression
            AiFunAndEvolutionReport healthy = AiEvolutionAndFunRules.EvaluateBatteryHealth(
                fastestFirstHarvestGameSeconds: 22f,
                rawPotNeverExceededB: true,
                artisanReachedSPlus: true,
                prestigeExecutedSuccessfully: true,
                combinedMechanicsHit: fullSet,
                requiredMechanicsCatalog: AiMechanicCatalog.Marco1RequiredMechanics,
                previousRoundMechanics: AiMechanicCatalog.Marco1RequiredMechanics);

            Assert.IsFalse(healthy.HasEvolutionRegression);
            Assert.IsEmpty(healthy.RegressedMechanics);
            Assert.AreEqual(1.0f, healthy.MechanicCoverage01, 1e-4f);
            Assert.AreEqual(100f, healthy.FirstHarvestToyScore0To100, 1e-4f);
            Assert.AreEqual(100f, healthy.QualityLadderScore0To100, 1e-4f);
            Assert.AreEqual(100f, healthy.OverallFunAndHealthScore0To100, 1e-4f);

            AiFunAndEvolutionReport degraded = AiEvolutionAndFunRules.EvaluateBatteryHealth(
                fastestFirstHarvestGameSeconds: 22f,
                rawPotNeverExceededB: true,
                artisanReachedSPlus: true,
                prestigeExecutedSuccessfully: true,
                combinedMechanicsHit: brokenSet,
                requiredMechanicsCatalog: AiMechanicCatalog.Marco1RequiredMechanics,
                previousRoundMechanics: AiMechanicCatalog.Marco1RequiredMechanics);

            Assert.IsTrue(degraded.HasEvolutionRegression);
            CollectionAssert.Contains(degraded.RegressedMechanics, AiMechanicCatalog.MiniSceneCureA);
            Assert.Less(degraded.OverallFunAndHealthScore0To100, healthy.OverallFunAndHealthScore0To100 - 30f);
        }

        sealed class PersonaSimResult
        {
            public int MinMoneySeen = int.MaxValue;
            public int OrdersDelivered;
            public int MaxStallSteps;
            public CraftGrade HighestGrade = CraftGrade.D;
            public bool HasHiredOperator;
            public bool SawOverloadOrSmellAlert;
            public bool MitigatedRisk;
            public readonly HashSet<string> MechanicsHit = new HashSet<string>(StringComparer.Ordinal);
        }

        static PersonaSimResult SimulatePureSession(AiAlchemistPersona persona, int steps, uint seed)
        {
            AiPersonaProfile profile = AiAlchemistPlaytesterRules.GetProfile(persona);
            uint rng = seed;
            var result = new PersonaSimResult();

            var world = new BasementWorldState { MoneyDollars = 150, RunNetWorthEarnedDollars = 150 };
            int nextInstanceId = 1;
            int nextBatchId = 1;
            int nextOrderId = 1;

            ResetStarterBasementFurniture(world, ref nextInstanceId, ref nextOrderId);

            float breakerCapacityWatts = 520f;
            bool breakerTripped = false;
            float operatorTimer = 0f;
            CraftGrade bestManualGrade = CraftGrade.C;
            const float stepDt = 0.55f;

            string lastSig = string.Empty;
            int stallSteps = 0;

            for (int step = 0; step < steps; step++)
            {
                RoomRiskSnapshot risk = BasementSliceRules.EvaluateBasementRisk(
                    world.PlacedItems,
                    world.Pots,
                    breakerCapacityWatts,
                    world.StreetHeat01);

                if (risk.ActiveAlert == CozyRiskAlert.BreakerTripped || risk.ActiveAlert == CozyRiskAlert.NeighborCurious)
                    result.SawOverloadOrSmellAlert = true;

                if (!breakerTripped && risk.ActiveAlert == CozyRiskAlert.BreakerTripped)
                    breakerTripped = true;

                world.StreetHeat01 = Math.Max(0f, world.StreetHeat01 - stepDt * 0.008f);

                if (!breakerTripped)
                {
                    for (int i = 0; i < world.Pots.Count; i++)
                    {
                        PotStationState pot = world.Pots[i];
                        GridCoord origin = FindItemOrigin(world.PlacedItems, pot.InstanceId);
                        bool hasOverheadUv = world.HasDirectOverheadUvLamp(origin);
                        pot.TickGrowth(stepDt, hasOverheadUv, hasExtraUvBoost: hasOverheadUv && world.HasNearbyLamp(origin));
                    }

                    if (world.HasHiredOperator)
                    {
                        operatorTimer -= stepDt * (world.HasLoFiRadioBoost() ? 1.35f : 1.0f);
                        if (operatorTimer <= 0f)
                        {
                            OperatorTaskDecision opTask = world.DecideNextOperatorTask();
                            if (opTask.Kind != OperatorTaskKind.None)
                            {
                                ExecuteOperatorTask(world, opTask, bestManualGrade, ref nextBatchId, result);
                                operatorTimer = 1.6f;
                            }
                        }
                    }
                }

                AiDecision decision = AiAlchemistPlaytesterRules.DecideNextAction(
                    in profile,
                    world,
                    in risk,
                    breakerTripped,
                    ref rng);

                switch (decision.Action)
                {
                    case AiHighLevelActionKind.ResetTrippedBreaker:
                        if (breakerTripped)
                        {
                            breakerCapacityWatts += 280f;
                            breakerTripped = false;
                            result.MitigatedRisk = true;
                            result.MechanicsHit.Add(AiMechanicCatalog.RiskMitigated);
                        }
                        break;

                    case AiHighLevelActionKind.FuzzInvalidGridPlacement:
                    {
                        PlacedFurnitureItem blockedDoor = BasementCatalog.GetSpec(BasementItemKind.ClayPot)
                            .ToPlacedItem(nextInstanceId, new GridCoord(0, 0), 0);
                        bool allowed = RoomGridRules.CanPlaceItem(6, 6, new GridCoord(0, 0), in blockedDoor, world.PlacedItems, out _);
                        Assert.IsFalse(allowed, "Porta (0,0) nunca pode aceitar móvel.");
                        result.MechanicsHit.Add(AiMechanicCatalog.InvalidGridGuardTested);
                        break;
                    }

                    case AiHighLevelActionKind.BuyAndPlaceItem:
                    {
                        BasementItemSpec spec = BasementCatalog.GetSpec(decision.ItemToBuy);
                        bool preferRot = persona == AiAlchemistPersona.Caotico || (nextInstanceId % 2 == 1);
                        if (world.MoneyDollars >= spec.CostDollars
                            && AiAlchemistPlaytesterRules.TryFindValidPlacementOnGrid(
                                6, 6, new GridCoord(0, 0),
                                decision.ItemToBuy,
                                nextInstanceId,
                                world.PlacedItems,
                                preferRot,
                                out PlacedFurnitureItem cand))
                        {
                            world.MoneyDollars -= spec.CostDollars;
                            world.PlacedItems.Add(cand);
                            nextInstanceId++;
                            if (decision.ItemToBuy == BasementItemKind.ClayPot)
                                world.Pots.Add(new PotStationState { InstanceId = cand.InstanceId, Phase = PotPhase.Empty });

                            result.MechanicsHit.Add(AiMechanicCatalog.BuyGridItem);
                            if (cand.QuarterTurnsClockwise != 0)
                                result.MechanicsHit.Add(AiMechanicCatalog.RotatePlacement);
                            if (decision.ItemToBuy == BasementItemKind.CarbonFilter)
                            {
                                result.MitigatedRisk = true;
                                result.MechanicsHit.Add(AiMechanicCatalog.RiskMitigated);
                            }
                        }
                        break;
                    }

                    case AiHighLevelActionKind.HireBotanistOperator:
                        if (!world.HasHiredOperator && world.MoneyDollars >= BasementSliceRules.HireCostDollars)
                        {
                            world.MoneyDollars -= BasementSliceRules.HireCostDollars;
                            world.HasHiredOperator = true;
                            result.MechanicsHit.Add(AiMechanicCatalog.HireOperator);
                        }
                        break;

                    case AiHighLevelActionKind.DeliverPhoneOrder:
                        if (TryDeliverOrder(world, decision.TargetOrderIndex, payoutMultiplier: 1.0f, ref nextOrderId))
                        {
                            result.OrdersDelivered++;
                            result.MechanicsHit.Add(AiMechanicCatalog.PhoneDeliverOrder);
                        }
                        break;

                    case AiHighLevelActionKind.DeliverInAlleyScreen:
                        if (TryDeliverOrder(
                            world,
                            decision.TargetOrderIndex,
                            payoutMultiplier: GrimoirePrestigeRules.StreetDirectSaleMultiplier,
                            ref nextOrderId))
                        {
                            result.OrdersDelivered++;
                            result.MechanicsHit.Add(AiMechanicCatalog.VisitAlleyScreen);
                            result.MechanicsHit.Add(AiMechanicCatalog.AlleyHandoffMiniScene);
                        }
                        break;

                    case AiHighLevelActionKind.ExecutePrestigeAndUnlockTalents:
                    {
                        int earnedSeals = GrimoirePrestigeRules.CalculateEarnedSeals(
                            world.RunNetWorthEarnedDollars,
                            discoveredRecipesCount: 1,
                            loyalVipClientsCount: Math.Min(3, result.OrdersDelivered / 2),
                            currentPrestigeCount: world.PrestigeCount);
                        if (earnedSeals > 0)
                        {
                            world.AlchemySeals += earnedSeals;
                            world.PrestigeCount++;

                            string[] priorityTalents =
                            {
                                GrimoirePrestigeRules.TalentAlchemistTemplate,
                                GrimoirePrestigeRules.TalentGoldenZone,
                                GrimoirePrestigeRules.TalentHiddenWiring,
                                GrimoirePrestigeRules.TalentVipRolodex,
                            };

                            int seals = world.AlchemySeals;
                            bool unlockedAny = false;
                            for (int t = 0; t < priorityTalents.Length; t++)
                            {
                                if (GrimoirePrestigeRules.TryUnlockTalent(world.UnlockedTalents, ref seals, priorityTalents[t]))
                                    unlockedAny = true;
                            }
                            world.AlchemySeals = seals;

                            int startingCash = GrimoirePrestigeRules.StartingCashForRun(world.UnlockedTalents);
                            world.MoneyDollars = startingCash;
                            world.RunNetWorthEarnedDollars = startingCash;
                            world.HasHiredOperator = false;
                            world.StreetHeat01 = 0f;
                            world.PlacedItems.Clear();
                            world.Pots.Clear();
                            world.Batches.Clear();
                            world.ActiveOrders.Clear();

                            breakerCapacityWatts = 520f + GrimoirePrestigeRules.ExtraBreakerWattsFromTalents(world.UnlockedTalents);
                            breakerTripped = false;
                            operatorTimer = 0f;

                            ResetStarterBasementFurniture(world, ref nextInstanceId, ref nextOrderId);

                            result.MechanicsHit.Add(AiMechanicCatalog.ExecutePrestigeReset);
                            if (unlockedAny)
                                result.MechanicsHit.Add(AiMechanicCatalog.UnlockGrimoireTalent);
                        }
                        break;
                    }

                    case AiHighLevelActionKind.PlantEmptyPot:
                    {
                        PotStationState pot = FindPot(world.Pots, decision.TargetPotInstanceId);
                        if (pot != null && pot.ApplyPlanting(AiAlchemistPlaytesterRules.SampleMiniGameAccuracy01(in profile, ref rng)))
                            result.MechanicsHit.Add(AiMechanicCatalog.MiniScenePlant);
                        break;
                    }

                    case AiHighLevelActionKind.WaterHalfGrownPot:
                    {
                        PotStationState pot = FindPot(world.Pots, decision.TargetPotInstanceId);
                        if (pot != null && pot.ApplyWatering(AiAlchemistPlaytesterRules.SampleMiniGameAccuracy01(in profile, ref rng)))
                            result.MechanicsHit.Add(AiMechanicCatalog.MiniSceneWater);
                        break;
                    }

                    case AiHighLevelActionKind.HarvestReadyPot:
                    {
                        PotStationState pot = FindPot(world.Pots, decision.TargetPotInstanceId);
                        if (pot != null && pot.Phase == PotPhase.ReadyToHarvest)
                        {
                            float acc = AiAlchemistPlaytesterRules.SampleMiniGameAccuracy01(in profile, ref rng);
                            bool hasGoldenZone = world.UnlockedTalents.Contains(GrimoirePrestigeRules.TalentGoldenZone);
                            ProductBatch raw = pot.Harvest(nextBatchId++, acc, hasGoldenZone);
                            world.Batches.Add(raw);
                            RecordGrade(ref bestManualGrade, result, raw.Grade);
                            result.MechanicsHit.Add(AiMechanicCatalog.MiniSceneHarvest);
                        }
                        break;
                    }

                    case AiHighLevelActionKind.CureRawBatch:
                    {
                        int idx = world.Batches.FindIndex(b => b.BatchId == decision.TargetBatchId && b.Stage == BatchStage.RawHarvest);
                        if (idx >= 0)
                        {
                            float acc = AiAlchemistPlaytesterRules.SampleMiniGameAccuracy01(in profile, ref rng);
                            ProductBatch cured = BasementSliceRules.RefineInCuringRack(world.Batches[idx], acc);
                            world.Batches[idx] = cured;
                            RecordGrade(ref bestManualGrade, result, cured.Grade);
                            if (cured.Grade >= CraftGrade.A)
                                result.MechanicsHit.Add(AiMechanicCatalog.MiniSceneCureA);
                        }
                        break;
                    }

                    case AiHighLevelActionKind.InfuseCuredBatch:
                    {
                        int idx = world.Batches.FindIndex(b => b.BatchId == decision.TargetBatchId && b.Stage == BatchStage.Cured);
                        if (idx >= 0)
                        {
                            float acc = AiAlchemistPlaytesterRules.SampleMiniGameAccuracy01(in profile, ref rng);
                            ProductBatch infused = BasementSliceRules.RefineInTerpeneInfuser(world.Batches[idx], acc, allowSPlus: acc >= 0.94f);
                            world.Batches[idx] = infused;
                            RecordGrade(ref bestManualGrade, result, infused.Grade);
                            if (infused.Grade >= CraftGrade.S)
                                result.MechanicsHit.Add(AiMechanicCatalog.MiniSceneInfuseS);
                        }
                        break;
                    }

                    case AiHighLevelActionKind.PackReadyBatch:
                    {
                        int idx = world.Batches.FindIndex(b => b.BatchId == decision.TargetBatchId && b.Stage != BatchStage.Packaged);
                        if (idx >= 0)
                        {
                            float acc = AiAlchemistPlaytesterRules.SampleMiniGameAccuracy01(in profile, ref rng);
                            ProductBatch packed = BasementSliceRules.PackageBatch(world.Batches[idx], acc);
                            world.Batches[idx] = packed;
                            RecordGrade(ref bestManualGrade, result, packed.Grade);
                            result.MechanicsHit.Add(AiMechanicCatalog.MiniScenePackZip);
                        }
                        break;
                    }
                }

                if (world.HasLoFiRadioBoost())
                    result.MechanicsHit.Add(AiMechanicCatalog.RadioBoostActive);

                for (int i = 0; i < world.Pots.Count; i++)
                {
                    GridCoord potOrigin = FindItemOrigin(world.PlacedItems, world.Pots[i].InstanceId);
                    if (world.HasDirectOverheadUvLamp(potOrigin))
                    {
                        result.MechanicsHit.Add(AiMechanicCatalog.LampSynergyActive);
                        break;
                    }
                }

                if (world.MoneyDollars < result.MinMoneySeen)
                    result.MinMoneySeen = world.MoneyDollars;

                string sig = BuildSig(world, result.OrdersDelivered);
                if (sig == lastSig)
                {
                    stallSteps++;
                    if (stallSteps > result.MaxStallSteps)
                        result.MaxStallSteps = stallSteps;
                }
                else
                {
                    lastSig = sig;
                    stallSteps = 0;
                }
            }

            result.HasHiredOperator = world.HasHiredOperator;
            return result;
        }

        static void ResetStarterBasementFurniture(
            BasementWorldState world,
            ref int nextInstanceId,
            ref int nextOrderId)
        {
            // Mobília inicial igual a BasementRoomController
            PlacedFurnitureItem starterPot = BasementCatalog.GetSpec(BasementItemKind.ClayPot)
                .ToPlacedItem(nextInstanceId++, new GridCoord(2, 2), quarterTurnsClockwise: 0);
            world.PlacedItems.Add(starterPot);
            world.Pots.Add(new PotStationState { InstanceId = starterPot.InstanceId, Phase = PotPhase.Empty });

            PlacedFurnitureItem starterLamp = BasementCatalog.GetSpec(BasementItemKind.UvGrowLamp)
                .ToPlacedItem(nextInstanceId++, new GridCoord(2, 2), quarterTurnsClockwise: 0);
            world.PlacedItems.Add(starterLamp);

            PlacedFurnitureItem starterBench = BasementCatalog.GetSpec(BasementItemKind.PackingBench)
                .ToPlacedItem(nextInstanceId++, new GridCoord(4, 4), quarterTurnsClockwise: 2);
            world.PlacedItems.Add(starterBench);

            EnsureOrders(world, ref nextOrderId);
        }

        static void ExecuteOperatorTask(
            BasementWorldState world,
            OperatorTaskDecision task,
            CraftGrade bestManualGrade,
            ref int nextBatchId,
            PersonaSimResult result)
        {
            bool hasAlchemistTemplate = world.UnlockedTalents.Contains(GrimoirePrestigeRules.TalentAlchemistTemplate);
            if (hasAlchemistTemplate)
                result.MechanicsHit.Add(AiMechanicCatalog.OperatorUsesAlchemistTemplate);

            float opAcc = bestManualGrade >= CraftGrade.A ? 0.85f : 0.72f;
            switch (task.Kind)
            {
                case OperatorTaskKind.PlantPot:
                    FindPot(world.Pots, task.TargetPotInstanceId)?.ApplyPlanting(opAcc);
                    break;
                case OperatorTaskKind.WaterPot:
                    FindPot(world.Pots, task.TargetPotInstanceId)?.ApplyWatering(opAcc);
                    break;
                case OperatorTaskKind.HarvestPot:
                {
                    PotStationState pot = FindPot(world.Pots, task.TargetPotInstanceId);
                    if (pot != null && pot.Phase == PotPhase.ReadyToHarvest)
                    {
                        bool hasGoldenZone = world.UnlockedTalents.Contains(GrimoirePrestigeRules.TalentGoldenZone);
                        world.Batches.Add(pot.Harvest(nextBatchId++, opAcc, hasGoldenZone));
                    }
                    break;
                }
                case OperatorTaskKind.CureBatch:
                {
                    int idx = world.Batches.FindIndex(b => b.BatchId == task.TargetBatchId && b.Stage == BatchStage.RawHarvest);
                    if (idx >= 0)
                        world.Batches[idx] = BasementSliceRules.RefineInCuringRack(world.Batches[idx], opAcc);
                    break;
                }
                case OperatorTaskKind.PackBatch:
                {
                    int idx = world.Batches.FindIndex(b => b.BatchId == task.TargetBatchId && b.Stage != BatchStage.Packaged);
                    if (idx >= 0)
                    {
                        ProductBatch packed = BasementSliceRules.PackageBatch(world.Batches[idx], opAcc);
                        if (hasAlchemistTemplate)
                        {
                            CraftGrade inherited = GrimoirePrestigeRules.ResolveOperatorOutputGrade(
                                bestManualGrade,
                                packed.AllowedCeiling,
                                hasAlchemistTemplateTalent: true,
                                operatorSkillLevel: 1);
                            if (inherited > packed.Grade)
                                packed.Grade = inherited;
                        }
                        world.Batches[idx] = packed;
                    }
                    break;
                }
            }
        }

        static bool TryDeliverOrder(
            BasementWorldState world,
            int orderIndex,
            float payoutMultiplier,
            ref int nextOrderId)
        {
            if (orderIndex < 0 || orderIndex >= world.ActiveOrders.Count)
                return false;

            ClientPhoneOrder order = world.ActiveOrders[orderIndex];
            var picked = new List<ProductBatch>(order.RequiredCount);
            for (int n = 0; n < order.RequiredCount; n++)
            {
                int bestIdx = -1;
                float bestScore = -1f;
                for (int i = 0; i < world.Batches.Count; i++)
                {
                    if (world.Batches[i].Stage != BatchStage.Packaged)
                        continue;
                    bool used = false;
                    for (int p = 0; p < picked.Count; p++)
                    {
                        if (picked[p].BatchId == world.Batches[i].BatchId)
                        {
                            used = true;
                            break;
                        }
                    }
                    if (!used && world.Batches[i].QualityScore > bestScore)
                    {
                        bestScore = world.Batches[i].QualityScore;
                        bestIdx = i;
                    }
                }
                if (bestIdx < 0)
                    return false;
                picked.Add(world.Batches[bestIdx]);
            }

            for (int i = 0; i < picked.Count; i++)
            {
                int id = picked[i].BatchId;
                world.Batches.RemoveAll(b => b.BatchId == id);
            }

            int basePayout = BasementSliceRules.CalculateOrderPayoutDollars(order, picked);
            float vipTapeMult = GrimoirePrestigeRules.VipPayoutBonusMultiplier(world.UnlockedTalents, world.PrestigeCount);
            int totalPayout = (int)Math.Round(basePayout * payoutMultiplier * vipTapeMult);

            world.MoneyDollars += totalPayout;
            world.RunNetWorthEarnedDollars += totalPayout;
            world.StreetHeat01 = Math.Clamp(world.StreetHeat01 + 0.08f, 0f, 1f);
            world.ActiveOrders.RemoveAt(orderIndex);
            EnsureOrders(world, ref nextOrderId);
            return true;
        }

        static void EnsureOrders(BasementWorldState world, ref int nextOrderId)
        {
            while (world.ActiveOrders.Count < 3)
            {
                int slot = (nextOrderId - 1) % 3 + 1;
                world.ActiveOrders.Add(new ClientPhoneOrder
                {
                    OrderId = nextOrderId++,
                    ClientNameKey = $"phone.client.{slot}.name",
                    FlavorKey = $"phone.client.{slot}.msg",
                    RequiredCount = slot == 3 ? 2 : 1,
                    MinGrade = slot == 1 ? CraftGrade.C : CraftGrade.B,
                    BasePricePerPack = 55 + (slot - 1) * 12,
                });
            }
        }

        static void RecordGrade(ref CraftGrade bestManual, PersonaSimResult result, CraftGrade grade)
        {
            if (grade > bestManual)
                bestManual = grade;
            if (grade > result.HighestGrade)
                result.HighestGrade = grade;
            if (grade == CraftGrade.SPlus)
                result.MechanicsHit.Add(AiMechanicCatalog.ReachedGradeSPlus);
        }

        static PotStationState FindPot(List<PotStationState> pots, int id)
        {
            for (int i = 0; i < pots.Count; i++)
            {
                if (pots[i].InstanceId == id)
                    return pots[i];
            }
            return null;
        }

        static GridCoord FindItemOrigin(List<PlacedFurnitureItem> items, int instanceId)
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].InstanceId == instanceId)
                    return items[i].Origin;
            }
            return default;
        }

        static string BuildSig(BasementWorldState w, int orders)
        {
            string s = w.PrestigeCount + "|" + w.MoneyDollars + "|" + orders + "|" + w.Batches.Count + "|";
            for (int i = 0; i < w.Pots.Count; i++)
                s += (int)w.Pots[i].Phase + ":" + (w.Pots[i].IsWaitingForWater ? "1" : "0") + ",";
            return s;
        }
    }
}
