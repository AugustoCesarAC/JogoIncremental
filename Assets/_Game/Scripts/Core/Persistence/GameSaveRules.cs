using System;
using System.Collections.Generic;

namespace JogoIncremental.Core
{
    [Serializable]
    public sealed class SavedFurnitureDto
    {
        public int InstanceId;
        public string ItemId = string.Empty;
        public int OriginX;
        public int OriginZ;
        public int BaseWidth;
        public int BaseDepth;
        public int QuarterTurns;
        public int Layer;
        public bool RequiresFront;
    }

    [Serializable]
    public sealed class SavedPotDto
    {
        public int InstanceId;
        public float GrowthProgress01;
        public float PlantScore01;
        public float FirstWaterScore01;
        public float WaterScore01;
        public int WateringsCompleted;
        public int Phase;
        public int Strain;
        public bool UsedOrganicSoil;
        public bool UsedFertilizer;
        public bool IsWindowEmergency;
    }

    [Serializable]
    public sealed class SavedBatchDto
    {
        public int BatchId;
        public float QualityScore;
        public int AllowedCeiling;
        public int Grade;
        public int Stage;
        public int Strain;
        public int Kind;
        public bool StoredInGeneralShelf;
    }

    [Serializable]
    public sealed class SavedShelfDto
    {
        public int InstanceId;
        public int Category;
        public int CapacityBonusSlots;
    }

    [Serializable]
    public sealed class SavedOwnedFurnitureDto
    {
        public string ItemId = string.Empty;
        public int Count;
    }

    [Serializable]
    public sealed class SavedFilterChargeDto
    {
        public int InstanceId;
        public int Charges;
    }

    [Serializable]
    public sealed class GameSaveSnapshot
    {
        public int SchemaVersion = GameSaveRules.CurrentSchemaVersion;
        public string SavedAtUtc = string.Empty;
        public string LanguageCode = "pt-BR";
        public float MasterVolume01 = 0.75f;
        public float MusicVolume01 = 0.65f;
        public float SfxVolume01 = 0.85f;
        public int SelectedTapeIndex;

        public int MoneyDollars;
        public long RunNetWorthEarnedDollars;
        public int PrestigeCount;
        public int AlchemySeals;
        public bool IsBasementExpanded10x8;
        public int HiredOperatorsCount;
        public float StreetHeat01;

        public int DayNumber = 1;
        public float TimeOfDay01 = 0.22f;
        public int UnpaidWagesDays;

        public float Energy01 = 1f;
        public float Hunger01 = 1f;
        public float Fun01 = 1f;
        public List<int> FridgeSnacks = new List<int>();

        public int SoilBags = 4;
        public int SeedsBrisaVerde = 4;
        public int SeedsNevoaRoxa = 1;
        public int SeedsAmbarLoFi;
        public int FertilizerPacks = 1;
        public int KitchenBases = 1;
        public int EmptyZipPouches = 6;
        public int GeneralSoilBags;
        public int GeneralSeedsBrisaVerde;
        public int GeneralSeedsNevoaRoxa;
        public int GeneralSeedsAmbarLoFi;
        public int GeneralFertilizerPacks;
        public int GeneralKitchenBases;
        public int GeneralEmptyZipPouches;
        public int OrganicSoilBags;
        public int CharcoalRefills;
        public int IncensePacks;
        public int GeneralOrganicSoilBags;
        public int GeneralCharcoalRefills;
        public int GeneralIncensePacks;
        public int SelectedPlantStrain;

        // Onda 5: Grimório Contínuo (Upgrades Globais + Rep Cap 100)
        public int ReputationPoints;
        public int ReputationCap = GlobalUpgradeState.DefaultBasementReputationCap;
        public List<int> GlobalUpgradeLevels = new List<int>();
        public bool HasUnlockedNgPlus;
        public List<string> ActiveNgPlusPerks = new List<string>();

        // Onda 5: Clientes ★1-★5 & Colecionáveis 3D Permanentes
        public List<int> ClientStars = new List<int>();
        public List<int> ClientDeliveries = new List<int>();
        public List<int> UnlockedCollectibles = new List<int>();

        // Onda 5: Boleto Semanal Unificado & Cheiro 3 dias
        public int AccruedPowerDollars;
        public int AccruedCondoFinesDollars;
        public int CurrentBillDueDollars;
        public int DaysSinceLastBill;
        public int OverdueDays;
        public bool IsDueWarningActive;
        public bool IsPowerCutByUnpaidBill;
        public int SmellOver50ConsecutiveDays;
        public bool SmellTutorialShown;
        public bool LowWattsWarningShown;

        // Onda 5: Automação Tier 1 (Gotejadores acoplados & Cargas de filtro) + Velocidade do relógio
        public List<int> DripperPotInstanceIds = new List<int>();
        public List<SavedFilterChargeDto> FilterRefillCharges = new List<SavedFilterChargeDto>();
        public float TimeSpeedMultiplier = 1f;

        public List<int> UnlockedStrains = new List<int>();
        public List<string> UnlockedTalents = new List<string>();
        public List<SavedFurnitureDto> PlacedItems = new List<SavedFurnitureDto>();
        public List<SavedPotDto> Pots = new List<SavedPotDto>();
        public List<SavedBatchDto> Batches = new List<SavedBatchDto>();
        public List<SavedShelfDto> Shelves = new List<SavedShelfDto>();
        public List<SavedOwnedFurnitureDto> OwnedFurniture = new List<SavedOwnedFurnitureDto>();
    }

    /// <summary>
    /// Regras puras de conversão WorldState <-> Snapshot versionado de Save/Load (compatível com Unity JsonUtility e testes puros).
    /// </summary>
    public static class GameSaveRules
    {
        public const int CurrentSchemaVersion = 3;
        public const int LegacyOperatorRefundDollars = 180;

        public static GameSaveSnapshot CaptureSnapshot(
            BasementWorldState world,
            string languageCode = "pt-BR",
            float masterVolume01 = 0.75f,
            float musicVolume01 = 0.65f,
            float sfxVolume01 = 0.85f,
            int selectedTapeIndex = 0)
        {
            var snap = new GameSaveSnapshot
            {
                SchemaVersion = CurrentSchemaVersion,
                SavedAtUtc = DateTime.UtcNow.ToString("O"),
                LanguageCode = string.IsNullOrWhiteSpace(languageCode) ? "pt-BR" : languageCode,
                MasterVolume01 = Math.Clamp(masterVolume01, 0f, 1f),
                MusicVolume01 = Math.Clamp(musicVolume01, 0f, 1f),
                SfxVolume01 = Math.Clamp(sfxVolume01, 0f, 1f),
                SelectedTapeIndex = Math.Max(0, selectedTapeIndex),
            };

            if (world == null)
                return snap;

            snap.MoneyDollars = world.MoneyDollars;
            snap.RunNetWorthEarnedDollars = world.RunNetWorthEarnedDollars;
            snap.PrestigeCount = world.PrestigeCount;
            snap.AlchemySeals = world.AlchemySeals;
            snap.IsBasementExpanded10x8 = world.IsBasementExpanded10x8;
            snap.HiredOperatorsCount = world.HiredOperatorsCount;
            snap.StreetHeat01 = world.StreetHeat01;

            if (world.DayCycle != null)
            {
                snap.DayNumber = world.DayCycle.DayNumber;
                snap.TimeOfDay01 = world.DayCycle.TimeOfDay01;
                snap.UnpaidWagesDays = world.DayCycle.UnpaidWagesDays;
            }

            if (world.PlayerNeeds != null)
            {
                snap.Energy01 = world.PlayerNeeds.Energy01;
                snap.Hunger01 = world.PlayerNeeds.Hunger01;
                snap.Fun01 = world.PlayerNeeds.Fun01;
                if (world.PlayerNeeds.FridgeSnacks != null)
                {
                    for (int i = 0; i < world.PlayerNeeds.FridgeSnacks.Count; i++)
                        snap.FridgeSnacks.Add((int)world.PlayerNeeds.FridgeSnacks[i]);
                }
            }

            if (world.Storage != null)
            {
                snap.SoilBags = world.Storage.SoilBags;
                snap.SeedsBrisaVerde = world.Storage.SeedsBrisaVerde;
                snap.SeedsNevoaRoxa = world.Storage.SeedsNevoaRoxa;
                snap.SeedsAmbarLoFi = world.Storage.SeedsAmbarLoFi;
                snap.FertilizerPacks = world.Storage.FertilizerPacks;
                snap.KitchenBases = world.Storage.KitchenBases;
                snap.EmptyZipPouches = world.Storage.EmptyZipPouches;
                snap.GeneralSoilBags = world.Storage.GetGeneralPrimaryCount(PrimaryInputKind.SoilBag);
                snap.GeneralSeedsBrisaVerde = world.Storage.GetGeneralPrimaryCount(PrimaryInputKind.SeedBrisaVerde);
                snap.GeneralSeedsNevoaRoxa = world.Storage.GetGeneralPrimaryCount(PrimaryInputKind.SeedNevoaRoxa);
                snap.GeneralSeedsAmbarLoFi = world.Storage.GetGeneralPrimaryCount(PrimaryInputKind.SeedAmbarLoFi);
                snap.GeneralFertilizerPacks = world.Storage.GetGeneralPrimaryCount(PrimaryInputKind.Fertilizer);
                snap.GeneralKitchenBases = world.Storage.GetGeneralPrimaryCount(PrimaryInputKind.KitchenBase);
                snap.GeneralEmptyZipPouches = world.Storage.GetGeneralPrimaryCount(PrimaryInputKind.EmptyZipPouch);
                snap.OrganicSoilBags = world.Storage.OrganicSoilBags;
                snap.CharcoalRefills = world.Storage.CharcoalRefills;
                snap.IncensePacks = world.Storage.IncensePacks;
                snap.GeneralOrganicSoilBags = world.Storage.GetGeneralPrimaryCount(PrimaryInputKind.OrganicSoilBag);
                snap.GeneralCharcoalRefills = world.Storage.GetGeneralPrimaryCount(PrimaryInputKind.CharcoalRefill);
                snap.GeneralIncensePacks = world.Storage.GetGeneralPrimaryCount(PrimaryInputKind.IncensePack);
                snap.SelectedPlantStrain = (int)world.Storage.SelectedPlantStrain;

                for (int i = 0; i < world.Storage.Shelves.Count; i++)
                {
                    StorageShelfAssignment sh = world.Storage.Shelves[i];
                    snap.Shelves.Add(new SavedShelfDto
                    {
                        InstanceId = sh.InstanceId,
                        Category = (int)sh.Category,
                        CapacityBonusSlots = sh.CapacityBonusSlots,
                    });
                }

                foreach (KeyValuePair<string, int> kv in world.Storage.OwnedFurnitureByItemId)
                {
                    if (kv.Value > 0 && !string.IsNullOrEmpty(kv.Key))
                    {
                        snap.OwnedFurniture.Add(new SavedOwnedFurnitureDto
                        {
                            ItemId = kv.Key,
                            Count = kv.Value,
                        });
                    }
                }
            }

            if (world.GlobalUpgrades != null)
            {
                snap.ReputationPoints = world.GlobalUpgrades.ReputationPoints;
                snap.ReputationCap = world.GlobalUpgrades.ReputationCap;
                snap.HasUnlockedNgPlus = world.GlobalUpgrades.HasUnlockedNgPlus;
                for (int i = 0; i < GlobalUpgradeState.CategoryCount; i++)
                    snap.GlobalUpgradeLevels.Add(world.GlobalUpgrades.GetLevel((GlobalUpgradeCategory)i));
                if (world.GlobalUpgrades.ActiveNgPlusPerks != null)
                {
                    foreach (string perk in world.GlobalUpgrades.ActiveNgPlusPerks)
                    {
                        if (!string.IsNullOrWhiteSpace(perk))
                            snap.ActiveNgPlusPerks.Add(perk);
                    }
                }
            }

            if (world.ClientLoyalty != null)
            {
                world.ClientLoyalty.EnsureArraysInitialized();
                for (int i = 0; i < ClientLoyaltyState.ClientCount; i++)
                {
                    snap.ClientStars.Add(world.ClientLoyalty.ClientStars[i]);
                    snap.ClientDeliveries.Add(world.ClientLoyalty.ClientDeliveries[i]);
                }
                foreach (CollectibleId col in world.ClientLoyalty.UnlockedCollectibles)
                    snap.UnlockedCollectibles.Add((int)col);
            }

            if (world.WeeklyBills != null)
            {
                snap.AccruedPowerDollars = world.WeeklyBills.AccruedPowerDollars;
                snap.AccruedCondoFinesDollars = world.WeeklyBills.AccruedCondoFinesDollars;
                snap.CurrentBillDueDollars = world.WeeklyBills.CurrentBillDueDollars;
                snap.DaysSinceLastBill = world.WeeklyBills.DaysSinceLastBill;
                snap.OverdueDays = world.WeeklyBills.OverdueDays;
                snap.IsDueWarningActive = world.WeeklyBills.IsDueWarningActive;
                snap.IsPowerCutByUnpaidBill = world.WeeklyBills.IsPowerCutByUnpaidBill;
                snap.SmellOver50ConsecutiveDays = world.WeeklyBills.SmellOver50ConsecutiveDays;
                snap.SmellTutorialShown = world.WeeklyBills.SmellTutorialShown;
                snap.LowWattsWarningShown = world.WeeklyBills.LowWattsWarningShown;
            }

            if (world.Automation != null)
            {
                if (world.Automation.DripperPotInstanceIds != null)
                {
                    foreach (int potId in world.Automation.DripperPotInstanceIds)
                        snap.DripperPotInstanceIds.Add(potId);
                }

                if (world.Automation.FilterRefillChargesByInstanceId != null)
                {
                    foreach (KeyValuePair<int, int> kv in world.Automation.FilterRefillChargesByInstanceId)
                    {
                        snap.FilterRefillCharges.Add(new SavedFilterChargeDto
                        {
                            InstanceId = kv.Key,
                            Charges = Math.Max(0, kv.Value),
                        });
                    }
                }
            }

            snap.TimeSpeedMultiplier = world.TimeSpeedMultiplier > 0f ? world.TimeSpeedMultiplier : 1f;

            foreach (CannabisStrainId s in world.UnlockedStrains)
                snap.UnlockedStrains.Add((int)s);

            foreach (string t in world.UnlockedTalents)
                snap.UnlockedTalents.Add(t);

            for (int i = 0; i < world.PlacedItems.Count; i++)
            {
                PlacedFurnitureItem item = world.PlacedItems[i];
                snap.PlacedItems.Add(new SavedFurnitureDto
                {
                    InstanceId = item.InstanceId,
                    ItemId = item.ItemId,
                    OriginX = item.Origin.X,
                    OriginZ = item.Origin.Z,
                    BaseWidth = item.BaseWidth,
                    BaseDepth = item.BaseDepth,
                    QuarterTurns = item.QuarterTurnsClockwise,
                    Layer = (int)item.Layer,
                    RequiresFront = item.RequiresFrontInteractionCell,
                });
            }

            for (int i = 0; i < world.Pots.Count; i++)
            {
                PotStationState pot = world.Pots[i];
                snap.Pots.Add(new SavedPotDto
                {
                    InstanceId = pot.InstanceId,
                    GrowthProgress01 = pot.GrowthProgress01,
                    PlantScore01 = pot.PlantMiniGameScore01,
                    FirstWaterScore01 = pot.FirstWaterScore01,
                    WaterScore01 = pot.WaterMiniGameScore01,
                    WateringsCompleted = pot.WateringsCompletedCount,
                    Phase = (int)pot.Phase,
                    Strain = (int)pot.PlantedStrain,
                    UsedOrganicSoil = pot.UsedOrganicSoil,
                    UsedFertilizer = pot.UsedFertilizer,
                    IsWindowEmergency = pot.IsWindowEmergency,
                });
            }

            for (int i = 0; i < world.Batches.Count; i++)
            {
                ProductBatch b = world.Batches[i];
                snap.Batches.Add(new SavedBatchDto
                {
                    BatchId = b.BatchId,
                    QualityScore = b.QualityScore,
                    AllowedCeiling = (int)b.AllowedCeiling,
                    Grade = (int)b.Grade,
                    Stage = (int)b.Stage,
                    Strain = (int)b.Strain,
                    Kind = (int)b.Kind,
                    StoredInGeneralShelf = b.StoredInGeneralShelf,
                });
            }

            return snap;
        }

        public static bool ApplySnapshotToWorld(GameSaveSnapshot snap, BasementWorldState target)
        {
            if (snap == null || target == null || snap.SchemaVersion <= 0 || snap.SchemaVersion > CurrentSchemaVersion)
                return false;

            bool isLegacyPreV3 = snap.SchemaVersion < 3;

            target.MoneyDollars = Math.Max(0, snap.MoneyDollars);
            target.RunNetWorthEarnedDollars = Math.Max(0, snap.RunNetWorthEarnedDollars);
            target.PrestigeCount = Math.Max(0, snap.PrestigeCount);
            target.AlchemySeals = Math.Max(0, snap.AlchemySeals);
            target.IsBasementExpanded10x8 = snap.IsBasementExpanded10x8;
            target.HiredOperatorsCount = isLegacyPreV3
                ? 0
                : Math.Clamp(
                    snap.HiredOperatorsCount,
                    0,
                    EdiblesAndStrainsRules.GetMaxOperatorsForBasement(snap.IsBasementExpanded10x8));
            target.StreetHeat01 = Math.Clamp(snap.StreetHeat01, 0f, 1f);
            target.TimeSpeedMultiplier = snap.TimeSpeedMultiplier > 0f ? Math.Clamp(snap.TimeSpeedMultiplier, 0.5f, 4f) : 1f;

            target.DayCycle ??= new DayCycleState();
            target.DayCycle.DayNumber = Math.Max(1, snap.DayNumber);
            target.DayCycle.TimeOfDay01 = Math.Clamp(snap.TimeOfDay01, 0f, 0.999f);
            target.DayCycle.UnpaidWagesDays = Math.Max(0, snap.UnpaidWagesDays);

            target.PlayerNeeds ??= new PlayerNeedsState();
            target.PlayerNeeds.Energy01 = Math.Clamp(snap.Energy01, 0f, 1f);
            target.PlayerNeeds.Hunger01 = Math.Clamp(snap.Hunger01, 0f, 1f);
            target.PlayerNeeds.Fun01 = Math.Clamp(snap.Fun01, 0f, 1f);
            target.PlayerNeeds.FridgeSnacks ??= new List<ConvenienceSnackKind>();
            target.PlayerNeeds.FridgeSnacks.Clear();
            if (snap.FridgeSnacks != null)
            {
                for (int i = 0; i < snap.FridgeSnacks.Count; i++)
                    target.PlayerNeeds.FridgeSnacks.Add((ConvenienceSnackKind)Math.Clamp(snap.FridgeSnacks[i], 0, 3));
            }

            target.Storage ??= new StorageInventoryState();
            target.Storage.SoilBags = Math.Max(0, snap.SoilBags);
            target.Storage.SeedsBrisaVerde = Math.Max(0, snap.SeedsBrisaVerde);
            target.Storage.SeedsNevoaRoxa = Math.Max(0, snap.SeedsNevoaRoxa);
            target.Storage.SeedsAmbarLoFi = Math.Max(0, snap.SeedsAmbarLoFi);
            target.Storage.FertilizerPacks = Math.Max(0, snap.FertilizerPacks);
            target.Storage.KitchenBases = Math.Max(0, snap.KitchenBases);
            target.Storage.EmptyZipPouches = Math.Max(0, snap.EmptyZipPouches);
            target.Storage.GeneralSoilBags = Math.Clamp(snap.GeneralSoilBags, 0, target.Storage.SoilBags);
            target.Storage.GeneralSeedsBrisaVerde = Math.Clamp(snap.GeneralSeedsBrisaVerde, 0, target.Storage.SeedsBrisaVerde);
            target.Storage.GeneralSeedsNevoaRoxa = Math.Clamp(snap.GeneralSeedsNevoaRoxa, 0, target.Storage.SeedsNevoaRoxa);
            target.Storage.GeneralSeedsAmbarLoFi = Math.Clamp(snap.GeneralSeedsAmbarLoFi, 0, target.Storage.SeedsAmbarLoFi);
            target.Storage.GeneralFertilizerPacks = Math.Clamp(snap.GeneralFertilizerPacks, 0, target.Storage.FertilizerPacks);
            target.Storage.GeneralKitchenBases = Math.Clamp(snap.GeneralKitchenBases, 0, target.Storage.KitchenBases);
            target.Storage.GeneralEmptyZipPouches = Math.Clamp(snap.GeneralEmptyZipPouches, 0, target.Storage.EmptyZipPouches);
            target.Storage.OrganicSoilBags = Math.Max(0, snap.OrganicSoilBags);
            target.Storage.CharcoalRefills = Math.Max(0, snap.CharcoalRefills);
            target.Storage.IncensePacks = Math.Max(0, snap.IncensePacks);
            target.Storage.GeneralOrganicSoilBags = Math.Clamp(snap.GeneralOrganicSoilBags, 0, target.Storage.OrganicSoilBags);
            target.Storage.GeneralCharcoalRefills = Math.Clamp(snap.GeneralCharcoalRefills, 0, target.Storage.CharcoalRefills);
            target.Storage.GeneralIncensePacks = Math.Clamp(snap.GeneralIncensePacks, 0, target.Storage.IncensePacks);
            target.Storage.SelectedPlantStrain = (CannabisStrainId)Math.Clamp(snap.SelectedPlantStrain, 0, 2);
            target.Storage.Shelves.Clear();
            if (snap.Shelves != null)
            {
                for (int i = 0; i < snap.Shelves.Count; i++)
                {
                    SavedShelfDto s = snap.Shelves[i];
                    target.Storage.Shelves.Add(new StorageShelfAssignment
                    {
                        InstanceId = s.InstanceId,
                        Category = (StorageCategory)Math.Clamp(s.Category, 0, 3),
                        CapacityBonusSlots = s.CapacityBonusSlots > 0 ? s.CapacityBonusSlots : StorageShelfAndInventoryRules.SlotsPerStorageShelf,
                    });
                }
            }

            target.Storage.OwnedFurnitureByItemId.Clear();
            if (snap.OwnedFurniture != null)
            {
                for (int i = 0; i < snap.OwnedFurniture.Count; i++)
                {
                    SavedOwnedFurnitureDto ow = snap.OwnedFurniture[i];
                    if (!string.IsNullOrEmpty(ow.ItemId) && ow.Count > 0)
                        target.Storage.OwnedFurnitureByItemId[ow.ItemId] = ow.Count;
                }
            }

            // Migração v1/v2 -> v3: reembolsa operários contratados em $180 cada + 1 esteira reta no inventário
            if (isLegacyPreV3 && snap.HiredOperatorsCount > 0)
            {
                int legacyOperators = Math.Max(0, snap.HiredOperatorsCount);
                target.MoneyDollars += legacyOperators * LegacyOperatorRefundDollars;
                target.Storage.AddOwnedFurniture(BasementItemKind.ConveyorStraight, 1);
                target.HiredOperatorsCount = 0;
            }

            // Onda 5: Upgrades Globais & Reputação
            target.GlobalUpgrades ??= new GlobalUpgradeState();
            target.GlobalUpgrades.ReputationCap = snap.ReputationCap > 0
                ? snap.ReputationCap
                : GlobalUpgradeState.DefaultBasementReputationCap;
            target.GlobalUpgrades.ReputationPoints = Math.Clamp(snap.ReputationPoints, 0, target.GlobalUpgrades.ReputationCap);
            target.GlobalUpgrades.HasUnlockedNgPlus = snap.HasUnlockedNgPlus;
            target.GlobalUpgrades.Levels = new int[GlobalUpgradeState.CategoryCount];
            if (snap.GlobalUpgradeLevels != null)
            {
                int count = Math.Min(GlobalUpgradeState.CategoryCount, snap.GlobalUpgradeLevels.Count);
                for (int i = 0; i < count; i++)
                    target.GlobalUpgrades.Levels[i] = Math.Max(0, snap.GlobalUpgradeLevels[i]);
            }
            target.GlobalUpgrades.ActiveNgPlusPerks ??= new HashSet<string>(StringComparer.Ordinal);
            target.GlobalUpgrades.ActiveNgPlusPerks.Clear();
            if (snap.ActiveNgPlusPerks != null)
            {
                for (int i = 0; i < snap.ActiveNgPlusPerks.Count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(snap.ActiveNgPlusPerks[i]))
                        target.GlobalUpgrades.ActiveNgPlusPerks.Add(snap.ActiveNgPlusPerks[i]);
                }
            }

            // Onda 5: Clientes ★1-★5 & Colecionáveis
            target.ClientLoyalty ??= new ClientLoyaltyState();
            target.ClientLoyalty.EnsureArraysInitialized();
            for (int i = 0; i < ClientLoyaltyState.ClientCount; i++)
            {
                target.ClientLoyalty.ClientStars[i] = (snap.ClientStars != null && i < snap.ClientStars.Count)
                    ? Math.Clamp(snap.ClientStars[i], ClientLoyaltyState.MinStars, ClientLoyaltyState.MaxStars)
                    : ClientLoyaltyState.MinStars;
                target.ClientLoyalty.ClientDeliveries[i] = (snap.ClientDeliveries != null && i < snap.ClientDeliveries.Count)
                    ? Math.Max(0, snap.ClientDeliveries[i])
                    : 0;
            }
            target.ClientLoyalty.UnlockedCollectibles.Clear();
            if (snap.UnlockedCollectibles != null)
            {
                for (int i = 0; i < snap.UnlockedCollectibles.Count; i++)
                    target.ClientLoyalty.UnlockedCollectibles.Add((CollectibleId)Math.Clamp(snap.UnlockedCollectibles[i], 0, (int)CollectibleId.NeighborhoodLegendPlaque));
            }

            // Onda 5: Boleto Semanal & Cheiro 3 dias
            target.WeeklyBills ??= new WeeklyBillState();
            target.WeeklyBills.AccruedPowerDollars = Math.Max(0, snap.AccruedPowerDollars);
            target.WeeklyBills.AccruedCondoFinesDollars = Math.Max(0, snap.AccruedCondoFinesDollars);
            target.WeeklyBills.CurrentBillDueDollars = Math.Max(0, snap.CurrentBillDueDollars);
            target.WeeklyBills.DaysSinceLastBill = Math.Max(0, snap.DaysSinceLastBill);
            target.WeeklyBills.OverdueDays = Math.Max(0, snap.OverdueDays);
            target.WeeklyBills.IsDueWarningActive = snap.IsDueWarningActive;
            target.WeeklyBills.IsPowerCutByUnpaidBill = snap.IsPowerCutByUnpaidBill;
            target.WeeklyBills.SmellOver50ConsecutiveDays = Math.Max(0, snap.SmellOver50ConsecutiveDays);
            target.WeeklyBills.SmellTutorialShown = snap.SmellTutorialShown;
            target.WeeklyBills.LowWattsWarningShown = snap.LowWattsWarningShown;

            // Onda 5: Automação Tier 1 (Gotejadores acoplados & Cargas de filtro)
            target.Automation ??= new AutomationState();
            target.Automation.DripperPotInstanceIds.Clear();
            if (snap.DripperPotInstanceIds != null)
            {
                for (int i = 0; i < snap.DripperPotInstanceIds.Count; i++)
                {
                    if (snap.DripperPotInstanceIds[i] > 0)
                        target.Automation.DripperPotInstanceIds.Add(snap.DripperPotInstanceIds[i]);
                }
            }
            target.Automation.FilterRefillChargesByInstanceId.Clear();
            if (snap.FilterRefillCharges != null)
            {
                for (int i = 0; i < snap.FilterRefillCharges.Count; i++)
                {
                    SavedFilterChargeDto fc = snap.FilterRefillCharges[i];
                    if (fc != null && fc.InstanceId > 0)
                        target.Automation.FilterRefillChargesByInstanceId[fc.InstanceId] = Math.Max(0, fc.Charges);
                }
            }
            target.Automation.TransitItems.Clear();

            target.UnlockedStrains.Clear();
            if (snap.UnlockedStrains != null && snap.UnlockedStrains.Count > 0)
            {
                for (int i = 0; i < snap.UnlockedStrains.Count; i++)
                    target.UnlockedStrains.Add((CannabisStrainId)Math.Clamp(snap.UnlockedStrains[i], 0, 2));
            }
            if (target.UnlockedStrains.Count == 0)
                target.UnlockedStrains.Add(CannabisStrainId.BrisaVerde);

            target.UnlockedTalents.Clear();
            if (snap.UnlockedTalents != null)
            {
                for (int i = 0; i < snap.UnlockedTalents.Count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(snap.UnlockedTalents[i]))
                        target.UnlockedTalents.Add(snap.UnlockedTalents[i]);
                }
            }

            target.PlacedItems.Clear();
            if (snap.PlacedItems != null)
            {
                for (int i = 0; i < snap.PlacedItems.Count; i++)
                {
                    SavedFurnitureDto f = snap.PlacedItems[i];
                    target.PlacedItems.Add(new PlacedFurnitureItem
                    {
                        InstanceId = f.InstanceId,
                        ItemId = f.ItemId,
                        Origin = new GridCoord(f.OriginX, f.OriginZ),
                        BaseWidth = Math.Max(1, f.BaseWidth),
                        BaseDepth = Math.Max(1, f.BaseDepth),
                        QuarterTurnsClockwise = ((f.QuarterTurns % 4) + 4) % 4,
                        Layer = (GridLayer)Math.Clamp(f.Layer, 0, 3),
                        RequiresFrontInteractionCell = f.RequiresFront,
                    });
                }
            }

            target.Pots.Clear();
            if (snap.Pots != null)
            {
                for (int i = 0; i < snap.Pots.Count; i++)
                {
                    SavedPotDto p = snap.Pots[i];
                    target.Pots.Add(new PotStationState
                    {
                        InstanceId = p.InstanceId,
                        GrowthProgress01 = Math.Clamp(p.GrowthProgress01, 0f, 1f),
                        PlantMiniGameScore01 = Math.Clamp(p.PlantScore01, 0f, 1f),
                        FirstWaterScore01 = Math.Clamp(p.FirstWaterScore01, 0f, 1f),
                        WaterMiniGameScore01 = Math.Clamp(p.WaterScore01, 0f, 1f),
                        WateringsCompletedCount = Math.Max(0, p.WateringsCompleted),
                        Phase = (PotPhase)Math.Clamp(p.Phase, 0, 4),
                        PlantedStrain = (CannabisStrainId)Math.Clamp(p.Strain, 0, 2),
                        UsedOrganicSoil = p.UsedOrganicSoil,
                        UsedFertilizer = p.UsedFertilizer,
                        IsWindowEmergency = p.IsWindowEmergency,
                    });
                }
            }

            target.Batches.Clear();
            if (snap.Batches != null)
            {
                for (int i = 0; i < snap.Batches.Count; i++)
                {
                    SavedBatchDto b = snap.Batches[i];
                    // Migração v1/v2 -> v3: desloca CraftGrade em +1 para acomodar CraftGrade.E = 0
                    int migratedCeiling = isLegacyPreV3 ? b.AllowedCeiling + 1 : b.AllowedCeiling;
                    int migratedGrade = isLegacyPreV3 ? b.Grade + 1 : b.Grade;

                    target.Batches.Add(new ProductBatch
                    {
                        BatchId = b.BatchId,
                        QualityScore = Math.Clamp(b.QualityScore, 0f, GrimoirePrestigeRules.AbsoluteMaxScore),
                        AllowedCeiling = (CraftGrade)Math.Clamp(migratedCeiling, 0, (int)CraftGrade.SPlus),
                        Grade = (CraftGrade)Math.Clamp(migratedGrade, 0, (int)CraftGrade.SPlus),
                        Stage = (BatchStage)Math.Clamp(b.Stage, 0, 3),
                        Strain = (CannabisStrainId)Math.Clamp(b.Strain, 0, 2),
                        Kind = (ProductKind)Math.Clamp(b.Kind, 0, 1),
                        StoredInGeneralShelf = b.StoredInGeneralShelf,
                    });
                }
            }

            return true;
        }
    }
}
