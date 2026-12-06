using System;
using System.Collections.Generic;

namespace JogoIncremental.Core
{
    public enum BasementItemKind : byte
    {
        ClayPot = 0,
        UvGrowLamp = 1,
        CuringRack = 2,
        TerpeneInfuser = 3,
        PackingBench = 4,
        CarbonFilter = 5,
        LoFiRadio = 6,
        Fridge = 7,
        Bed = 8,
        Sofa = 9,
        TvStand = 10,
        StorageShelf = 11,
        EdiblesKitchen = 12,
        ConveyorStraight = 13,
        ConveyorCorner = 14,
        HopperPuller = 15,
        CopperDripper = 16,
        BasicFan = 17,
        IndustrialExhaust = 18,
        BreakerBox = 19,
    }

    public readonly struct BasementItemSpec
    {
        public readonly BasementItemKind Kind;
        public readonly string ItemId;
        public readonly string NameKey;
        public readonly int CostDollars;
        public readonly int BaseWidth;
        public readonly int BaseDepth;
        public readonly GridLayer Layer;
        public readonly bool RequiresFrontInteractionCell;
        public readonly float WattsDelta;
        public readonly float SmellDelta;
        public readonly int MinReputationRequired;

        public BasementItemSpec(
            BasementItemKind kind,
            string itemId,
            int costDollars,
            int baseWidth,
            int baseDepth,
            GridLayer layer,
            bool requiresFrontInteractionCell,
            float wattsDelta,
            float smellDelta,
            int minReputationRequired = 0)
        {
            Kind = kind;
            ItemId = itemId;
            NameKey = "item." + itemId + ".name";
            CostDollars = costDollars;
            BaseWidth = baseWidth;
            BaseDepth = baseDepth;
            Layer = layer;
            RequiresFrontInteractionCell = requiresFrontInteractionCell;
            WattsDelta = wattsDelta;
            SmellDelta = smellDelta;
            MinReputationRequired = Math.Max(0, minReputationRequired);
        }

        public PlacedFurnitureItem ToPlacedItem(int instanceId, GridCoord origin, int quarterTurnsClockwise = 0)
        {
            return new PlacedFurnitureItem
            {
                InstanceId = instanceId,
                ItemId = ItemId,
                Origin = origin,
                BaseWidth = BaseWidth,
                BaseDepth = BaseDepth,
                QuarterTurnsClockwise = quarterTurnsClockwise,
                Layer = Layer,
                RequiresFrontInteractionCell = RequiresFrontInteractionCell,
            };
        }
    }

    /// <summary>
    /// Catálogo fixo e determinístico dos 7 equipamentos da fatia jogável do Porão ("O Brinquedo de 30 Segundos").
    /// </summary>
    public static class BasementCatalog
    {
        private static readonly BasementItemSpec[] Specs =
        {
            new BasementItemSpec(
                BasementItemKind.ClayPot,
                "pot_clay",
                costDollars: 40,
                baseWidth: 1,
                baseDepth: 1,
                layer: GridLayer.Floor,
                requiresFrontInteractionCell: true,
                wattsDelta: 0f,
                smellDelta: 22f),
            new BasementItemSpec(
                BasementItemKind.UvGrowLamp,
                "grow_lamp_uv",
                costDollars: 65,
                baseWidth: 1,
                baseDepth: 1,
                layer: GridLayer.Ceiling,
                requiresFrontInteractionCell: false,
                wattsDelta: 220f,
                smellDelta: 0f),
            new BasementItemSpec(
                BasementItemKind.CuringRack,
                "curing_rack",
                costDollars: 110,
                baseWidth: 2,
                baseDepth: 1,
                layer: GridLayer.Floor,
                requiresFrontInteractionCell: true,
                wattsDelta: 45f,
                smellDelta: 0f,
                minReputationRequired: 12),
            new BasementItemSpec(
                BasementItemKind.TerpeneInfuser,
                "terpene_infuser",
                costDollars: 190,
                baseWidth: 2,
                baseDepth: 1,
                layer: GridLayer.Floor,
                requiresFrontInteractionCell: true,
                wattsDelta: 140f,
                smellDelta: 0f,
                minReputationRequired: 28),
            new BasementItemSpec(
                BasementItemKind.PackingBench,
                "packing_bench",
                costDollars: 50,
                baseWidth: 2,
                baseDepth: 1,
                layer: GridLayer.Floor,
                requiresFrontInteractionCell: true,
                wattsDelta: 15f,
                smellDelta: 0f),
            new BasementItemSpec(
                BasementItemKind.CarbonFilter,
                "carbon_filter",
                costDollars: 75,
                baseWidth: 1,
                baseDepth: 1,
                layer: GridLayer.Floor,
                requiresFrontInteractionCell: false,
                wattsDelta: 60f,
                smellDelta: -45f,
                minReputationRequired: 10),
            new BasementItemSpec(
                BasementItemKind.LoFiRadio,
                "lofi_radio",
                costDollars: 45,
                baseWidth: 1,
                baseDepth: 1,
                layer: GridLayer.Floor,
                requiresFrontInteractionCell: false,
                wattsDelta: 15f,
                smellDelta: 0f),
            new BasementItemSpec(
                BasementItemKind.Fridge,
                "fridge",
                costDollars: 85,
                baseWidth: 1,
                baseDepth: 1,
                layer: GridLayer.Floor,
                requiresFrontInteractionCell: true,
                wattsDelta: 55f,
                smellDelta: 0f),
            new BasementItemSpec(
                BasementItemKind.Bed,
                "bed",
                costDollars: 110,
                baseWidth: 2,
                baseDepth: 1,
                layer: GridLayer.Floor,
                requiresFrontInteractionCell: true,
                wattsDelta: 0f,
                smellDelta: 0f),
            new BasementItemSpec(
                BasementItemKind.Sofa,
                "sofa",
                costDollars: 95,
                baseWidth: 2,
                baseDepth: 1,
                layer: GridLayer.Floor,
                requiresFrontInteractionCell: true,
                wattsDelta: 0f,
                smellDelta: 0f),
            new BasementItemSpec(
                BasementItemKind.TvStand,
                "tv_stand",
                costDollars: 105,
                baseWidth: 1,
                baseDepth: 1,
                layer: GridLayer.Floor,
                requiresFrontInteractionCell: false,
                wattsDelta: 40f,
                smellDelta: 0f),
            new BasementItemSpec(
                BasementItemKind.StorageShelf,
                "storage_shelf",
                costDollars: 60,
                baseWidth: 1,
                baseDepth: 1,
                layer: GridLayer.Floor,
                requiresFrontInteractionCell: true,
                wattsDelta: 0f,
                smellDelta: 0f),
            new BasementItemSpec(
                BasementItemKind.EdiblesKitchen,
                "edibles_kitchen",
                costDollars: 260,
                baseWidth: 2,
                baseDepth: 1,
                layer: GridLayer.Floor,
                requiresFrontInteractionCell: true,
                wattsDelta: 190f,
                smellDelta: 18f,
                minReputationRequired: 38),
            new BasementItemSpec(
                BasementItemKind.ConveyorStraight,
                "conveyor_straight",
                costDollars: 35,
                baseWidth: 1,
                baseDepth: 1,
                layer: GridLayer.Floor,
                requiresFrontInteractionCell: false,
                wattsDelta: 0f,
                smellDelta: 2f,
                minReputationRequired: 5),
            new BasementItemSpec(
                BasementItemKind.ConveyorCorner,
                "conveyor_corner",
                costDollars: 40,
                baseWidth: 1,
                baseDepth: 1,
                layer: GridLayer.Floor,
                requiresFrontInteractionCell: false,
                wattsDelta: 0f,
                smellDelta: 2f,
                minReputationRequired: 10),
            new BasementItemSpec(
                BasementItemKind.HopperPuller,
                "hopper_puller",
                costDollars: 75,
                baseWidth: 1,
                baseDepth: 1,
                layer: GridLayer.Floor,
                requiresFrontInteractionCell: false,
                wattsDelta: 25f,
                smellDelta: 0f,
                minReputationRequired: 15),
            new BasementItemSpec(
                BasementItemKind.CopperDripper,
                "copper_dripper",
                costDollars: 55,
                baseWidth: 1,
                baseDepth: 1,
                layer: GridLayer.Floor,
                requiresFrontInteractionCell: false,
                wattsDelta: 0f,
                smellDelta: 0f,
                minReputationRequired: 8),
            new BasementItemSpec(
                BasementItemKind.BasicFan,
                "basic_fan",
                costDollars: 45,
                baseWidth: 1,
                baseDepth: 1,
                layer: GridLayer.Floor,
                requiresFrontInteractionCell: false,
                wattsDelta: 25f,
                smellDelta: -22f,
                minReputationRequired: 0),
            new BasementItemSpec(
                BasementItemKind.IndustrialExhaust,
                "industrial_exhaust",
                costDollars: 220,
                baseWidth: 1,
                baseDepth: 1,
                layer: GridLayer.Floor,
                requiresFrontInteractionCell: false,
                wattsDelta: 135f,
                smellDelta: -85f,
                minReputationRequired: 45),
            new BasementItemSpec(
                BasementItemKind.BreakerBox,
                "breaker_box",
                costDollars: 0,
                baseWidth: 1,
                baseDepth: 1,
                layer: GridLayer.WallMount,
                requiresFrontInteractionCell: false,
                wattsDelta: 0f,
                smellDelta: 0f,
                minReputationRequired: 0),
        };

        public static IReadOnlyList<BasementItemSpec> AllSpecs => Specs;

        public static BasementItemSpec GetSpec(BasementItemKind kind)
        {
            int index = (int)kind;
            if (index < 0 || index >= Specs.Length)
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "Item do porão desconhecido.");
            return Specs[index];
        }

        public static bool TryGetSpecByItemId(string itemId, out BasementItemSpec spec)
        {
            if (!string.IsNullOrEmpty(itemId))
            {
                for (int i = 0; i < Specs.Length; i++)
                {
                    if (string.Equals(Specs[i].ItemId, itemId, StringComparison.Ordinal))
                    {
                        spec = Specs[i];
                        return true;
                    }
                }
            }

            spec = default;
            return false;
        }
    }

    public enum PotPhase : byte
    {
        Empty = 0,
        NeedsInitialWater = 1,
        GrowingNeedWater = 2,
        WateredGrowing = 3,
        ReadyToHarvest = 4,
    }

    public enum BatchStage : byte
    {
        RawHarvest = 0,
        Cured = 1,
        Infused = 2,
        Packaged = 3,
    }

    public struct ProductBatch
    {
        public int BatchId;
        public float QualityScore;
        public CraftGrade AllowedCeiling;
        public CraftGrade Grade;
        public BatchStage Stage;
        public CannabisStrainId Strain;
        public ProductKind Kind;
        public bool StoredInGeneralShelf;
    }

    /// <summary>
    /// Estado de um Vaso de Barro (plantio -> crescimento até 50% -> rega -> crescimento até 100% -> colheita).
    /// </summary>
    public sealed class PotStationState
    {
        public const float BaseTotalGrowthSeconds = 12f;
        public const float UvLampSpeedMultiplier = 1.65f;
        public const float WaterGateProgress01 = 0.50f;

        public int InstanceId { get; set; }
        public float GrowthProgress01 { get; set; }
        public float PlantMiniGameScore01 { get; set; }
        public float FirstWaterScore01 { get; set; }
        public float WaterMiniGameScore01 { get; set; }
        public int WateringsCompletedCount { get; set; }
        public PotPhase Phase { get; set; }
        public CannabisStrainId PlantedStrain { get; set; } = CannabisStrainId.BrisaVerde;
        public bool UsedOrganicSoil { get; set; }
        public bool UsedFertilizer { get; set; }
        public bool IsWindowEmergency { get; set; }

        public bool IsWaitingForWater =>
            Phase == PotPhase.NeedsInitialWater
            || (Phase == PotPhase.GrowingNeedWater && GrowthProgress01 >= WaterGateProgress01 - 1e-4f);

        public bool ApplyPlanting(
            float plantScore01,
            CannabisStrainId strain = CannabisStrainId.BrisaVerde,
            bool usedOrganicSoil = false,
            bool usedFertilizer = false)
        {
            if (Phase != PotPhase.Empty)
                return false;

            PlantMiniGameScore01 = Math.Clamp(plantScore01, 0f, 1f);
            FirstWaterScore01 = 0f;
            WaterMiniGameScore01 = 0f;
            WateringsCompletedCount = 0;
            GrowthProgress01 = 0f;
            PlantedStrain = strain;
            UsedOrganicSoil = usedOrganicSoil;
            UsedFertilizer = usedFertilizer;
            IsWindowEmergency = false;
            Phase = PotPhase.NeedsInitialWater;
            return true;
        }

        public void TickGrowth(
            float dtSeconds,
            bool hasOverheadUvLamp,
            bool hasExtraUvBoost = false,
            bool isWindowEmergencyMode = false)
        {
            if (dtSeconds <= 0f)
                return;

            if (Phase == PotPhase.Empty || Phase == PotPhase.NeedsInitialWater || Phase == PotPhase.ReadyToHarvest)
                return;

            // Sem Luminária UV diretamente em cima do vaso, só cresce no Modo Emergência da Janela (50% vel., Nota E, 0W).
            if (!hasOverheadUvLamp && !isWindowEmergencyMode)
                return;

            float strainSpeed = EdiblesAndStrainsRules.GetStrain(PlantedStrain).GrowthSpeedMultiplier;
            float lampSpeed;
            if (hasOverheadUvLamp)
            {
                lampSpeed = hasExtraUvBoost ? UvLampSpeedMultiplier : 1.15f;
            }
            else
            {
                IsWindowEmergency = true;
                lampSpeed = 0.50f;
            }

            float speedMultiplier = lampSpeed * strainSpeed;
            float deltaProgress = (dtSeconds / BaseTotalGrowthSeconds) * speedMultiplier;

            if (Phase == PotPhase.GrowingNeedWater)
            {
                // Pausa exatamente na metade do ciclo para a 2ª rega!
                GrowthProgress01 = Math.Min(WaterGateProgress01, GrowthProgress01 + deltaProgress);
                return;
            }

            if (Phase == PotPhase.WateredGrowing)
            {
                GrowthProgress01 = Math.Min(1f, GrowthProgress01 + deltaProgress);
                if (GrowthProgress01 >= 1f - 1e-5f)
                {
                    GrowthProgress01 = 1f;
                    Phase = PotPhase.ReadyToHarvest;
                }
            }
        }

        public bool ApplyWatering(float waterScore01)
        {
            float clamped = Math.Clamp(waterScore01, 0f, 1f);

            if (Phase == PotPhase.NeedsInitialWater)
            {
                FirstWaterScore01 = clamped;
                WaterMiniGameScore01 = clamped;
                WateringsCompletedCount = 1;
                Phase = PotPhase.GrowingNeedWater;
                return true;
            }

            if (Phase == PotPhase.GrowingNeedWater)
            {
                WaterMiniGameScore01 = WateringsCompletedCount > 0
                    ? (FirstWaterScore01 + clamped) * 0.5f
                    : clamped;
                WateringsCompletedCount = 2;
                Phase = PotPhase.WateredGrowing;
                return true;
            }

            return false;
        }

        public ProductBatch Harvest(float harvestTrimScore01, bool hasGoldenZoneTalent = false)
        {
            return Harvest(InstanceId > 0 ? InstanceId : 1, harvestTrimScore01, hasGoldenZoneTalent);
        }

        public bool TryHarvest(int batchId, float harvestTrimScore01, bool hasGoldenZoneTalent, out ProductBatch batch)
        {
            return TryHarvest(batchId, harvestTrimScore01, CraftGrade.B, hasGoldenZoneTalent, out batch);
        }

        public bool TryHarvest(
            int batchId,
            float harvestTrimScore01,
            CraftGrade allowedCeiling,
            bool hasGoldenZoneTalent,
            out ProductBatch batch)
        {
            if (Phase != PotPhase.ReadyToHarvest)
            {
                batch = default;
                return false;
            }

            batch = Harvest(batchId, harvestTrimScore01, allowedCeiling, hasGoldenZoneTalent);
            return true;
        }

        public ProductBatch Harvest(int batchId, float harvestTrimScore01, bool hasGoldenZoneTalent = false)
        {
            return Harvest(batchId, harvestTrimScore01, CraftGrade.B, hasGoldenZoneTalent);
        }

        public ProductBatch Harvest(
            int batchId,
            float harvestTrimScore01,
            CraftGrade allowedCeiling,
            bool hasGoldenZoneTalent = false)
        {
            if (Phase != PotPhase.ReadyToHarvest)
                throw new InvalidOperationException("O vaso precisa estar em ReadyToHarvest para colher.");

            CraftGrade effectiveCeiling = IsWindowEmergency ? CraftGrade.E : allowedCeiling;
            float rawScore = GrimoirePrestigeRules.EvaluateRawPotHarvestScore(
                PlantMiniGameScore01,
                WaterMiniGameScore01,
                harvestTrimScore01,
                effectiveCeiling,
                hasGoldenZoneTalent);

            var batch = new ProductBatch
            {
                BatchId = batchId,
                QualityScore = rawScore,
                AllowedCeiling = effectiveCeiling,
                Grade = GrimoirePrestigeRules.ScoreToGrade(rawScore, effectiveCeiling),
                Stage = BatchStage.RawHarvest,
                Strain = PlantedStrain,
                Kind = ProductKind.FlowerPack,
            };

            Phase = PotPhase.Empty;
            GrowthProgress01 = 0f;
            PlantMiniGameScore01 = 0f;
            FirstWaterScore01 = 0f;
            WaterMiniGameScore01 = 0f;
            WateringsCompletedCount = 0;
            UsedOrganicSoil = false;
            UsedFertilizer = false;
            IsWindowEmergency = false;

            return batch;
        }
    }

    public sealed class RefinementSlotState
    {
        public int InstanceId { get; set; }
        public BasementItemKind StationKind { get; set; }
        public bool HasActiveBatch { get; set; }
        public ProductBatch CurrentBatch { get; set; }
        public float Progress01 { get; set; }

        public bool IsComplete => HasActiveBatch && Progress01 >= 1f;
    }

    public sealed class ClientPhoneOrder
    {
        public int OrderId { get; set; }
        public string ClientNameKey { get; set; } = "phone.client.1.name";
        public string FlavorKey { get; set; } = "phone.client.1.msg";
        public int RequiredCount { get; set; } = 1;
        public CraftGrade MinGrade { get; set; } = CraftGrade.C;
        public int BasePricePerPack { get; set; } = 55;
        public CannabisStrainId PreferredStrain { get; set; } = CannabisStrainId.BrisaVerde;
        public bool RequiresExactStrain { get; set; }
        public bool WantsEdible { get; set; }
        public bool IsVipSubscription { get; set; }
        public bool CounterOfferAttempted { get; set; }
        public bool CounterOfferAccepted { get; set; }
        public int CounterOfferBonusPct { get; set; }
    }

    public enum OperatorTaskKind : byte
    {
        None = 0,
        PlantPot = 1,
        WaterPot = 2,
        HarvestPot = 3,
        CureBatch = 4,
        PackBatch = 5,
    }

    public readonly struct OperatorTaskDecision
    {
        public readonly OperatorTaskKind Kind;
        public readonly int TargetPotInstanceId;
        public readonly int TargetBatchId;
        public readonly int TargetStationInstanceId;

        public OperatorTaskDecision(
            OperatorTaskKind kind,
            int targetPotInstanceId = 0,
            int targetBatchId = 0,
            int targetStationInstanceId = 0)
        {
            Kind = kind;
            TargetPotInstanceId = targetPotInstanceId;
            TargetBatchId = targetBatchId;
            TargetStationInstanceId = targetStationInstanceId;
        }
    }

    /// <summary>
    /// Estado completo e serializável em memória do Porão Inicial ("O Brinquedo de 30 Segundos").
    /// </summary>
    public sealed class BasementWorldState
    {
        public const int HireCostDollars = BasementSliceRules.HireCostDollars;

        public int MoneyDollars { get; set; } = 150;
        public long RunNetWorthEarnedDollars { get; set; } = 150;
        public int PrestigeCount { get; set; }
        public int AlchemySeals { get; set; }
        public HashSet<string> UnlockedTalents { get; set; } = new HashSet<string>(StringComparer.Ordinal);
        public HashSet<CannabisStrainId> UnlockedStrains { get; set; } = new HashSet<CannabisStrainId> { CannabisStrainId.BrisaVerde };
        public bool IsBasementExpanded10x8 { get; set; }
        public int HiredOperatorsCount { get; set; }
        public bool HasHiredOperator
        {
            get => HiredOperatorsCount > 0;
            set => HiredOperatorsCount = value ? Math.Max(1, HiredOperatorsCount) : 0;
        }
        public float StreetHeat01 { get; set; }
        public int TotalOrdersDelivered { get; set; }
        public DayCycleState DayCycle { get; set; } = new DayCycleState();
        public StorageInventoryState Storage { get; set; } = new StorageInventoryState();
        public LandlordAndPlazaState Landlord { get; set; } = new LandlordAndPlazaState();
        public PlayerNeedsState PlayerNeeds { get; set; } = new PlayerNeedsState();
        public AutomationState Automation { get; set; } = new AutomationState();
        public GlobalUpgradeState GlobalUpgrades { get; set; } = new GlobalUpgradeState();
        public ClientLoyaltyState ClientLoyalty { get; set; } = new ClientLoyaltyState();
        public WeeklyBillState WeeklyBills { get; set; } = new WeeklyBillState();
        public float TemporarySmellRelief { get; set; }
        public float TemporarySmellReliefSecondsRemaining { get; set; }
        public float TimeSpeedMultiplier { get; set; } = 1f;
        public List<PlacedFurnitureItem> PlacedItems { get; set; } = new List<PlacedFurnitureItem>();
        public List<PotStationState> Pots { get; set; } = new List<PotStationState>();
        public List<RefinementSlotState> RefinementSlots { get; set; } = new List<RefinementSlotState>();
        public List<ProductBatch> Batches { get; set; } = new List<ProductBatch>();
        public List<ClientPhoneOrder> ActiveOrders { get; set; } = new List<ClientPhoneOrder>();

        public int MaxOperatorsAllowed => EdiblesAndStrainsRules.GetMaxOperatorsForBasement(IsBasementExpanded10x8);

        public bool HasDirectOverheadUvLamp(GridCoord potOrigin) =>
            BasementSliceRules.HasDirectOverheadUvLamp(potOrigin, PlacedItems);

        public bool HasNearbyLamp(GridCoord potOrigin) =>
            BasementSliceRules.HasNearbyLamp(
                potOrigin,
                PlacedItems,
                GrimoirePrestigeRules.LampManhattanRadiusFromTalents(UnlockedTalents));

        public bool HasLoFiRadioBoost() =>
            BasementSliceRules.HasLoFiRadioBoost(PlacedItems);

        public bool HasTvInRoom() =>
            BasementSliceRules.HasPlacedItemKind(PlacedItems, "tv_stand");

        public OperatorTaskDecision DecideNextOperatorTask(int playerOccupiedStationInstanceId = 0) =>
            BasementSliceRules.DecideNextOperatorTask(PlacedItems, Pots, Batches, playerOccupiedStationInstanceId);
    }

    /// <summary>
    /// Regras puras da fatia jogável do Porão: refinamento B-&gt;A-&gt;S-&gt;S+, embalagem, sinergia espacial,
    /// pedidos do celular e decisão determinística de tarefas do 1º Operador.
    /// </summary>
    public static class BasementSliceRules
    {
        public const int HireCostDollars = 180;
        public const int HarvestBudsPerPot = 3;
        public const int MaxBudsPerRefinementCycle = 3;
        public const float RefinementBonusPoints = 16f;
        public const float LoFiRadioSpeedMultiplier = 1.25f;
        public const float LoyaltyTipMultiplier = 1.15f;
        public const int NearbyLampMaxManhattanDistance = 2;

        public static int HarvestPotToBuds(
            PotStationState pot,
            ref int nextBatchId,
            float harvestTrimScore01,
            bool hasGoldenZoneTalent,
            IList<ProductBatch> outputList,
            int budsPerPlant = HarvestBudsPerPot)
        {
            if (pot == null || outputList == null || !pot.TryHarvest(nextBatchId, harvestTrimScore01, hasGoldenZoneTalent, out ProductBatch firstBud))
                return 0;

            int count = Math.Clamp(budsPerPlant, 1, 6);
            outputList.Add(firstBud);
            nextBatchId++;

            for (int i = 1; i < count; i++)
            {
                ProductBatch clone = firstBud;
                clone.BatchId = nextBatchId++;
                outputList.Add(clone);
            }

            return count;
        }

        /// <summary>
        /// Calcula quantidades variadas de pacotes pedidos por cada cliente (1 a 4 unidades),
        /// onde clientes comuns pedem 1–2 pacotes e colecionadores VIP pedem 2–4 pacotes.
        /// </summary>
        public static int ComputeOrderRequiredPacks(int orderSerialNumber, int clientSlot1To3)
        {
            int serial = Math.Max(1, orderSerialNumber);
            int slot = Math.Clamp(clientSlot1To3, 1, 3);
            return slot switch
            {
                1 => (serial % 3 == 0) ? 2 : 1,
                2 => 2 + (serial % 2),           // 2 ou 3 pacotes
                _ => 2 + (serial % 3),           // 2, 3 ou 4 pacotes
            };
        }

        public static ProductBatch RefineInCuringRack(ProductBatch rawBatch, float miniGameAccuracy01)
        {
            float score = GrimoirePrestigeRules.ApplyRefinementStationScore(
                rawBatch.QualityScore,
                CraftGrade.A,
                miniGameAccuracy01,
                RefinementBonusPoints);

            return new ProductBatch
            {
                BatchId = rawBatch.BatchId,
                QualityScore = score,
                AllowedCeiling = CraftGrade.A,
                Grade = GrimoirePrestigeRules.ScoreToGrade(score, CraftGrade.A),
                Stage = BatchStage.Cured,
                Strain = rawBatch.Strain,
                Kind = rawBatch.Kind,
                StoredInGeneralShelf = rawBatch.StoredInGeneralShelf,
            };
        }

        public static ProductBatch RefineInCuringRack(
            ProductBatch rawBatch,
            float miniGameAccuracy01,
            int infusionUpgradeLevel,
            bool hasCollectibleBonus)
        {
            CraftGrade ceiling = GrimoirePrestigeRules.ComputeRefinementCeiling(
                rawBatch.AllowedCeiling,
                BasementItemKind.CuringRack,
                miniGameAccuracy01,
                infusionUpgradeLevel,
                hasCollectibleBonus);

            float score = GrimoirePrestigeRules.ApplyRefinementStationScore(
                rawBatch.QualityScore,
                ceiling,
                miniGameAccuracy01,
                RefinementBonusPoints);

            return new ProductBatch
            {
                BatchId = rawBatch.BatchId,
                QualityScore = score,
                AllowedCeiling = ceiling,
                Grade = GrimoirePrestigeRules.ScoreToGrade(score, ceiling),
                Stage = BatchStage.Cured,
                Strain = rawBatch.Strain,
                Kind = rawBatch.Kind,
                StoredInGeneralShelf = rawBatch.StoredInGeneralShelf,
            };
        }

        public static ProductBatch RefineInTerpeneInfuser(
            ProductBatch curedBatch,
            float miniGameAccuracy01,
            bool allowSPlus = false)
        {
            CraftGrade ceiling = allowSPlus ? CraftGrade.SPlus : CraftGrade.S;
            float score = GrimoirePrestigeRules.ApplyRefinementStationScore(
                curedBatch.QualityScore,
                ceiling,
                miniGameAccuracy01,
                RefinementBonusPoints);

            return new ProductBatch
            {
                BatchId = curedBatch.BatchId,
                QualityScore = score,
                AllowedCeiling = ceiling,
                Grade = GrimoirePrestigeRules.ScoreToGrade(score, ceiling),
                Stage = BatchStage.Infused,
                Strain = curedBatch.Strain,
                Kind = curedBatch.Kind,
                StoredInGeneralShelf = curedBatch.StoredInGeneralShelf,
            };
        }

        public static ProductBatch RefineInTerpeneInfuser(
            ProductBatch curedBatch,
            float miniGameAccuracy01,
            int infusionUpgradeLevel,
            bool hasCollectibleBonus)
        {
            CraftGrade ceiling = GrimoirePrestigeRules.ComputeRefinementCeiling(
                curedBatch.AllowedCeiling,
                BasementItemKind.TerpeneInfuser,
                miniGameAccuracy01,
                infusionUpgradeLevel,
                hasCollectibleBonus);

            float score = GrimoirePrestigeRules.ApplyRefinementStationScore(
                curedBatch.QualityScore,
                ceiling,
                miniGameAccuracy01,
                RefinementBonusPoints);

            return new ProductBatch
            {
                BatchId = curedBatch.BatchId,
                QualityScore = score,
                AllowedCeiling = ceiling,
                Grade = GrimoirePrestigeRules.ScoreToGrade(score, ceiling),
                Stage = BatchStage.Infused,
                Strain = curedBatch.Strain,
                Kind = curedBatch.Kind,
                StoredInGeneralShelf = curedBatch.StoredInGeneralShelf,
            };
        }

        public static ProductBatch PackageBatch(ProductBatch inputBatch, float zipMiniGameAccuracy01)
        {
            float score = GrimoirePrestigeRules.ApplyPackagingScore(
                inputBatch.QualityScore,
                inputBatch.AllowedCeiling,
                zipMiniGameAccuracy01);

            return new ProductBatch
            {
                BatchId = inputBatch.BatchId,
                QualityScore = score,
                AllowedCeiling = inputBatch.AllowedCeiling,
                Grade = GrimoirePrestigeRules.ScoreToGrade(score, inputBatch.AllowedCeiling),
                Stage = BatchStage.Packaged,
                Strain = inputBatch.Strain,
                Kind = inputBatch.Kind,
                StoredInGeneralShelf = inputBatch.StoredInGeneralShelf,
            };
        }

        public const float SellRefundMultiplier = 0.70f;

        /// <summary>
        /// Move um móvel já colocado para uma nova célula/rotação garantindo zero colisão e porta/corredor livres.
        /// </summary>
        public static bool TryMovePlacedItem(
            int roomWidth,
            int roomDepth,
            GridCoord doorCell,
            IList<PlacedFurnitureItem> placedItems,
            int instanceId,
            GridCoord newOrigin,
            int newQuarterTurns,
            out string refusalReasonKey)
        {
            refusalReasonKey = string.Empty;
            if (placedItems == null)
                return false;

            int idx = -1;
            for (int i = 0; i < placedItems.Count; i++)
            {
                if (placedItems[i].InstanceId == instanceId)
                {
                    idx = i;
                    break;
                }
            }
            if (idx < 0)
            {
                refusalReasonKey = "grid.err.not_found";
                return false;
            }

            PlacedFurnitureItem original = placedItems[idx];
            var candidate = original;
            candidate.Origin = newOrigin;
            candidate.QuarterTurnsClockwise = ((newQuarterTurns % 4) + 4) % 4;

            var others = new List<PlacedFurnitureItem>(placedItems.Count - 1);
            for (int i = 0; i < placedItems.Count; i++)
            {
                if (i != idx)
                    others.Add(placedItems[i]);
            }

            if (!RoomGridRules.CanPlaceItem(roomWidth, roomDepth, doorCell, in candidate, others, out refusalReasonKey))
                return false;

            placedItems[idx] = candidate;
            return true;
        }

        /// <summary>
        /// Vende um móvel colocado reembolsando 70% do preço de catálogo. Protege o último Vaso e a última Bancada de Embalagem.
        /// </summary>
        public static bool TrySellPlacedItem(
            IList<PlacedFurnitureItem> placedItems,
            int instanceId,
            ref int moneyDollars,
            out int refundDollars,
            out string refusalReasonKey)
        {
            refundDollars = 0;
            refusalReasonKey = string.Empty;
            if (placedItems == null)
                return false;

            int idx = -1;
            for (int i = 0; i < placedItems.Count; i++)
            {
                if (placedItems[i].InstanceId == instanceId)
                {
                    idx = i;
                    break;
                }
            }
            if (idx < 0)
            {
                refusalReasonKey = "grid.err.not_found";
                return false;
            }

            string itemId = placedItems[idx].ItemId;
            if (string.Equals(itemId, "pot_clay", StringComparison.Ordinal)
                || string.Equals(itemId, "packing_bench", StringComparison.Ordinal))
            {
                int sameCount = 0;
                for (int i = 0; i < placedItems.Count; i++)
                {
                    if (string.Equals(placedItems[i].ItemId, itemId, StringComparison.Ordinal))
                        sameCount++;
                }
                if (sameCount <= 1)
                {
                    refusalReasonKey = "grid.err.cannot_sell_last_core";
                    return false;
                }
            }

            int baseCost = BasementCatalog.TryGetSpecByItemId(itemId, out BasementItemSpec spec)
                ? spec.CostDollars
                : 40;
            refundDollars = Math.Max(5, (int)Math.Round(baseCost * SellRefundMultiplier));
            moneyDollars += refundDollars;
            placedItems.RemoveAt(idx);
            return true;
        }

        /// <summary>
        /// Verifica se existe uma Luminária UV montada EXATAMENTE sobre a célula (X, Z) deste vaso (camada Ceiling).
        /// </summary>
        public static bool HasDirectOverheadUvLamp(GridCoord potOrigin, IReadOnlyList<PlacedFurnitureItem> items)
        {
            if (items == null)
                return false;

            for (int i = 0; i < items.Count; i++)
            {
                if (string.Equals(items[i].ItemId, "grow_lamp_uv", StringComparison.Ordinal)
                    && items[i].Origin.Equals(potOrigin))
                {
                    return true;
                }
            }

            return false;
        }

        public static bool HasPlacedItemKind(IReadOnlyList<PlacedFurnitureItem> items, string itemId)
        {
            if (items == null || string.IsNullOrEmpty(itemId))
                return false;
            for (int i = 0; i < items.Count; i++)
            {
                if (string.Equals(items[i].ItemId, itemId, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        public static bool HasNearbyLamp(
            GridCoord potOrigin,
            IReadOnlyList<PlacedFurnitureItem> items,
            int maxManhattanDistance = NearbyLampMaxManhattanDistance)
        {
            if (items == null)
                return false;

            for (int i = 0; i < items.Count; i++)
            {
                PlacedFurnitureItem item = items[i];
                if (string.Equals(item.ItemId, "grow_lamp_uv", StringComparison.Ordinal)
                    && potOrigin.ManhattanDistanceTo(item.Origin) <= maxManhattanDistance)
                {
                    return true;
                }
            }

            return false;
        }

        public static bool HasLoFiRadioBoost(IReadOnlyList<PlacedFurnitureItem> items)
        {
            if (items == null)
                return false;

            for (int i = 0; i < items.Count; i++)
            {
                if (string.Equals(items[i].ItemId, "lofi_radio", StringComparison.Ordinal))
                    return true;
            }

            return false;
        }

        public static int CalculateOrderPayoutDollars(
            ClientPhoneOrder order,
            IReadOnlyList<ProductBatch> deliveredPacks)
        {
            if (order == null || deliveredPacks == null || deliveredPacks.Count == 0)
                return 0;

            int total = 0;
            for (int i = 0; i < deliveredPacks.Count; i++)
            {
                ProductBatch pack = deliveredPacks[i];
                double packPrice = Math.Round(
                    order.BasePricePerPack * (double)GrimoirePrestigeRules.PriceMultiplierForGrade(pack.Grade));

                if (pack.Grade > order.MinGrade)
                    packPrice = Math.Round(packPrice * LoyaltyTipMultiplier);

                total += (int)packPrice;
            }

            return total;
        }

        public static RoomRiskSnapshot EvaluateBasementRisk(
            IReadOnlyList<PlacedFurnitureItem> items,
            IReadOnlyList<PotStationState> pots,
            float breakerMaxWatts,
            float currentStreetHeat01,
            float talentDiscretionReduction01 = 0f)
        {
            float rawSmell = 0f;
            float filtration = 0f;
            float watts = 0f;

            if (items != null)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    if (!BasementCatalog.TryGetSpecByItemId(items[i].ItemId, out BasementItemSpec spec))
                        continue;

                    watts += spec.WattsDelta;
                    if (spec.SmellDelta < 0f)
                        filtration += -spec.SmellDelta;
                }
            }

            if (pots != null)
            {
                float potSmell = BasementCatalog.GetSpec(BasementItemKind.ClayPot).SmellDelta;
                for (int i = 0; i < pots.Count; i++)
                {
                    PotStationState pot = pots[i];
                    if (pot != null && pot.Phase != PotPhase.Empty)
                        rawSmell += potSmell;
                }
            }

            return CozyRiskRules.EvaluateRoomEquilibrium(
                rawSmell,
                filtration,
                watts,
                breakerMaxWatts,
                currentStreetHeat01,
                talentDiscretionReduction01);
        }

        /// <summary>
        /// Avaliação completa de Cheiro/Watts do Porão (Onda 5): considera eficiência de refil do Filtro de Carvão (30% sem carga),
        /// alívio temporário de Incenso, redução de Watts/Cheiro dos Colecionáveis ★5 e teto dinâmico do Disjuntor da Região.
        /// </summary>
        public static RoomRiskSnapshot EvaluateBasementRisk(
            BasementWorldState world,
            float talentDiscretionReduction01 = 0f)
        {
            if (world == null)
                return CozyRiskRules.EvaluateRoomEquilibrium(0f, 0f, 0f, 600f, 0f, talentDiscretionReduction01);

            float rawSmell = 0f;
            float filtration = Math.Max(0f, world.TemporarySmellRelief);
            float watts = 0f;
            int exhaustUpgradeLv = world.GlobalUpgrades?.GetLevel(GlobalUpgradeCategory.Exhaust) ?? 0;
            float exhaustBonusMult = 1f + exhaustUpgradeLv * 0.08f;

            if (world.PlacedItems != null)
            {
                for (int i = 0; i < world.PlacedItems.Count; i++)
                {
                    PlacedFurnitureItem placed = world.PlacedItems[i];
                    if (!BasementCatalog.TryGetSpecByItemId(placed.ItemId, out BasementItemSpec spec))
                        continue;

                    watts += spec.WattsDelta;
                    if (spec.SmellDelta < 0f)
                    {
                        float eff = spec.Kind == BasementItemKind.CarbonFilter
                            ? AutomationAndUpgradesRules.GetCarbonFilterEfficiencyMultiplier(world.Automation, placed.InstanceId)
                            : 1f;
                        filtration += (-spec.SmellDelta) * eff * exhaustBonusMult;
                    }
                    else if (spec.SmellDelta > 0f && spec.Kind != BasementItemKind.ClayPot)
                    {
                        rawSmell += spec.SmellDelta;
                    }
                }
            }

            if (world.Pots != null)
            {
                float potSmell = BasementCatalog.GetSpec(BasementItemKind.ClayPot).SmellDelta;
                for (int i = 0; i < world.Pots.Count; i++)
                {
                    PotStationState pot = world.Pots[i];
                    if (pot != null && pot.Phase != PotPhase.Empty)
                        rawSmell += potSmell * EdiblesAndStrainsRules.GetStrain(pot.PlantedStrain).SmellMultiplier;
                }
            }

            rawSmell *= AutomationAndUpgradesRules.GetSmellReductionCollectibleMultiplier(world.ClientLoyalty);
            watts *= AutomationAndUpgradesRules.GetWattsReductionCollectibleMultiplier(world.ClientLoyalty);
            float breakerMaxWatts = AutomationAndUpgradesRules.GetRegionMaxBreakerWatts(world);

            return CozyRiskRules.EvaluateRoomEquilibrium(
                rawSmell,
                filtration,
                watts,
                breakerMaxWatts,
                world.StreetHeat01,
                talentDiscretionReduction01);
        }

        public static OperatorTaskDecision DecideNextOperatorTask(
            IReadOnlyList<PlacedFurnitureItem> placedItems,
            IReadOnlyList<PotStationState> pots,
            IReadOnlyList<ProductBatch> batches,
            int playerOccupiedStationInstanceId = 0)
        {
            int packingBenchId = FindFirstStationInstanceId(placedItems, "packing_bench", playerOccupiedStationInstanceId);
            int curingRackId = FindFirstStationInstanceId(placedItems, "curing_rack", playerOccupiedStationInstanceId);
            bool hasPackingBench = packingBenchId != 0;
            bool hasCuringRack = curingRackId != 0;
            bool anyCuringRackExists = FindFirstStationInstanceId(placedItems, "curing_rack", 0) != 0;

            // 1. PackBatch: prioriza lotes da Estante Geral primeiro, depois lotes já finalizados (ou crus se não houver Varal de Cura).
            if (hasPackingBench && batches != null)
            {
                int packIdx = StorageShelfAndInventoryRules.FindBatchIndexWithGeneralPriority(
                    batches,
                    b => b.Stage != BatchStage.Packaged
                         && (b.Stage == BatchStage.Cured
                             || b.Stage == BatchStage.Infused
                             || (b.Stage == BatchStage.RawHarvest && !anyCuringRackExists)),
                    b => (float)b.Stage * 100f + b.QualityScore);

                if (packIdx >= 0)
                {
                    return new OperatorTaskDecision(
                        OperatorTaskKind.PackBatch,
                        targetBatchId: batches[packIdx].BatchId,
                        targetStationInstanceId: packingBenchId);
                }
            }

            // 2. CureBatch: se houver Varal de Cura livre no cômodo e lote RawHarvest esperando cura (Estante Geral primeiro).
            if (hasCuringRack && batches != null)
            {
                int cureIdx = StorageShelfAndInventoryRules.FindBatchIndexWithGeneralPriority(
                    batches,
                    b => b.Stage == BatchStage.RawHarvest,
                    _ => 0f);

                if (cureIdx >= 0)
                {
                    return new OperatorTaskDecision(
                        OperatorTaskKind.CureBatch,
                        targetBatchId: batches[cureIdx].BatchId,
                        targetStationInstanceId: curingRackId);
                }
            }

            // 3. HarvestPot -> 4. WaterPot -> 5. PlantPot (nunca disputa o vaso aberto no Modal do jogador!)
            if (pots != null)
            {
                for (int i = 0; i < pots.Count; i++)
                {
                    PotStationState pot = pots[i];
                    if (pot != null && pot.InstanceId != playerOccupiedStationInstanceId && pot.Phase == PotPhase.ReadyToHarvest)
                        return new OperatorTaskDecision(OperatorTaskKind.HarvestPot, targetPotInstanceId: pot.InstanceId);
                }

                for (int i = 0; i < pots.Count; i++)
                {
                    PotStationState pot = pots[i];
                    if (pot != null && pot.InstanceId != playerOccupiedStationInstanceId && pot.IsWaitingForWater)
                        return new OperatorTaskDecision(OperatorTaskKind.WaterPot, targetPotInstanceId: pot.InstanceId);
                }

                for (int i = 0; i < pots.Count; i++)
                {
                    PotStationState pot = pots[i];
                    if (pot != null && pot.InstanceId != playerOccupiedStationInstanceId && pot.Phase == PotPhase.Empty)
                        return new OperatorTaskDecision(OperatorTaskKind.PlantPot, targetPotInstanceId: pot.InstanceId);
                }
            }

            return new OperatorTaskDecision(OperatorTaskKind.None);
        }

        private static int FindFirstStationInstanceId(IReadOnlyList<PlacedFurnitureItem> items, string itemId, int excludeInstanceId)
        {
            if (items == null)
                return 0;

            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].InstanceId != excludeInstanceId
                    && string.Equals(items[i].ItemId, itemId, StringComparison.Ordinal))
                {
                    return items[i].InstanceId;
                }
            }

            return 0;
        }
    }
}
