using System.Collections.Generic;
using JogoIncremental.Core;
using NUnit.Framework;

namespace JogoIncremental.Tests
{
    [TestFixture]
    public class Marco3RulesTests
    {
        [Test]
        public void DayCycle_PhaseProgression_FollowsEveningToDawnIntervals()
        {
            Assert.AreEqual(DayPhase.Evening, DayCycleAndBillsRules.ResolvePhase(0.00f));
            Assert.AreEqual(DayPhase.Evening, DayCycleAndBillsRules.ResolvePhase(0.19f));
            Assert.AreEqual(DayPhase.RainyNight, DayCycleAndBillsRules.ResolvePhase(0.20f));
            Assert.AreEqual(DayPhase.RainyNight, DayCycleAndBillsRules.ResolvePhase(0.61f));
            Assert.AreEqual(DayPhase.LateNight, DayCycleAndBillsRules.ResolvePhase(0.62f));
            Assert.AreEqual(DayPhase.LateNight, DayCycleAndBillsRules.ResolvePhase(0.85f));
            Assert.AreEqual(DayPhase.Dawn, DayCycleAndBillsRules.ResolvePhase(0.86f));
            Assert.AreEqual(DayPhase.Dawn, DayCycleAndBillsRules.ResolvePhase(0.99f));

            Assert.AreEqual("time.phase.evening", DayCycleAndBillsRules.GetPhaseLabelKey(DayPhase.Evening));
            Assert.AreEqual("time.phase.rainy_night", DayCycleAndBillsRules.GetPhaseLabelKey(DayPhase.RainyNight));
            Assert.AreEqual("time.phase.late_night", DayCycleAndBillsRules.GetPhaseLabelKey(DayPhase.LateNight));
            Assert.AreEqual("time.phase.dawn", DayCycleAndBillsRules.GetPhaseLabelKey(DayPhase.Dawn));
        }

        [Test]
        public void DayCycle_SoftBillsClosure_NeverGoesNegative_SlowsOnUnpaidWages_AndAutoSettles()
        {
            var state = new DayCycleState
            {
                DayNumber = 1,
                TimeOfDay01 = 0.90f,
            };

            // 1 operador ($45) + luz (400W * 0.035 = $14) = $59 devidos, mas caixa só tem $20
            int money = 20;
            bool closed = DayCycleAndBillsRules.TickDayCycle(
                state,
                dtSeconds: 0.15f * DayCycleState.DefaultDayDurationSeconds,
                hiredOperatorsCount: 1,
                totalRoomWatts: 400f,
                ref money,
                out DailyBillsSummary summary);

            Assert.IsTrue(closed);
            Assert.AreEqual(1, summary.DayClosed);
            Assert.AreEqual(45, summary.WagesDollars);
            Assert.AreEqual(14, summary.PowerBillDollars);
            Assert.AreEqual(20, summary.TotalPaidDollars);
            Assert.IsTrue(summary.HadShortfall);

            // Fechamento suave: dinheiro zera sem ficar negativo, dia avança e operador entra em atraso
            Assert.AreEqual(0, money);
            Assert.AreEqual(2, state.DayNumber);
            Assert.AreEqual(1, state.UnpaidWagesDays);
            Assert.IsTrue(state.IsOperatorSlowedByUnpaidWages);

            // Jogador ganha dinheiro suficiente (>= $45) durante o dia -> quita automaticamente no próximo tick
            money = DayCycleState.BaseWagePerOperatorPerDay;
            bool closedMidDay = DayCycleAndBillsRules.TickDayCycle(
                state,
                dtSeconds: 10f,
                hiredOperatorsCount: 1,
                totalRoomWatts: 400f,
                ref money,
                out _);

            Assert.IsFalse(closedMidDay);
            Assert.AreEqual(0, state.UnpaidWagesDays);
            Assert.IsFalse(state.IsOperatorSlowedByUnpaidWages);
        }

        [Test]
        public void DayCycle_AdvanceSleepToNextNight_RestoresEnergyAdvancesDayAndPaysBills()
        {
            var state = new DayCycleState
            {
                DayNumber = 2,
                TimeOfDay01 = 0.75f,
            };
            var needs = new PlayerNeedsState
            {
                Energy01 = 0.18f,
            };

            int money = 200;
            bool closed = DayCycleAndBillsRules.AdvanceSleepToNextNight(
                state,
                needs,
                hiredOperatorsCount: 1,
                totalRoomWatts: 300f, // round(300 * 0.035 = 10.5) -> 10 (banker's rounding) ou 11
                ref money,
                out DailyBillsSummary summary);

            Assert.IsTrue(closed);
            Assert.AreEqual(1f, needs.Energy01, 1e-5f);
            Assert.AreEqual(3, state.DayNumber);
            Assert.AreEqual(0.22f, state.TimeOfDay01, 1e-4f);
            Assert.AreEqual(DayPhase.RainyNight, state.CurrentPhase);
            Assert.IsFalse(summary.HadShortfall);
            Assert.AreEqual(200 - summary.TotalPaidDollars, money);
        }

        [Test]
        public void StorageShelf_BaseCapacities_CycleShelfCategory_AndBuyRefusalWhenPrimaryFull()
        {
            var storage = new StorageInventoryState();

            Assert.AreEqual(StorageShelfAndInventoryRules.BasePrimarySlots,
                StorageShelfAndInventoryRules.GetCategoryCapacity(storage, StorageCategory.PrimaryInputs));
            Assert.AreEqual(StorageShelfAndInventoryRules.BaseIntermediateSlots,
                StorageShelfAndInventoryRules.GetCategoryCapacity(storage, StorageCategory.IntermediateStock));
            Assert.AreEqual(StorageShelfAndInventoryRules.BaseReadySlots,
                StorageShelfAndInventoryRules.GetCategoryCapacity(storage, StorageCategory.ReadyToSell));

            // 1º ciclo em estante nova registra em IntermediateStock (+12)
            StorageCategory cat1 = StorageShelfAndInventoryRules.CycleShelfCategory(storage, instanceId: 101);
            Assert.AreEqual(StorageCategory.IntermediateStock, cat1);
            Assert.AreEqual(
                StorageShelfAndInventoryRules.BaseIntermediateSlots + StorageShelfAndInventoryRules.SlotsPerStorageShelf,
                StorageShelfAndInventoryRules.GetCategoryCapacity(storage, StorageCategory.IntermediateStock));

            // 2º ciclo -> ReadyToSell (+12)
            StorageCategory cat2 = StorageShelfAndInventoryRules.CycleShelfCategory(storage, instanceId: 101);
            Assert.AreEqual(StorageCategory.ReadyToSell, cat2);
            Assert.AreEqual(StorageShelfAndInventoryRules.BaseIntermediateSlots,
                StorageShelfAndInventoryRules.GetCategoryCapacity(storage, StorageCategory.IntermediateStock));
            Assert.AreEqual(
                StorageShelfAndInventoryRules.BaseReadySlots + StorageShelfAndInventoryRules.SlotsPerStorageShelf,
                StorageShelfAndInventoryRules.GetCategoryCapacity(storage, StorageCategory.ReadyToSell));

            // 3º ciclo -> PrimaryInputs (+12)
            StorageCategory cat3 = StorageShelfAndInventoryRules.CycleShelfCategory(storage, instanceId: 101);
            Assert.AreEqual(StorageCategory.PrimaryInputs, cat3);
            Assert.AreEqual(
                StorageShelfAndInventoryRules.BasePrimarySlots + StorageShelfAndInventoryRules.SlotsPerStorageShelf,
                StorageShelfAndInventoryRules.GetCategoryCapacity(storage, StorageCategory.PrimaryInputs));

            // Remove estante para voltar ao limite base de 20 slots primários
            StorageShelfAndInventoryRules.RemoveShelf(storage, 101);
            Assert.AreEqual(StorageShelfAndInventoryRules.BasePrimarySlots,
                StorageShelfAndInventoryRules.GetCategoryCapacity(storage, StorageCategory.PrimaryInputs));

            // Estado inicial tem 4+4+1+0+1+1+6 = 17 itens primários (capacidade 20)
            // Comprar pacote de 3 sacos de terra ($10) cabe exatamente em 20
            int money = 200;
            Assert.IsTrue(StorageShelfAndInventoryRules.TryBuyPrimaryInputPack(
                storage, PrimaryInputKind.SoilBag, ref money, out string reason));
            Assert.AreEqual(string.Empty, reason);
            Assert.AreEqual(190, money);
            Assert.AreEqual(20, storage.TotalPrimaryInputsCount);

            // Tentar comprar mais insumos com PrimaryInputs lotado recusa sem descontar dinheiro
            Assert.IsFalse(StorageShelfAndInventoryRules.TryBuyPrimaryInputPack(
                storage, PrimaryInputKind.SoilBag, ref money, out reason));
            Assert.AreEqual("storage.err.full_primary", reason);
            Assert.AreEqual(190, money);
        }

        [Test]
        public void StorageInventory_TryConsumePlantingInputs_ConsumesSeedAndSoil_WithFallbackAndMissingGuards()
        {
            var storage = new StorageInventoryState
            {
                SoilBags = 2,
                SeedsBrisaVerde = 1,
                SeedsNevoaRoxa = 1,
                SeedsAmbarLoFi = 0,
            };

            // Consome semente pedida (Névoa Roxa) + 1 terra
            Assert.IsTrue(StorageShelfAndInventoryRules.TryConsumePlantingInputs(
                storage, CannabisStrainId.NevoaRoxa, out CannabisStrainId planted1));
            Assert.AreEqual(CannabisStrainId.NevoaRoxa, planted1);
            Assert.AreEqual(0, storage.SeedsNevoaRoxa);
            Assert.AreEqual(1, storage.SoilBags);

            // Sem Âmbar Lo-Fi, faz fallback para Brisa Verde + 1 terra
            Assert.IsTrue(StorageShelfAndInventoryRules.TryConsumePlantingInputs(
                storage, CannabisStrainId.AmbarLoFi, out CannabisStrainId planted2));
            Assert.AreEqual(CannabisStrainId.BrisaVerde, planted2);
            Assert.AreEqual(0, storage.SeedsBrisaVerde);
            Assert.AreEqual(0, storage.SoilBags);

            // Sem sementes ou sem terra, recusa
            storage.SeedsBrisaVerde = 2;
            storage.SoilBags = 0;
            Assert.IsFalse(StorageShelfAndInventoryRules.TryConsumePlantingInputs(
                storage, CannabisStrainId.BrisaVerde, out _));
        }

        [Test]
        public void DiagnoseOperatorBlockReason_DetectsBreakerShelvesUvAndMissingInputs()
        {
            var world = new BasementWorldState();
            world.PlacedItems.Add(BasementCatalog.GetSpec(BasementItemKind.ClayPot).ToPlacedItem(1, new GridCoord(2, 2)));
            var pot = new PotStationState { InstanceId = 1, Phase = PotPhase.ReadyToHarvest };
            world.Pots.Add(pot);

            // 1) Disjuntor caído tem prioridade máxima
            Assert.AreEqual(
                OperatorBlockReason.BreakerTripped,
                StorageShelfAndInventoryRules.DiagnoseOperatorBlockReason(world, isBreakerTripped: true, default));

            // 2) Estante Intermediária cheia impede colheita
            for (int i = 0; i < StorageShelfAndInventoryRules.BaseIntermediateSlots; i++)
            {
                world.Batches.Add(new ProductBatch { BatchId = i + 1, Stage = BatchStage.RawHarvest });
            }
            Assert.AreEqual(
                OperatorBlockReason.ShelfFullIntermediate,
                StorageShelfAndInventoryRules.DiagnoseOperatorBlockReason(world, isBreakerTripped: false, default));

            // 3) Com 1 lote intermediário e Estante Pronta cheia, detecta ShelfFullReady
            world.Batches.Clear();
            world.Batches.Add(new ProductBatch { BatchId = 1, Stage = BatchStage.RawHarvest });
            for (int i = 0; i < StorageShelfAndInventoryRules.BaseReadySlots; i++)
            {
                world.Batches.Add(new ProductBatch { BatchId = i + 10, Stage = BatchStage.Packaged });
            }
            pot.Phase = PotPhase.Empty;
            Assert.AreEqual(
                OperatorBlockReason.ShelfFullReady,
                StorageShelfAndInventoryRules.DiagnoseOperatorBlockReason(world, isBreakerTripped: false, default));

            // 4) Vaso crescendo sem Luminária UV exatamente acima
            world.Batches.Clear();
            pot.Phase = PotPhase.GrowingNeedWater;
            Assert.AreEqual(
                OperatorBlockReason.MissingUvLamp,
                StorageShelfAndInventoryRules.DiagnoseOperatorBlockReason(world, isBreakerTripped: false, default));

            // 5) Vaso vazio e sem terra -> MissingPrimaryInputs
            pot.Phase = PotPhase.Empty;
            world.Storage.SoilBags = 0;
            Assert.AreEqual(
                OperatorBlockReason.MissingPrimaryInputs,
                StorageShelfAndInventoryRules.DiagnoseOperatorBlockReason(world, isBreakerTripped: false, default));
        }

        [Test]
        public void EdiblesAndStrains_ThreeStrainsDistinctMultipliers_AndPreferredStrainTip35Percent()
        {
            StrainSpec brisa = EdiblesAndStrainsRules.GetStrain(CannabisStrainId.BrisaVerde);
            StrainSpec nevoa = EdiblesAndStrainsRules.GetStrain(CannabisStrainId.NevoaRoxa);
            StrainSpec ambar = EdiblesAndStrainsRules.GetStrain(CannabisStrainId.AmbarLoFi);

            Assert.AreEqual(3, EdiblesAndStrainsRules.AllStrains.Count);
            Assert.Less(brisa.PriceMultiplier, nevoa.PriceMultiplier);
            Assert.Less(nevoa.PriceMultiplier, ambar.PriceMultiplier);
            Assert.Greater(brisa.GrowthSpeedMultiplier, nevoa.GrowthSpeedMultiplier);
            Assert.Greater(nevoa.GrowthSpeedMultiplier, ambar.GrowthSpeedMultiplier);
            Assert.Less(brisa.SmellMultiplier, nevoa.SmellMultiplier);
            Assert.Less(nevoa.SmellMultiplier, ambar.SmellMultiplier);

            var pack = new ProductBatch
            {
                BatchId = 1,
                Grade = CraftGrade.B,
                Stage = BatchStage.Packaged,
                Strain = CannabisStrainId.NevoaRoxa,
                Kind = ProductKind.FlowerPack,
            };

            int basePayout = EdiblesAndStrainsRules.ComputePackPayoutDollars(
                basePricePerPack: 100,
                pack,
                orderMinGrade: CraftGrade.B,
                preferredStrain: CannabisStrainId.BrisaVerde,
                orderWantsEdible: false);

            int preferredPayout = EdiblesAndStrainsRules.ComputePackPayoutDollars(
                basePricePerPack: 100,
                pack,
                orderMinGrade: CraftGrade.B,
                preferredStrain: CannabisStrainId.NevoaRoxa,
                orderWantsEdible: false);

            Assert.AreEqual(1.35f, (float)preferredPayout / basePayout, 0.02f);
        }

        [Test]
        public void EdiblesAndStrains_BasementExpansion10x8_RaisesMaxOperators_AndCraftBrowniePays265x()
        {
            bool isExpanded = false;
            int money = EdiblesAndStrainsRules.BasementExpansionCostDollars + 100;

            EdiblesAndStrainsRules.GetRoomDimensions(isExpanded, out int w0, out int d0);
            Assert.AreEqual(8, w0);
            Assert.AreEqual(6, d0);
            Assert.AreEqual(1, EdiblesAndStrainsRules.GetMaxOperatorsForBasement(isExpanded));

            Assert.IsTrue(EdiblesAndStrainsRules.TryPurchaseBasementExpansion(ref money, ref isExpanded));
            Assert.IsTrue(isExpanded);
            Assert.AreEqual(100, money);

            EdiblesAndStrainsRules.GetRoomDimensions(isExpanded, out int w1, out int d1);
            Assert.AreEqual(10, w1);
            Assert.AreEqual(8, d1);
            Assert.AreEqual(2, EdiblesAndStrainsRules.GetMaxOperatorsForBasement(isExpanded));

            // Compra repetida é recusada
            Assert.IsFalse(EdiblesAndStrainsRules.TryPurchaseBasementExpansion(ref money, ref isExpanded));

            // CraftArtisanBrownie gera ProductKind.ArtisanBrownie já Packaged e ~2.65x o valor
            var budA = new ProductBatch
            {
                BatchId = 10,
                QualityScore = 76f,
                AllowedCeiling = CraftGrade.A,
                Grade = CraftGrade.A,
                Stage = BatchStage.Cured,
                Strain = CannabisStrainId.BrisaVerde,
                Kind = ProductKind.FlowerPack,
            };
            var budB = new ProductBatch
            {
                BatchId = 11,
                QualityScore = 78f,
                AllowedCeiling = CraftGrade.A,
                Grade = CraftGrade.A,
                Stage = BatchStage.Cured,
                Strain = CannabisStrainId.AmbarLoFi,
                Kind = ProductKind.FlowerPack,
            };

            ProductBatch brownie = EdiblesAndStrainsRules.CraftArtisanBrownie(budA, budB, newBatchId: 50, kitchenMiniGameAccuracy01: 1.0f);
            Assert.AreEqual(50, brownie.BatchId);
            Assert.AreEqual(ProductKind.ArtisanBrownie, brownie.Kind);
            Assert.AreEqual(BatchStage.Packaged, brownie.Stage);
            Assert.AreEqual(CannabisStrainId.AmbarLoFi, brownie.Strain);

            var equivalentFlower = new ProductBatch
            {
                BatchId = 51,
                QualityScore = brownie.QualityScore,
                AllowedCeiling = brownie.AllowedCeiling,
                Grade = brownie.Grade,
                Stage = BatchStage.Packaged,
                Strain = brownie.Strain,
                Kind = ProductKind.FlowerPack,
            };

            int flowerPayout = EdiblesAndStrainsRules.ComputePackPayoutDollars(
                basePricePerPack: 100,
                equivalentFlower,
                orderMinGrade: equivalentFlower.Grade,
                preferredStrain: CannabisStrainId.BrisaVerde,
                orderWantsEdible: true);

            int browniePayout = EdiblesAndStrainsRules.ComputePackPayoutDollars(
                basePricePerPack: 100,
                brownie,
                orderMinGrade: brownie.Grade,
                preferredStrain: CannabisStrainId.BrisaVerde,
                orderWantsEdible: true);

            Assert.AreEqual(EdiblesAndStrainsRules.EdiblePriceMultiplier, (float)browniePayout / flowerPayout, 0.02f);
        }

        [Test]
        public void LandlordAndPlaza_IntercomTriggersOver80PercentSmell_AndResolvesWithAllThreeChoices()
        {
            var state = new LandlordAndPlazaState();

            // Abaixo de 80% de aroma não dispara
            LandlordAndPlazaRules.TickTimers(state, netSmell01: 0.75f, dtSeconds: 25f);
            Assert.IsFalse(state.IsIntercomRinging);

            // Aroma >= 80% por 18s dispara interfone
            LandlordAndPlazaRules.TickTimers(state, netSmell01: 0.80f, dtSeconds: 18f);
            Assert.IsTrue(state.IsIntercomRinging);

            // Escolha 1: PayTip ($65)
            int money = 100;
            var batches = new List<ProductBatch>();
            Assert.IsTrue(LandlordAndPlazaRules.TryResolveLandlordIntercom(
                state, LandlordChoiceKind.PayTip, ref money, batches, out string msgTip));
            Assert.AreEqual("landlord.res.tip", msgTip);
            Assert.AreEqual(35, money);
            Assert.IsFalse(state.IsIntercomRinging);
            Assert.Greater(state.LandlordCalmBuffSeconds, 0f);
            Assert.AreEqual(1, state.VisitsHandledCount);

            // Escolha 2: OfferSample (consome 1 pacote Packaged)
            state.LandlordCalmBuffSeconds = 0f;
            LandlordAndPlazaRules.TickTimers(state, netSmell01: 0.90f, dtSeconds: 18f);
            Assert.IsTrue(state.IsIntercomRinging);

            Assert.IsFalse(LandlordAndPlazaRules.TryResolveLandlordIntercom(
                state, LandlordChoiceKind.OfferSample, ref money, batches, out string msgNoSample));
            Assert.AreEqual("landlord.err.no_sample", msgNoSample);

            batches.Add(new ProductBatch { BatchId = 1, Stage = BatchStage.Packaged });
            Assert.IsTrue(LandlordAndPlazaRules.TryResolveLandlordIntercom(
                state, LandlordChoiceKind.OfferSample, ref money, batches, out string msgSample));
            Assert.AreEqual("landlord.res.sample", msgSample);
            Assert.AreEqual(0, batches.Count);
            Assert.IsFalse(state.IsIntercomRinging);
            Assert.AreEqual(2, state.VisitsHandledCount);

            // Escolha 3: PauseCultivation (grátis, pausa cultivo por 45s)
            state.LandlordCalmBuffSeconds = 0f;
            LandlordAndPlazaRules.TickTimers(state, netSmell01: 0.90f, dtSeconds: 18f);
            Assert.IsTrue(state.IsIntercomRinging);

            Assert.IsTrue(LandlordAndPlazaRules.TryResolveLandlordIntercom(
                state, LandlordChoiceKind.PauseCultivation, ref money, batches, out string msgPause));
            Assert.AreEqual("landlord.res.pause", msgPause);
            Assert.IsFalse(state.IsIntercomRinging);
            Assert.AreEqual(LandlordAndPlazaRules.LandlordPauseDurationSeconds, state.PauseCultivationSecondsRemaining, 1e-4f);
            Assert.AreEqual(3, state.VisitsHandledCount);
        }

        [Test]
        public void LandlordAndPlaza_PlazaMultipliers_AlternationReducesHeat_AndCooldown45sAfterThreeConsecutive()
        {
            Assert.AreEqual(1.45f, LandlordAndPlazaRules.GetVenuePriceMultiplier(SaleVenueKind.NightPlaza, DayPhase.RainyNight), 1e-4f);
            Assert.AreEqual(1.45f, LandlordAndPlazaRules.GetVenuePriceMultiplier(SaleVenueKind.NightPlaza, DayPhase.LateNight), 1e-4f);
            Assert.AreEqual(1.20f, LandlordAndPlazaRules.GetVenuePriceMultiplier(SaleVenueKind.NightPlaza, DayPhase.Evening), 1e-4f);
            Assert.AreEqual(1.20f, LandlordAndPlazaRules.GetVenuePriceMultiplier(SaleVenueKind.NightPlaza, DayPhase.Dawn), 1e-4f);

            var state = new LandlordAndPlazaState();
            float heat = 0.50f;

            // 1ª entrega na Praça (muda de PhoneDelivery -> NightPlaza): reduz heat
            LandlordAndPlazaRules.RecordExternalDelivery(state, SaleVenueKind.NightPlaza, isSmellFreeEdible: false, ref heat);
            float heatAfterPlaza1 = heat;
            Assert.Less(heatAfterPlaza1, 0.50f);

            // Alternar para Beco Chuvoso reduz ainda mais o StreetHeat01
            LandlordAndPlazaRules.RecordExternalDelivery(state, SaleVenueKind.RainyAlley, isSmellFreeEdible: false, ref heat);
            Assert.Less(heat, heatAfterPlaza1);

            // Voltar para Praça também reduz heat na troca de rota (1ª vez na nova sequência)
            float heatBeforeReturn = heat;
            LandlordAndPlazaRules.RecordExternalDelivery(state, SaleVenueKind.NightPlaza, isSmellFreeEdible: false, ref heat);
            Assert.Less(heat, heatBeforeReturn);
            Assert.IsTrue(LandlordAndPlazaRules.IsVenueAvailable(state, SaleVenueKind.NightPlaza));

            // 2ª e 3ª entregas seguidas na Praça disparam cooldown de 45s
            LandlordAndPlazaRules.RecordExternalDelivery(state, SaleVenueKind.NightPlaza, isSmellFreeEdible: false, ref heat);
            Assert.IsTrue(LandlordAndPlazaRules.IsVenueAvailable(state, SaleVenueKind.NightPlaza));

            LandlordAndPlazaRules.RecordExternalDelivery(state, SaleVenueKind.NightPlaza, isSmellFreeEdible: false, ref heat);
            Assert.AreEqual(45f, state.PlazaCooldownSeconds, 1e-4f);
            Assert.IsFalse(LandlordAndPlazaRules.IsVenueAvailable(state, SaleVenueKind.NightPlaza));
        }

        [Test]
        public void BasementSlice_TryMoveAndTrySellPlacedItem_HandlesDoorSafetyRefundAndCoreProtection()
        {
            var doorCell = new GridCoord(3, 0);
            var placed = new List<PlacedFurnitureItem>
            {
                BasementCatalog.GetSpec(BasementItemKind.ClayPot).ToPlacedItem(1, new GridCoord(1, 1)),
                BasementCatalog.GetSpec(BasementItemKind.ClayPot).ToPlacedItem(2, new GridCoord(2, 1)),
                BasementCatalog.GetSpec(BasementItemKind.PackingBench).ToPlacedItem(3, new GridCoord(5, 2)),
                BasementCatalog.GetSpec(BasementItemKind.CuringRack).ToPlacedItem(4, new GridCoord(0, 3)),
            };

            // Mover para célula livre funciona
            Assert.IsTrue(BasementSliceRules.TryMovePlacedItem(
                roomWidth: 8, roomDepth: 6, doorCell, placed, instanceId: 1,
                newOrigin: new GridCoord(4, 1), newQuarterTurns: 0, out string moveErr));
            Assert.AreEqual(string.Empty, moveErr);
            Assert.AreEqual(new GridCoord(4, 1), placed[0].Origin);

            // Recusar mover sobre a porta
            Assert.IsFalse(BasementSliceRules.TryMovePlacedItem(
                roomWidth: 8, roomDepth: 6, doorCell, placed, instanceId: 1,
                newOrigin: doorCell, newQuarterTurns: 0, out string doorErr));
            Assert.AreEqual("grid.refusal.blocks_door", doorErr);
            Assert.AreEqual(new GridCoord(4, 1), placed[0].Origin);

            // Venda de móvel não essencial reembolsa 70% ($110 * 0.70 = $77)
            int money = 100;
            Assert.IsTrue(BasementSliceRules.TrySellPlacedItem(placed, instanceId: 4, ref money, out int refundRack, out string sellErr));
            Assert.AreEqual(string.Empty, sellErr);
            Assert.AreEqual(77, refundRack);
            Assert.AreEqual(177, money);

            // Vender 1 dos 2 vasos é permitido ($40 * 0.70 = $28)
            Assert.IsTrue(BasementSliceRules.TrySellPlacedItem(placed, instanceId: 2, ref money, out int refundPot, out _));
            Assert.AreEqual(28, refundPot);
            Assert.AreEqual(205, money);

            // Proteger último vaso e última bancada de embalagem
            Assert.IsFalse(BasementSliceRules.TrySellPlacedItem(placed, instanceId: 1, ref money, out int zeroRefund1, out string errLastPot));
            Assert.AreEqual(0, zeroRefund1);
            Assert.AreEqual("grid.err.cannot_sell_last_core", errLastPot);

            Assert.IsFalse(BasementSliceRules.TrySellPlacedItem(placed, instanceId: 3, ref money, out int zeroRefund2, out string errLastBench));
            Assert.AreEqual(0, zeroRefund2);
            Assert.AreEqual("grid.err.cannot_sell_last_core", errLastBench);
        }

        [Test]
        public void GameSaveRules_CaptureAndApplySnapshot_PreservesFullMarco3State()
        {
            var source = new BasementWorldState
            {
                MoneyDollars = 945,
                RunNetWorthEarnedDollars = 3200,
                PrestigeCount = 2,
                AlchemySeals = 5,
                IsBasementExpanded10x8 = true,
                HiredOperatorsCount = 2,
                StreetHeat01 = 0.37f,
            };

            source.DayCycle.DayNumber = 7;
            source.DayCycle.TimeOfDay01 = 0.64f;
            source.DayCycle.UnpaidWagesDays = 1;

            source.Storage.SelectedPlantStrain = CannabisStrainId.AmbarLoFi;
            source.Storage.SoilBags = 9;
            source.Storage.SeedsAmbarLoFi = 4;
            StorageShelfAndInventoryRules.RegisterOrAssignShelf(source.Storage, 201, StorageCategory.IntermediateStock);
            StorageShelfAndInventoryRules.RegisterOrAssignShelf(source.Storage, 202, StorageCategory.ReadyToSell);

            source.PlayerNeeds.Energy01 = 0.62f;
            source.PlayerNeeds.Hunger01 = 0.48f;
            source.PlayerNeeds.Fun01 = 0.71f;
            source.PlayerNeeds.FridgeSnacks = new List<ConvenienceSnackKind>
            {
                ConvenienceSnackKind.CozyRamenCombo,
                ConvenienceSnackKind.NightSandwich,
            };

            source.UnlockedTalents.Add(GrimoirePrestigeRules.TalentGoldenZone);
            source.UnlockedTalents.Add(GrimoirePrestigeRules.TalentVipRolodex);

            source.PlacedItems.Add(BasementCatalog.GetSpec(BasementItemKind.ClayPot).ToPlacedItem(1, new GridCoord(2, 2)));
            source.Pots.Add(new PotStationState
            {
                InstanceId = 1,
                GrowthProgress01 = 0.78f,
                PlantMiniGameScore01 = 0.90f,
                FirstWaterScore01 = 0.85f,
                WaterMiniGameScore01 = 0.88f,
                WateringsCompletedCount = 2,
                Phase = PotPhase.WateredGrowing,
                PlantedStrain = CannabisStrainId.NevoaRoxa,
            });

            source.Batches.Add(new ProductBatch
            {
                BatchId = 77,
                QualityScore = 93.5f,
                AllowedCeiling = CraftGrade.SPlus,
                Grade = CraftGrade.SPlus,
                Stage = BatchStage.Packaged,
                Strain = CannabisStrainId.AmbarLoFi,
                Kind = ProductKind.ArtisanBrownie,
            });

            GameSaveSnapshot snap = GameSaveRules.CaptureSnapshot(source, languageCode: "en-US", masterVolume01: 0.55f, selectedTapeIndex: 2);
            var restored = new BasementWorldState();
            Assert.IsTrue(GameSaveRules.ApplySnapshotToWorld(snap, restored));

            Assert.AreEqual(945, restored.MoneyDollars);
            Assert.AreEqual(3200, restored.RunNetWorthEarnedDollars);
            Assert.AreEqual(2, restored.PrestigeCount);
            Assert.AreEqual(5, restored.AlchemySeals);
            Assert.IsTrue(restored.IsBasementExpanded10x8);
            Assert.AreEqual(2, restored.HiredOperatorsCount);
            Assert.AreEqual(0.37f, restored.StreetHeat01, 1e-4f);

            Assert.AreEqual(7, restored.DayCycle.DayNumber);
            Assert.AreEqual(0.64f, restored.DayCycle.TimeOfDay01, 1e-4f);
            Assert.AreEqual(1, restored.DayCycle.UnpaidWagesDays);

            Assert.AreEqual(CannabisStrainId.AmbarLoFi, restored.Storage.SelectedPlantStrain);
            Assert.AreEqual(9, restored.Storage.SoilBags);
            Assert.AreEqual(4, restored.Storage.SeedsAmbarLoFi);
            Assert.AreEqual(2, restored.Storage.Shelves.Count);
            Assert.AreEqual(StorageCategory.IntermediateStock, StorageShelfAndInventoryRules.GetShelfCategory(restored.Storage, 201));
            Assert.AreEqual(StorageCategory.ReadyToSell, StorageShelfAndInventoryRules.GetShelfCategory(restored.Storage, 202));

            Assert.AreEqual(0.62f, restored.PlayerNeeds.Energy01, 1e-4f);
            Assert.AreEqual(0.48f, restored.PlayerNeeds.Hunger01, 1e-4f);
            Assert.AreEqual(0.71f, restored.PlayerNeeds.Fun01, 1e-4f);
            CollectionAssert.AreEqual(
                new[] { ConvenienceSnackKind.CozyRamenCombo, ConvenienceSnackKind.NightSandwich },
                restored.PlayerNeeds.FridgeSnacks);

            Assert.IsTrue(restored.UnlockedTalents.Contains(GrimoirePrestigeRules.TalentGoldenZone));
            Assert.IsTrue(restored.UnlockedTalents.Contains(GrimoirePrestigeRules.TalentVipRolodex));

            Assert.AreEqual(1, restored.Pots.Count);
            Assert.AreEqual(CannabisStrainId.NevoaRoxa, restored.Pots[0].PlantedStrain);
            Assert.AreEqual(PotPhase.WateredGrowing, restored.Pots[0].Phase);
            Assert.AreEqual(0.78f, restored.Pots[0].GrowthProgress01, 1e-4f);

            Assert.AreEqual(1, restored.Batches.Count);
            Assert.AreEqual(ProductKind.ArtisanBrownie, restored.Batches[0].Kind);
            Assert.AreEqual(BatchStage.Packaged, restored.Batches[0].Stage);
            Assert.AreEqual(CraftGrade.SPlus, restored.Batches[0].Grade);
            Assert.AreEqual(CannabisStrainId.AmbarLoFi, restored.Batches[0].Strain);
            Assert.AreEqual(93.5f, restored.Batches[0].QualityScore, 1e-4f);

            // Snapshot inválido é rejeitado
            Assert.IsFalse(GameSaveRules.ApplySnapshotToWorld(null, restored));
            snap.SchemaVersion = GameSaveRules.CurrentSchemaVersion + 1;
            Assert.IsFalse(GameSaveRules.ApplySnapshotToWorld(snap, restored));
        }
    }
}
