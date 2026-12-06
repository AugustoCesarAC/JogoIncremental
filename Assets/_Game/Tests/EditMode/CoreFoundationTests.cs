using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using JogoIncremental.Core;
using NUnit.Framework;

namespace JogoIncremental.Tests
{
    [TestFixture]
    public class CoreFoundationTests
    {
        [Test]
        public void RoomGridRules_ValidatesBoundsDoorOverlapAndInteractionFront()
        {
            var door = new GridCoord(0, 0);
            var placed = new List<PlacedFurnitureItem>();

            var pot = new PlacedFurnitureItem
            {
                InstanceId = 1,
                ItemId = "pot_clay",
                Origin = new GridCoord(2, 2),
                BaseWidth = 1,
                BaseDepth = 1,
                QuarterTurnsClockwise = 0, // frente em (2, 3)
                Layer = GridLayer.Floor,
                RequiresFrontInteractionCell = true,
            };

            Assert.IsTrue(RoomGridRules.CanPlaceItem(6, 6, door, in pot, placed, out string reason), reason);
            placed.Add(pot);

            // Tentar colocar uma estante exatamente na célula frontal (2, 3) do vaso deve ser recusado!
            var blockingShelf = new PlacedFurnitureItem
            {
                InstanceId = 2,
                ItemId = "shelf",
                Origin = new GridCoord(2, 3),
                BaseWidth = 2,
                BaseDepth = 1,
                QuarterTurnsClockwise = 0,
                Layer = GridLayer.Floor,
                RequiresFrontInteractionCell = false,
            };

            Assert.IsFalse(RoomGridRules.CanPlaceItem(6, 6, door, in blockingShelf, placed, out reason));
            Assert.AreEqual("grid.refusal.blocks_station_access", reason);

            // Um tapete (camada Rug) pode ficar embaixo do vaso sem conflito!
            var rug = new PlacedFurnitureItem
            {
                InstanceId = 3,
                ItemId = "lofi_rug",
                Origin = new GridCoord(2, 2),
                BaseWidth = 2,
                BaseDepth = 2,
                QuarterTurnsClockwise = 0,
                Layer = GridLayer.Rug,
                RequiresFrontInteractionCell = false,
            };

            Assert.IsTrue(RoomGridRules.CanPlaceItem(6, 6, door, in rug, placed, out reason), reason);
        }

        [Test]
        public void CozyRiskRules_DetectsBreakerOverloadAndSmellThreshold()
        {
            RoomRiskSnapshot calm = CozyRiskRules.EvaluateRoomEquilibrium(
                rawSmellEmitted: 40f,
                smellFiltrationCapacity: 30f,
                wattsConsumed: 600f,
                breakerMaxWatts: 1000f,
                currentStreetHeat01: 0.2f);
            Assert.AreEqual(CozyRiskAlert.Calm, calm.ActiveAlert);

            RoomRiskSnapshot tripped = CozyRiskRules.EvaluateRoomEquilibrium(
                rawSmellEmitted: 20f,
                smellFiltrationCapacity: 30f,
                wattsConsumed: 1250f,
                breakerMaxWatts: 1000f,
                currentStreetHeat01: 0.1f);
            Assert.AreEqual(CozyRiskAlert.BreakerTripped, tripped.ActiveAlert);

            RoomRiskSnapshot smelly = CozyRiskRules.EvaluateRoomEquilibrium(
                rawSmellEmitted: 95f,
                smellFiltrationCapacity: 10f,
                wattsConsumed: 500f,
                breakerMaxWatts: 1000f,
                currentStreetHeat01: 0.1f);
            Assert.AreEqual(CozyRiskAlert.NeighborCurious, smelly.ActiveAlert);
        }

        [Test]
        public void GrimoirePrestigeRules_RewardsDiversityAndTransfersSignatureSToOperators()
        {
            Assert.AreEqual(2200L, GrimoirePrestigeRules.BasePrestigeNetWorthThreshold);
            Assert.IsFalse(GrimoirePrestigeRules.CanPrestige(1000L, 1));
            Assert.IsTrue(GrimoirePrestigeRules.CanPrestige(GrimoirePrestigeRules.BasePrestigeNetWorthThreshold, 1));

            int sealsMono = GrimoirePrestigeRules.CalculateEarnedSeals(
                GrimoirePrestigeRules.BasePrestigeNetWorthThreshold,
                discoveredRecipesCount: 1,
                loyalVipClientsCount: 0);
            int sealsDiverse = GrimoirePrestigeRules.CalculateEarnedSeals(
                GrimoirePrestigeRules.BasePrestigeNetWorthThreshold,
                discoveredRecipesCount: 3,
                loyalVipClientsCount: 2);
            Assert.Greater(sealsDiverse, sealsMono);

            // Sem o talento Gabarito do Alquimista, operador nível 1 produz grau C mesmo se o jogador já tirou S.
            Assert.AreEqual(
                CraftGrade.C,
                GrimoirePrestigeRules.ResolveOperatorOutputGrade(
                    CraftGrade.S,
                    installedStationsCeiling: CraftGrade.S,
                    hasAlchemistTemplateTalent: false,
                    operatorSkillLevel: 1));

            // Com o talento Gabarito do Alquimista + Nota S manual gravada, o operador herda S (limitado ao teto das estações)!
            Assert.AreEqual(
                CraftGrade.S,
                GrimoirePrestigeRules.ResolveOperatorOutputGrade(
                    CraftGrade.S,
                    installedStationsCeiling: CraftGrade.S,
                    hasAlchemistTemplateTalent: true,
                    operatorSkillLevel: 1));

            // Vaso básico cru NUNCA passa da nota B mesmo com 100% de precisão!
            float perfectPotScore = GrimoirePrestigeRules.EvaluateRawPotHarvestScore(1f, 1f, 1f);
            Assert.AreEqual(CraftGrade.B, GrimoirePrestigeRules.ScoreToGrade(perfectPotScore, CraftGrade.B));

            // Passando pelo Varal de Cura (teto A) -> Estação de Terpenos (teto S) -> Prensa/Insumo Ouro (teto S+), sobe degrau por degrau!
            float curedScore = GrimoirePrestigeRules.ApplyRefinementStationScore(perfectPotScore, CraftGrade.A, 1f, 15f);
            Assert.AreEqual(CraftGrade.A, GrimoirePrestigeRules.ScoreToGrade(curedScore, CraftGrade.A));
            float infusedScore = GrimoirePrestigeRules.ApplyRefinementStationScore(curedScore, CraftGrade.S, 1f, 15f);
            Assert.AreEqual(CraftGrade.S, GrimoirePrestigeRules.ScoreToGrade(infusedScore, CraftGrade.S));
            float masterScore = GrimoirePrestigeRules.ApplyRefinementStationScore(infusedScore, CraftGrade.SPlus, 1f, 15f);
            Assert.AreEqual(CraftGrade.SPlus, GrimoirePrestigeRules.ScoreToGrade(masterScore, CraftGrade.SPlus));
        }

        [Test]
        public void GrimoireTalents_UnlockWithSeals_AndApplyGameplayBonuses()
        {
            var unlocked = new HashSet<string>();

            // Estado inicial sem talentos desbloqueados
            Assert.AreEqual(150, GrimoirePrestigeRules.StartingCashForRun(unlocked));
            Assert.AreEqual(0f, GrimoirePrestigeRules.ExtraBreakerWattsFromTalents(unlocked), 1e-4f);
            Assert.AreEqual(2, GrimoirePrestigeRules.LampManhattanRadiusFromTalents(unlocked));
            Assert.AreEqual(1.0f, GrimoirePrestigeRules.VipPayoutBonusMultiplier(unlocked, prestigeCount: 0), 1e-4f);

            // Selos insuficientes ou ID inválido não desbloqueiam
            int fewSeals = 1;
            Assert.IsFalse(GrimoirePrestigeRules.TryUnlockTalent(unlocked, ref fewSeals, GrimoirePrestigeRules.TalentHiddenWiring));
            Assert.AreEqual(1, fewSeals);
            Assert.IsFalse(GrimoirePrestigeRules.TryUnlockTalent(unlocked, ref fewSeals, "talento.inexistente"));

            // Desbloqueia Fiação Oculta (2 selos) + Rede VIP (2 selos) e valida bônus acumuláveis
            int availableSeals = 4;
            Assert.IsTrue(GrimoirePrestigeRules.TryUnlockTalent(unlocked, ref availableSeals, GrimoirePrestigeRules.TalentHiddenWiring));
            Assert.AreEqual(2, availableSeals);
            Assert.IsFalse(GrimoirePrestigeRules.TryUnlockTalent(unlocked, ref availableSeals, GrimoirePrestigeRules.TalentHiddenWiring));

            Assert.AreEqual(320f, GrimoirePrestigeRules.ExtraBreakerWattsFromTalents(unlocked), 1e-4f);
            Assert.AreEqual(3, GrimoirePrestigeRules.LampManhattanRadiusFromTalents(unlocked));

            Assert.IsTrue(GrimoirePrestigeRules.TryUnlockTalent(unlocked, ref availableSeals, GrimoirePrestigeRules.TalentVipRolodex));
            Assert.AreEqual(0, availableSeals);

            Assert.AreEqual(300, GrimoirePrestigeRules.StartingCashForRun(unlocked));
            Assert.AreEqual(1.25f * 1.08f, GrimoirePrestigeRules.VipPayoutBonusMultiplier(unlocked, prestigeCount: 1), 1e-4f);
        }

        [Test]
        public void SaveDataRules_RoundTripsDeterministically()
        {
            SaveGameData original = SaveDataRules.CreateDefault("alquimista_01");
            original.MoneyDollars = 4280;
            original.LifetimeNetWorthDollars = 30500;
            original.PrestigeCount = 1;
            original.AlchemySeals = 7;
            original.UnlockedTalentIds.Add("master_hands.alchemist_template");

            string json = SaveDataRules.SerializeJson(original);
            SaveGameData loaded = SaveDataRules.DeserializeJson(json, out SaveUpgradeReport report);

            Assert.IsFalse(report.WasMigrated);
            Assert.AreEqual("alquimista_01", loaded.ProfileId);
            Assert.AreEqual(4280, loaded.MoneyDollars);
            Assert.AreEqual(7, loaded.AlchemySeals);
            Assert.Contains("master_hands.alchemist_template", loaded.UnlockedTalentIds);
        }

        [Test]
        public void IsometricCameraRules_CutsExteriorWallFacingCamera()
        {
            var frontWall = new CutawayWallDescriptor(
                wallId: 1,
                a: new Vec2(0f, 0f),
                b: new Vec2(6f, 0f),
                isExteriorWall: true,
                outwardNormal: new Vec2(0f, -1f),
                fullHeightMeters: 3.0f,
                cutBaseboardHeightMeters: 0.35f);

            // Yaw 45° olha para (+X, +Z), logo uma parede com normal externa (0, -1) aponta contra a câmera e deve abaixar!
            float h = IsometricCameraAndCutawayRules.ComputeTargetWallHeight(
                in frontWall,
                cameraYawDegrees: 45f,
                cameraFocusXZ: new Vec2(3f, 3f),
                priorityActorPositions: System.ReadOnlySpan<Vec2>.Empty);

            Assert.AreEqual(0.35f, h, 1e-4f);
        }

        [Test]
        public void StationMiniGameContract_RequiresSnippingBagAndBoostsPourWithShake()
        {
            var bag = new PourBagStepState
            {
                TotalTopSegments = 3,
                TiltAngleDegrees = 85f,
                ShakeVelocity01 = 0f,
                IsCursorOverOpening = true,
            };

            // Saco ainda fechado não despeja nada mesmo inclinado!
            Assert.AreEqual(0f, StationMiniGameContract.StepTiltAndShakePour(ref bag, 0.5f), 1e-5f);

            // Rasgar os 3 segmentos do topo abre o saco!
            Assert.IsTrue(StationMiniGameContract.TrySnipNextBagSegment(ref bag));
            Assert.IsTrue(StationMiniGameContract.TrySnipNextBagSegment(ref bag));
            Assert.IsTrue(StationMiniGameContract.TrySnipNextBagSegment(ref bag));
            Assert.IsTrue(bag.IsBagOpened);

            float flowNoShake = StationMiniGameContract.StepTiltAndShakePour(ref bag, 0.25f);
            Assert.Greater(flowNoShake, 0f);

            var shakenBag = new PourBagStepState
            {
                TotalTopSegments = 3,
                CutSegmentsCount = 3,
                TiltAngleDegrees = 85f,
                ShakeVelocity01 = 1.0f,
                IsCursorOverOpening = true,
            };
            float flowWithShake = StationMiniGameContract.StepTiltAndShakePour(ref shakenBag, 0.25f);
            Assert.Greater(flowWithShake, flowNoShake);

            shakenBag.ContainerFill01 = 0.82f;
            float cleanScore = StationMiniGameContract.EvaluatePourStepScore01(in shakenBag);
            Assert.GreaterOrEqual(cleanScore, 0.95f);
        }

        [Test]
        public void BasementSceneYaml_PreservesNonNullPanelSettingsAfterNewSceneSingle()
        {
            string scenePath = ResolveScenePath();
            Assert.IsTrue(File.Exists(scenePath), $"Cena PoraoMarco1.unity não encontrada em: {scenePath}");

            string yaml = File.ReadAllText(scenePath);
            Assert.IsTrue(yaml.Contains("UnityEngine.UIElements.UIDocument"), "PoraoMarco1.unity deve conter UIDocument da HUD.");
            Assert.IsFalse(
                yaml.Contains("m_PanelSettings: {fileID: 0}"),
                "Regressão NewScene(Single): m_PanelSettings serializado como {fileID: 0} deixa a HUD UI Toolkit invisível!");
        }

        [Test]
        public void HudOverlayVisibility_ShowsModalImmediately_AndAutoClearsSideDrawersDuringMiniScene()
        {
            HudOverlayVisibility modalActive = StationMiniGameContract.ComputeHudOverlayVisibility(
                isModalOpen: true,
                isPhoneOpen: true,
                isGrimoireOpen: true,
                isBuildMode: true);

            Assert.IsTrue(modalActive.ShowModalWindow);
            Assert.IsFalse(modalActive.ShowPhoneDrawer);
            Assert.IsFalse(modalActive.ShowGrimoireDrawer);
            Assert.IsFalse(modalActive.ShowBuildToolbar);

            HudOverlayVisibility modalClosed = StationMiniGameContract.ComputeHudOverlayVisibility(
                isModalOpen: false,
                isPhoneOpen: true,
                isGrimoireOpen: false,
                isBuildMode: true);

            Assert.IsFalse(modalClosed.ShowModalWindow);
            Assert.IsTrue(modalClosed.ShowPhoneDrawer);
            Assert.IsFalse(modalClosed.ShowGrimoireDrawer);
            Assert.IsTrue(modalClosed.ShowBuildToolbar);
        }

        [Test]
        public void StationMiniGameContract_SupportsDragTear_KeyboardADTilt_AndSeedSlideToCenter()
        {
            // 1) Rasgar topo do saco continuamente por arraste (StepDragTearBagTop)
            var bag = new PourBagStepState
            {
                TotalTopSegments = 4,
                IsCursorOverOpening = true,
            };

            Assert.AreEqual(2, StationMiniGameContract.StepDragTearBagTop(ref bag, 0.55f));
            Assert.AreEqual(2, bag.CutSegmentsCount);
            Assert.IsFalse(bag.IsBagOpened);

            Assert.AreEqual(2, StationMiniGameContract.StepDragTearBagTop(ref bag, 0.50f));
            Assert.AreEqual(4, bag.CutSegmentsCount);
            Assert.IsTrue(bag.IsBagOpened);

            // 2) Inclinação por teclas A (-1) e D (+1) e retorno ao soltar
            float tilt = 0f;
            tilt = StationMiniGameContract.StepSignedTiltInput(tilt, horizontalKeyAxis: +1f, dtSeconds: 0.5f);
            Assert.Greater(tilt, 35f);

            tilt = StationMiniGameContract.StepSignedTiltInput(tilt, horizontalKeyAxis: 0f, dtSeconds: 1.0f);
            Assert.AreEqual(0f, tilt, 1e-5f);

            tilt = StationMiniGameContract.StepSignedTiltInput(tilt, horizontalKeyAxis: -1f, dtSeconds: 0.5f);
            Assert.Less(tilt, -35f);

            // Despeja terra tanto com inclinação negativa (A) quanto positiva (D) sobre a abertura
            bag.SignedTiltDegrees = tilt;
            float pourLeft = StationMiniGameContract.StepTiltAndShakePour(ref bag, 0.25f);
            Assert.Greater(pourLeft, 0f);

            bag.SignedTiltDegrees = -tilt;
            float pourRight = StationMiniGameContract.StepTiltAndShakePour(ref bag, 0.25f);
            Assert.Greater(pourRight, 0f);

            // 3) Tubinho de semente: sem tirar a tampa não solta; após TryPopSeedVialCap, inclina com A até liberar, escorre até o centro e cobre 3 terrinhas
            var seed = new SeedSowStepState();
            Assert.IsFalse(seed.CapPopped);
            bool releasedBeforeCap = StationMiniGameContract.StepSeedVialTiltAndSlide(
                ref seed,
                horizontalKeyAxis: -1f,
                isOverPotOpening: true,
                landingRadialDist01: 0.75f,
                dtSeconds: 0.5f);
            Assert.IsFalse(releasedBeforeCap);
            Assert.IsFalse(seed.SeedReleased);
            Assert.IsFalse(seed.SeedDroppedInHole);

            Assert.IsTrue(StationMiniGameContract.TryPopSeedVialCap(ref seed));
            Assert.IsTrue(seed.CapPopped);

            for (int i = 0; i < 10 && !seed.SeedReleased; i++)
            {
                StationMiniGameContract.StepSeedVialTiltAndSlide(
                    ref seed,
                    horizontalKeyAxis: -1f,
                    isOverPotOpening: true,
                    landingRadialDist01: 0.75f,
                    dtSeconds: 0.25f);
            }

            Assert.IsTrue(seed.SeedReleased);
            Assert.Greater(seed.SeedRadialOffset01, 0f);
            Assert.IsFalse(seed.SeedDroppedInHole);

            bool dropped = StationMiniGameContract.StepSeedVialTiltAndSlide(
                ref seed,
                horizontalKeyAxis: 0f,
                isOverPotOpening: true,
                landingRadialDist01: 0.75f,
                dtSeconds: 0.4f);

            Assert.IsTrue(dropped);
            Assert.AreEqual(0f, seed.SeedRadialOffset01, 1e-5f);
            Assert.IsTrue(seed.SeedDroppedInHole);

            Assert.IsTrue(StationMiniGameContract.TryCoverSoilChunk(ref seed, 0));
            Assert.IsTrue(StationMiniGameContract.TryCoverSoilChunk(ref seed, 1));
            Assert.IsTrue(StationMiniGameContract.TryCoverSoilChunk(ref seed, 2));
            Assert.IsTrue(seed.IsComplete);
        }

        [Test]
        public void PackingWorkbench_PacksOneBudPerPouch_TossesToTray_AndSpawnsNextEmptyPouch()
        {
            var pack = new ZipPackStepState { TotalBudsOnTable = 3, RequiredBuds = 1 };

            for (int bud = 0; bud < 3; bud++)
            {
                Assert.IsTrue(StationMiniGameContract.TryDropSingleBudIntoPouch(ref pack));
                Assert.IsTrue(pack.AllBudsLoaded);
                Assert.IsFalse(StationMiniGameContract.TryDropSingleBudIntoPouch(ref pack));

                StationMiniGameContract.StepZipSlider(ref pack, 1.0f);
                Assert.IsTrue(pack.IsSealed);

                Assert.IsTrue(StationMiniGameContract.TryTossSealedPouchToSideTray(ref pack, out float score));
                Assert.AreEqual(1.0f, score, 1e-4f);

                if (bud < 2)
                {
                    Assert.AreEqual(bud + 1, pack.CompletedPacksInTrayCount);
                    Assert.IsFalse(pack.IsComplete);
                    Assert.AreEqual(0, pack.LoadedBudsCount);
                    Assert.AreEqual(0f, pack.ZipProgress01, 1e-5f);
                }
                else
                {
                    Assert.AreEqual(3, pack.CompletedPacksInTrayCount);
                    Assert.IsTrue(pack.IsComplete);
                }
            }
        }

        [Test]
        public void BasementHudSource_NeverUsesLeftAccentBorderStripeOnCards()
        {
            string hudPath = ResolveRepoAssetPath(Path.Combine("Scripts", "Runtime", "UI", "BasementHudController.cs"));
            Assert.IsTrue(File.Exists(hudPath), $"BasementHudController.cs não encontrado em: {hudPath}");

            string code = File.ReadAllText(hudPath);
            Assert.IsFalse(
                code.Contains("card.style.borderLeft"),
                "Proibido usar faixa lateral esquerda (border-left accent) nos cards da HUD!");
            Assert.IsFalse(
                code.Contains("borderLeftWidth = 3"),
                "Proibido usar faixa lateral esquerda (borderLeftWidth = 3) nos cards da HUD!");
            Assert.LessOrEqual(
                CountOccurrences(code, "borderLeftWidth ="),
                1,
                "borderLeftWidth = só é permitido no helper uniforme SetBorder.");
            Assert.LessOrEqual(
                CountOccurrences(code, "borderLeftColor ="),
                1,
                "borderLeftColor = só é permitido no helper uniforme SetBorder.");
        }

        [Test]
        public void PlayerNeedsAndLifeRules_DecaysNeeds_BuysSnacksToFridge_RestoresOnFurniture_AndIdleLifeNeverWorks()
        {
            // 1) TickNeedsDecay: trabalhar gasta mais Energia; Rádio Lo-Fi desacelera perda de Diversão
            var idleState = new PlayerNeedsState { Energy01 = 0.85f, Hunger01 = 0.85f, Fun01 = 0.85f };
            var workState = new PlayerNeedsState { Energy01 = 0.85f, Hunger01 = 0.85f, Fun01 = 0.85f };

            PlayerNeedsAndLifeRules.TickNeedsDecay(idleState, dtSeconds: 10f, isWorkingMiniGame: false, hasLoFiRadio: true);
            PlayerNeedsAndLifeRules.TickNeedsDecay(workState, dtSeconds: 10f, isWorkingMiniGame: true, hasLoFiRadio: false);

            Assert.Less(idleState.Hunger01, 0.85f);
            Assert.Less(workState.Energy01, idleState.Energy01);
            Assert.Greater(idleState.Fun01, workState.Fun01);

            // 2) TryBuySnackToFridge: desconta dinheiro e respeita MaxFridgeCapacity
            var fridgeState = new PlayerNeedsState(); // começa com 2 itens (InstantNoodles, IcedLoFiCoffee)
            int money = 300;
            int sandwichCost = ConvenienceCatalog.GetSpec(ConvenienceSnackKind.NightSandwich).CostDollars;

            Assert.IsTrue(PlayerNeedsAndLifeRules.TryBuySnackToFridge(ref money, fridgeState, ConvenienceSnackKind.NightSandwich, out string buyErr), buyErr);
            Assert.AreEqual(300 - sandwichCost, money);
            Assert.AreEqual(3, fridgeState.FridgeStockCount);

            int poorMoney = sandwichCost - 1;
            Assert.IsFalse(PlayerNeedsAndLifeRules.TryBuySnackToFridge(ref poorMoney, fridgeState, ConvenienceSnackKind.NightSandwich, out string poorErr));
            Assert.AreEqual("ui.not_enough_money", poorErr);
            Assert.AreEqual(sandwichCost - 1, poorMoney);

            while (fridgeState.FridgeStockCount < PlayerNeedsAndLifeRules.MaxFridgeCapacity)
            {
                Assert.IsTrue(PlayerNeedsAndLifeRules.TryBuySnackToFridge(ref money, fridgeState, ConvenienceSnackKind.InstantNoodles, out _));
            }

            int moneyAtFullFridge = money;
            Assert.IsFalse(PlayerNeedsAndLifeRules.TryBuySnackToFridge(ref money, fridgeState, ConvenienceSnackKind.InstantNoodles, out string fullErr));
            Assert.AreEqual("convenience.fridge_full", fullErr);
            Assert.AreEqual(moneyAtFullFridge, money);

            // 3) TryConsumeBestSnackFromFridge: escolhe café quando energia está muito baixa e lanche quando fome está baixa
            var tiredState = new PlayerNeedsState
            {
                Energy01 = 0.10f,
                Hunger01 = 0.90f,
                Fun01 = 0.90f,
                FridgeSnacks = new List<ConvenienceSnackKind>
                {
                    ConvenienceSnackKind.InstantNoodles,
                    ConvenienceSnackKind.IcedLoFiCoffee,
                },
            };
            Assert.IsTrue(PlayerNeedsAndLifeRules.TryConsumeBestSnackFromFridge(tiredState, out ConvenienceSnackKind tiredSnack));
            Assert.AreEqual(ConvenienceSnackKind.IcedLoFiCoffee, tiredSnack);
            Assert.Greater(tiredState.Energy01, 0.50f);

            var hungryState = new PlayerNeedsState
            {
                Energy01 = 0.90f,
                Hunger01 = 0.10f,
                Fun01 = 0.90f,
                FridgeSnacks = new List<ConvenienceSnackKind>
                {
                    ConvenienceSnackKind.IcedLoFiCoffee,
                    ConvenienceSnackKind.NightSandwich,
                },
            };
            Assert.IsTrue(PlayerNeedsAndLifeRules.TryConsumeBestSnackFromFridge(hungryState, out ConvenienceSnackKind hungrySnack));
            Assert.AreEqual(ConvenienceSnackKind.NightSandwich, hungrySnack);
            Assert.Greater(hungryState.Hunger01, 0.60f);

            // 4) TickBedRest e TickSofaRelax (TV dá mais bônus que sofá sozinho)
            var bedState = new PlayerNeedsState { Energy01 = 0.20f, Hunger01 = 0.80f, Fun01 = 0.50f };
            PlayerNeedsAndLifeRules.TickBedRest(bedState, dtSeconds: 2.0f);
            Assert.Greater(bedState.Energy01, 0.65f);

            var sofaOnly = new PlayerNeedsState { Energy01 = 0.80f, Hunger01 = 0.80f, Fun01 = 0.20f };
            var sofaWithTv = new PlayerNeedsState { Energy01 = 0.80f, Hunger01 = 0.80f, Fun01 = 0.20f };
            PlayerNeedsAndLifeRules.TickSofaRelax(sofaOnly, hasTvInRoom: false, dtSeconds: 2.0f);
            PlayerNeedsAndLifeRules.TickSofaRelax(sofaWithTv, hasTvInRoom: true, dtSeconds: 2.0f);
            Assert.Greater(sofaWithTv.Fun01, sofaOnly.Fun01);

            // 5) ComputeMoodStatus e ComputeMovementSpeedMultiplier
            var flowNeeds = new PlayerNeedsState { Energy01 = 0.80f, Hunger01 = 0.80f, Fun01 = 0.80f };
            Assert.AreEqual(CozyMoodStatus.InTheFlow, PlayerNeedsAndLifeRules.ComputeMoodStatus(flowNeeds));
            Assert.Greater(PlayerNeedsAndLifeRules.ComputeMovementSpeedMultiplier(flowNeeds), 1.0f);

            var exhaustedNeeds = new PlayerNeedsState { Energy01 = 0.10f, Hunger01 = 0.80f, Fun01 = 0.80f };
            Assert.AreEqual(CozyMoodStatus.NeedEnergy, PlayerNeedsAndLifeRules.ComputeMoodStatus(exhaustedNeeds));
            Assert.Less(PlayerNeedsAndLifeRules.ComputeMovementSpeedMultiplier(exhaustedNeeds), 1.0f);

            // 6) DecideIdleLifeAction: atende necessidades nos móveis e, com necessidades cheias, só descansa/curte (nunca trabalha nem retorna None)
            var placed = new List<PlacedFurnitureItem>
            {
                BasementCatalog.GetSpec(BasementItemKind.ClayPot).ToPlacedItem(1, new GridCoord(2, 2)),
                BasementCatalog.GetSpec(BasementItemKind.Fridge).ToPlacedItem(10, new GridCoord(1, 0)),
                BasementCatalog.GetSpec(BasementItemKind.Bed).ToPlacedItem(11, new GridCoord(0, 3)),
                BasementCatalog.GetSpec(BasementItemKind.Sofa).ToPlacedItem(12, new GridCoord(3, 1)),
                BasementCatalog.GetSpec(BasementItemKind.LoFiRadio).ToPlacedItem(13, new GridCoord(5, 0)),
            };

            uint rng = 12345u;
            var lifeNeeds = new PlayerNeedsState { Hunger01 = 0.30f, Energy01 = 0.85f, Fun01 = 0.85f };
            IdleLifeDecision hungryDecision = PlayerNeedsAndLifeRules.DecideIdleLifeAction(lifeNeeds, placed, 6, 6, ref rng);
            Assert.AreEqual(IdleLifeActionKind.EatAtFridge, hungryDecision.Action);
            Assert.AreEqual(10, hungryDecision.TargetFurnitureInstanceId);

            lifeNeeds.Hunger01 = 0.90f;
            lifeNeeds.Energy01 = 0.30f;
            IdleLifeDecision sleepyDecision = PlayerNeedsAndLifeRules.DecideIdleLifeAction(lifeNeeds, placed, 6, 6, ref rng);
            Assert.AreEqual(IdleLifeActionKind.NapOnBed, sleepyDecision.Action);
            Assert.AreEqual(11, sleepyDecision.TargetFurnitureInstanceId);

            lifeNeeds.Energy01 = 0.90f;
            lifeNeeds.Fun01 = 0.30f;
            IdleLifeDecision boredDecision = PlayerNeedsAndLifeRules.DecideIdleLifeAction(lifeNeeds, placed, 6, 6, ref rng);
            Assert.AreEqual(IdleLifeActionKind.WatchTvOnSofa, boredDecision.Action);
            Assert.AreEqual(12, boredDecision.TargetFurnitureInstanceId);

            lifeNeeds.Hunger01 = 0.95f;
            lifeNeeds.Energy01 = 0.95f;
            lifeNeeds.Fun01 = 0.95f;
            var leisureObserved = new HashSet<IdleLifeActionKind>();
            for (int i = 0; i < 40; i++)
            {
                IdleLifeDecision d = PlayerNeedsAndLifeRules.DecideIdleLifeAction(lifeNeeds, placed, 6, 6, ref rng);
                Assert.AreNotEqual(IdleLifeActionKind.None, d.Action);
                Assert.AreNotEqual(1, d.TargetFurnitureInstanceId, "Vida ociosa nunca pode interagir com vaso/estação de trabalho!");
                Assert.IsTrue(
                    d.Action == IdleLifeActionKind.WatchTvOnSofa
                    || d.Action == IdleLifeActionKind.VibeByRadio
                    || d.Action == IdleLifeActionKind.LookOutRainWindow
                    || d.Action == IdleLifeActionKind.WanderAndStretch,
                    $"Ação inesperada na vida ociosa com necessidades cheias: {d.Action}");
                leisureObserved.Add(d.Action);
            }

            Assert.GreaterOrEqual(leisureObserved.Count, 2);
        }

        [Test]
        public void RoomGridRules_InvertedBedAt05Rot0_PassesCanPlace_ProtectsBedside14_AndResolvesIdleNapCell()
        {
            var door = new GridCoord(0, 0);
            var placed = new List<PlacedFurnitureItem>();
            PlacedFurnitureItem bed = BasementCatalog.GetSpec(BasementItemKind.Bed)
                .ToPlacedItem(instanceId: 10, origin: new GridCoord(0, 5), quarterTurnsClockwise: 0);

            // Cama em (0, 5) rot 0 fica encostada na parede norte (Z=5); a frente primária (1, 6) está fora do cômodo 8x6,
            // mas a lateral oposta (1, 4) está livre dentro do cômodo e deve ser resolvida automaticamente!
            Assert.IsTrue(RoomGridRules.TryResolveInteractionCell(8, 6, in bed, out GridCoord bedsideCell));
            Assert.AreEqual(new GridCoord(1, 4), bedsideCell);
            Assert.IsTrue(RoomGridRules.CanPlaceItem(8, 6, door, in bed, placed, out string reason), reason);
            placed.Add(bed);

            // Bloquear a célula de acesso lateral (1, 4) da cama deve ser recusado
            PlacedFurnitureItem blockingShelf = BasementCatalog.GetSpec(BasementItemKind.StorageShelf)
                .ToPlacedItem(instanceId: 11, origin: new GridCoord(1, 4), quarterTurnsClockwise: 0);
            Assert.IsFalse(RoomGridRules.CanPlaceItem(8, 6, door, in blockingShelf, placed, out string blockReason));
            Assert.AreEqual("grid.refusal.blocks_station_access", blockReason);

            // DecideIdleLifeAction também resolve (1, 4) quando o personagem está com energia baixa
            uint rng = 77u;
            var sleepyNeeds = new PlayerNeedsState { Energy01 = 0.25f, Hunger01 = 0.90f, Fun01 = 0.90f };
            IdleLifeDecision nap = PlayerNeedsAndLifeRules.DecideIdleLifeAction(sleepyNeeds, placed, 8, 6, ref rng);
            Assert.AreEqual(IdleLifeActionKind.NapOnBed, nap.Action);
            Assert.AreEqual(10, nap.TargetFurnitureInstanceId);
            Assert.AreEqual(new GridCoord(1, 4), nap.TargetWalkCell);
        }

        static int CountOccurrences(string source, string substring)
        {
            int count = 0;
            int index = 0;
            while ((index = source.IndexOf(substring, index, System.StringComparison.Ordinal)) >= 0)
            {
                count++;
                index += substring.Length;
            }
            return count;
        }

        static string ResolveScenePath([CallerFilePath] string callerFile = "")
        {
            return ResolveRepoAssetPath(Path.Combine("Scenes", "PoraoMarco1.unity"), callerFile);
        }

        static string ResolveRepoAssetPath(string relativeFromAssetsGame, [CallerFilePath] string callerFile = "")
        {
            if (!string.IsNullOrEmpty(callerFile))
            {
                DirectoryInfo dir = Directory.GetParent(callerFile);
                while (dir != null)
                {
                    string candidate = Path.Combine(dir.FullName, "Assets", "_Game", relativeFromAssetsGame);
                    if (File.Exists(candidate))
                        return candidate;
                    dir = dir.Parent;
                }
            }
            return Path.GetFullPath(Path.Combine("Assets", "_Game", relativeFromAssetsGame));
        }
    }
}
