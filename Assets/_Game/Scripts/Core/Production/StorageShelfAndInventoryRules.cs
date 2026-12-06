using System;
using System.Collections.Generic;

namespace JogoIncremental.Core
{
    public enum StorageCategory : byte
    {
        PrimaryInputs = 0,     // Terra, sementes (3 cepas), fertilizante, base de cozinha, saquinhos
        IntermediateStock = 1, // Brotos colhidos, curados, infusionados (em processo)
        ReadyToSell = 2,       // Pacotes ziplock embalados + brownies/comestíveis prontos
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
    /// Estado de estoque das 3 categorias (Insumos Primários / Em Processo / Prontos para Venda) + atribuições das estantes.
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
        public CannabisStrainId SelectedPlantStrain { get; set; } = CannabisStrainId.BrisaVerde;
        public List<StorageShelfAssignment> Shelves { get; set; } = new List<StorageShelfAssignment>();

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
            }
        }

        public int TotalPrimaryInputsCount =>
            SoilBags + SeedsBrisaVerde + SeedsNevoaRoxa + SeedsAmbarLoFi + FertilizerPacks + KitchenBases + EmptyZipPouches;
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

        private static readonly PrimaryInputSpec[] Specs =
        {
            new PrimaryInputSpec(PrimaryInputKind.SoilBag, "soil_bag", unitCostDollars: 10, packQuantity: 3),
            new PrimaryInputSpec(PrimaryInputKind.SeedBrisaVerde, "seed_brisa", unitCostDollars: 16, packQuantity: 2),
            new PrimaryInputSpec(PrimaryInputKind.SeedNevoaRoxa, "seed_nevoa", unitCostDollars: 32, packQuantity: 2),
            new PrimaryInputSpec(PrimaryInputKind.SeedAmbarLoFi, "seed_ambar", unitCostDollars: 56, packQuantity: 2),
            new PrimaryInputSpec(PrimaryInputKind.Fertilizer, "fertilizer", unitCostDollars: 24, packQuantity: 2),
            new PrimaryInputSpec(PrimaryInputKind.KitchenBase, "kitchen_base", unitCostDollars: 22, packQuantity: 2),
            new PrimaryInputSpec(PrimaryInputKind.EmptyZipPouch, "zip_pouch", unitCostDollars: 12, packQuantity: 6),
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

        public static void RemoveShelf(StorageInventoryState storage, int instanceId)
        {
            if (storage == null)
                return;
            for (int i = storage.Shelves.Count - 1; i >= 0; i--)
            {
                if (storage.Shelves[i].InstanceId == instanceId)
                    storage.Shelves.RemoveAt(i);
            }
        }

        public static StorageCategory CycleShelfCategory(StorageInventoryState storage, int instanceId)
        {
            if (storage == null)
                return StorageCategory.PrimaryInputs;

            for (int i = 0; i < storage.Shelves.Count; i++)
            {
                if (storage.Shelves[i].InstanceId == instanceId)
                {
                    StorageCategory next = (StorageCategory)(((int)storage.Shelves[i].Category + 1) % 3);
                    storage.Shelves[i].Category = next;
                    return next;
                }
            }

            RegisterOrAssignShelf(storage, instanceId, StorageCategory.IntermediateStock);
            return StorageCategory.IntermediateStock;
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

        public static int GetCategoryCapacity(StorageInventoryState storage, StorageCategory category)
        {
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

        public static int GetCategoryUsedCount(
            StorageInventoryState storage,
            IReadOnlyList<ProductBatch> batches,
            StorageCategory category)
        {
            if (category == StorageCategory.PrimaryInputs)
                return storage != null ? storage.TotalPrimaryInputsCount : 0;

            if (batches == null)
                return 0;

            int count = 0;
            for (int i = 0; i < batches.Count; i++)
            {
                bool isReady = batches[i].Stage == BatchStage.Packaged;
                if (category == StorageCategory.ReadyToSell && isReady)
                    count++;
                else if (category == StorageCategory.IntermediateStock && !isReady)
                    count++;
            }

            return count;
        }

        public static bool HasRoomInCategory(
            StorageInventoryState storage,
            IReadOnlyList<ProductBatch> batches,
            StorageCategory category,
            int incomingCount = 1)
        {
            int used = GetCategoryUsedCount(storage, batches, category);
            int max = GetCategoryCapacity(storage, category);
            return used + Math.Max(1, incomingCount) <= max;
        }

        public static bool TryBuyPrimaryInputPack(
            StorageInventoryState storage,
            PrimaryInputKind kind,
            ref int moneyDollars,
            out string refusalReasonKey)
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

            int used = storage.TotalPrimaryInputsCount;
            int max = GetCategoryCapacity(storage, StorageCategory.PrimaryInputs);
            if (used + spec.PackQuantity > max)
            {
                refusalReasonKey = "storage.err.full_primary";
                return false;
            }

            moneyDollars -= spec.UnitCostDollars;
            storage.SetPrimaryCount(kind, storage.GetPrimaryCount(kind) + spec.PackQuantity);
            return true;
        }

        /// <summary>
        /// Tenta consumir 1 semente da cepa selecionada (ou qualquer semente disponível se fallbackAllowed) + 1 terra.
        /// Se o jogador estiver sem insumos, permite fallback opcional ou retorna false para avisar.
        /// </summary>
        public static bool TryConsumePlantingInputs(
            StorageInventoryState storage,
            CannabisStrainId requestedStrain,
            out CannabisStrainId plantedStrain)
        {
            plantedStrain = requestedStrain;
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

            if (storage.SoilBags <= 0)
                return false;

            storage.SetPrimaryCount(seedKind, storage.GetPrimaryCount(seedKind) - 1);
            storage.SoilBags = Math.Max(0, storage.SoilBags - 1);
            return true;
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

            bool hasUnpackedBud = GetCategoryUsedCount(world.Storage, world.Batches, StorageCategory.IntermediateStock) > 0;
            if (hasUnpackedBud && !HasRoomInCategory(world.Storage, world.Batches, StorageCategory.ReadyToSell, 1))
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
