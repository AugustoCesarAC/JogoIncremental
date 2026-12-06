using System.Collections.Generic;
using JogoIncremental.Core;
using NUnit.Framework;

namespace JogoIncremental.Tests
{
    [TestFixture]
    public class BasementSliceRulesTests
    {
        [Test]
        public void PotLifecycle_PausesAtHalfUntilWatered_UvLampAccelerates_AndRawHarvestCapsAtGradeB()
        {
            var pot = new PotStationState { InstanceId = 1 };
            Assert.AreEqual(PotPhase.Empty, pot.Phase);

            // Plantio perfeito: entra aguardando a 1ª rega inicial
            Assert.IsTrue(pot.ApplyPlanting(1.0f));
            Assert.AreEqual(PotPhase.NeedsInitialWater, pot.Phase);
            Assert.IsTrue(pot.IsWaitingForWater);
            Assert.AreEqual(0, pot.WateringsCompletedCount);
            Assert.AreEqual(0f, pot.GrowthProgress01, 1e-5f);

            // Antes da 1ª rega, o crescimento NÃO avança mesmo com luz UV em cima
            pot.TickGrowth(6f, hasOverheadUvLamp: true);
            Assert.AreEqual(0f, pot.GrowthProgress01, 1e-5f);
            Assert.AreEqual(PotPhase.NeedsInitialWater, pot.Phase);
            Assert.IsTrue(pot.IsWaitingForWater);

            // 1ª rega inicial libera a primeira metade do crescimento
            Assert.IsTrue(pot.ApplyWatering(1.0f));
            Assert.AreEqual(PotPhase.GrowingNeedWater, pot.Phase);
            Assert.AreEqual(1, pot.WateringsCompletedCount);
            Assert.IsFalse(pot.IsWaitingForWater);

            // Sem Luminária UV diretamente em cima (hasOverheadUvLamp: false): crescimento TRAVA em 0f!
            pot.TickGrowth(6f, hasOverheadUvLamp: false);
            Assert.AreEqual(0f, pot.GrowthProgress01, 1e-5f);
            Assert.AreEqual(PotPhase.GrowingNeedWater, pot.Phase);
            Assert.IsFalse(pot.IsWaitingForWater);

            // Com Luminária UV em cima (hasOverheadUvLamp: true): cresce até a metade (0.50) e pausa esperando a 2ª rega
            pot.TickGrowth(5.5f, hasOverheadUvLamp: true);
            Assert.AreEqual(0.50f, pot.GrowthProgress01, 1e-4f);
            Assert.AreEqual(PotPhase.GrowingNeedWater, pot.Phase);
            Assert.IsTrue(pot.IsWaitingForWater);

            // Continuar passando tempo sem regar NÃO avança além de 0.50
            pot.TickGrowth(10f, hasOverheadUvLamp: true, hasExtraUvBoost: true);
            Assert.AreEqual(0.50f, pot.GrowthProgress01, 1e-4f);
            Assert.AreEqual(PotPhase.GrowingNeedWater, pot.Phase);

            // 2ª rega perfeita libera a segunda metade do ciclo
            Assert.IsTrue(pot.ApplyWatering(1.0f));
            Assert.AreEqual(PotPhase.WateredGrowing, pot.Phase);
            Assert.AreEqual(2, pot.WateringsCompletedCount);
            Assert.IsFalse(pot.IsWaitingForWater);

            // Sem Luminária UV na segunda metade também não avança
            pot.TickGrowth(4.0f, hasOverheadUvLamp: false);
            Assert.AreEqual(0.50f, pot.GrowthProgress01, 1e-4f);
            Assert.AreEqual(PotPhase.WateredGrowing, pot.Phase);

            // Comparação com hasExtraUvBoost: true (1.65x) vs hasExtraUvBoost: false (1.15x) em 3.7s
            var uvBasePot = new PotStationState { InstanceId = 2 };
            uvBasePot.ApplyPlanting(1.0f);
            uvBasePot.ApplyWatering(1.0f);
            uvBasePot.TickGrowth(3.7f, hasOverheadUvLamp: true, hasExtraUvBoost: false);
            Assert.Less(uvBasePot.GrowthProgress01, 0.50f);
            Assert.IsFalse(uvBasePot.IsWaitingForWater);

            var uvBoostPot = new PotStationState { InstanceId = 3 };
            uvBoostPot.ApplyPlanting(1.0f);
            uvBoostPot.ApplyWatering(1.0f);
            // Com 1.65x de velocidade, 0.50 de progresso leva ~3.636s
            uvBoostPot.TickGrowth(3.7f, hasOverheadUvLamp: true, hasExtraUvBoost: true);
            Assert.IsTrue(uvBoostPot.IsWaitingForWater);
            Assert.AreEqual(0.50f, uvBoostPot.GrowthProgress01, 1e-4f);

            // Conclui o crescimento do primeiro vaso com Luminária UV em cima
            pot.TickGrowth(5.5f, hasOverheadUvLamp: true);
            Assert.AreEqual(PotPhase.ReadyToHarvest, pot.Phase);
            Assert.AreEqual(1.0f, pot.GrowthProgress01, 1e-4f);

            // Colheita perfeita (mesmo com talento Zona Dourada) NUNCA ultrapassa 79 e Grau B
            ProductBatch raw = pot.Harvest(harvestTrimScore01: 1.0f, hasGoldenZoneTalent: true);
            Assert.LessOrEqual(raw.QualityScore, GrimoirePrestigeRules.MaxRawPotScoreCapB);
            Assert.AreEqual(CraftGrade.B, raw.AllowedCeiling);
            Assert.AreEqual(CraftGrade.B, raw.Grade);
            Assert.AreEqual(BatchStage.RawHarvest, raw.Stage);

            // Vaso reseta para Empty após a colheita
            Assert.AreEqual(PotPhase.Empty, pot.Phase);
            Assert.AreEqual(0f, pot.GrowthProgress01, 1e-5f);
        }

        [Test]
        public void RefinementLadder_ElevatesBToAToSToSPlus_AndIncreasesPhoneOrderPayout()
        {
            var pot = new PotStationState { InstanceId = 10 };
            pot.ApplyPlanting(1.0f);
            pot.ApplyWatering(1.0f); // 1ª rega inicial
            pot.TickGrowth(6f, hasOverheadUvLamp: true);
            pot.ApplyWatering(1.0f); // 2ª rega na metade
            pot.TickGrowth(6f, hasOverheadUvLamp: true);

            ProductBatch raw = pot.Harvest(1.0f);
            Assert.AreEqual(CraftGrade.B, raw.Grade);

            // Varal de Cura eleva de B para A
            ProductBatch cured = BasementSliceRules.RefineInCuringRack(raw, miniGameAccuracy01: 1.0f);
            Assert.AreEqual(BatchStage.Cured, cured.Stage);
            Assert.AreEqual(CraftGrade.A, cured.AllowedCeiling);
            Assert.AreEqual(CraftGrade.A, cured.Grade);

            // Infusor de Terpenos eleva de A para S
            ProductBatch infusedS = BasementSliceRules.RefineInTerpeneInfuser(cured, miniGameAccuracy01: 1.0f, allowSPlus: false);
            Assert.AreEqual(BatchStage.Infused, infusedS.Stage);
            Assert.AreEqual(CraftGrade.S, infusedS.AllowedCeiling);
            Assert.AreEqual(CraftGrade.S, infusedS.Grade);

            // Infusor de Terpenos com teto S+ habilitado eleva até S+
            ProductBatch infusedSPlus = BasementSliceRules.RefineInTerpeneInfuser(infusedS, miniGameAccuracy01: 1.0f, allowSPlus: true);
            Assert.AreEqual(BatchStage.Infused, infusedSPlus.Stage);
            Assert.AreEqual(CraftGrade.SPlus, infusedSPlus.AllowedCeiling);
            Assert.AreEqual(CraftGrade.SPlus, infusedSPlus.Grade);

            // Embalagem na Bancada preserva/consolida cada degrau em BatchStage.Packaged
            ProductBatch packedB = BasementSliceRules.PackageBatch(raw, zipMiniGameAccuracy01: 0.9f);
            ProductBatch packedA = BasementSliceRules.PackageBatch(cured, zipMiniGameAccuracy01: 0.9f);
            ProductBatch packedS = BasementSliceRules.PackageBatch(infusedS, zipMiniGameAccuracy01: 0.9f);
            ProductBatch packedSPlus = BasementSliceRules.PackageBatch(infusedSPlus, zipMiniGameAccuracy01: 1.0f);

            Assert.AreEqual(BatchStage.Packaged, packedB.Stage);
            Assert.AreEqual(BatchStage.Packaged, packedSPlus.Stage);
            Assert.AreEqual(CraftGrade.B, packedB.Grade);
            Assert.AreEqual(CraftGrade.A, packedA.Grade);
            Assert.AreEqual(CraftGrade.S, packedS.Grade);
            Assert.AreEqual(CraftGrade.SPlus, packedSPlus.Grade);

            // Pedido de celular com MinGrade = B: graus acima de B recebem +15% de gorjeta de fidelidade
            var order = new ClientPhoneOrder
            {
                OrderId = 1,
                ClientNameKey = "phone.client.2.name",
                FlavorKey = "phone.client.2.msg",
                RequiredCount = 1,
                MinGrade = CraftGrade.B,
                BasePricePerPack = 55,
            };

            int payB = BasementSliceRules.CalculateOrderPayoutDollars(order, new[] { packedB });
            int payA = BasementSliceRules.CalculateOrderPayoutDollars(order, new[] { packedA });
            int payS = BasementSliceRules.CalculateOrderPayoutDollars(order, new[] { packedS });
            int paySPlus = BasementSliceRules.CalculateOrderPayoutDollars(order, new[] { packedSPlus });

            Assert.AreEqual(74, payB);     // round(55 * 1.35) = 74 (sem gorjeta pois Grade == MinGrade)
            Assert.AreEqual(117, payA);    // round(round(55 * 1.85) * 1.15) = 117
            Assert.AreEqual(164, payS);    // round(round(55 * 2.60) * 1.15) = 164
            Assert.AreEqual(237, paySPlus);// round(round(55 * 3.75) * 1.15) = 237

            Assert.Greater(payA, payB);
            Assert.Greater(payS, payA);
            Assert.Greater(paySPlus, payS);
        }

        [Test]
        public void DecideNextOperatorTask_FollowsPriorityOrderAndReturnsNoneWhenIdle()
        {
            BasementItemSpec curingSpec = BasementCatalog.GetSpec(BasementItemKind.CuringRack);
            BasementItemSpec packingSpec = BasementCatalog.GetSpec(BasementItemKind.PackingBench);

            var placedItems = new List<PlacedFurnitureItem>
            {
                curingSpec.ToPlacedItem(instanceId: 100, origin: new GridCoord(0, 0)),
                packingSpec.ToPlacedItem(instanceId: 101, origin: new GridCoord(3, 0)),
            };

            var emptyPot = new PotStationState { InstanceId = 1, Phase = PotPhase.Empty };
            var needWaterPot = new PotStationState
            {
                InstanceId = 2,
                Phase = PotPhase.GrowingNeedWater,
                GrowthProgress01 = 0.50f,
            };
            var growingBeforeWaterPot = new PotStationState
            {
                InstanceId = 3,
                Phase = PotPhase.GrowingNeedWater,
                GrowthProgress01 = 0.20f,
            };
            var readyPot = new PotStationState { InstanceId = 4, Phase = PotPhase.ReadyToHarvest };

            var rawBatch = new ProductBatch
            {
                BatchId = 201,
                QualityScore = 75f,
                AllowedCeiling = CraftGrade.B,
                Grade = CraftGrade.B,
                Stage = BatchStage.RawHarvest,
            };
            var curedBatch = new ProductBatch
            {
                BatchId = 202,
                QualityScore = 88f,
                AllowedCeiling = CraftGrade.A,
                Grade = CraftGrade.A,
                Stage = BatchStage.Cured,
            };

            var pots = new List<PotStationState> { emptyPot, needWaterPot, growingBeforeWaterPot, readyPot };
            var batches = new List<ProductBatch> { rawBatch, curedBatch };

            // 1º: PackBatch (lote curado pronto para embalar)
            OperatorTaskDecision d1 = BasementSliceRules.DecideNextOperatorTask(placedItems, pots, batches);
            Assert.AreEqual(OperatorTaskKind.PackBatch, d1.Kind);
            Assert.AreEqual(202, d1.TargetBatchId);
            Assert.AreEqual(101, d1.TargetStationInstanceId);

            // Remove lote curado -> 2º: CureBatch (Varal presente + lote RawHarvest)
            batches.RemoveAt(1);
            OperatorTaskDecision d2 = BasementSliceRules.DecideNextOperatorTask(placedItems, pots, batches);
            Assert.AreEqual(OperatorTaskKind.CureBatch, d2.Kind);
            Assert.AreEqual(201, d2.TargetBatchId);
            Assert.AreEqual(100, d2.TargetStationInstanceId);

            // Remove lote cru -> 3º: HarvestPot
            batches.Clear();
            OperatorTaskDecision d3 = BasementSliceRules.DecideNextOperatorTask(placedItems, pots, batches);
            Assert.AreEqual(OperatorTaskKind.HarvestPot, d3.Kind);
            Assert.AreEqual(4, d3.TargetPotInstanceId);

            // Colhe o vaso pronto -> 4º: WaterPot (apenas o vaso em 0.50, não o em 0.20)
            readyPot.Harvest(1.0f);
            OperatorTaskDecision d4 = BasementSliceRules.DecideNextOperatorTask(placedItems, pots, batches);
            Assert.AreEqual(OperatorTaskKind.WaterPot, d4.Kind);
            Assert.AreEqual(2, d4.TargetPotInstanceId);

            // Rega o vaso -> 5º: PlantPot
            needWaterPot.ApplyWatering(1.0f);
            OperatorTaskDecision d5 = BasementSliceRules.DecideNextOperatorTask(placedItems, pots, batches);
            Assert.AreEqual(OperatorTaskKind.PlantPot, d5.Kind);
            Assert.AreEqual(1, d5.TargetPotInstanceId);

            // Planta todos os vasos vazios (ficam em NeedsInitialWater até a 1ª rega) -> WaterPot, depois GrowingNeedWater a 0.0 -> None sem travar
            emptyPot.ApplyPlanting(1.0f);
            readyPot.ApplyPlanting(1.0f);
            OperatorTaskDecision d6Water = BasementSliceRules.DecideNextOperatorTask(placedItems, pots, batches);
            Assert.AreEqual(OperatorTaskKind.WaterPot, d6Water.Kind);

            emptyPot.ApplyWatering(1.0f);
            readyPot.ApplyWatering(1.0f);
            OperatorTaskDecision d6 = BasementSliceRules.DecideNextOperatorTask(placedItems, pots, batches);
            Assert.AreEqual(OperatorTaskKind.None, d6.Kind);
        }

        [Test]
        public void UvGrowLamp_PlacesDirectlyOverClayPotOnCeilingLayer_AndEnablesGrowth()
        {
            var door = new GridCoord(0, 0);
            BasementItemSpec potSpec = BasementCatalog.GetSpec(BasementItemKind.ClayPot);
            BasementItemSpec lampSpec = BasementCatalog.GetSpec(BasementItemKind.UvGrowLamp);

            Assert.AreEqual(GridLayer.Floor, potSpec.Layer);
            Assert.AreEqual(GridLayer.Ceiling, lampSpec.Layer);

            PlacedFurnitureItem potAt22 = potSpec.ToPlacedItem(instanceId: 1, origin: new GridCoord(2, 2));
            PlacedFurnitureItem lampAt22 = lampSpec.ToPlacedItem(instanceId: 2, origin: new GridCoord(2, 2));
            PlacedFurnitureItem potAt42 = potSpec.ToPlacedItem(instanceId: 3, origin: new GridCoord(4, 2));

            // Ordem 1: Vaso (Floor) primeiro -> Luminária UV (Ceiling) depois na mesma célula (2, 2)
            var itemsOrderA = new List<PlacedFurnitureItem>();
            Assert.IsTrue(RoomGridRules.CanPlaceItem(6, 6, door, in potAt22, itemsOrderA, out string reasonA1), reasonA1);
            itemsOrderA.Add(potAt22);
            Assert.IsTrue(RoomGridRules.CanPlaceItem(6, 6, door, in lampAt22, itemsOrderA, out string reasonA2), reasonA2);
            itemsOrderA.Add(lampAt22);
            Assert.IsTrue(RoomGridRules.CanPlaceItem(6, 6, door, in potAt42, itemsOrderA, out string reasonA3), reasonA3);
            itemsOrderA.Add(potAt42);

            // Ordem 2 (inversa): Luminária UV (Ceiling) primeiro -> Vaso (Floor) depois na mesma célula (2, 2)
            var itemsOrderB = new List<PlacedFurnitureItem>();
            Assert.IsTrue(RoomGridRules.CanPlaceItem(6, 6, door, in lampAt22, itemsOrderB, out string reasonB1), reasonB1);
            itemsOrderB.Add(lampAt22);
            Assert.IsTrue(RoomGridRules.CanPlaceItem(6, 6, door, in potAt22, itemsOrderB, out string reasonB2), reasonB2);
            itemsOrderB.Add(potAt22);

            Assert.IsTrue(BasementSliceRules.HasDirectOverheadUvLamp(new GridCoord(2, 2), itemsOrderA));
            Assert.IsTrue(BasementSliceRules.HasDirectOverheadUvLamp(new GridCoord(2, 2), itemsOrderB));
            Assert.IsFalse(BasementSliceRules.HasDirectOverheadUvLamp(new GridCoord(4, 2), itemsOrderA));

            // Valida que apenas o vaso com Luminária UV diretamente em cima cresce
            var litPot = new PotStationState { InstanceId = 1 };
            litPot.ApplyPlanting(1.0f);
            litPot.ApplyWatering(1.0f);
            litPot.TickGrowth(3.0f, BasementSliceRules.HasDirectOverheadUvLamp(new GridCoord(2, 2), itemsOrderA));
            Assert.Greater(litPot.GrowthProgress01, 0f);

            var unlitPot = new PotStationState { InstanceId = 3 };
            unlitPot.ApplyPlanting(1.0f);
            unlitPot.ApplyWatering(1.0f);
            unlitPot.TickGrowth(3.0f, BasementSliceRules.HasDirectOverheadUvLamp(new GridCoord(4, 2), itemsOrderA));
            Assert.AreEqual(0f, unlitPot.GrowthProgress01, 1e-5f);
        }

        [Test]
        public void CatalogAndSpatialSynergies_ValidateAllSevenItemsLampDistanceAndRadio()
        {
            Assert.AreEqual(13, BasementCatalog.AllSpecs.Count);
            Assert.AreEqual(180, BasementSliceRules.HireCostDollars);

            BasementItemSpec lamp = BasementCatalog.GetSpec(BasementItemKind.UvGrowLamp);
            BasementItemSpec radio = BasementCatalog.GetSpec(BasementItemKind.LoFiRadio);

            Assert.AreEqual("item.grow_lamp_uv.name", lamp.NameKey);
            Assert.AreEqual(220f, lamp.WattsDelta);
            Assert.IsFalse(lamp.RequiresFrontInteractionCell);
            Assert.IsTrue(BasementCatalog.GetSpec(BasementItemKind.ClayPot).RequiresFrontInteractionCell);

            var items = new List<PlacedFurnitureItem>
            {
                lamp.ToPlacedItem(1, new GridCoord(2, 2)),
            };

            Assert.IsTrue(BasementSliceRules.HasNearbyLamp(new GridCoord(3, 3), items)); // Manhattan = 2
            Assert.IsFalse(BasementSliceRules.HasNearbyLamp(new GridCoord(4, 3), items)); // Manhattan = 3
            Assert.IsFalse(BasementSliceRules.HasLoFiRadioBoost(items));

            items.Add(radio.ToPlacedItem(2, new GridCoord(0, 0)));
            Assert.IsTrue(BasementSliceRules.HasLoFiRadioBoost(items));
        }

        [Test]
        public void OperatorSkipsPlayerOccupiedStation_AndTryHarvestNeverThrowsOnConcurrentHarvest()
        {
            // Regressão real pega pela persona Novato na Rodada 1 da IA Playtester:
            // o Operador Téo colhia o mesmo vaso aberto no Modal do jogador, causando InvalidOperationException ao fechar o Modal.
            var pots = new List<PotStationState>
            {
                new PotStationState { InstanceId = 1, Phase = PotPhase.ReadyToHarvest, GrowthProgress01 = 1f },
                new PotStationState { InstanceId = 2, Phase = PotPhase.Empty },
            };

            // Com o vaso #1 ocupado pelo Modal do jogador, o Operador pula #1 e vai plantar #2!
            OperatorTaskDecision decision = BasementSliceRules.DecideNextOperatorTask(
                placedItems: new List<PlacedFurnitureItem>(),
                pots: pots,
                batches: new List<ProductBatch>(),
                playerOccupiedStationInstanceId: 1);

            Assert.AreEqual(OperatorTaskKind.PlantPot, decision.Kind);
            Assert.AreEqual(2, decision.TargetPotInstanceId);

            // Primeira colheita tem sucesso; segunda chamada concorrente em vaso já colhido retorna false sem lançar exceção!
            Assert.IsTrue(pots[0].TryHarvest(batchId: 50, harvestTrimScore01: 0.9f, hasGoldenZoneTalent: false, out ProductBatch firstBatch));
            Assert.AreEqual(CraftGrade.B, firstBatch.AllowedCeiling);
            Assert.IsFalse(pots[0].TryHarvest(batchId: 51, harvestTrimScore01: 0.9f, hasGoldenZoneTalent: false, out _));
        }

        [Test]
        public void HarvestPotToBuds_YieldsThreeIndividualBuds_AndOrdersRequestVariedQuantities()
        {
            var pot = new PotStationState { InstanceId = 7 };
            Assert.IsTrue(pot.ApplyPlanting(1.0f));
            Assert.IsTrue(pot.ApplyWatering(1.0f));
            pot.TickGrowth(6f, hasOverheadUvLamp: true);
            Assert.IsTrue(pot.ApplyWatering(1.0f));
            pot.TickGrowth(6f, hasOverheadUvLamp: true);
            Assert.AreEqual(PotPhase.ReadyToHarvest, pot.Phase);

            int nextId = 300;
            var list = new List<ProductBatch>();
            int harvestedCount = BasementSliceRules.HarvestPotToBuds(pot, ref nextId, 1.0f, false, list);

            Assert.AreEqual(3, harvestedCount);
            Assert.AreEqual(3, list.Count);
            Assert.AreEqual(303, nextId);
            Assert.AreEqual(PotPhase.Empty, pot.Phase);

            for (int i = 0; i < list.Count; i++)
            {
                Assert.AreEqual(300 + i, list[i].BatchId);
                Assert.AreEqual(BatchStage.RawHarvest, list[i].Stage);
                Assert.AreEqual(CraftGrade.B, list[i].AllowedCeiling);
                Assert.AreEqual(CraftGrade.B, list[i].Grade);
                Assert.LessOrEqual(list[i].QualityScore, GrimoirePrestigeRules.MaxRawPotScoreCapB);
            }

            // Colher novamente o mesmo vaso já vazio retorna 0 e não altera nextId
            Assert.AreEqual(0, BasementSliceRules.HarvestPotToBuds(pot, ref nextId, 1.0f, false, list));
            Assert.AreEqual(303, nextId);

            // Pedidos do celular variam entre 1 e 4 pacotes conforme cliente e serial
            var observedCounts = new HashSet<int>();
            for (int serial = 1; serial <= 6; serial++)
            {
                for (int slot = 1; slot <= 3; slot++)
                {
                    int req = BasementSliceRules.ComputeOrderRequiredPacks(serial, slot);
                    Assert.GreaterOrEqual(req, 1);
                    Assert.LessOrEqual(req, 4);
                    observedCounts.Add(req);
                }
            }

            CollectionAssert.AreEquivalent(new[] { 1, 2, 3, 4 }, observedCounts);
        }

        [Test]
        public void DecideNextOperatorTask_PrioritizesGeneralShelfBatchesBeforeDedicated()
        {
            var placedItems = new List<PlacedFurnitureItem>
            {
                BasementCatalog.GetSpec(BasementItemKind.CuringRack).ToPlacedItem(100, new GridCoord(0, 0)),
                BasementCatalog.GetSpec(BasementItemKind.PackingBench).ToPlacedItem(101, new GridCoord(3, 0)),
            };
            var pots = new List<PotStationState>();

            // Lote dedicado tem qualidade maior (92), mas lote na Estante Geral (80) deve ser embalado primeiro!
            var batches = new List<ProductBatch>
            {
                new ProductBatch
                {
                    BatchId = 301,
                    QualityScore = 92f,
                    Stage = BatchStage.Cured,
                    StoredInGeneralShelf = false,
                },
                new ProductBatch
                {
                    BatchId = 302,
                    QualityScore = 80f,
                    Stage = BatchStage.Cured,
                    StoredInGeneralShelf = true,
                },
                new ProductBatch
                {
                    BatchId = 303,
                    QualityScore = 75f,
                    Stage = BatchStage.RawHarvest,
                    StoredInGeneralShelf = false,
                },
                new ProductBatch
                {
                    BatchId = 304,
                    QualityScore = 65f,
                    Stage = BatchStage.RawHarvest,
                    StoredInGeneralShelf = true,
                },
            };

            OperatorTaskDecision packGeneral = BasementSliceRules.DecideNextOperatorTask(placedItems, pots, batches);
            Assert.AreEqual(OperatorTaskKind.PackBatch, packGeneral.Kind);
            Assert.AreEqual(302, packGeneral.TargetBatchId);

            // Remove lotes curados -> operador cura lote RawHarvest da Estante Geral (304) antes do dedicado (303)
            batches.RemoveRange(0, 2);
            OperatorTaskDecision cureGeneral = BasementSliceRules.DecideNextOperatorTask(placedItems, pots, batches);
            Assert.AreEqual(OperatorTaskKind.CureBatch, cureGeneral.Kind);
            Assert.AreEqual(304, cureGeneral.TargetBatchId);
        }

        [Test]
        public void PhoneDealRules_CounterOffer_AcceptsRejectsAndLocksSingleAttempt()
        {
            // Probabilidade escala limpo: +10% ~= 0.85, +20% ~= 0.60
            var baseOrder = new ClientPhoneOrder { OrderId = 1, BasePricePerPack = 60, RequiredCount = 2 };
            Assert.AreEqual(0.85f, PhoneDealRules.ComputeCounterOfferAcceptChance01(baseOrder, 10, 0), 1e-4f);
            Assert.AreEqual(0.60f, PhoneDealRules.ComputeCounterOfferAcceptChance01(baseOrder, 20, 0), 1e-4f);

            // Determinismo: encontra seed que aceita e seed que rejeita para validar os dois fluxos + trava
            uint acceptSeed = 0u;
            bool foundAccept = false;
            uint rejectSeed = 0u;
            bool foundReject = false;

            for (uint s = 1; s < 200; s++)
            {
                var probe = new ClientPhoneOrder { OrderId = 10, BasePricePerPack = 100, RequiredCount = 2 };
                uint rng = s;
                Assert.IsTrue(PhoneDealRules.TryEvaluateCounterOffer(probe, priceBoostPct: 20, extraPacks: 1, ref rng, out bool accepted));
                if (accepted && !foundAccept)
                {
                    foundAccept = true;
                    acceptSeed = s;
                }
                else if (!accepted && !foundReject)
                {
                    foundReject = true;
                    rejectSeed = s;
                }
                if (foundAccept && foundReject)
                    break;
            }

            Assert.IsTrue(foundAccept, "Deve haver seeds determinísticas em que o cliente aceita a contra-proposta.");
            Assert.IsTrue(foundReject, "Deve haver seeds determinísticas em que o cliente rejeita a contra-proposta.");

            // Caso aceito: atualiza BasePricePerPack, RequiredCount, CounterOfferBonusPct e trava contra spam
            var acceptedOrder = new ClientPhoneOrder { OrderId = 11, BasePricePerPack = 100, RequiredCount = 2 };
            uint rngA = acceptSeed;
            Assert.IsTrue(PhoneDealRules.TryEvaluateCounterOffer(acceptedOrder, priceBoostPct: 20, extraPacks: 1, ref rngA, out bool wasAccepted));
            Assert.IsTrue(wasAccepted);
            Assert.IsTrue(acceptedOrder.CounterOfferAttempted);
            Assert.IsTrue(acceptedOrder.CounterOfferAccepted);
            Assert.AreEqual(20, acceptedOrder.CounterOfferBonusPct);
            Assert.AreEqual(120, acceptedOrder.BasePricePerPack);
            Assert.AreEqual(3, acceptedOrder.RequiredCount);

            // Segunda tentativa na mesma ordem é bloqueada!
            Assert.IsFalse(PhoneDealRules.TryEvaluateCounterOffer(acceptedOrder, priceBoostPct: 10, extraPacks: 0, ref rngA, out _));

            // Caso rejeitado: preserva preço/quantidade originais e trava também
            var rejectedOrder = new ClientPhoneOrder { OrderId = 12, BasePricePerPack = 100, RequiredCount = 2 };
            uint rngR = rejectSeed;
            Assert.IsTrue(PhoneDealRules.TryEvaluateCounterOffer(rejectedOrder, priceBoostPct: 20, extraPacks: 1, ref rngR, out bool wasAcceptedR));
            Assert.IsFalse(wasAcceptedR);
            Assert.IsTrue(rejectedOrder.CounterOfferAttempted);
            Assert.IsFalse(rejectedOrder.CounterOfferAccepted);
            Assert.AreEqual(0, rejectedOrder.CounterOfferBonusPct);
            Assert.AreEqual(100, rejectedOrder.BasePricePerPack);
            Assert.AreEqual(2, rejectedOrder.RequiredCount);
            Assert.IsFalse(PhoneDealRules.TryEvaluateCounterOffer(rejectedOrder, priceBoostPct: 10, extraPacks: 0, ref rngR, out _));
        }
    }
}
