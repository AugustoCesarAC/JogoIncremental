using System.Collections.Generic;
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
            Assert.IsFalse(GrimoirePrestigeRules.CanPrestige(10_000, 1));
            Assert.IsTrue(GrimoirePrestigeRules.CanPrestige(25_000, 1));

            int sealsMono = GrimoirePrestigeRules.CalculateEarnedSeals(25_000, discoveredRecipesCount: 1, loyalVipClientsCount: 0);
            int sealsDiverse = GrimoirePrestigeRules.CalculateEarnedSeals(25_000, discoveredRecipesCount: 3, loyalVipClientsCount: 2);
            Assert.Greater(sealsDiverse, sealsMono);

            // Sem o talento Gabarito do Alquimista, operador nível 1 produz Standard mesmo se o jogador já tirou S.
            Assert.AreEqual(
                CraftGrade.Standard,
                GrimoirePrestigeRules.ResolveOperatorOutputGrade(CraftGrade.SignatureS, hasAlchemistTemplateTalent: false, operatorSkillLevel: 1));

            // Com o talento Gabarito do Alquimista + Nota S manual gravada, o operador herda SignatureS!
            Assert.AreEqual(
                CraftGrade.SignatureS,
                GrimoirePrestigeRules.ResolveOperatorOutputGrade(CraftGrade.SignatureS, hasAlchemistTemplateTalent: true, operatorSkillLevel: 1));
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
    }
}
