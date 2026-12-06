using System;
using System.Collections.Generic;

namespace JogoIncremental.Core
{
    public enum ConveyorPayloadKind : byte
    {
        None = 0,
        PrimaryInput = 1,
        ProductBatch = 2,
    }

    public sealed class ConveyorTransitItem
    {
        public int ConveyorInstanceId { get; set; }
        public ConveyorPayloadKind PayloadKind { get; set; }
        public PrimaryInputKind InputKind { get; set; }
        public ProductBatch Batch { get; set; }
        public float Progress01 { get; set; }
    }

    /// <summary>
    /// Estado de Automação Tier 1 do Porão (gotejadores acoplados, cargas de refil de carvão,
    /// itens trafegando nas esteiras de roletes e acumulador de tick dos funis).
    /// </summary>
    public sealed class AutomationState
    {
        public const int DefaultCarbonFilterCharges = 6;
        public const float EmptyFilterEfficiencyMultiplier = 0.30f;
        public const float BaseConveyorCellsPerSecond = 0.65f;
        public const float HopperPullIntervalSeconds = 1.0f;

        public HashSet<int> DripperPotInstanceIds { get; set; } = new HashSet<int>();
        public Dictionary<int, int> FilterRefillChargesByInstanceId { get; set; } = new Dictionary<int, int>();
        public List<ConveyorTransitItem> TransitItems { get; set; } = new List<ConveyorTransitItem>();
        public float TickAccumulator { get; set; }
    }

    public enum GlobalUpgradeCategory : byte
    {
        Pots = 0,
        UvLamps = 1,
        Exhaust = 2,
        InfusionAndPacking = 3,
        Automation = 4,
        BreakerPanel = 5,
    }

    /// <summary>
    /// Estado do Grimório Contínuo (Upgrades Globais retroativos por categoria com marcos Mk.2/Mk.3)
    /// e Teto de Reputação do imóvel (Rep Cap 100 no Porão).
    /// </summary>
    public sealed class GlobalUpgradeState
    {
        public const int CategoryCount = 6;
        public const int DefaultBasementReputationCap = 100;
        public const int MaxUpgradeLevel = 9;
        public const int MaxBreakerPanelLevel = 4; // 600W base + 4 * 100W = 1000W no Porão

        public int ReputationPoints { get; set; }
        public int ReputationCap { get; set; } = DefaultBasementReputationCap;
        public int[] Levels { get; set; } = new int[CategoryCount];
        public bool HasUnlockedNgPlus { get; set; }
        public HashSet<string> ActiveNgPlusPerks { get; set; } = new HashSet<string>(StringComparer.Ordinal);

        public int GetLevel(GlobalUpgradeCategory category)
        {
            int idx = (int)category;
            if (Levels == null || idx < 0 || idx >= Levels.Length)
                return 0;
            return Math.Max(0, Levels[idx]);
        }

        public void SetLevel(GlobalUpgradeCategory category, int level)
        {
            if (Levels == null || Levels.Length < CategoryCount)
                Levels = new int[CategoryCount];

            int idx = (int)category;
            if (idx >= 0 && idx < Levels.Length)
                Levels[idx] = Math.Max(0, level);
        }
    }

    public enum CityClientId : byte
    {
        Maya = 0,
        Leo = 1,
        Clarice = 2,
        ChefBruno = 3,
        Sombra = 4,
    }

    public enum CollectibleId : byte
    {
        VinylGolden = 0,              // Maya ★5
        VintageLantern = 1,           // Leo ★5
        MasterKey = 2,                // Clarice ★5
        CopperSpatula = 3,            // ChefBruno ★5
        GeneticVial = 4,              // Sombra ★5
        NeighborhoodLegendPlaque = 5, // Set Bonus (>= 3 colecionáveis individuais)
    }

    /// <summary>
    /// Fidelidade ★1 -> ★5 dos 5 clientes da cidade e os 6 Colecionáveis 3D Permanentes do Porão.
    /// </summary>
    public sealed class ClientLoyaltyState
    {
        public const int ClientCount = 5;
        public const int MinStars = 1;
        public const int MaxStars = 5;
        public const int IndividualCollectiblesForLegendPlaque = 3;

        // Entregas necessárias para ★1, ★2, ★3, ★4 e ★5
        public static readonly int[] DeliveriesForStar = { 0, 2, 4, 7, 10 };

        public int[] ClientStars { get; set; } = { 1, 1, 1, 1, 1 };
        public int[] ClientDeliveries { get; set; } = new int[ClientCount];
        public HashSet<CollectibleId> UnlockedCollectibles { get; set; } = new HashSet<CollectibleId>();

        public void EnsureArraysInitialized()
        {
            if (ClientStars == null || ClientStars.Length < ClientCount)
            {
                var nextStars = new int[ClientCount];
                for (int i = 0; i < ClientCount; i++)
                    nextStars[i] = (ClientStars != null && i < ClientStars.Length) ? Math.Clamp(ClientStars[i], MinStars, MaxStars) : MinStars;
                ClientStars = nextStars;
            }

            if (ClientDeliveries == null || ClientDeliveries.Length < ClientCount)
            {
                var nextDel = new int[ClientCount];
                for (int i = 0; i < ClientCount; i++)
                    nextDel[i] = (ClientDeliveries != null && i < ClientDeliveries.Length) ? Math.Max(0, ClientDeliveries[i]) : 0;
                ClientDeliveries = nextDel;
            }

            UnlockedCollectibles ??= new HashSet<CollectibleId>();
        }

        public int GetStars(CityClientId client)
        {
            EnsureArraysInitialized();
            int idx = (int)client;
            return idx >= 0 && idx < ClientStars.Length ? Math.Clamp(ClientStars[idx], MinStars, MaxStars) : MinStars;
        }

        public int GetDeliveries(CityClientId client)
        {
            EnsureArraysInitialized();
            int idx = (int)client;
            return idx >= 0 && idx < ClientDeliveries.Length ? Math.Max(0, ClientDeliveries[idx]) : 0;
        }

        public bool HasCollectible(CollectibleId id) =>
            UnlockedCollectibles != null && UnlockedCollectibles.Contains(id);
    }

    /// <summary>
    /// Regras puras (zero UnityEngine) de Automação Tier 1 por Caminhos (portas IN/OUT, Gotejador de Cobre,
    /// Esteiras de Roletes, Funil de Estante), Grimório Contínuo (Upgrades Globais Mk.1/Mk.2/Mk.3 + Rep Cap 100)
    /// e Fidelidade de Clientes ★1..★5 com Colecionáveis 3D Permanentes.
    /// </summary>
    public static class AutomationAndUpgradesRules
    {
        public const float BaseBasementBreakerWatts = 600f;
        public const float WattsPerBreakerPanelLevel = 100f;

        // =====================================================================
        // 1) Gramática Universal de Portas IN / OUT no Grid
        // =====================================================================

        /// <summary>
        /// Calcula as células vizinhas conectadas às portas IN (traseira local -Z rotacionada)
        /// e OUT (frontal local +Z rotacionada; na ConveyorCorner gira +90° à direita +X rotacionado).
        /// </summary>
        public static bool TryGetPorts(
            in PlacedFurnitureItem item,
            out bool hasIn,
            out GridCoord inCell,
            out bool hasOut,
            out GridCoord outCell)
        {
            hasIn = false;
            hasOut = false;
            inCell = default;
            outCell = default;

            if (string.IsNullOrEmpty(item.ItemId))
                return false;

            bool isCorner = string.Equals(item.ItemId, "conveyor_corner", StringComparison.Ordinal);
            bool isStraight = string.Equals(item.ItemId, "conveyor_straight", StringComparison.Ordinal);
            bool isHopper = string.Equals(item.ItemId, "hopper_puller", StringComparison.Ordinal);
            bool isShelf = string.Equals(item.ItemId, "storage_shelf", StringComparison.Ordinal);
            bool isFilter = string.Equals(item.ItemId, "carbon_filter", StringComparison.Ordinal);
            bool isWorkStation = string.Equals(item.ItemId, "pot_clay", StringComparison.Ordinal)
                                 || string.Equals(item.ItemId, "curing_rack", StringComparison.Ordinal)
                                 || string.Equals(item.ItemId, "terpene_infuser", StringComparison.Ordinal)
                                 || string.Equals(item.ItemId, "packing_bench", StringComparison.Ordinal)
                                 || string.Equals(item.ItemId, "edibles_kitchen", StringComparison.Ordinal);

            if (!isCorner && !isStraight && !isHopper && !isShelf && !isFilter && !isWorkStation)
                return false;

            RoomGridRules.ComputeRotatedFootprint(
                item.BaseWidth,
                item.BaseDepth,
                item.QuarterTurnsClockwise,
                out int w,
                out int d);
            int rot = RoomGridRules.NormalizeQuarterTurns(item.QuarterTurnsClockwise);

            // Traseira local (-Z rotacionado) = porta IN
            inCell = rot switch
            {
                0 => new GridCoord(item.Origin.X + w / 2, item.Origin.Z - 1),
                1 => new GridCoord(item.Origin.X - 1, item.Origin.Z + d / 2),
                2 => new GridCoord(item.Origin.X + w / 2, item.Origin.Z + d),
                _ => new GridCoord(item.Origin.X + w, item.Origin.Z + d / 2),
            };
            hasIn = true;

            if (isFilter)
            {
                hasOut = false;
                return true;
            }

            if (isCorner)
            {
                // Na curva (ConveyorCorner), a saída gira +90° sentido horário (+X rotacionado)
                outCell = rot switch
                {
                    0 => new GridCoord(item.Origin.X + w, item.Origin.Z + d / 2),
                    1 => new GridCoord(item.Origin.X + w / 2, item.Origin.Z - 1),
                    2 => new GridCoord(item.Origin.X - 1, item.Origin.Z + d / 2),
                    _ => new GridCoord(item.Origin.X + w / 2, item.Origin.Z + d),
                };
            }
            else
            {
                // Frente local (+Z rotacionado) = porta OUT
                outCell = rot switch
                {
                    0 => new GridCoord(item.Origin.X + w / 2, item.Origin.Z + d),
                    1 => new GridCoord(item.Origin.X + w, item.Origin.Z + d / 2),
                    2 => new GridCoord(item.Origin.X + w / 2, item.Origin.Z - 1),
                    _ => new GridCoord(item.Origin.X - 1, item.Origin.Z + d / 2),
                };
            }

            hasOut = true;
            return true;
        }

        // =====================================================================
        // 2) Acoplamentos (Gotejador de Cobre & Refil de Filtro de Carvão) + Tick
        // =====================================================================

        /// <summary>
        /// Consome 1 copper_dripper do inventário de construção e acopla diretamente na borda do vaso.
        /// </summary>
        public static bool TryAttachCopperDripper(BasementWorldState world, int potInstanceId)
        {
            if (world == null || world.Storage == null || potInstanceId <= 0)
                return false;

            world.Automation ??= new AutomationState();
            if (world.Automation.DripperPotInstanceIds.Contains(potInstanceId))
                return false;

            PotStationState pot = FindPot(world.Pots, potInstanceId);
            if (pot == null)
                return false;

            if (world.Storage.GetOwnedFurnitureCount(BasementItemKind.CopperDripper) <= 0)
                return false;

            world.Storage.AddOwnedFurniture(BasementItemKind.CopperDripper, -1);
            world.Automation.DripperPotInstanceIds.Add(potInstanceId);
            return true;
        }

        /// <summary>
        /// Reabastece um Filtro de Carvão instalado usando 1 CharcoalRefill (6 cargas por refil).
        /// </summary>
        public static bool TryRefillCarbonFilter(BasementWorldState world, int filterInstanceId)
        {
            if (world == null || world.Storage == null || filterInstanceId <= 0)
                return false;

            if (!HasPlacedItemWithIdAndKind(world.PlacedItems, filterInstanceId, "carbon_filter"))
                return false;

            if (!StorageShelfAndInventoryRules.TryConsumePrimaryInputUnit(world.Storage, PrimaryInputKind.CharcoalRefill))
                return false;

            world.Automation ??= new AutomationState();
            world.Automation.FilterRefillChargesByInstanceId[filterInstanceId] = AutomationState.DefaultCarbonFilterCharges;
            return true;
        }

        /// <summary>
        /// Retorna 1.0 quando o filtro tem cargas (ou acabou de ser instalado) e 0.30 (30%) quando zerou as cargas.
        /// </summary>
        public static float GetCarbonFilterEfficiencyMultiplier(AutomationState automation, int filterInstanceId)
        {
            if (automation == null || automation.FilterRefillChargesByInstanceId == null)
                return 1f;

            if (!automation.FilterRefillChargesByInstanceId.TryGetValue(filterInstanceId, out int charges))
                return 1f;

            return charges > 0 ? 1f : AutomationState.EmptyFilterEfficiencyMultiplier;
        }

        /// <summary>
        /// Consome 1 carga diária de cada Filtro de Carvão instalado na virada do dia.
        /// </summary>
        public static void ConsumeDailyCarbonFilterCharges(BasementWorldState world)
        {
            if (world == null || world.PlacedItems == null)
                return;

            world.Automation ??= new AutomationState();
            for (int i = 0; i < world.PlacedItems.Count; i++)
            {
                PlacedFurnitureItem item = world.PlacedItems[i];
                if (!string.Equals(item.ItemId, "carbon_filter", StringComparison.Ordinal))
                    continue;

                if (!world.Automation.FilterRefillChargesByInstanceId.TryGetValue(item.InstanceId, out int charges))
                    charges = AutomationState.DefaultCarbonFilterCharges;

                world.Automation.FilterRefillChargesByInstanceId[item.InstanceId] = Math.Max(0, charges - 1);
            }
        }

        /// <summary>
        /// Avança a simulação determinística da Automação Tier 1:
        /// - Gotejadores de Cobre regam vasos em espera automaticamente (0W — funciona mesmo sem energia!);
        /// - Esteiras de Roletes movem itens a 0.65 * (1 + autoLv * 0.15) células/s e entregam no destino;
        /// - Funis (HopperPuller, requer hasPower) puxam da Estante atrás (Estante Geral primeiro!) e despacham à frente.
        /// </summary>
        public static void TickAutomation(
            BasementWorldState world,
            float dtSeconds,
            bool hasPower,
            ref int nextBatchId)
        {
            if (world == null || dtSeconds <= 0f)
                return;

            world.Automation ??= new AutomationState();
            world.GlobalUpgrades ??= new GlobalUpgradeState();

            // 0) Decaimento do alívio temporário de Incenso (60s)
            if (world.TemporarySmellReliefSecondsRemaining > 0f)
            {
                world.TemporarySmellReliefSecondsRemaining = Math.Max(0f, world.TemporarySmellReliefSecondsRemaining - dtSeconds);
                if (world.TemporarySmellReliefSecondsRemaining <= 1e-4f)
                {
                    world.TemporarySmellReliefSecondsRemaining = 0f;
                    world.TemporarySmellRelief = 0f;
                }
            }

            int potUpgradeLv = world.GlobalUpgrades.GetLevel(GlobalUpgradeCategory.Pots);
            int automationLv = world.GlobalUpgrades.GetLevel(GlobalUpgradeCategory.Automation);
            int infusionLv = world.GlobalUpgrades.GetLevel(GlobalUpgradeCategory.InfusionAndPacking);

            // 1) Gotejadores de Cobre acoplados (0W — funciona mesmo durante apagão!)
            if (world.Pots != null && world.Automation.DripperPotInstanceIds.Count > 0)
            {
                float dripperScore = Math.Clamp(0.78f + potUpgradeLv * 0.02f, 0f, 1f);
                for (int i = 0; i < world.Pots.Count; i++)
                {
                    PotStationState pot = world.Pots[i];
                    if (pot != null
                        && world.Automation.DripperPotInstanceIds.Contains(pot.InstanceId)
                        && pot.IsWaitingForWater)
                    {
                        pot.ApplyWatering(dripperScore);
                    }
                }
            }

            // 2) Esteiras de Roletes (movem itens em trânsito e entregam ao completar >= 1f)
            float conveyorSpeed = AutomationState.BaseConveyorCellsPerSecond * (1f + automationLv * 0.15f);
            List<ConveyorTransitItem> transits = world.Automation.TransitItems;
            for (int i = transits.Count - 1; i >= 0; i--)
            {
                ConveyorTransitItem transit = transits[i];
                if (transit == null)
                {
                    transits.RemoveAt(i);
                    continue;
                }

                if (!TryFindPlacedItemByInstanceId(world.PlacedItems, transit.ConveyorInstanceId, out PlacedFurnitureItem conveyor))
                {
                    // Esteira foi removida: devolve item ao estoque se possível para nunca perder
                    ReturnOrphanTransitItemToStorage(world, transit);
                    transits.RemoveAt(i);
                    continue;
                }

                transit.Progress01 = Math.Min(1f, transit.Progress01 + conveyorSpeed * dtSeconds);
                if (transit.Progress01 < 1f - 1e-5f)
                    continue;

                if (!TryGetPorts(in conveyor, out _, out _, out bool hasOut, out GridCoord outCell) || !hasOut)
                    continue;

                if (!TryFindFloorItemAtCell(world.PlacedItems, outCell, out PlacedFurnitureItem targetItem))
                    continue;

                if (TryDeliverTransitItem(
                    world,
                    in targetItem,
                    transit,
                    hasPower,
                    potUpgradeLv,
                    infusionLv,
                    out bool transferredToNextConveyor))
                {
                    if (!transferredToNextConveyor)
                        transits.RemoveAt(i);
                }
            }

            // 3) Funis (HopperPuller — requer hasPower)
            if (!hasPower || world.PlacedItems == null || world.Storage == null)
                return;

            world.Automation.TickAccumulator += dtSeconds;
            float pullInterval = AutomationState.HopperPullIntervalSeconds / (1f + automationLv * 0.15f);
            if (world.Automation.TickAccumulator < pullInterval)
                return;

            world.Automation.TickAccumulator -= pullInterval;
            if (world.Automation.TickAccumulator > pullInterval * 2f)
                world.Automation.TickAccumulator = 0f;

            for (int i = 0; i < world.PlacedItems.Count; i++)
            {
                PlacedFurnitureItem hopper = world.PlacedItems[i];
                if (!string.Equals(hopper.ItemId, "hopper_puller", StringComparison.Ordinal))
                    continue;

                if (!TryGetPorts(in hopper, out bool hasIn, out GridCoord inCell, out bool hasOut, out GridCoord outCell)
                    || !hasIn
                    || !hasOut)
                {
                    continue;
                }

                if (!TryFindFloorItemAtCell(world.PlacedItems, inCell, out PlacedFurnitureItem sourceItem)
                    || !string.Equals(sourceItem.ItemId, "storage_shelf", StringComparison.Ordinal))
                {
                    continue;
                }

                if (!TryFindFloorItemAtCell(world.PlacedItems, outCell, out PlacedFurnitureItem destItem))
                    continue;

                TryExecuteHopperDispatch(world, in sourceItem, in destItem, potUpgradeLv, infusionLv);
            }
        }

        // =====================================================================
        // 3) Upgrades Globais (Marcos Mk.2/Mk.3) + Reputação (Rep Cap 100)
        // =====================================================================

        public static int GetMilestoneTier(int level) =>
            level >= 6 ? 3 : level >= 3 ? 2 : 1;

        public static void GetUpgradeCost(
            GlobalUpgradeCategory cat,
            int currentLevel,
            out int costDollars,
            out int minReputation)
        {
            int lv = Math.Max(0, currentLevel);
            int baseCost;
            int linearCost;
            int quadCost;
            int baseRep;

            switch (cat)
            {
                case GlobalUpgradeCategory.Pots:
                    baseCost = 90;
                    linearCost = 75;
                    quadCost = 25;
                    baseRep = 0;
                    break;
                case GlobalUpgradeCategory.UvLamps:
                    baseCost = 110;
                    linearCost = 85;
                    quadCost = 25;
                    baseRep = 5;
                    break;
                case GlobalUpgradeCategory.Exhaust:
                    baseCost = 100;
                    linearCost = 80;
                    quadCost = 20;
                    baseRep = 5;
                    break;
                case GlobalUpgradeCategory.InfusionAndPacking:
                    baseCost = 130;
                    linearCost = 95;
                    quadCost = 30;
                    baseRep = 12;
                    break;
                case GlobalUpgradeCategory.Automation:
                    baseCost = 120;
                    linearCost = 90;
                    quadCost = 25;
                    baseRep = 10;
                    break;
                case GlobalUpgradeCategory.BreakerPanel:
                default:
                    baseCost = 140;
                    linearCost = 110;
                    quadCost = 40;
                    baseRep = 8;
                    break;
            }

            costDollars = baseCost + lv * linearCost + lv * lv * quadCost;
            minReputation = Math.Min(GlobalUpgradeState.DefaultBasementReputationCap, baseRep + lv * 12);
        }

        /// <summary>
        /// Compra um Upgrade Global retroativo por categoria exigindo Dinheiro e Reputação (SEM resetar o porão).
        /// </summary>
        public static bool TryBuyGlobalUpgrade(
            BasementWorldState world,
            GlobalUpgradeCategory cat,
            out string reasonKey)
        {
            reasonKey = string.Empty;
            if (world == null)
                return false;

            world.GlobalUpgrades ??= new GlobalUpgradeState();
            int currentLevel = world.GlobalUpgrades.GetLevel(cat);
            int maxLevel = cat == GlobalUpgradeCategory.BreakerPanel
                ? GlobalUpgradeState.MaxBreakerPanelLevel
                : GlobalUpgradeState.MaxUpgradeLevel;

            if (currentLevel >= maxLevel)
            {
                reasonKey = "upgrade.err.max_level";
                return false;
            }

            GetUpgradeCost(cat, currentLevel, out int costDollars, out int minReputation);

            if (world.GlobalUpgrades.ReputationPoints < minReputation)
            {
                reasonKey = "upgrade.err.need_reputation";
                return false;
            }

            if (world.MoneyDollars < costDollars)
            {
                reasonKey = "ui.not_enough_money";
                return false;
            }

            world.MoneyDollars -= costDollars;
            world.GlobalUpgrades.SetLevel(cat, currentLevel + 1);
            return true;
        }

        /// <summary>
        /// Teto de energia da região: base 600W + BreakerPanelLv * 100W (até 1000W no Porão)
        /// + bônus de Colecionável Set Bonus (+100W) + Talento Fiação Oculta.
        /// </summary>
        public static float GetRegionMaxBreakerWatts(BasementWorldState world)
        {
            if (world == null)
                return BaseBasementBreakerWatts;

            int breakerLv = Math.Clamp(
                world.GlobalUpgrades?.GetLevel(GlobalUpgradeCategory.BreakerPanel) ?? 0,
                0,
                GlobalUpgradeState.MaxBreakerPanelLevel);

            float watts = BaseBasementBreakerWatts + breakerLv * WattsPerBreakerPanelLevel;
            watts += GetBreakerSetBonusWatts(world.ClientLoyalty);
            watts += GrimoirePrestigeRules.ExtraBreakerWattsFromTalents(world.UnlockedTalents);
            return watts;
        }

        /// <summary>
        /// Adiciona ou remove Reputação respeitando ReputationCap (100 no Porão) e clamp &gt;= 0.
        /// Ganhos positivos respeitam smellPenaltyMultiplier (ex.: 0.5x em cheiro &gt;= 75%).
        /// </summary>
        public static int AddReputation(
            BasementWorldState world,
            int delta,
            float smellPenaltyMultiplier = 1f)
        {
            if (world == null)
                return 0;

            world.GlobalUpgrades ??= new GlobalUpgradeState();
            int before = world.GlobalUpgrades.ReputationPoints;

            int effectiveDelta = delta > 0
                ? (int)Math.Round(delta * Math.Clamp(smellPenaltyMultiplier, 0f, 2f))
                : delta;

            int cap = Math.Max(1, world.GlobalUpgrades.ReputationCap);
            int after = Math.Clamp(before + effectiveDelta, 0, cap);
            world.GlobalUpgrades.ReputationPoints = after;
            return after - before;
        }

        // =====================================================================
        // 4) Clientes ★1 -> ★5 & 6 Colecionáveis 3D Permanentes
        // =====================================================================

        public static CollectibleId GetCollectibleForClient(CityClientId client) => client switch
        {
            CityClientId.Maya => CollectibleId.VinylGolden,
            CityClientId.Leo => CollectibleId.VintageLantern,
            CityClientId.Clarice => CollectibleId.MasterKey,
            CityClientId.ChefBruno => CollectibleId.CopperSpatula,
            _ => CollectibleId.GeneticVial, // Sombra
        };

        /// <summary>
        /// Registra entrega concluída para um cliente da cidade. Evolui ★1 -> ★5 pelos marcos 2, 4, 7 e 10
        /// (qualidade acima da pedida acelera +1 ponto de fidelidade). Ao atingir ★5 desbloqueia o Colecionável
        /// do cliente; ao juntar &gt;= 3 colecionáveis individuais desbloqueia NeighborhoodLegendPlaque automaticamente.
        /// </summary>
        public static void RecordClientDelivery(
            ClientLoyaltyState loyalty,
            CityClientId client,
            bool exceededRequestedGrade,
            out int newStars,
            out CollectibleId? newlyUnlockedCollectible,
            out bool unlockedLegendPlaque)
        {
            newStars = ClientLoyaltyState.MinStars;
            newlyUnlockedCollectible = null;
            unlockedLegendPlaque = false;
            if (loyalty == null)
                return;

            loyalty.EnsureArraysInitialized();
            int idx = (int)client;
            if (idx < 0 || idx >= ClientLoyaltyState.ClientCount)
                return;

            loyalty.ClientDeliveries[idx] += exceededRequestedGrade ? 2 : 1;
            int total = loyalty.ClientDeliveries[idx];

            int computedStars = ClientLoyaltyState.MinStars;
            for (int s = ClientLoyaltyState.DeliveriesForStar.Length - 1; s >= 0; s--)
            {
                if (total >= ClientLoyaltyState.DeliveriesForStar[s])
                {
                    computedStars = s + 1;
                    break;
                }
            }

            newStars = Math.Clamp(Math.Max(loyalty.ClientStars[idx], computedStars), ClientLoyaltyState.MinStars, ClientLoyaltyState.MaxStars);
            loyalty.ClientStars[idx] = newStars;

            if (newStars >= ClientLoyaltyState.MaxStars)
            {
                CollectibleId clientCollectible = GetCollectibleForClient(client);
                if (loyalty.UnlockedCollectibles.Add(clientCollectible))
                    newlyUnlockedCollectible = clientCollectible;
            }

            int individualCount = CountIndividualCollectibles(loyalty);
            if (individualCount >= ClientLoyaltyState.IndividualCollectiblesForLegendPlaque
                && loyalty.UnlockedCollectibles.Add(CollectibleId.NeighborhoodLegendPlaque))
            {
                unlockedLegendPlaque = true;
            }
        }

        public static int CountIndividualCollectibles(ClientLoyaltyState loyalty)
        {
            if (loyalty?.UnlockedCollectibles == null)
                return 0;

            int count = 0;
            foreach (CollectibleId id in loyalty.UnlockedCollectibles)
            {
                if (id != CollectibleId.NeighborhoodLegendPlaque)
                    count++;
            }
            return count;
        }

        public static float GetRadioSpeedCollectibleMultiplier(ClientLoyaltyState loyalty) =>
            loyalty != null && loyalty.HasCollectible(CollectibleId.VinylGolden) ? 1.20f : 1.00f;

        public static float GetWattsReductionCollectibleMultiplier(ClientLoyaltyState loyalty) =>
            loyalty != null && loyalty.HasCollectible(CollectibleId.VintageLantern) ? 0.80f : 1.00f;

        public static float GetEnergyDrainCollectibleMultiplier(ClientLoyaltyState loyalty) =>
            loyalty != null && loyalty.HasCollectible(CollectibleId.VinylGolden) ? 0.75f : 1.00f;

        public static float GetSmellReductionCollectibleMultiplier(ClientLoyaltyState loyalty) =>
            loyalty != null && loyalty.HasCollectible(CollectibleId.MasterKey) ? 0.70f : 1.00f;

        public static int GetExtraBrowniesCount(ClientLoyaltyState loyalty) =>
            loyalty != null && loyalty.HasCollectible(CollectibleId.CopperSpatula) ? 1 : 0;

        public static int GetExtraHarvestBudsCount(ClientLoyaltyState loyalty) =>
            loyalty != null && loyalty.HasCollectible(CollectibleId.GeneticVial) ? 1 : 0;

        public static float GetUndergroundDiscountMultiplier(ClientLoyaltyState loyalty) =>
            loyalty != null && loyalty.HasCollectible(CollectibleId.GeneticVial) ? 0.85f : 1.00f;

        public static float GetDeliveryPayoutSetBonusMultiplier(ClientLoyaltyState loyalty) =>
            loyalty != null && loyalty.HasCollectible(CollectibleId.NeighborhoodLegendPlaque) ? 1.15f : 1.00f;

        public static float GetBreakerSetBonusWatts(ClientLoyaltyState loyalty) =>
            loyalty != null && loyalty.HasCollectible(CollectibleId.NeighborhoodLegendPlaque) ? 100f : 0f;

        // =====================================================================
        // Helpers internos da simulação de Automação Tier 1
        // =====================================================================

        static bool TryDeliverTransitItem(
            BasementWorldState world,
            in PlacedFurnitureItem targetItem,
            ConveyorTransitItem transit,
            bool hasPower,
            int potUpgradeLv,
            int infusionLv,
            out bool transferredToNextConveyor)
        {
            transferredToNextConveyor = false;
            string targetId = targetItem.ItemId;

            // 1) Próxima esteira livre
            if (RoomGridRules.IsWalkOverLowConveyor(targetId))
            {
                if (IsConveyorOccupied(world.Automation.TransitItems, targetItem.InstanceId))
                    return false;

                transit.ConveyorInstanceId = targetItem.InstanceId;
                transit.Progress01 = 0f;
                transferredToNextConveyor = true;
                return true;
            }

            // 2) Estante (com transbordo automático na Estante Geral!)
            if (string.Equals(targetId, "storage_shelf", StringComparison.Ordinal))
            {
                if (transit.PayloadKind == ConveyorPayloadKind.PrimaryInput)
                {
                    return StorageShelfAndInventoryRules.TryAddPrimaryInputWithOverflow(
                        world.Storage,
                        world.Batches,
                        transit.InputKind,
                        1,
                        out _,
                        out _);
                }

                if (transit.PayloadKind == ConveyorPayloadKind.ProductBatch)
                {
                    return StorageShelfAndInventoryRules.TryStoreBatchWithOverflow(
                        world.Storage,
                        world.Batches,
                        transit.Batch);
                }

                return false;
            }

            // 3) Vaso vazio recebe insumo (semente ou terra) e planta automaticamente se houver o par no estoque
            if (string.Equals(targetId, "pot_clay", StringComparison.Ordinal))
            {
                if (transit.PayloadKind != ConveyorPayloadKind.PrimaryInput)
                    return false;

                PotStationState pot = FindPot(world.Pots, targetItem.InstanceId);
                if (pot == null || pot.Phase != PotPhase.Empty)
                    return false;

                float autoScore = Math.Clamp(0.75f + potUpgradeLv * 0.02f, 0f, 1f);
                if (IsSeedInput(transit.InputKind, out CannabisStrainId seedStrain))
                {
                    bool usedOrganic = false;
                    if (world.Storage.OrganicSoilBags > 0
                        && StorageShelfAndInventoryRules.TryConsumePrimaryInputUnit(world.Storage, PrimaryInputKind.OrganicSoilBag))
                    {
                        usedOrganic = true;
                    }
                    else if (!StorageShelfAndInventoryRules.TryConsumePrimaryInputUnit(world.Storage, PrimaryInputKind.SoilBag))
                    {
                        return false;
                    }

                    bool usedFert = world.Storage.FertilizerPacks > 0
                                    && StorageShelfAndInventoryRules.TryConsumePrimaryInputUnit(world.Storage, PrimaryInputKind.Fertilizer);
                    return pot.ApplyPlanting(autoScore, seedStrain, usedOrganic, usedFert);
                }

                if (transit.InputKind == PrimaryInputKind.SoilBag || transit.InputKind == PrimaryInputKind.OrganicSoilBag)
                {
                    bool usedOrganic = transit.InputKind == PrimaryInputKind.OrganicSoilBag;
                    CannabisStrainId requestedStrain = world.Storage.SelectedPlantStrain;
                    PrimaryInputKind seedKind = StorageShelfAndInventoryRules.SeedInputForStrain(requestedStrain);
                    if (world.Storage.GetPrimaryCount(seedKind) <= 0)
                    {
                        if (world.Storage.SeedsBrisaVerde > 0)
                        {
                            requestedStrain = CannabisStrainId.BrisaVerde;
                            seedKind = PrimaryInputKind.SeedBrisaVerde;
                        }
                        else
                        {
                            return false;
                        }
                    }

                    if (!StorageShelfAndInventoryRules.TryConsumePrimaryInputUnit(world.Storage, seedKind))
                        return false;

                    bool usedFert = world.Storage.FertilizerPacks > 0
                                    && StorageShelfAndInventoryRules.TryConsumePrimaryInputUnit(world.Storage, PrimaryInputKind.Fertilizer);
                    return pot.ApplyPlanting(autoScore, requestedStrain, usedOrganic, usedFert);
                }

                return false;
            }

            // 4) Filtro de Carvão recebe refil de carvão
            if (string.Equals(targetId, "carbon_filter", StringComparison.Ordinal))
            {
                if (transit.PayloadKind != ConveyorPayloadKind.PrimaryInput
                    || transit.InputKind != PrimaryInputKind.CharcoalRefill)
                {
                    return false;
                }

                world.Automation.FilterRefillChargesByInstanceId[targetItem.InstanceId] = AutomationState.DefaultCarbonFilterCharges;
                return true;
            }

            // 5) Bancada de Embalagem recebe broto e embala automaticamente se houver saquinho e hasPower
            if (string.Equals(targetId, "packing_bench", StringComparison.Ordinal))
            {
                if (!hasPower
                    || transit.PayloadKind != ConveyorPayloadKind.ProductBatch
                    || transit.Batch.Stage == BatchStage.Packaged)
                {
                    return false;
                }

                if (world.Storage.EmptyZipPouches <= 0
                    || !StorageShelfAndInventoryRules.HasRoomInCategory(world.Storage, world.Batches, StorageCategory.ReadyToSell, 1))
                {
                    return false;
                }

                if (!StorageShelfAndInventoryRules.TryConsumeEmptyZipPouch(world.Storage))
                    return false;

                float packAcc = Math.Clamp(0.76f + infusionLv * 0.02f, 0f, 1f);
                ProductBatch packed = BasementSliceRules.PackageBatch(transit.Batch, packAcc);
                return StorageShelfAndInventoryRules.TryStoreBatchWithOverflow(world.Storage, world.Batches, packed);
            }

            // 6) Varal de Cura recebe broto cru e cura automaticamente se houver hasPower
            if (string.Equals(targetId, "curing_rack", StringComparison.Ordinal))
            {
                if (!hasPower
                    || transit.PayloadKind != ConveyorPayloadKind.ProductBatch
                    || transit.Batch.Stage != BatchStage.RawHarvest)
                {
                    return false;
                }

                if (!StorageShelfAndInventoryRules.HasRoomInCategory(world.Storage, world.Batches, StorageCategory.IntermediateStock, 1))
                    return false;

                float cureAcc = Math.Clamp(0.76f + infusionLv * 0.02f, 0f, 1f);
                bool hasCollectible = world.ClientLoyalty != null && world.ClientLoyalty.UnlockedCollectibles.Count > 0;
                ProductBatch cured = BasementSliceRules.RefineInCuringRack(transit.Batch, cureAcc, infusionLv, hasCollectible);
                return StorageShelfAndInventoryRules.TryStoreBatchWithOverflow(world.Storage, world.Batches, cured);
            }

            return false;
        }

        static void TryExecuteHopperDispatch(
            BasementWorldState world,
            in PlacedFurnitureItem sourceShelf,
            in PlacedFurnitureItem destItem,
            int potUpgradeLv,
            int infusionLv)
        {
            string destId = destItem.ItemId;

            // A) Funil conectado direto a Vaso vazio -> planta automático (consumindo Estante Geral primeiro!)
            if (string.Equals(destId, "pot_clay", StringComparison.Ordinal))
            {
                PotStationState pot = FindPot(world.Pots, destItem.InstanceId);
                if (pot == null || pot.Phase != PotPhase.Empty)
                    return;

                bool preferOrganic = world.Storage.OrganicSoilBags > 0;
                if (!StorageShelfAndInventoryRules.TryConsumePlantingInputs(
                    world.Storage,
                    world.Storage.SelectedPlantStrain,
                    preferOrganic,
                    out CannabisStrainId plantedStrain,
                    out bool usedOrganic))
                {
                    return;
                }

                bool usedFert = world.Storage.FertilizerPacks > 0
                                && StorageShelfAndInventoryRules.TryConsumePrimaryInputUnit(world.Storage, PrimaryInputKind.Fertilizer);
                float autoScore = Math.Clamp(0.75f + potUpgradeLv * 0.02f, 0f, 1f);
                pot.ApplyPlanting(autoScore, plantedStrain, usedOrganic, usedFert);
                return;
            }

            // B) Funil conectado direto a Filtro de Carvão precisando de refil
            if (string.Equals(destId, "carbon_filter", StringComparison.Ordinal))
            {
                int currentCharges = world.Automation.FilterRefillChargesByInstanceId.TryGetValue(destItem.InstanceId, out int c)
                    ? c
                    : AutomationState.DefaultCarbonFilterCharges;
                if (currentCharges < AutomationState.DefaultCarbonFilterCharges)
                    TryRefillCarbonFilter(world, destItem.InstanceId);
                return;
            }

            // C) Funil conectado direto a Bancada de Embalagem -> puxa broto (Geral primeiro!) e embala
            if (string.Equals(destId, "packing_bench", StringComparison.Ordinal))
            {
                if (world.Storage.EmptyZipPouches <= 0 || world.Batches == null || world.Batches.Count == 0)
                    return;

                int batchIdx = StorageShelfAndInventoryRules.FindBatchIndexWithGeneralPriority(
                    world.Batches,
                    b => b.Stage != BatchStage.Packaged,
                    b => (float)b.Stage * 100f + b.QualityScore);
                if (batchIdx < 0)
                    return;

                ProductBatch sourceBatch = world.Batches[batchIdx];
                if (!StorageShelfAndInventoryRules.HasRoomForStageTransition(world.Storage, world.Batches, sourceBatch, BatchStage.Packaged))
                    return;

                if (!StorageShelfAndInventoryRules.TryConsumeEmptyZipPouch(world.Storage))
                    return;

                float packAcc = Math.Clamp(0.76f + infusionLv * 0.02f, 0f, 1f);
                ProductBatch packed = BasementSliceRules.PackageBatch(sourceBatch, packAcc);
                if (StorageShelfAndInventoryRules.AssignBatchSlotWithOverflow(world.Storage, world.Batches, ref packed, replacingBatchId: sourceBatch.BatchId))
                    world.Batches[batchIdx] = packed;
                return;
            }

            // D) Funil conectado direto a Varal de Cura -> puxa broto RawHarvest (Geral primeiro!) e cura
            if (string.Equals(destId, "curing_rack", StringComparison.Ordinal))
            {
                if (world.Batches == null || world.Batches.Count == 0)
                    return;

                int batchIdx = StorageShelfAndInventoryRules.FindBatchIndexWithGeneralPriority(
                    world.Batches,
                    b => b.Stage == BatchStage.RawHarvest,
                    b => b.QualityScore);
                if (batchIdx < 0)
                    return;

                ProductBatch rawBatch = world.Batches[batchIdx];
                float cureAcc = Math.Clamp(0.76f + infusionLv * 0.02f, 0f, 1f);
                bool hasCollectible = world.ClientLoyalty != null && world.ClientLoyalty.UnlockedCollectibles.Count > 0;
                ProductBatch cured = BasementSliceRules.RefineInCuringRack(rawBatch, cureAcc, infusionLv, hasCollectible);
                if (StorageShelfAndInventoryRules.AssignBatchSlotWithOverflow(world.Storage, world.Batches, ref cured, replacingBatchId: rawBatch.BatchId))
                    world.Batches[batchIdx] = cured;
                return;
            }

            // E) Funil conectado a uma Esteira livre -> despacha 1 item/lote (sempre priorizando Estante Geral!)
            if (RoomGridRules.IsWalkOverLowConveyor(destId))
            {
                if (IsConveyorOccupied(world.Automation.TransitItems, destItem.InstanceId))
                    return;

                StorageCategory shelfCat = StorageShelfAndInventoryRules.GetShelfCategory(world.Storage, sourceShelf.InstanceId);

                if (shelfCat == StorageCategory.IntermediateStock
                    || (shelfCat == StorageCategory.General && HasUnpackagedBatch(world.Batches)))
                {
                    if (TryPullBatchToConveyor(world, destItem.InstanceId, b => b.Stage != BatchStage.Packaged))
                        return;
                }

                if (shelfCat == StorageCategory.PrimaryInputs || shelfCat == StorageCategory.General)
                {
                    if (TryPullPrimaryInputToConveyor(world, destItem.InstanceId))
                        return;
                }

                if (shelfCat == StorageCategory.ReadyToSell || shelfCat == StorageCategory.General)
                {
                    TryPullBatchToConveyor(world, destItem.InstanceId, b => b.Stage == BatchStage.Packaged);
                }
            }
        }

        static bool TryPullBatchToConveyor(
            BasementWorldState world,
            int conveyorInstanceId,
            Predicate<ProductBatch> match)
        {
            if (world.Batches == null || world.Batches.Count == 0)
                return false;

            int idx = StorageShelfAndInventoryRules.FindBatchIndexWithGeneralPriority(
                world.Batches,
                match,
                b => (float)b.Stage * 100f + b.QualityScore);
            if (idx < 0)
                return false;

            ProductBatch picked = world.Batches[idx];
            world.Batches.RemoveAt(idx);
            world.Automation.TransitItems.Add(new ConveyorTransitItem
            {
                ConveyorInstanceId = conveyorInstanceId,
                PayloadKind = ConveyorPayloadKind.ProductBatch,
                Batch = picked,
                Progress01 = 0f,
            });
            return true;
        }

        static bool TryPullPrimaryInputToConveyor(BasementWorldState world, int conveyorInstanceId)
        {
            PrimaryInputKind selectedSeed = StorageShelfAndInventoryRules.SeedInputForStrain(world.Storage.SelectedPlantStrain);
            PrimaryInputKind[] priorityOrder =
            {
                PrimaryInputKind.CharcoalRefill,
                selectedSeed,
                PrimaryInputKind.SeedBrisaVerde,
                PrimaryInputKind.OrganicSoilBag,
                PrimaryInputKind.SoilBag,
                PrimaryInputKind.EmptyZipPouch,
            };

            // Primeiro tenta puxar qualquer item que esteja na Estante Geral (prioridade absoluta da Estante Geral)
            for (int i = 0; i < priorityOrder.Length; i++)
            {
                PrimaryInputKind kind = priorityOrder[i];
                if (kind == PrimaryInputKind.CharcoalRefill && !AnyFilterNeedsRefill(world))
                    continue;

                if (world.Storage.GetGeneralPrimaryCount(kind) > 0
                    && StorageShelfAndInventoryRules.TryConsumePrimaryInputUnit(world.Storage, kind))
                {
                    world.Automation.TransitItems.Add(new ConveyorTransitItem
                    {
                        ConveyorInstanceId = conveyorInstanceId,
                        PayloadKind = ConveyorPayloadKind.PrimaryInput,
                        InputKind = kind,
                        Progress01 = 0f,
                    });
                    return true;
                }
            }

            // Em seguida puxa da estante dedicada
            for (int i = 0; i < priorityOrder.Length; i++)
            {
                PrimaryInputKind kind = priorityOrder[i];
                if (kind == PrimaryInputKind.CharcoalRefill && !AnyFilterNeedsRefill(world))
                    continue;

                if (world.Storage.GetPrimaryCount(kind) > 0
                    && StorageShelfAndInventoryRules.TryConsumePrimaryInputUnit(world.Storage, kind))
                {
                    world.Automation.TransitItems.Add(new ConveyorTransitItem
                    {
                        ConveyorInstanceId = conveyorInstanceId,
                        PayloadKind = ConveyorPayloadKind.PrimaryInput,
                        InputKind = kind,
                        Progress01 = 0f,
                    });
                    return true;
                }
            }

            return false;
        }

        static bool AnyFilterNeedsRefill(BasementWorldState world)
        {
            if (world?.PlacedItems == null || world.Automation == null)
                return false;

            for (int i = 0; i < world.PlacedItems.Count; i++)
            {
                PlacedFurnitureItem item = world.PlacedItems[i];
                if (!string.Equals(item.ItemId, "carbon_filter", StringComparison.Ordinal))
                    continue;

                if (world.Automation.FilterRefillChargesByInstanceId.TryGetValue(item.InstanceId, out int charges)
                    && charges < AutomationState.DefaultCarbonFilterCharges)
                {
                    return true;
                }
            }

            return false;
        }

        static bool HasUnpackagedBatch(IReadOnlyList<ProductBatch> batches)
        {
            if (batches == null)
                return false;

            for (int i = 0; i < batches.Count; i++)
            {
                if (batches[i].Stage != BatchStage.Packaged)
                    return true;
            }
            return false;
        }

        static bool IsConveyorOccupied(IReadOnlyList<ConveyorTransitItem> transits, int conveyorInstanceId)
        {
            if (transits == null)
                return false;

            for (int i = 0; i < transits.Count; i++)
            {
                if (transits[i] != null && transits[i].ConveyorInstanceId == conveyorInstanceId)
                    return true;
            }
            return false;
        }

        static void ReturnOrphanTransitItemToStorage(BasementWorldState world, ConveyorTransitItem transit)
        {
            if (world?.Storage == null || transit == null)
                return;

            if (transit.PayloadKind == ConveyorPayloadKind.PrimaryInput)
            {
                StorageShelfAndInventoryRules.TryAddPrimaryInputWithOverflow(
                    world.Storage,
                    world.Batches,
                    transit.InputKind,
                    1,
                    out _,
                    out _);
            }
            else if (transit.PayloadKind == ConveyorPayloadKind.ProductBatch)
            {
                StorageShelfAndInventoryRules.TryStoreBatchWithOverflow(world.Storage, world.Batches, transit.Batch);
            }
        }

        static bool IsSeedInput(PrimaryInputKind kind, out CannabisStrainId strain)
        {
            switch (kind)
            {
                case PrimaryInputKind.SeedBrisaVerde:
                    strain = CannabisStrainId.BrisaVerde;
                    return true;
                case PrimaryInputKind.SeedNevoaRoxa:
                    strain = CannabisStrainId.NevoaRoxa;
                    return true;
                case PrimaryInputKind.SeedAmbarLoFi:
                    strain = CannabisStrainId.AmbarLoFi;
                    return true;
                default:
                    strain = CannabisStrainId.BrisaVerde;
                    return false;
            }
        }

        static PotStationState FindPot(IReadOnlyList<PotStationState> pots, int instanceId)
        {
            if (pots == null)
                return null;
            for (int i = 0; i < pots.Count; i++)
            {
                if (pots[i] != null && pots[i].InstanceId == instanceId)
                    return pots[i];
            }
            return null;
        }

        static bool HasPlacedItemWithIdAndKind(IReadOnlyList<PlacedFurnitureItem> items, int instanceId, string itemId)
        {
            if (items == null)
                return false;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].InstanceId == instanceId && string.Equals(items[i].ItemId, itemId, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        static bool TryFindPlacedItemByInstanceId(IReadOnlyList<PlacedFurnitureItem> items, int instanceId, out PlacedFurnitureItem found)
        {
            if (items != null)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    if (items[i].InstanceId == instanceId)
                    {
                        found = items[i];
                        return true;
                    }
                }
            }
            found = default;
            return false;
        }

        static bool TryFindFloorItemAtCell(IReadOnlyList<PlacedFurnitureItem> items, GridCoord cell, out PlacedFurnitureItem found)
        {
            if (items != null)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    PlacedFurnitureItem item = items[i];
                    if (item.Layer != GridLayer.Floor)
                        continue;

                    RoomGridRules.ComputeRotatedFootprint(
                        item.BaseWidth,
                        item.BaseDepth,
                        item.QuarterTurnsClockwise,
                        out int w,
                        out int d);

                    if (RoomGridRules.FootprintsOverlap(item.Origin, w, d, cell, 1, 1))
                    {
                        found = item;
                        return true;
                    }
                }
            }

            found = default;
            return false;
        }
    }
}
