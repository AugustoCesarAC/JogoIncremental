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

            // Plantio perfeito
            Assert.IsTrue(pot.ApplyPlanting(1.0f));
            Assert.AreEqual(PotPhase.GrowingNeedWater, pot.Phase);
            Assert.AreEqual(0f, pot.GrowthProgress01, 1e-5f);

            // Sem luz UV: em 6 segundos chega exatamente na metade (0.50) e pausa esperando rega
            pot.TickGrowth(6f, hasNearbyUvLamp: false);
            Assert.AreEqual(0.50f, pot.GrowthProgress01, 1e-4f);
            Assert.AreEqual(PotPhase.GrowingNeedWater, pot.Phase);
            Assert.IsTrue(pot.IsWaitingForWater);

            // Continuar passando tempo sem regar NÃO avança além de 0.50
            pot.TickGrowth(10f, hasNearbyUvLamp: true);
            Assert.AreEqual(0.50f, pot.GrowthProgress01, 1e-4f);
            Assert.AreEqual(PotPhase.GrowingNeedWater, pot.Phase);

            // Rega perfeita libera a segunda metade do ciclo
            Assert.IsTrue(pot.ApplyWatering(1.0f));
            Assert.AreEqual(PotPhase.WateredGrowing, pot.Phase);

            // Comparação com outro vaso recebendo Luz UV próxima: precisa completar antes dos 6s padrão
            var uvPot = new PotStationState { InstanceId = 2 };
            uvPot.ApplyPlanting(1.0f);
            // Com 1.65x de velocidade, 0.50 de progresso leva ~3.636s (menor que 6s)
            uvPot.TickGrowth(3.7f, hasNearbyUvLamp: true);
            Assert.IsTrue(uvPot.IsWaitingForWater);
            Assert.AreEqual(0.50f, uvPot.GrowthProgress01, 1e-4f);

            // Conclui o crescimento do primeiro vaso com Luz UV
            pot.TickGrowth(4.0f, hasNearbyUvLamp: true);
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
            pot.TickGrowth(6f, false);
            pot.ApplyWatering(1.0f);
            pot.TickGrowth(6f, false);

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

            // Planta todos os vasos vazios (ficam em GrowingNeedWater a 0.0) -> None sem travar
            emptyPot.ApplyPlanting(1.0f);
            readyPot.ApplyPlanting(1.0f);
            OperatorTaskDecision d6 = BasementSliceRules.DecideNextOperatorTask(placedItems, pots, batches);
            Assert.AreEqual(OperatorTaskKind.None, d6.Kind);
        }

        [Test]
        public void CatalogAndSpatialSynergies_ValidateAllSevenItemsLampDistanceAndRadio()
        {
            Assert.AreEqual(7, BasementCatalog.AllSpecs.Count);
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
    }
}
