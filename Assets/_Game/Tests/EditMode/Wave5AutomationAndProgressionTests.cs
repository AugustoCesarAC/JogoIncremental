using System.Collections.Generic;
using JogoIncremental.Core;
using NUnit.Framework;

namespace JogoIncremental.Tests
{
    [TestFixture]
    public class Wave5AutomationAndProgressionTests
    {
        // =====================================================================
        // 1) Escada Global de Qualidade E -> D -> C -> B -> A -> S -> S+
        // =====================================================================

        [Test]
        public void CraftGradeLadder_EtoSPlus_ValidatesScoreThresholdsPricesKeysAndHints()
        {
            Assert.AreEqual(0, (int)CraftGrade.E);
            Assert.AreEqual(1, (int)CraftGrade.D);
            Assert.AreEqual(2, (int)CraftGrade.C);
            Assert.AreEqual(3, (int)CraftGrade.B);
            Assert.AreEqual(4, (int)CraftGrade.A);
            Assert.AreEqual(5, (int)CraftGrade.S);
            Assert.AreEqual(6, (int)CraftGrade.SPlus);

            Assert.AreEqual(24f, GrimoirePrestigeRules.MaxScoreCeilingForGrade(CraftGrade.E), 1e-4f);
            Assert.AreEqual(44f, GrimoirePrestigeRules.MaxScoreCeilingForGrade(CraftGrade.D), 1e-4f);
            Assert.AreEqual(64f, GrimoirePrestigeRules.MaxScoreCeilingForGrade(CraftGrade.C), 1e-4f);
            Assert.AreEqual(79f, GrimoirePrestigeRules.MaxScoreCeilingForGrade(CraftGrade.B), 1e-4f);
            Assert.AreEqual(89f, GrimoirePrestigeRules.MaxScoreCeilingForGrade(CraftGrade.A), 1e-4f);
            Assert.AreEqual(97f, GrimoirePrestigeRules.MaxScoreCeilingForGrade(CraftGrade.S), 1e-4f);

            Assert.AreEqual(CraftGrade.E, GrimoirePrestigeRules.ScoreToGrade(24.9f));
            Assert.AreEqual(CraftGrade.D, GrimoirePrestigeRules.ScoreToGrade(25f));
            Assert.AreEqual(CraftGrade.D, GrimoirePrestigeRules.ScoreToGrade(44.9f));
            Assert.AreEqual(CraftGrade.C, GrimoirePrestigeRules.ScoreToGrade(45f));
            Assert.AreEqual(CraftGrade.C, GrimoirePrestigeRules.ScoreToGrade(64.9f));
            Assert.AreEqual(CraftGrade.B, GrimoirePrestigeRules.ScoreToGrade(65f));
            Assert.AreEqual(CraftGrade.A, GrimoirePrestigeRules.ScoreToGrade(80f));
            Assert.AreEqual(CraftGrade.S, GrimoirePrestigeRules.ScoreToGrade(90f));
            Assert.AreEqual(CraftGrade.SPlus, GrimoirePrestigeRules.ScoreToGrade(98f));

            Assert.AreEqual(0.60f, GrimoirePrestigeRules.PriceMultiplierForGrade(CraftGrade.E), 1e-4f);
            Assert.AreEqual(0.78f, GrimoirePrestigeRules.PriceMultiplierForGrade(CraftGrade.D), 1e-4f);
            Assert.AreEqual(1.00f, GrimoirePrestigeRules.PriceMultiplierForGrade(CraftGrade.C), 1e-4f);
            Assert.AreEqual(1.35f, GrimoirePrestigeRules.PriceMultiplierForGrade(CraftGrade.B), 1e-4f);
            Assert.AreEqual(1.85f, GrimoirePrestigeRules.PriceMultiplierForGrade(CraftGrade.A), 1e-4f);
            Assert.AreEqual(2.60f, GrimoirePrestigeRules.PriceMultiplierForGrade(CraftGrade.S), 1e-4f);
            Assert.AreEqual(3.75f, GrimoirePrestigeRules.PriceMultiplierForGrade(CraftGrade.SPlus), 1e-4f);

            Assert.AreEqual("grade.e", GrimoirePrestigeRules.LocalizationKeyForGrade(CraftGrade.E));
            Assert.AreEqual("grade.d", GrimoirePrestigeRules.LocalizationKeyForGrade(CraftGrade.D));
            Assert.AreEqual("grade.s_plus", GrimoirePrestigeRules.LocalizationKeyForGrade(CraftGrade.SPlus));

            Assert.AreEqual("grade.hint.unlock_d", GrimoirePrestigeRules.GetCeilingUpgradeHintKey(CraftGrade.E));
            Assert.AreEqual("grade.hint.unlock_c", GrimoirePrestigeRules.GetCeilingUpgradeHintKey(CraftGrade.D));
            Assert.AreEqual("grade.hint.unlock_b", GrimoirePrestigeRules.GetCeilingUpgradeHintKey(CraftGrade.C));
            Assert.AreEqual("grade.hint.unlock_a", GrimoirePrestigeRules.GetCeilingUpgradeHintKey(CraftGrade.B));
            Assert.AreEqual("grade.hint.unlock_s_future", GrimoirePrestigeRules.GetCeilingUpgradeHintKey(CraftGrade.A));
        }

        [Test]
        public void PotAndRefinementCeilings_ProgressFromEtoSInBasement_AndWindowEmergencyLocksToE()
        {
            // Base inicial (Terra Comum + Brisa Verde + Vaso Lv0 + sem adubo) -> travado em E!
            CraftGrade baseCeiling = GrimoirePrestigeRules.ComputePotAllowedCeiling(
                usedOrganicSoil: false, usedFertilizer: false, CannabisStrainId.BrisaVerde, potUpgradeLevel: 0, uvUpgradeLevel: 0);
            Assert.AreEqual(CraftGrade.E, baseCeiling);

            // Solo orgânico ou Vaso Mk.2 (Lv3) -> D
            Assert.AreEqual(CraftGrade.D, GrimoirePrestigeRules.ComputePotAllowedCeiling(
                usedOrganicSoil: true, usedFertilizer: false, CannabisStrainId.BrisaVerde, potUpgradeLevel: 0, uvUpgradeLevel: 0));
            Assert.AreEqual(CraftGrade.D, GrimoirePrestigeRules.ComputePotAllowedCeiling(
                usedOrganicSoil: false, usedFertilizer: false, CannabisStrainId.BrisaVerde, potUpgradeLevel: 3, uvUpgradeLevel: 0));

            // + Cepa underground ou Fertilizante -> C
            Assert.AreEqual(CraftGrade.C, GrimoirePrestigeRules.ComputePotAllowedCeiling(
                usedOrganicSoil: true, usedFertilizer: true, CannabisStrainId.BrisaVerde, potUpgradeLevel: 0, uvUpgradeLevel: 0));
            Assert.AreEqual(CraftGrade.C, GrimoirePrestigeRules.ComputePotAllowedCeiling(
                usedOrganicSoil: false, usedFertilizer: false, CannabisStrainId.NevoaRoxa, potUpgradeLevel: 3, uvUpgradeLevel: 0));

            // + Vaso Mk.3 (Lv6) ou (UV Lv3 + adubo + solo orgânico) -> B (teto natural do cultivo cru no Porão)
            Assert.AreEqual(CraftGrade.B, GrimoirePrestigeRules.ComputePotAllowedCeiling(
                usedOrganicSoil: true, usedFertilizer: true, CannabisStrainId.BrisaVerde, potUpgradeLevel: 0, uvUpgradeLevel: 3));
            Assert.AreEqual(CraftGrade.B, GrimoirePrestigeRules.ComputePotAllowedCeiling(
                usedOrganicSoil: false, usedFertilizer: false, CannabisStrainId.AmbarLoFi, potUpgradeLevel: 6, uvUpgradeLevel: 0));

            // Modo Emergência da Janela (0W): SEMPRE travado em E, mesmo com tudo no máximo!
            Assert.AreEqual(CraftGrade.E, GrimoirePrestigeRules.ComputePotAllowedCeiling(
                usedOrganicSoil: true, usedFertilizer: true, CannabisStrainId.AmbarLoFi, potUpgradeLevel: 6, uvUpgradeLevel: 6, isWindowEmergency: true));

            // Valida ciclo no vaso no Modo Emergência da Janela (cresce sem UV a 50% e colhe em E)
            var emergencyPot = new PotStationState { InstanceId = 99 };
            Assert.IsTrue(emergencyPot.ApplyPlanting(1f, CannabisStrainId.AmbarLoFi, usedOrganicSoil: true, usedFertilizer: true));
            Assert.IsTrue(emergencyPot.ApplyWatering(1f));
            emergencyPot.TickGrowth(16f, hasOverheadUvLamp: false, hasExtraUvBoost: false, isWindowEmergencyMode: true);
            Assert.IsTrue(emergencyPot.IsWindowEmergency);
            Assert.IsTrue(emergencyPot.IsWaitingForWater);
            Assert.IsTrue(emergencyPot.ApplyWatering(1f));
            emergencyPot.TickGrowth(16f, hasOverheadUvLamp: false, hasExtraUvBoost: false, isWindowEmergencyMode: true);
            Assert.AreEqual(PotPhase.ReadyToHarvest, emergencyPot.Phase);
            ProductBatch emergencyBud = emergencyPot.Harvest(1, 1f, CraftGrade.B, hasGoldenZoneTalent: true);
            Assert.AreEqual(CraftGrade.E, emergencyBud.AllowedCeiling);
            Assert.AreEqual(CraftGrade.E, emergencyBud.Grade);
            Assert.LessOrEqual(emergencyBud.QualityScore, 24f);

            // Refinamento no Varal de Cura: +1 até B, e A artesanal só com B + acc>=0.90 + (infLv>=3 ou colecionável)
            Assert.AreEqual(CraftGrade.D, GrimoirePrestigeRules.ComputeRefinementCeiling(CraftGrade.E, BasementItemKind.CuringRack, 0.80f, 0, false));
            Assert.AreEqual(CraftGrade.B, GrimoirePrestigeRules.ComputeRefinementCeiling(CraftGrade.C, BasementItemKind.CuringRack, 0.80f, 0, false));
            Assert.AreEqual(CraftGrade.B, GrimoirePrestigeRules.ComputeRefinementCeiling(CraftGrade.B, BasementItemKind.CuringRack, 0.95f, 0, false));
            Assert.AreEqual(CraftGrade.A, GrimoirePrestigeRules.ComputeRefinementCeiling(CraftGrade.B, BasementItemKind.CuringRack, 0.92f, 3, false));
            Assert.AreEqual(CraftGrade.A, GrimoirePrestigeRules.ComputeRefinementCeiling(CraftGrade.B, BasementItemKind.CuringRack, 0.90f, 0, true));

            // Refinamento no Infusor de Terpenos: +1 até A no Porão; S só com infLv>=6 + acc>=0.95 + colecionável (S+ fica pro futuro!)
            Assert.AreEqual(CraftGrade.A, GrimoirePrestigeRules.ComputeRefinementCeiling(CraftGrade.B, BasementItemKind.TerpeneInfuser, 0.85f, 0, false));
            Assert.AreEqual(CraftGrade.A, GrimoirePrestigeRules.ComputeRefinementCeiling(CraftGrade.A, BasementItemKind.TerpeneInfuser, 0.98f, 5, true));
            Assert.AreEqual(CraftGrade.A, GrimoirePrestigeRules.ComputeRefinementCeiling(CraftGrade.A, BasementItemKind.TerpeneInfuser, 0.94f, 6, true));
            Assert.AreEqual(CraftGrade.S, GrimoirePrestigeRules.ComputeRefinementCeiling(CraftGrade.A, BasementItemKind.TerpeneInfuser, 0.95f, 6, true));
            Assert.AreEqual(CraftGrade.S, GrimoirePrestigeRules.ComputeRefinementCeiling(CraftGrade.S, BasementItemKind.TerpeneInfuser, 1.00f, 9, true));
        }

        // =====================================================================
        // 2) Catálogo Tier 1, Portas IN/OUT e Walk-Over em Esteiras Baixas
        // =====================================================================

        [Test]
        public void CatalogAndGrid_NewAutomationItems_RespectRepRequirementsAndWalkOverConveyorPlacement()
        {
            Assert.AreEqual(20, BasementCatalog.AllSpecs.Count);

            BasementItemSpec straight = BasementCatalog.GetSpec(BasementItemKind.ConveyorStraight);
            BasementItemSpec corner = BasementCatalog.GetSpec(BasementItemKind.ConveyorCorner);
            BasementItemSpec hopper = BasementCatalog.GetSpec(BasementItemKind.HopperPuller);
            BasementItemSpec dripper = BasementCatalog.GetSpec(BasementItemKind.CopperDripper);
            BasementItemSpec fan = BasementCatalog.GetSpec(BasementItemKind.BasicFan);
            BasementItemSpec industrial = BasementCatalog.GetSpec(BasementItemKind.IndustrialExhaust);
            BasementItemSpec breaker = BasementCatalog.GetSpec(BasementItemKind.BreakerBox);

            Assert.AreEqual("conveyor_straight", straight.ItemId);
            Assert.AreEqual(35, straight.CostDollars);
            Assert.AreEqual(0f, straight.WattsDelta, 1e-4f);
            Assert.AreEqual(2f, straight.SmellDelta, 1e-4f);
            Assert.AreEqual(5, straight.MinReputationRequired);

            Assert.AreEqual("conveyor_corner", corner.ItemId);
            Assert.AreEqual(40, corner.CostDollars);
            Assert.AreEqual(10, corner.MinReputationRequired);

            Assert.AreEqual("hopper_puller", hopper.ItemId);
            Assert.AreEqual(75, hopper.CostDollars);
            Assert.AreEqual(25f, hopper.WattsDelta, 1e-4f);
            Assert.AreEqual(15, hopper.MinReputationRequired);

            Assert.AreEqual("copper_dripper", dripper.ItemId);
            Assert.AreEqual(55, dripper.CostDollars);
            Assert.AreEqual(8, dripper.MinReputationRequired);

            Assert.AreEqual("basic_fan", fan.ItemId);
            Assert.AreEqual(-22f, fan.SmellDelta, 1e-4f);
            Assert.AreEqual(25f, fan.WattsDelta, 1e-4f);

            Assert.AreEqual("industrial_exhaust", industrial.ItemId);
            Assert.AreEqual(-85f, industrial.SmellDelta, 1e-4f);
            Assert.AreEqual(135f, industrial.WattsDelta, 1e-4f);
            Assert.AreEqual(45, industrial.MinReputationRequired);

            Assert.AreEqual("breaker_box", breaker.ItemId);
            Assert.AreEqual(GridLayer.WallMount, breaker.Layer);
            Assert.AreEqual(0, breaker.CostDollars);

            // Compra respeitando MinReputationRequired
            var storage = new StorageInventoryState();
            int money = 500;
            Assert.IsFalse(StorageShelfAndInventoryRules.TryBuyFurnitureToInventory(
                storage, BasementItemKind.HopperPuller, isBasementExpanded10x8: false, currentReputation: 10, ref money, out string repErr));
            Assert.AreEqual("upgrade.err.need_reputation", repErr);
            Assert.AreEqual(500, money);

            Assert.IsTrue(StorageShelfAndInventoryRules.TryBuyFurnitureToInventory(
                storage, BasementItemKind.HopperPuller, isBasementExpanded10x8: false, currentReputation: 15, ref money, out string okErr), okErr);
            Assert.AreEqual(425, money);
            Assert.AreEqual(1, storage.GetOwnedFurnitureCount(BasementItemKind.HopperPuller));

            // Walk-Over: esteira baixa encosta direto na célula frontal (2, 3) do Vaso (2, 2) sem bloquear acesso!
            var door = new GridCoord(0, 0);
            var placed = new List<PlacedFurnitureItem>();
            PlacedFurnitureItem pot = BasementCatalog.GetSpec(BasementItemKind.ClayPot).ToPlacedItem(1, new GridCoord(2, 2), 0);
            placed.Add(pot);

            PlacedFurnitureItem conveyorInFront = straight.ToPlacedItem(2, new GridCoord(2, 3), 0);
            Assert.IsTrue(RoomGridRules.IsWalkOverLowConveyor(conveyorInFront.ItemId));
            Assert.IsTrue(RoomGridRules.CanPlaceItem(8, 6, door, in conveyorInFront, placed, out string err1), err1);
            placed.Add(conveyorInFront);

            // Também permite colocar estação apontada diretamente para uma esteira curva já colocada!
            PlacedFurnitureItem cornerTile = corner.ToPlacedItem(3, new GridCoord(4, 3), 0);
            Assert.IsTrue(RoomGridRules.CanPlaceItem(8, 6, door, in cornerTile, placed, out string err2), err2);
            placed.Add(cornerTile);

            PlacedFurnitureItem potFacingCorner = BasementCatalog.GetSpec(BasementItemKind.ClayPot).ToPlacedItem(4, new GridCoord(4, 2), 0);
            Assert.IsTrue(RoomGridRules.CanPlaceItem(8, 6, door, in potFacingCorner, placed, out string err3), err3);

            // Portas IN/OUT nas rotações: reta (rot 0: IN=(2,2), OUT=(2,4)), curva (rot 0: IN=(4,2), OUT=(5,3))
            Assert.IsTrue(AutomationAndUpgradesRules.TryGetPorts(in conveyorInFront, out bool sIn, out GridCoord sInCell, out bool sOut, out GridCoord sOutCell));
            Assert.IsTrue(sIn);
            Assert.IsTrue(sOut);
            Assert.AreEqual(new GridCoord(2, 2), sInCell);
            Assert.AreEqual(new GridCoord(2, 4), sOutCell);

            Assert.IsTrue(AutomationAndUpgradesRules.TryGetPorts(in cornerTile, out bool cIn, out GridCoord cInCell, out bool cOut, out GridCoord cOutCell));
            Assert.IsTrue(cIn);
            Assert.IsTrue(cOut);
            Assert.AreEqual(new GridCoord(4, 2), cInCell);
            Assert.AreEqual(new GridCoord(5, 3), cOutCell); // +90° à direita!

            PlacedFurnitureItem cornerRot1 = corner.ToPlacedItem(5, new GridCoord(4, 3), quarterTurnsClockwise: 1);
            Assert.IsTrue(AutomationAndUpgradesRules.TryGetPorts(in cornerRot1, out _, out GridCoord c1In, out _, out GridCoord c1Out));
            Assert.AreEqual(new GridCoord(3, 3), c1In); // -X
            Assert.AreEqual(new GridCoord(4, 2), c1Out); // -Z (+90° a partir de +X)
        }

        // =====================================================================
        // 3) Automação Tier 1: Gotejador (0W), Funil, Esteiras & Filtro Refil
        // =====================================================================

        [Test]
        public void AutomationTier1_CopperDripperWatersWithoutPower_AndHopperConveyorChainPacksFromGeneralFirst()
        {
            var world = new BasementWorldState();
            int nextBatchId = 500;

            // Vaso em (1, 1) com Gotejador acoplado
            PlacedFurnitureItem potItem = BasementCatalog.GetSpec(BasementItemKind.ClayPot).ToPlacedItem(1, new GridCoord(1, 1));
            var pot = new PotStationState { InstanceId = 1 };
            pot.ApplyPlanting(0.85f);
            world.PlacedItems.Add(potItem);
            world.Pots.Add(pot);

            // Sem gotejador no inventário, acoplar falha
            Assert.IsFalse(AutomationAndUpgradesRules.TryAttachCopperDripper(world, potInstanceId: 1));

            world.Storage.AddOwnedFurniture(BasementItemKind.CopperDripper, 1);
            Assert.IsTrue(AutomationAndUpgradesRules.TryAttachCopperDripper(world, potInstanceId: 1));
            Assert.AreEqual(0, world.Storage.GetOwnedFurnitureCount(BasementItemKind.CopperDripper));
            Assert.IsTrue(world.Automation.DripperPotInstanceIds.Contains(1));

            // Mesmo com hasPower = false (apagão / 0W!), o Gotejador rega o vaso automaticamente!
            Assert.IsTrue(pot.IsWaitingForWater);
            AutomationAndUpgradesRules.TickAutomation(world, dtSeconds: 0.25f, hasPower: false, ref nextBatchId);
            Assert.IsFalse(pot.IsWaitingForWater);
            Assert.AreEqual(PotPhase.GrowingNeedWater, pot.Phase);
            Assert.AreEqual(0.78f, pot.FirstWaterScore01, 1e-4f);

            // Linha de automação: Estante Geral (3,1) -> Funil (3,2, rot0) -> Esteira Reta (3,3, rot0) -> Esteira Curva (3,4, rot0 -> OUT=(4,4)) -> Bancada (4,4)
            PlacedFurnitureItem shelf = BasementCatalog.GetSpec(BasementItemKind.StorageShelf).ToPlacedItem(10, new GridCoord(3, 1), 0);
            PlacedFurnitureItem hopper = BasementCatalog.GetSpec(BasementItemKind.HopperPuller).ToPlacedItem(11, new GridCoord(3, 2), 0);
            PlacedFurnitureItem conv1 = BasementCatalog.GetSpec(BasementItemKind.ConveyorStraight).ToPlacedItem(12, new GridCoord(3, 3), 0);
            PlacedFurnitureItem conv2 = BasementCatalog.GetSpec(BasementItemKind.ConveyorCorner).ToPlacedItem(13, new GridCoord(3, 4), 0);
            PlacedFurnitureItem bench = BasementCatalog.GetSpec(BasementItemKind.PackingBench).ToPlacedItem(14, new GridCoord(4, 4), 0);

            world.PlacedItems.AddRange(new[] { shelf, hopper, conv1, conv2, bench });
            StorageShelfAndInventoryRules.RegisterOrAssignShelf(world.Storage, 10, StorageCategory.General);

            // Dois lotes curados: #201 dedicado (nota 89) e #202 na Estante Geral (nota 80) -> Funil DEVE puxar #202 primeiro!
            world.Batches.Add(new ProductBatch
            {
                BatchId = 201,
                QualityScore = 89f,
                AllowedCeiling = CraftGrade.A,
                Grade = CraftGrade.A,
                Stage = BatchStage.Cured,
                StoredInGeneralShelf = false,
            });
            world.Batches.Add(new ProductBatch
            {
                BatchId = 202,
                QualityScore = 80f,
                AllowedCeiling = CraftGrade.A,
                Grade = CraftGrade.A,
                Stage = BatchStage.Cured,
                StoredInGeneralShelf = true,
            });

            // Sem energia, o Funil NÃO puxa nada
            AutomationAndUpgradesRules.TickAutomation(world, dtSeconds: 1.5f, hasPower: false, ref nextBatchId);
            Assert.AreEqual(0, world.Automation.TransitItems.Count);

            // Com energia, Funil puxa o lote #202 (Estante Geral primeiro!) para conv1
            AutomationAndUpgradesRules.TickAutomation(world, dtSeconds: 1.1f, hasPower: true, ref nextBatchId);
            Assert.AreEqual(1, world.Automation.TransitItems.Count);
            Assert.AreEqual(12, world.Automation.TransitItems[0].ConveyorInstanceId);
            Assert.AreEqual(202, world.Automation.TransitItems[0].Batch.BatchId);

            // Avança ticks até passar por conv1 -> conv2 -> Bancada de Embalagem (consome 1 saquinho e embala #202!)
            int initialPouches = world.Storage.EmptyZipPouches;
            for (int step = 0; step < 12; step++)
                AutomationAndUpgradesRules.TickAutomation(world, dtSeconds: 0.4f, hasPower: true, ref nextBatchId);

            Assert.Less(world.Storage.EmptyZipPouches, initialPouches);
            int packedIdx = world.Batches.FindIndex(b => b.BatchId == 202 && b.Stage == BatchStage.Packaged);
            Assert.GreaterOrEqual(packedIdx, 0, "O lote #202 da Estante Geral deveria percorrer a esteira curva e ser embalado automaticamente.");
        }

        [Test]
        public void CarbonFilterRefill_AndIncenseRelief_AffectRiskAndRefillProperly()
        {
            var world = new BasementWorldState();
            PlacedFurnitureItem potItem = BasementCatalog.GetSpec(BasementItemKind.ClayPot).ToPlacedItem(1, new GridCoord(1, 1));
            PlacedFurnitureItem filterItem = BasementCatalog.GetSpec(BasementItemKind.CarbonFilter).ToPlacedItem(2, new GridCoord(2, 1));
            world.PlacedItems.Add(potItem);
            world.PlacedItems.Add(filterItem);
            world.Pots.Add(new PotStationState { InstanceId = 1, Phase = PotPhase.WateredGrowing, PlantedStrain = CannabisStrainId.AmbarLoFi });

            // Filtro novo/carregado tem 100% de eficiência
            Assert.AreEqual(1f, AutomationAndUpgradesRules.GetCarbonFilterEfficiencyMultiplier(world.Automation, 2), 1e-4f);

            // 6 viradas de dia drenam as 6 cargas -> eficiência cai para 30%
            for (int d = 0; d < 6; d++)
                AutomationAndUpgradesRules.ConsumeDailyCarbonFilterCharges(world);

            Assert.AreEqual(0, world.Automation.FilterRefillChargesByInstanceId[2]);
            Assert.AreEqual(0.30f, AutomationAndUpgradesRules.GetCarbonFilterEfficiencyMultiplier(world.Automation, 2), 1e-4f);

            RoomRiskSnapshot emptyFilterRisk = BasementSliceRules.EvaluateBasementRisk(world);

            // Reabastecer com CharcoalRefill restaura 6 cargas e reduz o cheiro
            world.Storage.CharcoalRefills = 1;
            Assert.IsTrue(AutomationAndUpgradesRules.TryRefillCarbonFilter(world, 2));
            Assert.AreEqual(0, world.Storage.CharcoalRefills);
            Assert.AreEqual(6, world.Automation.FilterRefillChargesByInstanceId[2]);
            Assert.AreEqual(1f, AutomationAndUpgradesRules.GetCarbonFilterEfficiencyMultiplier(world.Automation, 2), 1e-4f);

            RoomRiskSnapshot refilledRisk = BasementSliceRules.EvaluateBasementRisk(world);
            Assert.LessOrEqual(refilledRisk.NetSmell01, emptyFilterRisk.NetSmell01);

            // Incenso reduz -25 de cheiro imediatamente por 60s e depois expira
            world.Storage.IncensePacks = 1;
            float relief = 0f;
            Assert.IsTrue(StorageShelfAndInventoryRules.TryUseIncense(world.Storage, ref relief));
            Assert.AreEqual(25f, relief, 1e-4f);
            Assert.AreEqual(0, world.Storage.IncensePacks);

            world.Storage.IncensePacks = 1;
            Assert.IsTrue(StorageShelfAndInventoryRules.TryUseIncense(world));
            Assert.AreEqual(25f, world.TemporarySmellRelief, 1e-4f);
            Assert.AreEqual(60f, world.TemporarySmellReliefSecondsRemaining, 1e-4f);

            int dummyBatch = 1;
            AutomationAndUpgradesRules.TickAutomation(world, dtSeconds: 61f, hasPower: true, ref dummyBatch);
            Assert.AreEqual(0f, world.TemporarySmellRelief, 1e-4f);
            Assert.AreEqual(0f, world.TemporarySmellReliefSecondsRemaining, 1e-4f);
        }

        // =====================================================================
        // 4) Upgrades Globais (Mk.1/Mk.2/Mk.3) + Rep Cap 100 + Disjuntor 600..1000W
        // =====================================================================

        [Test]
        public void GlobalUpgradesAndReputationCap_EnforceCostRepMilestonesAndBreakerScaling()
        {
            Assert.AreEqual(1, AutomationAndUpgradesRules.GetMilestoneTier(0));
            Assert.AreEqual(1, AutomationAndUpgradesRules.GetMilestoneTier(2));
            Assert.AreEqual(2, AutomationAndUpgradesRules.GetMilestoneTier(3));
            Assert.AreEqual(2, AutomationAndUpgradesRules.GetMilestoneTier(5));
            Assert.AreEqual(3, AutomationAndUpgradesRules.GetMilestoneTier(6));

            var world = new BasementWorldState { MoneyDollars = 5000 };
            Assert.AreEqual(600f, AutomationAndUpgradesRules.GetRegionMaxBreakerWatts(world), 1e-4f);

            // Sem reputação suficiente, upgrade de Disjuntor é recusado
            Assert.IsFalse(AutomationAndUpgradesRules.TryBuyGlobalUpgrade(world, GlobalUpgradeCategory.BreakerPanel, out string needRepErr));
            Assert.AreEqual("upgrade.err.need_reputation", needRepErr);

            // Reputação respeita teto de 100 no Porão e penalidade de cheiro só em ganhos positivos
            Assert.AreEqual(25, AutomationAndUpgradesRules.AddReputation(world, 50, smellPenaltyMultiplier: 0.50f));
            Assert.AreEqual(25, world.GlobalUpgrades.ReputationPoints);

            AutomationAndUpgradesRules.AddReputation(world, 200, smellPenaltyMultiplier: 1.0f);
            Assert.AreEqual(100, world.GlobalUpgrades.ReputationPoints); // Rep Cap 100!

            // Compra os 4 níveis do Quadro de Força -> 600W -> 1000W (sem resetar móveis!)
            world.PlacedItems.Add(BasementCatalog.GetSpec(BasementItemKind.ClayPot).ToPlacedItem(1, new GridCoord(2, 2)));
            for (int lv = 0; lv < 4; lv++)
            {
                Assert.IsTrue(AutomationAndUpgradesRules.TryBuyGlobalUpgrade(world, GlobalUpgradeCategory.BreakerPanel, out string ok), ok);
            }
            Assert.AreEqual(1000f, AutomationAndUpgradesRules.GetRegionMaxBreakerWatts(world), 1e-4f);
            Assert.AreEqual(1, world.PlacedItems.Count, "Upgrades Globais nunca resetam o porão!");

            // Nível máximo do Disjuntor no Porão recusa nova compra
            Assert.IsFalse(AutomationAndUpgradesRules.TryBuyGlobalUpgrade(world, GlobalUpgradeCategory.BreakerPanel, out string maxErr));
            Assert.AreEqual("upgrade.err.max_level", maxErr);
        }

        // =====================================================================
        // 5) Clientes ★1->★5 & 6 Colecionáveis 3D Permanentes (Set Bonus >= 3)
        // =====================================================================

        [Test]
        public void ClientLoyaltyAndCollectibles_ReachesFiveStars_UnlocksIndividualAndLegendSetBonus()
        {
            var loyalty = new ClientLoyaltyState();
            Assert.AreEqual(1, loyalty.GetStars(CityClientId.Maya));
            Assert.AreEqual(1.0f, AutomationAndUpgradesRules.GetRadioSpeedCollectibleMultiplier(loyalty), 1e-4f);
            Assert.AreEqual(1.0f, AutomationAndUpgradesRules.GetWattsReductionCollectibleMultiplier(loyalty), 1e-4f);

            // Maya: 10 entregas normais (2->★2, 4->★3, 7->★4, 10->★5) desbloqueiam VinylGolden
            CollectibleId? unlocked = null;
            bool plaque = false;
            int stars = 1;
            for (int i = 1; i <= 10; i++)
            {
                AutomationAndUpgradesRules.RecordClientDelivery(
                    loyalty, CityClientId.Maya, exceededRequestedGrade: false, out stars, out CollectibleId? col, out bool p);
                if (col.HasValue) unlocked = col;
                if (p) plaque = true;

                if (i == 2) Assert.AreEqual(2, stars);
                if (i == 4) Assert.AreEqual(3, stars);
                if (i == 7) Assert.AreEqual(4, stars);
                if (i == 10) Assert.AreEqual(5, stars);
            }
            Assert.AreEqual(CollectibleId.VinylGolden, unlocked);
            Assert.IsFalse(plaque);
            Assert.AreEqual(1.20f, AutomationAndUpgradesRules.GetRadioSpeedCollectibleMultiplier(loyalty), 1e-4f);
            Assert.AreEqual(0.75f, AutomationAndUpgradesRules.GetEnergyDrainCollectibleMultiplier(loyalty), 1e-4f);

            // Leo: 5 entregas acima da nota pedida (+2 cada = 10) -> ★5 + VintageLantern
            for (int i = 0; i < 5; i++)
                AutomationAndUpgradesRules.RecordClientDelivery(loyalty, CityClientId.Leo, exceededRequestedGrade: true, out _, out _, out _);
            Assert.IsTrue(loyalty.HasCollectible(CollectibleId.VintageLantern));
            Assert.AreEqual(0.80f, AutomationAndUpgradesRules.GetWattsReductionCollectibleMultiplier(loyalty), 1e-4f);
            Assert.IsFalse(loyalty.HasCollectible(CollectibleId.NeighborhoodLegendPlaque));

            // Clarice (3º colecionável individual!) -> MasterKey + automaticamente NeighborhoodLegendPlaque!
            bool triggeredPlaqueOnThird = false;
            for (int i = 0; i < 5; i++)
            {
                AutomationAndUpgradesRules.RecordClientDelivery(
                    loyalty, CityClientId.Clarice, exceededRequestedGrade: true, out _, out _, out bool p);
                if (p) triggeredPlaqueOnThird = true;
            }
            Assert.IsTrue(loyalty.HasCollectible(CollectibleId.MasterKey));
            Assert.IsTrue(triggeredPlaqueOnThird);
            Assert.IsTrue(loyalty.HasCollectible(CollectibleId.NeighborhoodLegendPlaque));
            Assert.AreEqual(0.70f, AutomationAndUpgradesRules.GetSmellReductionCollectibleMultiplier(loyalty), 1e-4f);
            Assert.AreEqual(1.15f, AutomationAndUpgradesRules.GetDeliveryPayoutSetBonusMultiplier(loyalty), 1e-4f);
            Assert.AreEqual(100f, AutomationAndUpgradesRules.GetBreakerSetBonusWatts(loyalty), 1e-4f);

            // Chef Bruno & Sombra -> CopperSpatula (+1 brownie) & GeneticVial (+1 broto, 15% desc underground)
            for (int i = 0; i < 5; i++)
            {
                AutomationAndUpgradesRules.RecordClientDelivery(loyalty, CityClientId.ChefBruno, exceededRequestedGrade: true, out _, out _, out _);
                AutomationAndUpgradesRules.RecordClientDelivery(loyalty, CityClientId.Sombra, exceededRequestedGrade: true, out _, out _, out _);
            }
            Assert.AreEqual(1, AutomationAndUpgradesRules.GetExtraBrowniesCount(loyalty));
            Assert.AreEqual(1, AutomationAndUpgradesRules.GetExtraHarvestBudsCount(loyalty));
            Assert.AreEqual(0.85f, AutomationAndUpgradesRules.GetUndergroundDiscountMultiplier(loyalty), 1e-4f);
        }

        // =====================================================================
        // 6) Cheiro (30/50/75/90 + 3 dias), Watts (80% margem), Boleto Semanal & Anti-Softlock
        // =====================================================================

        [Test]
        public void SmellTiersLowPowerMarginWeeklyBillAndOddJobs_FollowFullCozyCycleWithoutSoftlock()
        {
            Assert.AreEqual(420f, DayCycleState.DefaultDayDurationSeconds, 1e-4f);

            // Escada de SmellTier & Margem Amarela de Watts (80..100%)
            RoomRiskSnapshot clean = CozyRiskRules.EvaluateRoomEquilibrium(20f, 0f, 300f, 600f, 0f);
            Assert.AreEqual(SmellTier.Clean, clean.SmellTier);
            Assert.IsFalse(clean.IsLowPowerMargin);

            RoomRiskSnapshot tut = CozyRiskRules.EvaluateRoomEquilibrium(35f, 0f, 480f, 600f, 0f);
            Assert.AreEqual(SmellTier.Tutorial30, tut.SmellTier);
            Assert.IsTrue(tut.IsLowPowerMargin); // 480/600 = 80%

            RoomRiskSnapshot haze = CozyRiskRules.EvaluateRoomEquilibrium(55f, 0f, 600f, 600f, 0f);
            Assert.AreEqual(SmellTier.Haze50, haze.SmellTier);
            Assert.IsTrue(haze.IsLowPowerMargin); // 100% ainda sem cair

            RoomRiskSnapshot intercom = CozyRiskRules.EvaluateRoomEquilibrium(78f, 0f, 650f, 600f, 0f);
            Assert.AreEqual(SmellTier.Intercom75, intercom.SmellTier);
            Assert.IsFalse(intercom.IsLowPowerMargin); // >100% já caiu
            Assert.AreEqual(CozyRiskAlert.BreakerTripped, intercom.ActiveAlert);

            RoomRiskSnapshot lockdown = CozyRiskRules.EvaluateRoomEquilibrium(92f, 0f, 300f, 600f, 0f);
            Assert.AreEqual(SmellTier.Lockdown90, lockdown.SmellTier);

            // Ciclo semanal: 3 dias de cheiro >= 50% -> -10% Rep + $45 multa; Dia 6 aviso; Dia 7 boleto; Dia 9 corte suave
            var world = new BasementWorldState { MoneyDollars = 0 };
            world.DayCycle.TimeOfDay01 = 0f;
            world.GlobalUpgrades.ReputationPoints = 50;

            for (int day = 1; day <= 9; day++)
            {
                float smell = day <= 3 ? 0.55f : 0.20f; // 3 dias com cheiro >= 50%, depois limpa!
                bool turned = DayCycleAndBillsRules.TickCozyDayAndWeeklyBill(
                    world,
                    dtSeconds: DayCycleState.DefaultDayDurationSeconds,
                    currentRoomWatts: 400f, // $14/dia de luz
                    currentSmell01: smell,
                    out _,
                    out bool smell3DayPenalty,
                    out bool generatedBill);

                Assert.IsTrue(turned);

                if (day == 3)
                {
                    Assert.IsTrue(smell3DayPenalty);
                    Assert.AreEqual(45, world.GlobalUpgrades.ReputationPoints); // 50 - 10% (5) = 45
                    Assert.AreEqual(45, world.WeeklyBills.AccruedCondoFinesDollars);
                }
                else
                {
                    Assert.IsFalse(smell3DayPenalty);
                }

                if (day == 4)
                    Assert.AreEqual(0, world.WeeklyBills.SmellOver50ConsecutiveDays);

                if (day == 6)
                {
                    Assert.IsTrue(world.WeeklyBills.IsDueWarningActive);
                    Assert.IsFalse(generatedBill);
                }

                if (day == 7)
                {
                    Assert.IsTrue(generatedBill);
                    // $85 condomínio + 7*$14 luz ($98) + $45 multa = $228
                    Assert.AreEqual(85 + 98 + 45, world.WeeklyBills.CurrentBillDueDollars);
                    Assert.AreEqual(0, world.WeeklyBills.OverdueDays);
                    Assert.IsFalse(world.WeeklyBills.IsPowerCutByUnpaidBill);
                }

                if (day == 8)
                {
                    Assert.AreEqual(1, world.WeeklyBills.OverdueDays);
                    Assert.IsFalse(world.WeeklyBills.IsPowerCutByUnpaidBill);
                }

                if (day == 9)
                {
                    Assert.AreEqual(2, world.WeeklyBills.OverdueDays);
                    Assert.IsTrue(world.WeeklyBills.IsPowerCutByUnpaidBill);
                }
            }

            // Anti-Softlock: mesmo com $0 e energia cortada, Bicos Rápidos (0W) geram dinheiro e permitem quitação parcial e total!
            float energyBefore = world.PlayerNeeds.Energy01;
            Assert.IsTrue(DayCycleAndBillsRules.TryPerformOddJob(world, OddJobKind.FoodTruckShift, out int earned1));
            Assert.AreEqual(80, earned1);
            Assert.AreEqual(energyBefore - DayCycleAndBillsRules.OddJobEnergyCost01, world.PlayerNeeds.Energy01, 1e-4f);

            // Quitação parcial de $80
            Assert.IsTrue(DayCycleAndBillsRules.TryPayWeeklyBill(world, maxAmountToPay: 80, out int paid1));
            Assert.AreEqual(80, paid1);
            Assert.AreEqual(148, world.WeeklyBills.CurrentBillDueDollars);
            Assert.IsTrue(world.WeeklyBills.IsPowerCutByUnpaidBill); // ainda em aberto

            // Mais bicos para quitar o restante -> religa energia automaticamente!
            Assert.IsTrue(DayCycleAndBillsRules.TryPerformOddJob(world, OddJobKind.FoodTruckShift, out _));
            Assert.IsTrue(DayCycleAndBillsRules.TryPerformOddJob(world, OddJobKind.AlleyCourier, out int earnedCourier));
            Assert.AreEqual(60, earnedCourier);
            Assert.IsTrue(DayCycleAndBillsRules.TryPerformOddJob(world, OddJobKind.ConvenienceRestock, out int earnedRestock));
            Assert.AreEqual(45, earnedRestock);

            Assert.IsTrue(DayCycleAndBillsRules.TryPayWeeklyBill(world, maxAmountToPay: 0, out int paid2));
            Assert.AreEqual(148, paid2);
            Assert.AreEqual(0, world.WeeklyBills.CurrentBillDueDollars);
            Assert.AreEqual(0, world.WeeklyBills.OverdueDays);
            Assert.IsFalse(world.WeeklyBills.IsPowerCutByUnpaidBill);
            Assert.IsFalse(world.WeeklyBills.IsDueWarningActive);
        }

        // =====================================================================
        // 7) Save v3 Round-Trip + Migração Limpa v1/v2 -> v3
        // =====================================================================

        [Test]
        public void GameSaveV3_RoundTripsAllWave5Fields_AndMigratesLegacyGradesAndOperators()
        {
            Assert.AreEqual(3, GameSaveRules.CurrentSchemaVersion);

            // 1) Migração v2 -> v3: CraftGrade antigo (+1) + reembolso de 2 operários ($360 + 1 conveyor_straight, zera operários)
            var legacyV2 = new GameSaveSnapshot
            {
                SchemaVersion = 2,
                MoneyDollars = 100,
                HiredOperatorsCount = 2,
                Batches = new List<SavedBatchDto>
                {
                    // No v2: D=0, C=1, B=2, A=3, S=4, SPlus=5
                    new SavedBatchDto { BatchId = 1, Grade = 0, AllowedCeiling = 2, Stage = (int)BatchStage.RawHarvest, QualityScore = 30f },
                    new SavedBatchDto { BatchId = 2, Grade = 5, AllowedCeiling = 5, Stage = (int)BatchStage.Packaged, QualityScore = 99f },
                },
            };

            var migrated = new BasementWorldState();
            Assert.IsTrue(GameSaveRules.ApplySnapshotToWorld(legacyV2, migrated));
            Assert.AreEqual(100 + 2 * 180, migrated.MoneyDollars);
            Assert.AreEqual(0, migrated.HiredOperatorsCount);
            Assert.AreEqual(1, migrated.Storage.GetOwnedFurnitureCount(BasementItemKind.ConveyorStraight));
            Assert.AreEqual(CraftGrade.D, migrated.Batches[0].Grade);
            Assert.AreEqual(CraftGrade.B, migrated.Batches[0].AllowedCeiling);
            Assert.AreEqual(CraftGrade.SPlus, migrated.Batches[1].Grade);
            Assert.AreEqual(CraftGrade.SPlus, migrated.Batches[1].AllowedCeiling);

            // 2) Round-trip completo v3 com todos os novos campos da Onda 5
            var source = new BasementWorldState
            {
                MoneyDollars = 1250,
                TimeSpeedMultiplier = 2f,
            };
            source.GlobalUpgrades.ReputationPoints = 74;
            source.GlobalUpgrades.ReputationCap = 100;
            source.GlobalUpgrades.SetLevel(GlobalUpgradeCategory.Pots, 4);
            source.GlobalUpgrades.SetLevel(GlobalUpgradeCategory.BreakerPanel, 3);
            source.GlobalUpgrades.HasUnlockedNgPlus = true;
            source.GlobalUpgrades.ActiveNgPlusPerks.Add("perk.golden_drip");

            source.ClientLoyalty.ClientStars[(int)CityClientId.Maya] = 5;
            source.ClientLoyalty.ClientDeliveries[(int)CityClientId.Maya] = 11;
            source.ClientLoyalty.UnlockedCollectibles.Add(CollectibleId.VinylGolden);
            source.ClientLoyalty.UnlockedCollectibles.Add(CollectibleId.NeighborhoodLegendPlaque);

            source.WeeklyBills.AccruedPowerDollars = 42;
            source.WeeklyBills.AccruedCondoFinesDollars = 45;
            source.WeeklyBills.CurrentBillDueDollars = 190;
            source.WeeklyBills.DaysSinceLastBill = 6;
            source.WeeklyBills.OverdueDays = 1;
            source.WeeklyBills.IsDueWarningActive = true;
            source.WeeklyBills.IsPowerCutByUnpaidBill = false;
            source.WeeklyBills.SmellOver50ConsecutiveDays = 2;
            source.WeeklyBills.SmellTutorialShown = true;
            source.WeeklyBills.LowWattsWarningShown = true;

            source.Automation.DripperPotInstanceIds.Add(11);
            source.Automation.FilterRefillChargesByInstanceId[22] = 4;

            source.Storage.OrganicSoilBags = 5;
            source.Storage.GeneralOrganicSoilBags = 2;
            source.Storage.CharcoalRefills = 4;
            source.Storage.GeneralCharcoalRefills = 1;
            source.Storage.IncensePacks = 3;
            source.Storage.GeneralIncensePacks = 1;

            source.Batches.Add(new ProductBatch
            {
                BatchId = 99,
                QualityScore = 22f,
                AllowedCeiling = CraftGrade.E,
                Grade = CraftGrade.E,
                Stage = BatchStage.RawHarvest,
            });

            GameSaveSnapshot v3Snap = GameSaveRules.CaptureSnapshot(source);
            Assert.AreEqual(3, v3Snap.SchemaVersion);

            var restored = new BasementWorldState();
            Assert.IsTrue(GameSaveRules.ApplySnapshotToWorld(v3Snap, restored));

            Assert.AreEqual(2f, restored.TimeSpeedMultiplier, 1e-4f);
            Assert.AreEqual(74, restored.GlobalUpgrades.ReputationPoints);
            Assert.AreEqual(4, restored.GlobalUpgrades.GetLevel(GlobalUpgradeCategory.Pots));
            Assert.AreEqual(3, restored.GlobalUpgrades.GetLevel(GlobalUpgradeCategory.BreakerPanel));
            Assert.IsTrue(restored.GlobalUpgrades.HasUnlockedNgPlus);
            Assert.IsTrue(restored.GlobalUpgrades.ActiveNgPlusPerks.Contains("perk.golden_drip"));

            Assert.AreEqual(5, restored.ClientLoyalty.GetStars(CityClientId.Maya));
            Assert.AreEqual(11, restored.ClientLoyalty.GetDeliveries(CityClientId.Maya));
            Assert.IsTrue(restored.ClientLoyalty.HasCollectible(CollectibleId.VinylGolden));
            Assert.IsTrue(restored.ClientLoyalty.HasCollectible(CollectibleId.NeighborhoodLegendPlaque));

            Assert.AreEqual(42, restored.WeeklyBills.AccruedPowerDollars);
            Assert.AreEqual(45, restored.WeeklyBills.AccruedCondoFinesDollars);
            Assert.AreEqual(190, restored.WeeklyBills.CurrentBillDueDollars);
            Assert.AreEqual(6, restored.WeeklyBills.DaysSinceLastBill);
            Assert.AreEqual(1, restored.WeeklyBills.OverdueDays);
            Assert.IsTrue(restored.WeeklyBills.IsDueWarningActive);
            Assert.AreEqual(2, restored.WeeklyBills.SmellOver50ConsecutiveDays);
            Assert.IsTrue(restored.WeeklyBills.SmellTutorialShown);
            Assert.IsTrue(restored.WeeklyBills.LowWattsWarningShown);

            Assert.IsTrue(restored.Automation.DripperPotInstanceIds.Contains(11));
            Assert.AreEqual(4, restored.Automation.FilterRefillChargesByInstanceId[22]);

            Assert.AreEqual(5, restored.Storage.OrganicSoilBags);
            Assert.AreEqual(2, restored.Storage.GeneralOrganicSoilBags);
            Assert.AreEqual(4, restored.Storage.CharcoalRefills);
            Assert.AreEqual(1, restored.Storage.GeneralCharcoalRefills);
            Assert.AreEqual(3, restored.Storage.IncensePacks);
            Assert.AreEqual(1, restored.Storage.GeneralIncensePacks);

            Assert.AreEqual(CraftGrade.E, restored.Batches[0].Grade);
            Assert.AreEqual(CraftGrade.E, restored.Batches[0].AllowedCeiling);
        }
    }
}
