using System;
using System.Collections.Generic;

namespace JogoIncremental.Core
{
    public enum StorageCategory : byte
    {
        PrimaryInputs = 0,     // Terra, sementes (3 cepas), fertilizante, base de cozinha, saquinhos
        IntermediateStock = 1, // Brotos colhidos, curados, infusionados (em processo)
        ReadyToSell = 2,       // Pacotes ziplock embalados + brownies/comestíveis prontos
        General = 3,           // Estante Geral (overflow de qualquer categoria, prioridade de consumo)
    }

    public enum PrimaryInputKind : byte
    {
        SoilBag = 0,
        SeedBrisaVerde = 1,
        SeedNevoaRoxa = 2,
        SeedAmbarLoFi = 3,
        Fertilizer = 4,
        KitchenBase = 5,
        EmptyZipPouch = 6,
        OrganicSoilBag = 7,
        CharcoalRefill = 8,
        IncensePack = 9,
    }

    public readonly struct PrimaryInputSpec
    {
        public readonly PrimaryInputKind Kind;
        public readonly string Key;
        public readonly string NameKey;
        public readonly int UnitCostDollars;
        public readonly int PackQuantity;

        public PrimaryInputSpec(PrimaryInputKind kind, string key, int unitCostDollars, int packQuantity = 1)
        {
            Kind = kind;
            Key = key;
            NameKey = "input." + key + ".name";
            UnitCostDollars = unitCostDollars;
            PackQuantity = packQuantity;
        }
    }

    public sealed class StorageShelfAssignment
    {
        public int InstanceId { get; set; }
        public StorageCategory Category { get; set; } = StorageCategory.PrimaryInputs;
        public int CapacityBonusSlots { get; set; } = StorageShelfAndInventoryRules.SlotsPerStorageShelf;
    }

    public enum OperatorBlockReason : byte
    {
        None = 0,
        ShelfFullIntermediate = 1,
        ShelfFullReady = 2,
        MissingPrimaryInputs = 3,
        MissingUvLamp = 4,
        BreakerTripped = 5,
        UnpaidWagesSlowed = 6,
        CultivationPausedByLandlord = 7,
        NoWorkPending = 8,
    }

    /// <summary>
    /// Estado de estoque das 4 categorias (Insumos Primários / Em Processo / Prontos para Venda / Estante Geral) + atribuições das estantes.
    /// </summary>
    public sealed class StorageInventoryState
    {
        public int SoilBags { get; set; } = 4;
        public int SeedsBrisaVerde { get; set; } = 4;
        public int SeedsNevoaRoxa { get; set; } = 1;
        public int SeedsAmbarLoFi { get; set; } = 0;
        public int FertilizerPacks { get; set; } = 1;
        public int KitchenBases { get; set; } = 1;
        public int EmptyZipPouches { get; set; } = 6;
        public int OrganicSoilBags { get; set; } = 0;
        public int CharcoalRefills { get; set; } = 0;
        public int IncensePacks { get; set; } = 0;

        // Parcela dos insumos primários armazenada na Estante Geral (mantendo os totais acima como Total = Dedicado + Geral).
        public int GeneralSoilBags { get; set; }
        public int GeneralSeedsBrisaVerde { get; set; }
        public int GeneralSeedsNevoaRoxa { get; set; }
        public int GeneralSeedsAmbarLoFi { get; set; }
        public int GeneralFertilizerPacks { get; set; }
        public int GeneralKitchenBases { get; set; }
        public int GeneralEmptyZipPouches { get; set; }
        public int GeneralOrganicSoilBags { get; set; }
        public int GeneralCharcoalRefills { get; set; }
        public int GeneralIncensePacks { get; set; }

        public CannabisStrainId SelectedPlantStrain { get; set; } = CannabisStrainId.BrisaVerde;
        public List<StorageShelfAssignment> Shelves { get; set; } = new List<StorageShelfAssignment>();
        public Dictionary<string, int> OwnedFurnitureByItemId { get; set; } = new Dictionary<string, int>(StringComparer.Ordinal);

        public int GetOwnedFurnitureCount(BasementItemKind kind)
        {
            string itemId = BasementCatalog.GetSpec(kind).ItemId;
            return OwnedFurnitureByItemId.TryGetValue(itemId, out int c) ? Math.Max(0, c) : 0;
        }

        public void AddOwnedFurniture(BasementItemKind kind, int delta)
        {
            string itemId = BasementCatalog.GetSpec(kind).ItemId;
            int next = Math.Max(0, GetOwnedFurnitureCount(kind) + delta);
            OwnedFurnitureByItemId[itemId] = next;
        }

        public int GetPrimaryCount(PrimaryInputKind kind)
        {
            return kind switch
            {
                PrimaryInputKind.SoilBag => SoilBags,
                PrimaryInputKind.SeedBrisaVerde => SeedsBrisaVerde,
                PrimaryInputKind.SeedNevoaRoxa => SeedsNevoaRoxa,
                PrimaryInputKind.SeedAmbarLoFi => SeedsAmbarLoFi,
                PrimaryInputKind.Fertilizer => FertilizerPacks,
                PrimaryInputKind.KitchenBase => KitchenBases,
                PrimaryInputKind.EmptyZipPouch => EmptyZipPouches,
                PrimaryInputKind.OrganicSoilBag => OrganicSoilBags,
                PrimaryInputKind.CharcoalRefill => CharcoalRefills,
                PrimaryInputKind.IncensePack => IncensePacks,
                _ => 0,
            };
        }

        public void SetPrimaryCount(PrimaryInputKind kind, int value)
        {
            int clamped = Math.Max(0, value);
            switch (kind)
            {
                case PrimaryInputKind.SoilBag: SoilBags = clamped; break;
                case PrimaryInputKind.SeedBrisaVerde: SeedsBrisaVerde = clamped; break;
                case PrimaryInputKind.SeedNevoaRoxa: SeedsNevoaRoxa = clamped; break;
                case PrimaryInputKind.SeedAmbarLoFi: SeedsAmbarLoFi = clamped; break;
                case PrimaryInputKind.Fertilizer: FertilizerPacks = clamped; break;
                case PrimaryInputKind.KitchenBase: KitchenBases = clamped; break;
                case PrimaryInputKind.EmptyZipPouch: EmptyZipPouches = clamped; break;
                case PrimaryInputKind.OrganicSoilBag: OrganicSoilBags = clamped; break;
                case PrimaryInputKind.CharcoalRefill: CharcoalRefills = clamped; break;
                case PrimaryInputKind.IncensePack: IncensePacks = clamped; break;
            }

            if (GetGeneralPrimaryCount(kind) > clamped)
                SetGeneralPrimaryCount(kind, clamped);
        }

        public int GetGeneralPrimaryCount(PrimaryInputKind kind)
        {
            int total = Math.Max(0, GetPrimaryCount(kind));
            int raw = kind switch
            {
                PrimaryInputKind.SoilBag => GeneralSoilBags,
                PrimaryInputKind.SeedBrisaVerde => GeneralSeedsBrisaVerde,
                PrimaryInputKind.SeedNevoaRoxa => GeneralSeedsNevoaRoxa,
                PrimaryInputKind.SeedAmbarLoFi => GeneralSeedsAmbarLoFi,
                PrimaryInputKind.Fertilizer => GeneralFertilizerPacks,
                PrimaryInputKind.KitchenBase => GeneralKitchenBases,
                PrimaryInputKind.EmptyZipPouch => GeneralEmptyZipPouches,
                PrimaryInputKind.OrganicSoilBag => GeneralOrganicSoilBags,
                PrimaryInputKind.CharcoalRefill => GeneralCharcoalRefills,
                PrimaryInputKind.IncensePack => GeneralIncensePacks,
                _ => 0,
            };
            return Math.Clamp(raw, 0, total);
        }

        public void SetGeneralPrimaryCount(PrimaryInputKind kind, int value)
        {
            int clamped = Math.Clamp(value, 0, Math.Max(0, GetPrimaryCount(kind)));
            switch (kind)
            {
                case PrimaryInputKind.SoilBag: GeneralSoilBags = clamped; break;
                case PrimaryInputKind.SeedBrisaVerde: GeneralSeedsBrisaVerde = clamped; break;
                case PrimaryInputKind.SeedNevoaRoxa: GeneralSeedsNevoaRoxa = clamped; break;
                case PrimaryInputKind.SeedAmbarLoFi: GeneralSeedsAmbarLoFi = clamped; break;
                case PrimaryInputKind.Fertilizer: GeneralFertilizerPacks = clamped; break;
                case PrimaryInputKind.KitchenBase: GeneralKitchenBases = clamped; break;
                case PrimaryInputKind.EmptyZipPouch: GeneralEmptyZipPouches = clamped; break;
                case PrimaryInputKind.OrganicSoilBag: GeneralOrganicSoilBags = clamped; break;
                case PrimaryInputKind.CharcoalRefill: GeneralCharcoalRefills = clamped; break;
                case PrimaryInputKind.IncensePack: GeneralIncensePacks = clamped; break;
            }
        }

        public int TotalPrimaryInputsCount =>
            SoilBags + SeedsBrisaVerde + SeedsNevoaRoxa + SeedsAmbarLoFi + FertilizerPacks + KitchenBases + EmptyZipPouches
            + OrganicSoilBags + CharcoalRefills + IncensePacks;

        public int TotalGeneralPrimaryInputsCount =>
            GetGeneralPrimaryCount(PrimaryInputKind.SoilBag)
            + GetGeneralPrimaryCount(PrimaryInputKind.SeedBrisaVerde)
            + GetGeneralPrimaryCount(PrimaryInputKind.SeedNevoaRoxa)
            + GetGeneralPrimaryCount(PrimaryInputKind.SeedAmbarLoFi)
            + GetGeneralPrimaryCount(PrimaryInputKind.Fertilizer)
            + GetGeneralPrimaryCount(PrimaryInputKind.KitchenBase)
            + GetGeneralPrimaryCount(PrimaryInputKind.EmptyZipPouch)
            + GetGeneralPrimaryCount(PrimaryInputKind.OrganicSoilBag)
            + GetGeneralPrimaryCount(PrimaryInputKind.CharcoalRefill)
            + GetGeneralPrimaryCount(PrimaryInputKind.IncensePack);
    }

    /// <summary>
    /// Regras puras das Estantes Categorizáveis, capacidades (atual / máxima), compra de insumos
    /// e diagnóstico determinístico para o Chat com o Operador ("Por que o turno está travado?").
    /// </summary>
    public static class StorageShelfAndInventoryRules
    {
        public const int BasePrimarySlots = 20;
        public const int BaseIntermediateSlots = 9;
        public const int BaseReadySlots = 8;
        public const int SlotsPerStorageShelf = 12;
        public const float IncenseSmellReliefAmount = 25f;
        public const float IncenseReliefDurationSeconds = 60f;

        private static readonly PrimaryInputSpec[] Specs =
        {
            new PrimaryInputSpec(PrimaryInputKind.SoilBag, "soil_bag", unitCostDollars: 10, packQuantity: 3),
            new PrimaryInputSpec(PrimaryInputKind.SeedBrisaVerde, "seed_brisa", unitCostDollars: 16, packQuantity: 2),
            new PrimaryInputSpec(PrimaryInputKind.SeedNevoaRoxa, "seed_nevoa", unitCostDollars: 32, packQuantity: 2),
            new PrimaryInputSpec(PrimaryInputKind.SeedAmbarLoFi, "seed_ambar", unitCostDollars: 56, packQuantity: 2),
            new PrimaryInputSpec(PrimaryInputKind.Fertilizer, "fertilizer", unitCostDollars: 24, packQuantity: 2),
            new PrimaryInputSpec(PrimaryInputKind.KitchenBase, "kitchen_base", unitCostDollars: 22, packQuantity: 2),
            new PrimaryInputSpec(PrimaryInputKind.EmptyZipPouch, "zip_pouch", unitCostDollars: 12, packQuantity: 6),
            new PrimaryInputSpec(PrimaryInputKind.OrganicSoilBag, "organic_soil", unitCostDollars: 24, packQuantity: 3),
            new PrimaryInputSpec(PrimaryInputKind.CharcoalRefill, "charcoal_refill", unitCostDollars: 18, packQuantity: 3),
            new PrimaryInputSpec(PrimaryInputKind.IncensePack, "incense_pack", unitCostDollars: 14, packQuantity: 3),
        };

        public static IReadOnlyList<PrimaryInputSpec> AllPrimaryInputs => Specs;

        public static PrimaryInputSpec GetInputSpec(PrimaryInputKind kind)
        {
            int idx = (int)kind;
            return idx >= 0 && idx < Specs.Length ? Specs[idx] : Specs[0];
        }

        public static PrimaryInputKind SeedInputForStrain(CannabisStrainId strain)
        {
            return strain switch
            {
                CannabisStrainId.NevoaRoxa => PrimaryInputKind.SeedNevoaRoxa,
                CannabisStrainId.AmbarLoFi => PrimaryInputKind.SeedAmbarLoFi,
                _ => PrimaryInputKind.SeedBrisaVerde,
            };
        }

        public static string GetCategoryNameKey(StorageCategory category)
        {
            return category switch
            {
                StorageCategory.PrimaryInputs => "storage.cat.primary",
                StorageCategory.IntermediateStock => "storage.cat.intermediate",
                StorageCategory.General => "storage.cat.general",
                _ => "storage.cat.ready",
            };
        }

        public static void RegisterOrAssignShelf(StorageInventoryState storage, int instanceId, StorageCategory category)
        {
            if (storage == null || instanceId <= 0)
                return;

            for (int i = 0; i < storage.Shelves.Count; i++)
            {
                if (storage.Shelves[i].InstanceId == instanceId)
                {
                    storage.Shelves[i].Category = category;
                    return;
                }
            }

            storage.Shelves.Add(new StorageShelfAssignment
            {
                InstanceId = instanceId,
                Category = category,
                CapacityBonusSlots = SlotsPerStorageShelf,
            });
        }

        public static void RemoveShelf(StorageInventoryState storage, int instanceId) =>
            RemoveShelf(storage, instanceId, null);

        public static void RemoveShelf(StorageInventoryState storage, int instanceId, IList<ProductBatch> batches)
        {
            if (storage == null)
                return;
            for (int i = storage.Shelves.Count - 1; i >= 0; i--)
            {
                if (storage.Shelves[i].InstanceId == instanceId)
                    storage.Shelves.RemoveAt(i);
            }

            RebalanceStorageOverflow(storage, batches);
        }

        public static StorageCategory CycleShelfCategory(StorageInventoryState storage, int instanceId) =>
            CycleShelfCategory(storage, instanceId, null);

        public static StorageCategory CycleShelfCategory(StorageInventoryState storage, int instanceId, IList<ProductBatch> batches)
        {
            if (storage == null)
                return StorageCategory.PrimaryInputs;

            for (int i = 0; i < storage.Shelves.Count; i++)
            {
                if (storage.Shelves[i].InstanceId == instanceId)
                {
                    StorageCategory next = (StorageCategory)(((int)storage.Shelves[i].Category + 1) % 4);
                    storage.Shelves[i].Category = next;
                    RebalanceStorageOverflow(storage, batches);
                    return next;
                }
            }

            RegisterOrAssignShelf(storage, instanceId, StorageCategory.IntermediateStock);
            RebalanceStorageOverflow(storage, batches);
            return StorageCategory.IntermediateStock;
        }

        public static void SetShelfCategory(
            StorageInventoryState storage,
            int instanceId,
            StorageCategory category,
            IList<ProductBatch> batches = null)
        {
            if (storage == null || instanceId <= 0)
                return;

            RegisterOrAssignShelf(storage, instanceId, category);
            RebalanceStorageOverflow(storage, batches);
        }

        public static StorageCategory GetShelfCategory(StorageInventoryState storage, int instanceId)
        {
            if (storage != null)
            {
                for (int i = 0; i < storage.Shelves.Count; i++)
                {
                    if (storage.Shelves[i].InstanceId == instanceId)
                        return storage.Shelves[i].Category;
                }
            }
            return StorageCategory.PrimaryInputs;
        }

        public static int GetDedicatedCategoryCapacity(StorageInventoryState storage, StorageCategory category)
        {
            if (category == StorageCategory.General)
                return 0;

            int cap = category switch
            {
                StorageCategory.PrimaryInputs => BasePrimarySlots,
                StorageCategory.IntermediateStock => BaseIntermediateSlots,
                _ => BaseReadySlots,
            };

            if (storage != null)
            {
                for (int i = 0; i < storage.Shelves.Count; i++)
                {
                    if (storage.Shelves[i].Category == category)
                        cap += Math.Max(1, storage.Shelves[i].CapacityBonusSlots);
                }
            }

            return cap;
        }

        public static int GetGeneralShelfCapacity(StorageInventoryState storage)
        {
            if (storage == null)
                return 0;

            int cap = 0;
            for (int i = 0; i < storage.Shelves.Count; i++)
            {
                if (storage.Shelves[i].Category == StorageCategory.General)
                    cap += Math.Max(1, storage.Shelves[i].CapacityBonusSlots);
            }
            return cap;
        }

        public static int GetDedicatedCategoryUsedCount(
            StorageInventoryState storage,
            IReadOnlyList<ProductBatch> batches,
            StorageCategory category)
        {
            return GetDedicatedCategoryUsedCountInternal(storage, batches, category, excludeBatchId: 0);
        }

        static int GetDedicatedCategoryUsedCountInternal(
            StorageInventoryState storage,
            IReadOnlyList<ProductBatch> batches,
            StorageCategory category,
            int excludeBatchId)
        {
            if (category == StorageCategory.General)
                return 0;

            if (category == StorageCategory.PrimaryInputs)
            {
                return storage != null
                    ? Math.Max(0, storage.TotalPrimaryInputsCount - storage.TotalGeneralPrimaryInputsCount)
                    : 0;
            }

            if (batches == null)
                return 0;

            int count = 0;
            for (int i = 0; i < batches.Count; i++)
            {
                ProductBatch b = batches[i];
                if (excludeBatchId > 0 && b.BatchId == excludeBatchId)
                    continue;
                if (b.StoredInGeneralShelf)
                    continue;

                bool isReady = b.Stage == BatchStage.Packaged;
                if (category == StorageCategory.ReadyToSell && isReady)
                    count++;
                else if (category == StorageCategory.IntermediateStock && !isReady)
                    count++;
            }

            return count;
        }

        public static int GetGeneralShelfUsedCount(
            StorageInventoryState storage,
            IReadOnlyList<ProductBatch> batches)
        {
            return GetGeneralShelfUsedCountInternal(storage, batches, excludeBatchId: 0);
        }

        static int GetGeneralShelfUsedCountInternal(
            StorageInventoryState storage,
            IReadOnlyList<ProductBatch> batches,
            int excludeBatchId)
        {
            int count = storage != null ? storage.TotalGeneralPrimaryInputsCount : 0;
            if (batches != null)
            {
                for (int i = 0; i < batches.Count; i++)
                {
                    ProductBatch b = batches[i];
                    if (excludeBatchId > 0 && b.BatchId == excludeBatchId)
                        continue;
                    if (b.StoredInGeneralShelf)
                        count++;
                }
            }
            return count;
        }

        public static int GetCategoryCapacity(StorageInventoryState storage, StorageCategory category)
        {
            return category == StorageCategory.General
                ? GetGeneralShelfCapacity(storage)
                : GetDedicatedCategoryCapacity(storage, category);
        }

        public static int GetCategoryUsedCount(
            StorageInventoryState storage,
            IReadOnlyList<ProductBatch> batches,
            StorageCategory category)
        {
            return category == StorageCategory.General
                ? GetGeneralShelfUsedCount(storage, batches)
                : GetDedicatedCategoryUsedCount(storage, batches, category);
        }

        public static bool HasRoomInCategory(
            StorageInventoryState storage,
            IReadOnlyList<ProductBatch> batches,
            StorageCategory category,
            int incomingCount = 1)
        {
            int needed = Math.Max(1, incomingCount);
            int generalCap = GetGeneralShelfCapacity(storage);
            int generalUsed = GetGeneralShelfUsedCount(storage, batches);
            int generalFree = Math.Max(0, generalCap - generalUsed);

            if (category == StorageCategory.General)
                return generalFree >= needed;

            int dedicatedCap = GetDedicatedCategoryCapacity(storage, category);
            int dedicatedUsed = GetDedicatedCategoryUsedCount(storage, batches, category);
            int dedicatedFree = Math.Max(0, dedicatedCap - dedicatedUsed);
            return dedicatedFree + generalFree >= needed;
        }

        public static bool HasRoomForStageTransition(
            StorageInventoryState storage,
            IReadOnlyList<ProductBatch> batches,
            ProductBatch sourceBatch,
            BatchStage nextStage)
        {
            StorageCategory targetCategory = nextStage == BatchStage.Packaged
                ? StorageCategory.ReadyToSell
                : StorageCategory.IntermediateStock;

            int excludeId = sourceBatch.BatchId > 0 ? sourceBatch.BatchId : 0;
            int dedicatedCap = GetDedicatedCategoryCapacity(storage, targetCategory);
            int dedicatedUsed = GetDedicatedCategoryUsedCountInternal(storage, batches, targetCategory, excludeId);
            int dedicatedFree = Math.Max(0, dedicatedCap - dedicatedUsed);

            int generalCap = GetGeneralShelfCapacity(storage);
            int generalUsed = GetGeneralShelfUsedCountInternal(storage, batches, excludeId);
            int generalFree = Math.Max(0, generalCap - generalUsed);

            return dedicatedFree + generalFree >= 1;
        }

        public static bool HasRoomForEdiblesCraft(
            StorageInventoryState storage,
            IReadOnlyList<ProductBatch> batches,
            in ProductBatch budA,
            in ProductBatch budB)
        {
            int dedicatedReadyFree = Math.Max(
                0,
                GetDedicatedCategoryCapacity(storage, StorageCategory.ReadyToSell)
                - GetDedicatedCategoryUsedCount(storage, batches, StorageCategory.ReadyToSell));

            int generalCap = GetGeneralShelfCapacity(storage);
            int generalUsed = GetGeneralShelfUsedCount(storage, batches);

            if (budA.StoredInGeneralShelf)
                generalUsed = Math.Max(0, generalUsed - 1);
            if (budB.StoredInGeneralShelf && budB.BatchId != budA.BatchId)
                generalUsed = Math.Max(0, generalUsed - 1);
            if (storage != null && storage.GeneralKitchenBases > 0)
                generalUsed = Math.Max(0, generalUsed - 1);

            int generalFree = Math.Max(0, generalCap - generalUsed);
            return dedicatedReadyFree + generalFree >= 1;
        }

        public static bool TryBuyFurnitureToInventory(
            StorageInventoryState storage,
            BasementItemKind kind,
            bool isBasementExpanded10x8,
            ref int moneyDollars,
            out string refusalReasonKey)
        {
            return TryBuyFurnitureToInventory(
                storage,
                kind,
                isBasementExpanded10x8,
                currentReputation: int.MaxValue,
                ref moneyDollars,
                out refusalReasonKey);
        }

        public static bool TryBuyFurnitureToInventory(
            StorageInventoryState storage,
            BasementItemKind kind,
            bool isBasementExpanded10x8,
            int currentReputation,
            ref int moneyDollars,
            out string refusalReasonKey)
        {
            refusalReasonKey = string.Empty;
            if (storage == null)
                return false;

            if (kind == BasementItemKind.EdiblesKitchen && !isBasementExpanded10x8)
            {
                refusalReasonKey = "expansion.locked_hint";
                return false;
            }

            BasementItemSpec spec = BasementCatalog.GetSpec(kind);
            if (currentReputation < spec.MinReputationRequired)
            {
                refusalReasonKey = "upgrade.err.need_reputation";
                return false;
            }

            if (moneyDollars < spec.CostDollars)
            {
                refusalReasonKey = "ui.not_enough_money";
                return false;
            }

            moneyDollars -= spec.CostDollars;
            storage.AddOwnedFurniture(kind, 1);
            return true;
        }

        public static bool TryConsumeOwnedFurnitureForBuild(
            StorageInventoryState storage,
            BasementItemKind kind,
            out string refusalReasonKey)
        {
            refusalReasonKey = string.Empty;
            if (storage == null || storage.GetOwnedFurnitureCount(kind) <= 0)
            {
                refusalReasonKey = "build.err.none_in_inventory";
                return false;
            }

            storage.AddOwnedFurniture(kind, -1);
            return true;
        }

        public static bool TryAddPrimaryInputWithOverflow(
            StorageInventoryState storage,
            IReadOnlyList<ProductBatch> batches,
            PrimaryInputKind kind,
            int quantity,
            out int storedDedicated,
            out int storedGeneral)
        {
            storedDedicated = 0;
            storedGeneral = 0;
            if (storage == null || quantity <= 0)
                return false;

            if (!HasRoomInCategory(storage, batches, StorageCategory.PrimaryInputs, quantity))
                return false;

            int dedicatedCap = GetDedicatedCategoryCapacity(storage, StorageCategory.PrimaryInputs);
            int dedicatedUsed = GetDedicatedCategoryUsedCount(storage, batches, StorageCategory.PrimaryInputs);
            int dedicatedFree = Math.Max(0, dedicatedCap - dedicatedUsed);

            storedDedicated = Math.Min(quantity, dedicatedFree);
            storedGeneral = quantity - storedDedicated;

            storage.SetPrimaryCount(kind, storage.GetPrimaryCount(kind) + quantity);
            if (storedGeneral > 0)
                storage.SetGeneralPrimaryCount(kind, storage.GetGeneralPrimaryCount(kind) + storedGeneral);

            return true;
        }

        public static bool TryBuyPrimaryInputPack(
            StorageInventoryState storage,
            PrimaryInputKind kind,
            ref int moneyDollars,
            out string refusalReasonKey)
        {
            return TryBuyPrimaryInputPack(storage, kind, ref moneyDollars, out refusalReasonKey, batches: null);
        }

        public static bool TryBuyPrimaryInputPack(
            StorageInventoryState storage,
            PrimaryInputKind kind,
            ref int moneyDollars,
            out string refusalReasonKey,
            IReadOnlyList<ProductBatch> batches)
        {
            refusalReasonKey = string.Empty;
            if (storage == null)
            {
                refusalReasonKey = "storage.err.full_primary";
                return false;
            }

            PrimaryInputSpec spec = GetInputSpec(kind);
            if (moneyDollars < spec.UnitCostDollars)
            {
                refusalReasonKey = "ui.err.no_money";
                return false;
            }

            if (!TryAddPrimaryInputWithOverflow(storage, batches, kind, spec.PackQuantity, out _, out _))
            {
                refusalReasonKey = "storage.err.full_primary";
                return false;
            }

            moneyDollars -= spec.UnitCostDollars;
            return true;
        }

        public static bool AssignBatchSlotWithOverflow(
            StorageInventoryState storage,
            IReadOnlyList<ProductBatch> batches,
            ref ProductBatch batch,
            int replacingBatchId = 0)
        {
            if (storage == null)
            {
                batch.StoredInGeneralShelf = false;
                return true;
            }

            StorageCategory targetCategory = batch.Stage == BatchStage.Packaged
                ? StorageCategory.ReadyToSell
                : StorageCategory.IntermediateStock;

            int excludeId = replacingBatchId > 0 ? replacingBatchId : 0;
            int dedicatedCap = GetDedicatedCategoryCapacity(storage, targetCategory);
            int dedicatedUsed = GetDedicatedCategoryUsedCountInternal(storage, batches, targetCategory, excludeId);
            int dedicatedFree = Math.Max(0, dedicatedCap - dedicatedUsed);

            if (dedicatedFree > 0)
            {
                batch.StoredInGeneralShelf = false;
                return true;
            }

            int generalCap = GetGeneralShelfCapacity(storage);
            int generalUsed = GetGeneralShelfUsedCountInternal(storage, batches, excludeId);
            int generalFree = Math.Max(0, generalCap - generalUsed);

            if (generalFree > 0)
            {
                batch.StoredInGeneralShelf = true;
                return true;
            }

            return false;
        }

        public static bool TryStoreBatchWithOverflow(
            StorageInventoryState storage,
            IList<ProductBatch> batches,
            ProductBatch batch)
        {
            if (storage == null || batches == null)
                return false;

            IReadOnlyList<ProductBatch> ro = batches as IReadOnlyList<ProductBatch> ?? new List<ProductBatch>(batches);
            if (!AssignBatchSlotWithOverflow(storage, ro, ref batch, replacingBatchId: 0))
                return false;

            batches.Add(batch);
            return true;
        }

        public static void RebalanceStorageOverflow(StorageInventoryState storage, IList<ProductBatch> batches)
        {
            if (storage == null)
                return;

            // Garante consistência Total >= General antes de rebalancear.
            for (int i = 0; i < Specs.Length; i++)
            {
                PrimaryInputKind kind = Specs[i].Kind;
                int total = storage.GetPrimaryCount(kind);
                int gen = storage.GetGeneralPrimaryCount(kind);
                if (gen > total)
                    storage.SetGeneralPrimaryCount(kind, total);
            }

            // 1) Traz insumos primários da Estante Geral de volta para slots dedicados livres.
            int dedicatedPrimaryCap = GetDedicatedCategoryCapacity(storage, StorageCategory.PrimaryInputs);
            int dedicatedPrimaryUsed = Math.Max(0, storage.TotalPrimaryInputsCount - storage.TotalGeneralPrimaryInputsCount);
            int dedicatedPrimaryFree = Math.Max(0, dedicatedPrimaryCap - dedicatedPrimaryUsed);

            if (dedicatedPrimaryFree > 0 && storage.TotalGeneralPrimaryInputsCount > 0)
            {
                for (int i = 0; i < Specs.Length && dedicatedPrimaryFree > 0; i++)
                {
                    PrimaryInputKind kind = Specs[i].Kind;
                    int genCount = storage.GetGeneralPrimaryCount(kind);
                    if (genCount <= 0)
                        continue;

                    int move = Math.Min(genCount, dedicatedPrimaryFree);
                    storage.SetGeneralPrimaryCount(kind, genCount - move);
                    dedicatedPrimaryFree -= move;
                }
            }

            // 2) Traz lotes armazenados na Estante Geral de volta para slots dedicados livres.
            if (batches == null || batches.Count == 0)
                return;

            int dedicatedIntermUsed = 0;
            int dedicatedReadyUsed = 0;
            for (int i = 0; i < batches.Count; i++)
            {
                ProductBatch b = batches[i];
                if (b.StoredInGeneralShelf)
                    continue;
                if (b.Stage == BatchStage.Packaged)
                    dedicatedReadyUsed++;
                else
                    dedicatedIntermUsed++;
            }

            int dedicatedIntermFree = Math.Max(0, GetDedicatedCategoryCapacity(storage, StorageCategory.IntermediateStock) - dedicatedIntermUsed);
            int dedicatedReadyFree = Math.Max(0, GetDedicatedCategoryCapacity(storage, StorageCategory.ReadyToSell) - dedicatedReadyUsed);

            for (int i = 0; i < batches.Count; i++)
            {
                ProductBatch b = batches[i];
                if (!b.StoredInGeneralShelf)
                    continue;

                if (b.Stage == BatchStage.Packaged)
                {
                    if (dedicatedReadyFree > 0)
                    {
                        b.StoredInGeneralShelf = false;
                        batches[i] = b;
                        dedicatedReadyFree--;
                    }
                }
                else
                {
                    if (dedicatedIntermFree > 0)
                    {
                        b.StoredInGeneralShelf = false;
                        batches[i] = b;
                        dedicatedIntermFree--;
                    }
                }
            }
        }

        public static bool TryConsumePrimaryInputUnit(StorageInventoryState storage, PrimaryInputKind kind)
        {
            if (storage == null)
                return false;

            int total = storage.GetPrimaryCount(kind);
            if (total <= 0)
                return false;

            int general = storage.GetGeneralPrimaryCount(kind);
            if (general > 0)
                storage.SetGeneralPrimaryCount(kind, general - 1);

            storage.SetPrimaryCount(kind, total - 1);
            return true;
        }

        public static bool TryConsumeKitchenBase(StorageInventoryState storage) =>
            TryConsumePrimaryInputUnit(storage, PrimaryInputKind.KitchenBase);

        public static bool TryConsumeEmptyZipPouch(StorageInventoryState storage) =>
            TryConsumePrimaryInputUnit(storage, PrimaryInputKind.EmptyZipPouch);

        /// <summary>
        /// Acende 1 Incenso (consome da Estante Geral primeiro) para aliviar imediatamente -25 de cheiro por 60s.
        /// </summary>
        public static bool TryUseIncense(StorageInventoryState storage, ref float temporarySmellRelief)
        {
            if (!TryConsumePrimaryInputUnit(storage, PrimaryInputKind.IncensePack))
                return false;

            temporarySmellRelief = Math.Clamp(temporarySmellRelief + IncenseSmellReliefAmount, 0f, 75f);
            return true;
        }

        public static bool TryUseIncense(BasementWorldState world)
        {
            if (world == null || world.Storage == null)
                return false;

            float relief = world.TemporarySmellRelief;
            if (!TryUseIncense(world.Storage, ref relief))
                return false;

            world.TemporarySmellRelief = relief;
            world.TemporarySmellReliefSecondsRemaining = IncenseReliefDurationSeconds;
            return true;
        }

        public static int FindBatchIndexWithGeneralPriority(
            IReadOnlyList<ProductBatch> batches,
            Predicate<ProductBatch> match,
            Func<ProductBatch, float> tieBreakScore = null)
        {
            if (batches == null || batches.Count == 0)
                return -1;

            int bestIdx = -1;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < batches.Count; i++)
            {
                ProductBatch b = batches[i];
                if (match != null && !match(b))
                    continue;

                float score = (b.StoredInGeneralShelf ? 100000f : 0f)
                              + (tieBreakScore != null ? tieBreakScore(b) : 0f);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestIdx = i;
                }
            }

            return bestIdx;
        }

        /// <summary>
        /// Tenta consumir 1 semente da cepa selecionada (ou qualquer semente disponível se fallbackAllowed) + 1 terra.
        /// Consome sempre da Estante Geral primeiro antes da estante dedicada.
        /// </summary>
        public static bool TryConsumePlantingInputs(
            StorageInventoryState storage,
            CannabisStrainId requestedStrain,
            out CannabisStrainId plantedStrain)
        {
            return TryConsumePlantingInputs(
                storage,
                requestedStrain,
                preferOrganicSoil: false,
                out plantedStrain,
                out _);
        }

        public static bool TryConsumePlantingInputs(
            StorageInventoryState storage,
            CannabisStrainId requestedStrain,
            bool preferOrganicSoil,
            out CannabisStrainId plantedStrain,
            out bool usedOrganicSoil)
        {
            plantedStrain = requestedStrain;
            usedOrganicSoil = false;
            if (storage == null)
                return true;

            PrimaryInputKind seedKind = SeedInputForStrain(requestedStrain);
            if (storage.GetPrimaryCount(seedKind) <= 0)
            {
                // Fallback para Brisa Verde se existir estoque
                if (storage.SeedsBrisaVerde > 0)
                {
                    plantedStrain = CannabisStrainId.BrisaVerde;
                    seedKind = PrimaryInputKind.SeedBrisaVerde;
                }
                else
                {
                    return false;
                }
            }

            PrimaryInputKind soilKind;
            if (preferOrganicSoil && storage.OrganicSoilBags > 0)
            {
                soilKind = PrimaryInputKind.OrganicSoilBag;
                usedOrganicSoil = true;
            }
            else if (storage.SoilBags > 0)
            {
                soilKind = PrimaryInputKind.SoilBag;
                usedOrganicSoil = false;
            }
            else if (storage.OrganicSoilBags > 0)
            {
                soilKind = PrimaryInputKind.OrganicSoilBag;
                usedOrganicSoil = true;
            }
            else
            {
                return false;
            }

            return TryConsumePrimaryInputUnit(storage, seedKind)
                   && TryConsumePrimaryInputUnit(storage, soilKind);
        }

        /// <summary>
        /// Diagnostica o motivo pelo qual o Operador pode estar parado/travado, alimentando o diálogo natural
        /// quando o jogador clica no funcionário ("O que está travando o turno?").
        /// </summary>
        public static OperatorBlockReason DiagnoseOperatorBlockReason(
            BasementWorldState world,
            bool isBreakerTripped,
            OperatorTaskDecision nextTask)
        {
            if (world == null)
                return OperatorBlockReason.NoWorkPending;

            if (isBreakerTripped)
                return OperatorBlockReason.BreakerTripped;

            if (world.Landlord != null && world.Landlord.PauseCultivationSecondsRemaining > 0.1f)
                return OperatorBlockReason.CultivationPausedByLandlord;

            // Verifica se está cheio de intermediários impedindo colheita
            bool anyPotReady = false;
            bool anyPotWithoutUv = false;
            bool anyPotEmpty = false;
            for (int i = 0; i < world.Pots.Count; i++)
            {
                PotStationState pot = world.Pots[i];
                if (pot.Phase == PotPhase.ReadyToHarvest)
                    anyPotReady = true;
                else if (pot.Phase == PotPhase.Empty)
                    anyPotEmpty = true;
                else if (pot.Phase == PotPhase.GrowingNeedWater || pot.Phase == PotPhase.WateredGrowing)
                {
                    GridCoord origin = FindPotOrigin(world.PlacedItems, pot.InstanceId);
                    if (!world.HasDirectOverheadUvLamp(origin))
                        anyPotWithoutUv = true;
                }
            }

            if (anyPotReady && !HasRoomInCategory(world.Storage, world.Batches, StorageCategory.IntermediateStock, 1))
                return OperatorBlockReason.ShelfFullIntermediate;

            bool hasUnpackedBud = false;
            bool canPackAnyBud = HasRoomInCategory(world.Storage, world.Batches, StorageCategory.ReadyToSell, 1);
            if (world.Batches != null)
            {
                for (int i = 0; i < world.Batches.Count; i++)
                {
                    if (world.Batches[i].Stage != BatchStage.Packaged)
                    {
                        hasUnpackedBud = true;
                        if (!canPackAnyBud && HasRoomForStageTransition(world.Storage, world.Batches, world.Batches[i], BatchStage.Packaged))
                            canPackAnyBud = true;
                    }
                }
            }
            if (hasUnpackedBud && !canPackAnyBud)
                return OperatorBlockReason.ShelfFullReady;

            if (anyPotWithoutUv)
                return OperatorBlockReason.MissingUvLamp;

            if (anyPotEmpty && world.Storage != null)
            {
                bool hasAnySeed = world.Storage.SeedsBrisaVerde > 0 || world.Storage.SeedsNevoaRoxa > 0 || world.Storage.SeedsAmbarLoFi > 0;
                if (!hasAnySeed || world.Storage.SoilBags <= 0)
                    return OperatorBlockReason.MissingPrimaryInputs;
            }

            if (world.DayCycle != null && world.DayCycle.IsOperatorSlowedByUnpaidWages)
                return OperatorBlockReason.UnpaidWagesSlowed;

            return nextTask.Kind == OperatorTaskKind.None
                ? OperatorBlockReason.NoWorkPending
                : OperatorBlockReason.None;
        }

        public static string GetOperatorChatReplyKey(OperatorBlockReason reason)
        {
            return reason switch
            {
                OperatorBlockReason.ShelfFullIntermediate => "op.chat.reply.shelf_intermediate_full",
                OperatorBlockReason.ShelfFullReady => "op.chat.reply.shelf_ready_full",
                OperatorBlockReason.MissingPrimaryInputs => "op.chat.reply.missing_inputs",
                OperatorBlockReason.MissingUvLamp => "op.chat.reply.missing_uv",
                OperatorBlockReason.BreakerTripped => "op.chat.reply.breaker_tripped",
                OperatorBlockReason.UnpaidWagesSlowed => "op.chat.reply.unpaid_wages",
                OperatorBlockReason.CultivationPausedByLandlord => "op.chat.reply.landlord_pause",
                OperatorBlockReason.NoWorkPending => "op.chat.reply.waiting_growth",
                _ => "op.chat.reply.working_fine",
            };
        }

        static GridCoord FindPotOrigin(IReadOnlyList<PlacedFurnitureItem> items, int instanceId)
        {
            if (items != null)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    if (items[i].InstanceId == instanceId)
                        return items[i].Origin;
                }
            }
            return default;
        }
    }
}
