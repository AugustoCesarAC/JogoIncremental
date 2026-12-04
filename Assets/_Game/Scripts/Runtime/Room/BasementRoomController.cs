using System;
using System.Collections.Generic;
using JogoIncremental.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JogoIncremental
{
    /// <summary>
    /// Controlador espacial e sistêmico do Porão Inicial 6x6 ("O Brinquedo de 30 Segundos"):
    /// une a câmera isométrica FOV 25° + paredes Cutaway URP, a Matriz estilo The Sims jogável no mouse,
    /// o Boneco do Alquimista + Operador Téo caminhando até os móveis e o Palco 3D dos Mini-Games Especiais!
    /// Expõe APIs limpas para que tanto o mouse humano quanto a IA Playtester operem exatamente as mesmas regras.
    /// </summary>
    public sealed class BasementRoomController : MonoBehaviour
    {
        public const int RoomWidth = 6;
        public const int RoomDepth = 6;
        public const float BaseBreakerMaxWatts = 520f;
        public static readonly GridCoord DoorCell = new GridCoord(0, 0);

        sealed class PlacedStationVisual
        {
            public PlacedFurnitureItem Data;
            public BasementItemKind Kind;
            public GameObject Root;
            public Transform PlantDynamicVisual;
            public Renderer StatusBadgeRenderer;
        }

        [SerializeField] Camera roomCamera;
        [SerializeField] MiniSceneModalStage modalStage;

        readonly BasementWorldState _world = new BasementWorldState();
        readonly Dictionary<int, PlacedStationVisual> _visualsById = new Dictionary<int, PlacedStationVisual>();
        readonly List<CutawayWallDescriptor> _wallDescriptors = new List<CutawayWallDescriptor>();
        readonly List<Material> _wallMaterials = new List<Material>();
        readonly List<float> _wallCurrentHeights = new List<float>();

        Transform _roomGeometryRoot;
        Transform _alleyGeometryRoot;
        Transform _cassetteShelfRoot;
        Transform _itemsRoot;
        Transform _buildGhostRoot;
        Renderer _buildGhostRenderer;
        Light _mainWarmLight;

        Bootstrap _bootstrap;
        AlchemistAvatarView _playerAvatar;
        AlchemistAvatarView _operatorAvatar;
        AlchemistAvatarView _alleyClientAvatar;

        int _nextInstanceId = 1;
        int _nextBatchId = 1;
        int _nextOrderId = 1;

        float _cameraYawDeg = IsometricCameraAndCutawayRules.DefaultBaseYawDegrees;
        float _targetCameraYawDeg = IsometricCameraAndCutawayRules.DefaultBaseYawDegrees;
        float _cameraBoomMeters = 12.2f;
        Vec2 _currentCameraFocusXZ = new Vec2(3f, 3f);
        bool _isInAlleyScreen;

        bool _isBuildMode;
        BasementItemKind _selectedBuildKind = BasementItemKind.ClayPot;
        int _selectedBuildRotation;

        bool _breakerTripped;
        int _playerModalStationId;
        float _operatorWorkTimer;
        OperatorTaskDecision _activeOperatorTask;
        CraftGrade _bestManualGradeAchieved = CraftGrade.C;
        RoomRiskSnapshot _latestRiskSnapshot;

        public BasementWorldState World => _world;
        public MiniSceneModalStage ModalStage => modalStage;
        public RoomRiskSnapshot LatestRisk => _latestRiskSnapshot;
        public bool IsBuildMode => _isBuildMode;
        public bool IsInAlleyScreen => _isInAlleyScreen;
        public BasementItemKind SelectedBuildKind => _selectedBuildKind;
        public int SelectedBuildRotation => _selectedBuildRotation;
        public bool IsBreakerTripped => _breakerTripped;
        public CraftGrade BestManualGradeAchieved => _bestManualGradeAchieved;
        public bool IsMouseOverHudUi { get; set; }

        public event Action StateChanged;
        public event Action<string, CraftGrade> BatchProduced;
        public event Action<int, int> OrderDelivered;
        public event Action<int, int> AlleySaleCompleted;
        public event Action<int, int> PrestigeExecuted;
        public event Action<string> TalentUnlocked;
        public event Action<CraftGrade> OperatorUsedTemplate;

        void Start()
        {
            InitializeRoomIfNeeded();
        }

        public void InitializeRoomIfNeeded()
        {
            if (_roomGeometryRoot != null)
                return;

            if (roomCamera == null)
                roomCamera = Camera.main;

            _bootstrap = FindAnyObjectByType<Bootstrap>();
            if (_bootstrap != null && _bootstrap.CurrentSave != null)
            {
                _world.PrestigeCount = _bootstrap.CurrentSave.PrestigeCount;
                _world.AlchemySeals = _bootstrap.CurrentSave.AlchemySeals;
                if (_bootstrap.CurrentSave.UnlockedTalentIds != null)
                {
                    foreach (string t in _bootstrap.CurrentSave.UnlockedTalentIds)
                        _world.UnlockedTalents.Add(t);
                }
            }

            if (modalStage == null)
            {
                modalStage = GetComponentInChildren<MiniSceneModalStage>();
                if (modalStage == null)
                {
                    var stageGo = new GameObject("MiniSceneModalStage");
                    stageGo.transform.SetParent(transform, false);
                    modalStage = stageGo.AddComponent<MiniSceneModalStage>();
                }
            }

            BuildRoomDioramaGeometry();
            BuildAlleyDioramaGeometry();

            var playerGo = new GameObject("AlchemistPlayerAvatar");
            playerGo.transform.SetParent(transform, false);
            playerGo.transform.position = CellToWorldCenter(new GridCoord(1, 1));
            _playerAvatar = playerGo.AddComponent<AlchemistAvatarView>();
            _playerAvatar.BuildVisuals(isOperatorHelper: false);

            modalStage.InitializeStage(onMicroActionPulse: () => _playerAvatar.PulseHandsFromModalAction());
            BuildPlacementGhost();

            int startCash = GrimoirePrestigeRules.StartingCashForRun(_world.UnlockedTalents);
            _world.MoneyDollars = startCash;
            _world.RunNetWorthEarnedDollars = startCash;
            PlaceItemInternal(BasementItemKind.ClayPot, new GridCoord(2, 2), quarterTurns: 0, freeStarter: true);
            PlaceItemInternal(BasementItemKind.PackingBench, new GridCoord(4, 4), quarterTurns: 2, freeStarter: true);
            RebuildCassetteTrophies();

            EnsureActivePhoneOrders();
            RefreshRisksAndSynergies();
            UpdateIsometricCamera(0f, snapImmediate: true);
            StateChanged?.Invoke();
        }

        void Update()
        {
            if (_roomGeometryRoot == null)
                return;

            float dt = Time.deltaTime;
            HandleHotkeysAndRoomMouse(dt);
            TickPotsAndOperator(dt);
            RefreshRisksAndSynergies();
            UpdateIsometricCamera(dt, snapImmediate: false);
        }

        // =====================================================================
        // API PÚBLICA LIMPA (USADA PELA HUD, MOUSE HUMANO E IA PLAYTESTER!)
        // =====================================================================
        public void RotateCameraQuarterTurn(int direction)
        {
            _targetCameraYawDeg += direction >= 0 ? 90f : -90f;
        }

        public void SetBuildMode(bool active, BasementItemKind? selectKind = null)
        {
            if (selectKind.HasValue)
                _selectedBuildKind = selectKind.Value;
            _isBuildMode = active;
            if (_buildGhostRoot != null)
                _buildGhostRoot.gameObject.SetActive(active);
            StateChanged?.Invoke();
        }

        public void RotateSelectedBuildItem()
        {
            _selectedBuildRotation = RoomGridRules.NormalizeQuarterTurns(_selectedBuildRotation + 1);
        }

        public bool TryBuyAndPlaceItem(BasementItemKind kind, GridCoord origin, int quarterTurns, out string refusalKey)
        {
            BasementItemSpec spec = BasementCatalog.GetSpec(kind);
            if (_world.MoneyDollars < spec.CostDollars)
            {
                refusalKey = "ui.not_enough_money";
                return false;
            }

            PlacedFurnitureItem candidate = spec.ToPlacedItem(_nextInstanceId, origin, quarterTurns);
            if (!RoomGridRules.CanPlaceItem(RoomWidth, RoomDepth, DoorCell, in candidate, _world.PlacedItems, out refusalKey))
                return false;

            _world.MoneyDollars -= spec.CostDollars;
            PlaceItemInternal(kind, origin, quarterTurns, freeStarter: false);
            RefreshRisksAndSynergies();
            StateChanged?.Invoke();
            return true;
        }

        public bool TryResetBreaker()
        {
            if (!_breakerTripped)
                return false;

            // Se ainda estiver com excesso crônico de Watts, desliga 1 lâmpada excedente ou concede folga de fusível reforçado (+260W)
            _extraFuseCapacityWatts += 280f;
            _breakerTripped = false;
            if (_mainWarmLight != null)
                _mainWarmLight.intensity = 2.8f;

            _playerAvatar.CommandWalkAndWork(
                CellToWorldCenter(new GridCoord(0, 2)),
                new Vector3(-0.4f, 1.2f, 2.5f),
                AvatarWorkPose.StandingBench);
            RefreshRisksAndSynergies();
            StateChanged?.Invoke();
            return true;
        }

        float _extraFuseCapacityWatts;
        public float CurrentBreakerCapacityWatts =>
            BaseBreakerMaxWatts + _extraFuseCapacityWatts + GrimoirePrestigeRules.ExtraBreakerWattsFromTalents(_world.UnlockedTalents);

        public void SetAlleyScreen(bool showAlley)
        {
            if (showAlley && _isBuildMode)
                SetBuildMode(false);
            _isInAlleyScreen = showAlley;
            StateChanged?.Invoke();
        }

        public bool StartAlleyHandoffForOrder(int orderIndex)
        {
            if (orderIndex < 0 || orderIndex >= _world.ActiveOrders.Count)
                return false;

            ClientPhoneOrder order = _world.ActiveOrders[orderIndex];
            int packedCount = 0;
            for (int i = 0; i < _world.Batches.Count; i++)
            {
                if (_world.Batches[i].Stage == BatchStage.Packaged)
                    packedCount++;
            }
            if (packedCount < order.RequiredCount)
                return false;

            SetAlleyScreen(true);
            int targetOrderId = order.OrderId;
            modalStage.OpenMiniGame(ModalMiniGameMode.AlleyHandoff, CraftGrade.SPlus, acc =>
            {
                int idxNow = _world.ActiveOrders.FindIndex(o => o.OrderId == targetOrderId);
                if (idxNow >= 0 && TryDeliverPhoneOrderInternal(idxNow, isAlleyDirectSale: true, out int earned))
                {
                    AlleySaleCompleted?.Invoke(targetOrderId, earned);
                }
                StateChanged?.Invoke();
            });
            StateChanged?.Invoke();
            return true;
        }

        public bool TryUnlockGrimoireTalent(string talentId)
        {
            int seals = _world.AlchemySeals;
            if (!GrimoirePrestigeRules.TryUnlockTalent(_world.UnlockedTalents, ref seals, talentId))
                return false;

            _world.AlchemySeals = seals;
            SyncSaveWithWorld("talento grimorio");
            RefreshRisksAndSynergies();
            TalentUnlocked?.Invoke(talentId);
            StateChanged?.Invoke();
            return true;
        }

        public bool TryExecutePrestige(out int earnedSeals)
        {
            earnedSeals = GrimoirePrestigeRules.CalculateEarnedSeals(
                _world.RunNetWorthEarnedDollars,
                discoveredRecipesCount: 1,
                loyalVipClientsCount: _world.HasHiredOperator ? 1 : 0,
                currentPrestigeCount: _world.PrestigeCount);

            if (earnedSeals <= 0)
                return false;

            if (modalStage != null && modalStage.IsOpen)
                modalStage.CloseModal();

            _world.AlchemySeals += earnedSeals;
            _world.PrestigeCount++;
            _isInAlleyScreen = false;
            _isBuildMode = false;
            _breakerTripped = false;
            _extraFuseCapacityWatts = 0f;
            _playerModalStationId = 0;
            _activeOperatorTask = default;
            _world.HasHiredOperator = false;
            _world.StreetHeat01 = 0f;

            if (_operatorAvatar != null)
            {
                Destroy(_operatorAvatar.gameObject);
                _operatorAvatar = null;
            }

            foreach (KeyValuePair<int, PlacedStationVisual> kv in _visualsById)
            {
                if (kv.Value.Root != null)
                    Destroy(kv.Value.Root);
            }
            _visualsById.Clear();
            _world.PlacedItems.Clear();
            _world.Pots.Clear();
            _world.Batches.Clear();
            _world.ActiveOrders.Clear();

            int startCash = GrimoirePrestigeRules.StartingCashForRun(_world.UnlockedTalents);
            _world.MoneyDollars = startCash;
            _world.RunNetWorthEarnedDollars = startCash;
            if (_mainWarmLight != null)
                _mainWarmLight.intensity = 2.8f;

            PlaceItemInternal(BasementItemKind.ClayPot, new GridCoord(2, 2), quarterTurns: 0, freeStarter: true);
            PlaceItemInternal(BasementItemKind.PackingBench, new GridCoord(4, 4), quarterTurns: 2, freeStarter: true);
            EnsureActivePhoneOrders();
            RebuildCassetteTrophies();
            RefreshRisksAndSynergies();

            SyncSaveWithWorld("prestigio");
            PrestigeExecuted?.Invoke(_world.PrestigeCount, earnedSeals);
            StateChanged?.Invoke();
            return true;
        }

        public bool TryHireOperator()
        {
            if (_world.HasHiredOperator || _world.MoneyDollars < BasementSliceRules.HireCostDollars)
                return false;

            _world.MoneyDollars -= BasementSliceRules.HireCostDollars;
            _world.HasHiredOperator = true;

            if (_operatorAvatar == null)
            {
                var opGo = new GameObject("BotanistOperator_Teo");
                opGo.transform.SetParent(transform, false);
                opGo.transform.position = CellToWorldCenter(DoorCell);
                _operatorAvatar = opGo.AddComponent<AlchemistAvatarView>();
                _operatorAvatar.BuildVisuals(isOperatorHelper: true);
            }

            StateChanged?.Invoke();
            return true;
        }

        public bool TryDeliverPhoneOrder(int orderIndex, out int earnedDollars) =>
            TryDeliverPhoneOrderInternal(orderIndex, isAlleyDirectSale: false, out earnedDollars);

        bool TryDeliverPhoneOrderInternal(int orderIndex, bool isAlleyDirectSale, out int earnedDollars)
        {
            earnedDollars = 0;
            if (orderIndex < 0 || orderIndex >= _world.ActiveOrders.Count)
                return false;

            ClientPhoneOrder order = _world.ActiveOrders[orderIndex];
            var selectedPacks = new List<ProductBatch>(order.RequiredCount);

            // Escolhe os melhores pacotes embalados disponíveis para maximizar pagamento e gorjeta!
            for (int n = 0; n < order.RequiredCount; n++)
            {
                int bestIdx = -1;
                float bestScore = -1f;
                for (int i = 0; i < _world.Batches.Count; i++)
                {
                    if (_world.Batches[i].Stage != BatchStage.Packaged)
                        continue;
                    bool alreadyPicked = false;
                    for (int s = 0; s < selectedPacks.Count; s++)
                    {
                        if (selectedPacks[s].BatchId == _world.Batches[i].BatchId)
                        {
                            alreadyPicked = true;
                            break;
                        }
                    }
                    if (!alreadyPicked && _world.Batches[i].QualityScore > bestScore)
                    {
                        bestScore = _world.Batches[i].QualityScore;
                        bestIdx = i;
                    }
                }

                if (bestIdx < 0)
                    return false;

                selectedPacks.Add(_world.Batches[bestIdx]);
            }

            for (int s = 0; s < selectedPacks.Count; s++)
            {
                int id = selectedPacks[s].BatchId;
                _world.Batches.RemoveAll(b => b.BatchId == id);
            }

            int basePayout = BasementSliceRules.CalculateOrderPayoutDollars(order, selectedPacks);
            float mult = GrimoirePrestigeRules.VipPayoutBonusMultiplier(_world.UnlockedTalents, _world.PrestigeCount);
            if (isAlleyDirectSale)
                mult *= GrimoirePrestigeRules.StreetDirectSaleMultiplier;

            earnedDollars = Mathf.Max(1, Mathf.RoundToInt(basePayout * mult));
            _world.MoneyDollars += earnedDollars;
            _world.RunNetWorthEarnedDollars += earnedDollars;
            _world.StreetHeat01 = Mathf.Clamp01(_world.StreetHeat01 + (isAlleyDirectSale ? 0.11f : 0.07f));

            _world.ActiveOrders.RemoveAt(orderIndex);
            EnsureActivePhoneOrders();
            SyncSaveWithWorld("autosave");

            OrderDelivered?.Invoke(order.OrderId, earnedDollars);
            StateChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Inicia a dupla camada: manda o boneco caminhar até a frente do móvel e abre o Modal 3D correspondente!
        /// </summary>
        public bool InteractWithStationInstance(int instanceId)
        {
            if (!_visualsById.TryGetValue(instanceId, out PlacedStationVisual station))
                return false;

            if (_breakerTripped)
                return TryResetBreaker();

            GridCoord frontCell = RoomGridRules.ComputeInteractionCell(in station.Data);
            Vector3 frontWorld = CellToWorldCenter(frontCell);
            Vector3 stationWorld = station.Root.transform.position;

            switch (station.Kind)
            {
                case BasementItemKind.ClayPot:
                {
                    PotStationState pot = FindPotState(instanceId);
                    if (pot == null)
                        return false;

                    if (pot.Phase == PotPhase.Empty)
                    {
                        _playerModalStationId = instanceId;
                        _playerAvatar.CommandWalkAndWork(frontWorld, stationWorld, AvatarWorkPose.CrouchingLowPot);
                        modalStage.OpenMiniGame(ModalMiniGameMode.PotPlant, CraftGrade.B, acc =>
                        {
                            pot.ApplyPlanting(acc);
                            RefreshStationBadge(station);
                            StateChanged?.Invoke();

                            // Encadeia automaticamente a 1ª Rega já no começo, logo após plantar e fechar as terrinhas!
                            if (pot.Phase == PotPhase.NeedsInitialWater)
                            {
                                _playerModalStationId = instanceId;
                                modalStage.OpenMiniGame(
                                    ModalMiniGameMode.PotWater,
                                    CraftGrade.B,
                                    waterAcc =>
                                    {
                                        _playerModalStationId = 0;
                                        pot.ApplyWatering(waterAcc);
                                        _playerAvatar.ClearWorkPose();
                                        RefreshStationBadge(station);
                                        StateChanged?.Invoke();
                                    },
                                    isInitialSeedWatering: true);
                                StateChanged?.Invoke();
                            }
                            else
                            {
                                _playerModalStationId = 0;
                                _playerAvatar.ClearWorkPose();
                            }
                        });
                        StateChanged?.Invoke();
                        return true;
                    }

                    if (pot.IsWaitingForWater)
                    {
                        bool initialWater = pot.Phase == PotPhase.NeedsInitialWater;
                        _playerModalStationId = instanceId;
                        _playerAvatar.CommandWalkAndWork(frontWorld, stationWorld, AvatarWorkPose.CrouchingLowPot);
                        modalStage.OpenMiniGame(
                            ModalMiniGameMode.PotWater,
                            CraftGrade.B,
                            acc =>
                            {
                                _playerModalStationId = 0;
                                pot.ApplyWatering(acc);
                                _playerAvatar.ClearWorkPose();
                                RefreshStationBadge(station);
                                StateChanged?.Invoke();
                            },
                            isInitialSeedWatering: initialWater);
                        StateChanged?.Invoke();
                        return true;
                    }

                    if (pot.Phase == PotPhase.ReadyToHarvest)
                    {
                        _playerModalStationId = instanceId;
                        _playerAvatar.CommandWalkAndWork(frontWorld, stationWorld, AvatarWorkPose.CrouchingLowPot);
                        modalStage.OpenMiniGame(ModalMiniGameMode.PotHarvest, CraftGrade.B, acc =>
                        {
                            _playerModalStationId = 0;
                            bool hasGolden = _world.UnlockedTalents.Contains(GrimoirePrestigeRules.TalentGoldenZone);
                            int countBefore = _world.Batches.Count;
                            int added = BasementSliceRules.HarvestPotToBuds(
                                pot,
                                ref _nextBatchId,
                                acc,
                                hasGolden,
                                _world.Batches,
                                BasementSliceRules.HarvestBudsPerPot);
                            if (added > 0 && countBefore < _world.Batches.Count)
                            {
                                CraftGrade g = _world.Batches[countBefore].Grade;
                                RecordManualGrade(g);
                                BatchProduced?.Invoke("harvest", g);
                            }
                            _playerAvatar.ClearWorkPose();
                            RefreshStationBadge(station);
                            StateChanged?.Invoke();
                        });
                        StateChanged?.Invoke();
                        return true;
                    }
                    return false;
                }

                case BasementItemKind.CuringRack:
                {
                    int batchIdx = FindBatchIndexInStage(BatchStage.RawHarvest);
                    if (batchIdx < 0)
                        return false;

                    _playerModalStationId = instanceId;
                    _playerAvatar.CommandWalkAndWork(frontWorld, stationWorld, AvatarWorkPose.StandingBench);
                    modalStage.OpenMiniGame(ModalMiniGameMode.CuringRack, CraftGrade.A, acc =>
                    {
                        _playerModalStationId = 0;
                        int curedCount = 0;
                        CraftGrade bestCured = CraftGrade.C;
                        for (int k = 0; k < BasementSliceRules.MaxBudsPerRefinementCycle; k++)
                        {
                            int idxNow = FindBatchIndexInStage(BatchStage.RawHarvest);
                            if (idxNow < 0)
                                break;
                            ProductBatch cured = BasementSliceRules.RefineInCuringRack(_world.Batches[idxNow], acc);
                            _world.Batches[idxNow] = cured;
                            if (cured.Grade > bestCured)
                                bestCured = cured.Grade;
                            curedCount++;
                        }
                        if (curedCount > 0)
                        {
                            RecordManualGrade(bestCured);
                            BatchProduced?.Invoke("cure", bestCured);
                        }
                        _playerAvatar.ClearWorkPose();
                        StateChanged?.Invoke();
                    });
                    StateChanged?.Invoke();
                    return true;
                }

                case BasementItemKind.TerpeneInfuser:
                {
                    int batchIdx = FindBatchIndexInStage(BatchStage.Cured);
                    if (batchIdx < 0)
                        return false;

                    _playerModalStationId = instanceId;
                    _playerAvatar.CommandWalkAndWork(frontWorld, stationWorld, AvatarWorkPose.StandingBench);
                    modalStage.OpenMiniGame(ModalMiniGameMode.TerpeneInfuser, CraftGrade.SPlus, acc =>
                    {
                        _playerModalStationId = 0;
                        bool hasGolden = _world.UnlockedTalents.Contains(GrimoirePrestigeRules.TalentGoldenZone);
                        bool allowSPlus = acc >= (hasGolden ? 0.88f : 0.94f);
                        int infusedCount = 0;
                        CraftGrade bestInfused = CraftGrade.C;
                        for (int k = 0; k < BasementSliceRules.MaxBudsPerRefinementCycle; k++)
                        {
                            int idxNow = FindBatchIndexInStage(BatchStage.Cured);
                            if (idxNow < 0)
                                break;
                            ProductBatch infused = BasementSliceRules.RefineInTerpeneInfuser(_world.Batches[idxNow], acc, allowSPlus);
                            _world.Batches[idxNow] = infused;
                            if (infused.Grade > bestInfused)
                                bestInfused = infused.Grade;
                            infusedCount++;
                        }
                        if (infusedCount > 0)
                        {
                            RecordManualGrade(bestInfused);
                            BatchProduced?.Invoke("infuse", bestInfused);
                        }
                        _playerAvatar.ClearWorkPose();
                        StateChanged?.Invoke();
                    });
                    StateChanged?.Invoke();
                    return true;
                }

                case BasementItemKind.PackingBench:
                {
                    int batchIdx = FindBestPackableBatchIndex();
                    if (batchIdx < 0)
                        return false;

                    CraftGrade ceil = _world.Batches[batchIdx].AllowedCeiling;
                    int tableBuds = Mathf.Clamp(CountPackableBuds(), 1, 5);
                    _playerModalStationId = instanceId;
                    _playerAvatar.CommandWalkAndWork(frontWorld, stationWorld, AvatarWorkPose.StandingBench);
                    modalStage.OpenMiniGame(
                        ModalMiniGameMode.PackingBench,
                        ceil,
                        onCompletedWithAccuracy01: _ =>
                        {
                            _playerModalStationId = 0;
                            _playerAvatar.ClearWorkPose();
                            StateChanged?.Invoke();
                        },
                        isInitialSeedWatering: false,
                        budsOnTableCount: tableBuds,
                        onSinglePackCompleted: singleAcc =>
                        {
                            int idxNow = FindBestPackableBatchIndex();
                            if (idxNow >= 0)
                            {
                                ProductBatch packed = BasementSliceRules.PackageBatch(_world.Batches[idxNow], singleAcc);
                                _world.Batches[idxNow] = packed;
                                RecordManualGrade(packed.Grade);
                                BatchProduced?.Invoke("pack", packed.Grade);
                                StateChanged?.Invoke();
                            }
                        });
                    StateChanged?.Invoke();
                    return true;
                }
            }

            return false;
        }

        // =====================================================================
        // LOOP DE CRESCIMENTO, OPERADOR TÉO, RISCOS E CONTROLES NO MOUSE
        // =====================================================================
        void HandleHotkeysAndRoomMouse(float dt)
        {
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.escapeKey.wasPressedThisFrame)
                {
                    if (modalStage != null && modalStage.IsOpen)
                    {
                        modalStage.CloseModal();
                        _playerAvatar.ClearWorkPose();
                        StateChanged?.Invoke();
                        return;
                    }
                    if (_isBuildMode)
                        SetBuildMode(false);
                }

                if (kb.qKey.wasPressedThisFrame) RotateCameraQuarterTurn(-1);
                if (kb.eKey.wasPressedThisFrame) RotateCameraQuarterTurn(1);
                if (kb.vKey.wasPressedThisFrame && (modalStage == null || !modalStage.IsOpen))
                    SetAlleyScreen(!_isInAlleyScreen);
                if (kb.bKey.wasPressedThisFrame && (modalStage == null || !modalStage.IsOpen))
                    SetBuildMode(!_isBuildMode);
                if (kb.rKey.wasPressedThisFrame && _isBuildMode)
                    RotateSelectedBuildItem();
            }

            if (modalStage != null && modalStage.IsOpen)
                return;

            Mouse mouse = Mouse.current;
            if (mouse == null || roomCamera == null || IsMouseOverHudUi)
                return;

            Ray ray = roomCamera.ScreenPointToRay(mouse.position.ReadValue());

            if (_isBuildMode)
            {
                if (mouse.rightButton.wasPressedThisFrame)
                    RotateSelectedBuildItem();

                Plane floorPlane = new Plane(Vector3.up, Vector3.zero);
                if (floorPlane.Raycast(ray, out float dist))
                {
                    Vector3 hit = ray.GetPoint(dist);
                    GridCoord cell = WorldToCell(hit);
                    UpdateBuildGhostVisual(cell);

                    if (mouse.leftButton.wasPressedThisFrame)
                        TryBuyAndPlaceItem(_selectedBuildKind, cell, _selectedBuildRotation, out _);
                }
                return;
            }

            // Zoom suave no scroll fora do modal
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f)
                _cameraBoomMeters = Mathf.Clamp(_cameraBoomMeters - Mathf.Sign(scroll) * 0.75f, 8.5f, 16.5f);

            // Clique 100% no mouse nas estações, no cliente do Beco Chuvoso ou no quadro de disjuntores!
            if (mouse.leftButton.wasPressedThisFrame && Physics.Raycast(ray, out RaycastHit hitInfo, 60f))
            {
                if (hitInfo.transform != null && hitInfo.transform.name == "BreakerBoxInteractive")
                {
                    TryResetBreaker();
                    return;
                }

                if (_alleyClientAvatar != null
                    && (hitInfo.transform == _alleyClientAvatar.transform || hitInfo.transform.IsChildOf(_alleyClientAvatar.transform)))
                {
                    StartAlleyHandoffForOrder(0);
                    return;
                }

                foreach (KeyValuePair<int, PlacedStationVisual> kv in _visualsById)
                {
                    if (hitInfo.transform == kv.Value.Root.transform || hitInfo.transform.IsChildOf(kv.Value.Root.transform))
                    {
                        InteractWithStationInstance(kv.Key);
                        return;
                    }
                }
            }
        }

        void TickPotsAndOperator(float dt)
        {
            _world.StreetHeat01 = Mathf.MoveTowards(_world.StreetHeat01, 0f, dt * 0.008f);

            bool radioBoost = _world.HasLoFiRadioBoost();
            _playerAvatar.SetSpeedBoost(radioBoost);
            if (_operatorAvatar != null)
                _operatorAvatar.SetSpeedBoost(radioBoost);

            if (_breakerTripped)
                return;

            for (int i = 0; i < _world.Pots.Count; i++)
            {
                PotStationState pot = _world.Pots[i];
                if (_visualsById.TryGetValue(pot.InstanceId, out PlacedStationVisual vis))
                {
                    PotPhase before = pot.Phase;
                    bool waitingBefore = pot.IsWaitingForWater;
                    bool lampNear = _world.HasNearbyLamp(vis.Data.Origin);
                    pot.TickGrowth(dt, lampNear);

                    UpdatePotPlantScaleAndBadge(vis, pot);
                    if (before != pot.Phase || waitingBefore != pot.IsWaitingForWater)
                        StateChanged?.Invoke();
                }
            }

            if (_world.HasHiredOperator && _operatorAvatar != null)
                TickBotanistOperator(dt, radioBoost);
        }

        void TickBotanistOperator(float dt, bool radioBoost)
        {
            int lockedStationId = (modalStage != null && modalStage.IsOpen) ? _playerModalStationId : 0;
            if (lockedStationId == 0)
                _playerModalStationId = 0;

            // Se o jogador abriu o Modal justamente na estação que o operador estava indo operar, o operador cede a vez!
            if (lockedStationId != 0
                && (_activeOperatorTask.TargetPotInstanceId == lockedStationId
                    || _activeOperatorTask.TargetStationInstanceId == lockedStationId))
            {
                _activeOperatorTask = default;
                _operatorAvatar.ClearWorkPose();
                return;
            }

            if (_activeOperatorTask.Kind == OperatorTaskKind.None)
            {
                _activeOperatorTask = _world.DecideNextOperatorTask(lockedStationId);
                if (_activeOperatorTask.Kind == OperatorTaskKind.None)
                {
                    _operatorAvatar.ClearWorkPose();
                    return;
                }

                int stationId = _activeOperatorTask.TargetPotInstanceId != 0
                    ? _activeOperatorTask.TargetPotInstanceId
                    : _activeOperatorTask.TargetStationInstanceId;

                if (_visualsById.TryGetValue(stationId, out PlacedStationVisual st))
                {
                    GridCoord front = RoomGridRules.ComputeInteractionCell(in st.Data);
                    AvatarWorkPose pose = st.Kind == BasementItemKind.ClayPot
                        ? AvatarWorkPose.CrouchingLowPot
                        : AvatarWorkPose.StandingBench;
                    _operatorAvatar.CommandWalkAndWork(CellToWorldCenter(front), st.Root.transform.position, pose);
                    _operatorWorkTimer = radioBoost ? 1.6f : 2.2f;
                }
                else
                {
                    _activeOperatorTask = default;
                }
                return;
            }

            if (_operatorAvatar.IsMoving)
                return;

            _operatorWorkTimer -= dt;
            if (_operatorWorkTimer > 0f)
                return;

            ExecuteCompletedOperatorTask(_activeOperatorTask);
            _activeOperatorTask = default;
            _operatorAvatar.ClearWorkPose();
            StateChanged?.Invoke();
        }

        void ExecuteCompletedOperatorTask(OperatorTaskDecision task)
        {
            bool hasTemplate = _world.UnlockedTalents.Contains(GrimoirePrestigeRules.TalentAlchemistTemplate);
            CraftGrade ceiling = InstalledStationCeiling();
            CraftGrade opGrade = GrimoirePrestigeRules.ResolveOperatorOutputGrade(_bestManualGradeAchieved, ceiling, hasTemplate, operatorSkillLevel: 2);
            float opAcc = opGrade switch
            {
                CraftGrade.SPlus => 0.99f,
                CraftGrade.S => 0.95f,
                CraftGrade.A => 0.90f,
                CraftGrade.B => 0.82f,
                _ => 0.68f,
            };

            if (hasTemplate && _bestManualGradeAchieved >= CraftGrade.B)
                OperatorUsedTemplate?.Invoke(opGrade);

            switch (task.Kind)
            {
                case OperatorTaskKind.PlantPot:
                    FindPotState(task.TargetPotInstanceId)?.ApplyPlanting(opAcc);
                    break;
                case OperatorTaskKind.WaterPot:
                    FindPotState(task.TargetPotInstanceId)?.ApplyWatering(opAcc);
                    break;
                case OperatorTaskKind.HarvestPot:
                {
                    PotStationState pot = FindPotState(task.TargetPotInstanceId);
                    if (pot != null && pot.Phase == PotPhase.ReadyToHarvest)
                    {
                        BasementSliceRules.HarvestPotToBuds(
                            pot,
                            ref _nextBatchId,
                            opAcc,
                            hasGoldenZoneTalent: false,
                            _world.Batches,
                            BasementSliceRules.HarvestBudsPerPot);
                    }
                    break;
                }
                case OperatorTaskKind.CureBatch:
                {
                    for (int k = 0; k < BasementSliceRules.MaxBudsPerRefinementCycle; k++)
                    {
                        int idx = _world.Batches.FindIndex(b => b.Stage == BatchStage.RawHarvest);
                        if (idx < 0)
                            break;
                        _world.Batches[idx] = BasementSliceRules.RefineInCuringRack(_world.Batches[idx], opAcc);
                    }
                    break;
                }
                case OperatorTaskKind.PackBatch:
                {
                    int idx = _world.Batches.FindIndex(b => b.BatchId == task.TargetBatchId && b.Stage != BatchStage.Packaged);
                    if (idx >= 0)
                        _world.Batches[idx] = BasementSliceRules.PackageBatch(_world.Batches[idx], opAcc);
                    break;
                }
            }
        }

        void RefreshRisksAndSynergies()
        {
            _latestRiskSnapshot = BasementSliceRules.EvaluateBasementRisk(
                _world.PlacedItems,
                _world.Pots,
                CurrentBreakerCapacityWatts,
                _world.StreetHeat01);

            if (!_breakerTripped && _latestRiskSnapshot.ActiveAlert == CozyRiskAlert.BreakerTripped)
            {
                _breakerTripped = true;
                if (_mainWarmLight != null)
                    _mainWarmLight.intensity = 0.35f; // Fica só o luar azulado da chuva até religar o disjuntor!
                StateChanged?.Invoke();
            }
        }

        // =====================================================================
        // CONSTRUÇÃO GEOMÉTRICA DO DIORAMA 6x6 + MÓVEIS ESTILIZADOS LO-FI
        // =====================================================================
        void BuildRoomDioramaGeometry()
        {
            _roomGeometryRoot = new GameObject("BasementDiorama6x6").transform;
            _roomGeometryRoot.SetParent(transform, false);

            _itemsRoot = new GameObject("PlacedGridItems").transform;
            _itemsRoot.SetParent(transform, false);

            Material tileA = LoFiMaterialPalette.GetLit("FloorTileA", new Color(0.20f, 0.18f, 0.17f), 0.22f);
            Material tileB = LoFiMaterialPalette.GetLit("FloorTileB", new Color(0.24f, 0.21f, 0.19f), 0.25f);

            for (int z = 0; z < RoomDepth; z++)
            {
                for (int x = 0; x < RoomWidth; x++)
                {
                    Material mat = ((x + z) & 1) == 0 ? tileA : tileB;
                    LoFiMaterialPalette.CreateStyledPrimitive(
                        PrimitiveType.Cube, $"Tile_{x}_{z}", _roomGeometryRoot,
                        new Vector3(x + 0.5f, -0.05f, z + 0.5f), new Vector3(0.98f, 0.10f, 0.98f), mat, keepCollider: true);
                }
            }

            // 4 paredes com shader IsometricCutawayLit (abaixam automaticamente quando voltadas p/ câmera!)
            Color brickDark = new Color(0.19f, 0.20f, 0.25f, 1f);
            AddCutawayWall("Wall_South", new Vector3(3f, 1.4f, -0.08f), new Vector3(6.2f, 2.8f, 0.16f),
                new Vec2(0f, 0f), new Vec2(6f, 0f), new Vec2(0f, -1f), brickDark);
            AddCutawayWall("Wall_North", new Vector3(3f, 1.4f, 6.08f), new Vector3(6.2f, 2.8f, 0.16f),
                new Vec2(0f, 6f), new Vec2(6f, 6f), new Vec2(0f, 1f), brickDark);
            AddCutawayWall("Wall_West", new Vector3(-0.08f, 1.4f, 3f), new Vector3(0.16f, 2.8f, 6.2f),
                new Vec2(0f, 0f), new Vec2(0f, 6f), new Vec2(-1f, 0f), brickDark);
            AddCutawayWall("Wall_East", new Vector3(6.08f, 1.4f, 3f), new Vector3(0.16f, 2.8f, 6.2f),
                new Vec2(6f, 0f), new Vec2(6f, 6f), new Vec2(1f, 0f), brickDark);

            // Janelinha alta de chuva azulada + Quadro de Disjuntores clicável na parede oeste
            Material rainGlass = LoFiMaterialPalette.GetLit("RainWindow", new Color(0.35f, 0.58f, 0.85f), 0.8f, 0.1f, new Color(0.15f, 0.30f, 0.52f));
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "RainBasementWindow", _roomGeometryRoot,
                new Vector3(3.0f, 2.15f, 6.01f), new Vector3(1.6f, 0.55f, 0.08f), rainGlass);

            Material breakerMat = LoFiMaterialPalette.GetLit("BreakerSteel", new Color(0.38f, 0.42f, 0.46f), 0.5f, 0.5f);
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "BreakerBoxInteractive", _roomGeometryRoot,
                new Vector3(0.06f, 1.35f, 2.5f), new Vector3(0.14f, 0.48f, 0.36f), breakerMat, keepCollider: true);

            // Luz pendente âmbar aconchegante + contraluz chuvosa azulada
            var warmGo = new GameObject("BasementWarmPendantLight");
            warmGo.transform.SetParent(_roomGeometryRoot, false);
            warmGo.transform.localPosition = new Vector3(3.0f, 2.65f, 3.0f);
            _mainWarmLight = warmGo.AddComponent<Light>();
            _mainWarmLight.type = LightType.Point;
            _mainWarmLight.color = new Color(1.0f, 0.76f, 0.48f);
            _mainWarmLight.intensity = 2.8f;
            _mainWarmLight.range = 11f;

            var rainLightGo = new GameObject("RainWindowMoonLight");
            rainLightGo.transform.SetParent(_roomGeometryRoot, false);
            rainLightGo.transform.localPosition = new Vector3(3.0f, 2.3f, 5.6f);
            var rainLight = rainLightGo.AddComponent<Light>();
            rainLight.type = LightType.Point;
            rainLight.color = new Color(0.38f, 0.62f, 0.95f);
            rainLight.intensity = 1.45f;
            rainLight.range = 8f;
        }

        void AddCutawayWall(string name, Vector3 pos, Vector3 scale, Vec2 a, Vec2 b, Vec2 outwardNormal, Color color)
        {
            Material mat = LoFiMaterialPalette.CreateCutawayWallMaterial(name, color);
            GameObject w = LoFiMaterialPalette.CreateStyledPrimitive(PrimitiveType.Cube, name, _roomGeometryRoot, pos, scale, mat);
            _wallDescriptors.Add(new CutawayWallDescriptor(_wallDescriptors.Count + 1, a, b, isExteriorWall: true, outwardNormal, fullHeightMeters: 2.8f, cutBaseboardHeightMeters: 0.32f));
            _wallMaterials.Add(mat);
            _wallCurrentHeights.Add(2.8f);
            _ = w;
        }

        void PlaceItemInternal(BasementItemKind kind, GridCoord origin, int quarterTurns, bool freeStarter)
        {
            _ = freeStarter;
            int id = _nextInstanceId++;
            BasementItemSpec spec = BasementCatalog.GetSpec(kind);
            PlacedFurnitureItem data = spec.ToPlacedItem(id, origin, quarterTurns);
            _world.PlacedItems.Add(data);

            RoomGridRules.ComputeRotatedFootprint(data.BaseWidth, data.BaseDepth, data.QuarterTurnsClockwise, out int w, out int d);
            Vector3 worldCenter = new Vector3(origin.X + w * 0.5f, 0f, origin.Z + d * 0.5f);

            var root = new GameObject($"{spec.ItemId}_{id}");
            root.transform.SetParent(_itemsRoot, false);
            root.transform.position = worldCenter;
            root.transform.rotation = Quaternion.Euler(0f, RoomGridRules.NormalizeQuarterTurns(quarterTurns) * 90f, 0f);

            var visual = new PlacedStationVisual
            {
                Data = data,
                Kind = kind,
                Root = root,
            };

            BuildFurnitureMesh(visual);
            _visualsById[id] = visual;

            if (kind == BasementItemKind.ClayPot)
            {
                var potState = new PotStationState { InstanceId = id, Phase = PotPhase.Empty };
                _world.Pots.Add(potState);
                RefreshStationBadge(visual);
            }
        }

        void BuildFurnitureMesh(PlacedStationVisual v)
        {
            Transform r = v.Root.transform;
            switch (v.Kind)
            {
                case BasementItemKind.ClayPot:
                {
                    Material clay = LoFiMaterialPalette.GetLit("RoomClayPot", new Color(0.72f, 0.38f, 0.25f), 0.25f);
                    Material soil = LoFiMaterialPalette.GetLit("RoomPotSoil", new Color(0.22f, 0.15f, 0.11f), 0.12f);
                    Material green = LoFiMaterialPalette.GetLit("RoomPlantFoliage", new Color(0.34f, 0.74f, 0.38f), 0.32f);

                    LoFiMaterialPalette.CreateStyledPrimitive(PrimitiveType.Cylinder, "PotColliderBody", r, new Vector3(0f, 0.24f, 0f), new Vector3(0.62f, 0.24f, 0.62f), clay, keepCollider: true);
                    LoFiMaterialPalette.CreateStyledPrimitive(PrimitiveType.Cylinder, "SoilTop", r, new Vector3(0f, 0.45f, 0f), new Vector3(0.56f, 0.03f, 0.56f), soil);

                    GameObject plant = LoFiMaterialPalette.CreateStyledPrimitive(PrimitiveType.Sphere, "PlantFoliage", r, new Vector3(0f, 0.62f, 0f), Vector3.one * 0.01f, green);
                    plant.SetActive(false);
                    v.PlantDynamicVisual = plant.transform;

                    GameObject badge = LoFiMaterialPalette.CreateStyledPrimitive(
                        PrimitiveType.Sphere, "StatusOrb", r, new Vector3(0f, 1.05f, 0f), Vector3.one * 0.16f,
                        LoFiMaterialPalette.CreateUniqueLit("PotBadge_" + v.Data.InstanceId, new Color(0.95f, 0.75f, 0.25f), 0.5f));
                    v.StatusBadgeRenderer = badge.GetComponent<Renderer>();
                    break;
                }

                case BasementItemKind.UvGrowLamp:
                {
                    Material stand = LoFiMaterialPalette.GetLit("LampStand", new Color(0.22f, 0.22f, 0.26f), 0.5f, 0.6f);
                    Material uvGlow = LoFiMaterialPalette.GetLit("UvHood", new Color(0.78f, 0.45f, 0.98f), 0.6f, 0.1f, new Color(0.55f, 0.22f, 0.85f));
                    LoFiMaterialPalette.CreateStyledPrimitive(PrimitiveType.Cylinder, "TripodPole", r, new Vector3(0f, 0.75f, 0f), new Vector3(0.10f, 0.75f, 0.10f), stand, keepCollider: true);
                    LoFiMaterialPalette.CreateStyledPrimitive(PrimitiveType.Cube, "UvPanel", r, new Vector3(0f, 1.48f, 0f), new Vector3(0.68f, 0.08f, 0.68f), uvGlow);

                    var uvLightGo = new GameObject("UvSpotHalo");
                    uvLightGo.transform.SetParent(r, false);
                    uvLightGo.transform.localPosition = new Vector3(0f, 1.40f, 0f);
                    var l = uvLightGo.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.color = new Color(0.78f, 0.42f, 1.0f);
                    l.intensity = 1.6f;
                    l.range = 3.2f;
                    break;
                }

                case BasementItemKind.CuringRack:
                {
                    Material wood = LoFiMaterialPalette.GetLit("CureFrame", new Color(0.46f, 0.32f, 0.20f), 0.28f);
                    LoFiMaterialPalette.CreateStyledPrimitive(PrimitiveType.Cube, "CureRackCollider", r, new Vector3(0f, 0.65f, 0f), new Vector3(1.75f, 1.30f, 0.65f), wood, keepCollider: true);
                    break;
                }

                case BasementItemKind.TerpeneInfuser:
                {
                    Material labMat = LoFiMaterialPalette.GetLit("InfuserTable", new Color(0.24f, 0.30f, 0.36f), 0.65f, 0.4f);
                    Material amber = LoFiMaterialPalette.GetLit("InfuserGlass", new Color(0.96f, 0.72f, 0.22f), 0.8f, 0.1f, new Color(0.35f, 0.22f, 0.04f));
                    LoFiMaterialPalette.CreateStyledPrimitive(PrimitiveType.Cube, "InfuserBench", r, new Vector3(0f, 0.44f, 0f), new Vector3(1.75f, 0.88f, 0.75f), labMat, keepCollider: true);
                    LoFiMaterialPalette.CreateStyledPrimitive(PrimitiveType.Sphere, "AlembicVessel", r, new Vector3(0f, 1.05f, 0f), new Vector3(0.38f, 0.42f, 0.38f), amber);
                    break;
                }

                case BasementItemKind.PackingBench:
                {
                    Material benchWood = LoFiMaterialPalette.GetLit("PackTableWood", new Color(0.38f, 0.27f, 0.19f), 0.30f);
                    Material scaleCyan = LoFiMaterialPalette.GetLit("PackScale", new Color(0.24f, 0.78f, 0.88f), 0.6f);
                    LoFiMaterialPalette.CreateStyledPrimitive(PrimitiveType.Cube, "BenchTable", r, new Vector3(0f, 0.42f, 0f), new Vector3(1.80f, 0.84f, 0.80f), benchWood, keepCollider: true);
                    LoFiMaterialPalette.CreateStyledPrimitive(PrimitiveType.Cube, "DigitalScale", r, new Vector3(-0.35f, 0.88f, 0f), new Vector3(0.32f, 0.06f, 0.28f), scaleCyan);
                    break;
                }

                case BasementItemKind.CarbonFilter:
                {
                    Material steel = LoFiMaterialPalette.GetLit("FilterSteel", new Color(0.52f, 0.56f, 0.60f), 0.6f, 0.65f);
                    LoFiMaterialPalette.CreateStyledPrimitive(PrimitiveType.Cylinder, "CarbonCylinder", r, new Vector3(0f, 0.65f, 0f), new Vector3(0.55f, 0.65f, 0.55f), steel, keepCollider: true);
                    break;
                }

                case BasementItemKind.LoFiRadio:
                {
                    Material retro = LoFiMaterialPalette.GetLit("LoFiBoombox", new Color(0.68f, 0.28f, 0.26f), 0.42f, 0.1f, new Color(0.18f, 0.06f, 0.06f));
                    LoFiMaterialPalette.CreateStyledPrimitive(PrimitiveType.Cube, "RadioStand", r, new Vector3(0f, 0.45f, 0f), new Vector3(0.62f, 0.50f, 0.42f), retro, keepCollider: true);
                    break;
                }
            }
        }

        void BuildPlacementGhost()
        {
            _buildGhostRoot = new GameObject("BuildModeGhost").transform;
            _buildGhostRoot.SetParent(transform, false);
            Material ghostMat = LoFiMaterialPalette.CreateUniqueLit("GhostMat", new Color(0.28f, 0.90f, 0.52f, 1f), 0.5f);
            GameObject box = LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "GhostFootprint", _buildGhostRoot, new Vector3(0f, 0.08f, 0f), new Vector3(0.92f, 0.14f, 0.92f), ghostMat);
            _buildGhostRenderer = box.GetComponent<Renderer>();
            _buildGhostRoot.gameObject.SetActive(false);
        }

        void UpdateBuildGhostVisual(GridCoord cell)
        {
            if (_buildGhostRoot == null)
                return;

            BasementItemSpec spec = BasementCatalog.GetSpec(_selectedBuildKind);
            PlacedFurnitureItem cand = spec.ToPlacedItem(_nextInstanceId, cell, _selectedBuildRotation);
            RoomGridRules.ComputeRotatedFootprint(cand.BaseWidth, cand.BaseDepth, cand.QuarterTurnsClockwise, out int w, out int d);

            bool canPlace = _world.MoneyDollars >= spec.CostDollars
                            && RoomGridRules.CanPlaceItem(RoomWidth, RoomDepth, DoorCell, in cand, _world.PlacedItems, out _);

            _buildGhostRoot.position = new Vector3(cell.X + w * 0.5f, 0f, cell.Z + d * 0.5f);
            _buildGhostRenderer.transform.localScale = new Vector3(w - 0.08f, 0.14f, d - 0.08f);
            _buildGhostRenderer.material.color = canPlace
                ? new Color(0.25f, 0.92f, 0.52f)
                : new Color(0.95f, 0.30f, 0.28f);
        }

        void UpdatePotPlantScaleAndBadge(PlacedStationVisual vis, PotStationState pot)
        {
            if (vis.PlantDynamicVisual != null)
            {
                bool showPlant = pot.Phase != PotPhase.Empty;
                vis.PlantDynamicVisual.gameObject.SetActive(showPlant);
                if (showPlant)
                {
                    float s = Mathf.Lerp(0.14f, 0.54f, pot.GrowthProgress01);
                    vis.PlantDynamicVisual.localScale = new Vector3(s, s * 1.25f, s);
                    vis.PlantDynamicVisual.localPosition = new Vector3(0f, 0.46f + s * 0.45f, 0f);
                }
            }
            RefreshStationBadge(vis);
        }

        void RefreshStationBadge(PlacedStationVisual vis)
        {
            if (vis.StatusBadgeRenderer == null)
                return;

            PotStationState pot = FindPotState(vis.Data.InstanceId);
            if (pot == null)
                return;

            bool needsAction = pot.Phase == PotPhase.Empty || pot.IsWaitingForWater || pot.Phase == PotPhase.ReadyToHarvest;
            vis.StatusBadgeRenderer.gameObject.SetActive(needsAction);
            if (!needsAction)
                return;

            Color c = pot.Phase switch
            {
                PotPhase.Empty => new Color(0.95f, 0.74f, 0.28f),        // Âmbar = plantar
                PotPhase.ReadyToHarvest => new Color(0.32f, 0.95f, 0.48f), // Verde brilhante = colher!
                _ => new Color(0.32f, 0.80f, 0.98f),                     // Azul = precisa de água!
            };
            vis.StatusBadgeRenderer.material.color = c;
        }

        void UpdateIsometricCamera(float dt, bool snapImmediate)
        {
            if (roomCamera == null)
                return;

            _cameraYawDeg = snapImmediate
                ? _targetCameraYawDeg
                : IsometricCameraAndCutawayRules.DampAngleDeg(_cameraYawDeg, _targetCameraYawDeg, 10f, dt);

            Vec2 desiredFocus = _isInAlleyScreen
                ? new Vec2(40f, 3f)
                : new Vec2(RoomWidth * 0.5f, RoomDepth * 0.5f);

            _currentCameraFocusXZ = snapImmediate
                ? desiredFocus
                : IsometricCameraAndCutawayRules.DampVec2(_currentCameraFocusXZ, desiredFocus, 9.5f, dt);

            IsometricCameraPose pose = IsometricCameraAndCutawayRules.ComputeCameraPose(
                focusPointXZ: _currentCameraFocusXZ,
                focusBounds: new RectXZ(0f, 0f, 46f, RoomDepth),
                yawDegrees: _cameraYawDeg,
                pitchDegrees: IsometricCameraAndCutawayRules.DefaultPitchDegrees,
                fovDegrees: IsometricCameraAndCutawayRules.DefaultFovDegrees,
                boomDistanceMeters: _cameraBoomMeters,
                focusHeightY: 0.55f,
                shake: CameraShakeSample.Zero);

            roomCamera.fieldOfView = pose.FovDegrees;
            roomCamera.transform.position = new Vector3(pose.CameraPosX, pose.CameraPosY, pose.CameraPosZ);
            roomCamera.transform.rotation = Quaternion.Euler(pose.PitchDegrees, pose.YawDegrees, pose.RollDegrees);

            // Atualiza altura de Cutaway das 4 paredes!
            Span<Vec2> actorPoints = stackalloc Vec2[1];
            actorPoints[0] = _playerAvatar != null
                ? new Vec2(_playerAvatar.transform.position.x, _playerAvatar.transform.position.z)
                : new Vec2(3f, 3f);

            for (int i = 0; i < _wallDescriptors.Count; i++)
            {
                CutawayWallDescriptor desc = _wallDescriptors[i];
                float targetH = IsometricCameraAndCutawayRules.ComputeTargetWallHeight(
                    in desc, _cameraYawDeg, new Vec2(3f, 3f), actorPoints);
                _wallCurrentHeights[i] = snapImmediate
                    ? targetH
                    : IsometricCameraAndCutawayRules.StepCutawayHeight(_wallCurrentHeights[i], targetH, dt);
                if (_wallMaterials[i] != null && _wallMaterials[i].HasProperty("_CutawayHeight"))
                    _wallMaterials[i].SetFloat("_CutawayHeight", _wallCurrentHeights[i]);
            }
        }

        void BuildAlleyDioramaGeometry()
        {
            _alleyGeometryRoot = new GameObject("RainyAlleyScreen3D").transform;
            _alleyGeometryRoot.SetParent(transform, false);
            _alleyGeometryRoot.position = new Vector3(37f, 0f, 0f);

            Material wetAsphalt = LoFiMaterialPalette.GetLit("WetAsphalt", new Color(0.11f, 0.12f, 0.15f), 0.78f, 0.15f);
            Material alleyBrick = LoFiMaterialPalette.GetLit("AlleyBrick", new Color(0.22f, 0.17f, 0.16f), 0.25f);
            Material poleSteel = LoFiMaterialPalette.GetLit("LampPostSteel", new Color(0.20f, 0.22f, 0.26f), 0.55f, 0.7f);
            Material sodiumBulb = LoFiMaterialPalette.GetLit("SodiumGlow", new Color(1.0f, 0.74f, 0.34f), 0.6f, 0.1f, new Color(0.95f, 0.58f, 0.18f));
            Material neonSign = LoFiMaterialPalette.GetLit("NeonViolet", new Color(0.75f, 0.32f, 0.95f), 0.7f, 0.1f, new Color(0.65f, 0.20f, 0.88f));

            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "WetAsphaltGround", _alleyGeometryRoot,
                new Vector3(3f, -0.05f, 3f), new Vector3(7.0f, 0.10f, 6.4f), wetAsphalt);

            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "AlleyBackBrickWall", _alleyGeometryRoot,
                new Vector3(3f, 1.55f, 5.9f), new Vector3(7.0f, 3.1f, 0.24f), alleyBrick);

            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "AlleyNeonBar", _alleyGeometryRoot,
                new Vector3(1.6f, 2.25f, 5.74f), new Vector3(1.8f, 0.18f, 0.08f), neonSign);

            // Poste de luz amarela quente + luminária
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cylinder, "StreetLampPole", _alleyGeometryRoot,
                new Vector3(4.5f, 1.55f, 4.8f), new Vector3(0.12f, 1.55f, 0.12f), poleSteel);
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Sphere, "StreetLampBulb", _alleyGeometryRoot,
                new Vector3(4.2f, 2.95f, 4.5f), Vector3.one * 0.26f, sodiumBulb);

            var alleyLightGo = new GameObject("SodiumStreetLight");
            alleyLightGo.transform.SetParent(_alleyGeometryRoot, false);
            alleyLightGo.transform.localPosition = new Vector3(4.1f, 2.8f, 4.3f);
            var l = alleyLightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1.0f, 0.72f, 0.34f);
            l.intensity = 3.4f;
            l.range = 10f;

            // Cliente esperando discretamente sob o poste no beco (clicável!)
            var clientGo = new GameObject("AlleyWaitingClient");
            clientGo.transform.SetParent(_alleyGeometryRoot, false);
            clientGo.transform.localPosition = new Vector3(3.4f, 0f, 3.8f);
            clientGo.transform.localRotation = Quaternion.Euler(0f, 205f, 0f);
            _alleyClientAvatar = clientGo.AddComponent<AlchemistAvatarView>();
            _alleyClientAvatar.BuildVisuals(isOperatorHelper: true);
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Capsule, "AlleyClientClickCollider", clientGo.transform,
                new Vector3(0f, 0.75f, 0f), new Vector3(0.65f, 0.85f, 0.65f),
                LoFiMaterialPalette.GetLit("ClientCoat", new Color(0.20f, 0.32f, 0.46f), 0.3f), keepCollider: true);
        }

        void RebuildCassetteTrophies()
        {
            if (_cassetteShelfRoot == null && _roomGeometryRoot != null)
            {
                _cassetteShelfRoot = new GameObject("LoFiCassetteTrophyShelf").transform;
                _cassetteShelfRoot.SetParent(_roomGeometryRoot, false);
                _cassetteShelfRoot.localPosition = new Vector3(1.2f, 1.65f, 5.88f);
                LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cube, "WoodShelf", _cassetteShelfRoot,
                    Vector3.zero, new Vector3(1.6f, 0.06f, 0.22f),
                    LoFiMaterialPalette.GetLit("ShelfWood", new Color(0.42f, 0.28f, 0.18f), 0.3f));
            }

            if (_cassetteShelfRoot == null)
                return;

            for (int i = _cassetteShelfRoot.childCount - 1; i >= 1; i--)
                Destroy(_cassetteShelfRoot.GetChild(i).gameObject);

            int tapes = Mathf.Clamp(_world.PrestigeCount, 0, 6);
            Material tapeMat = LoFiMaterialPalette.GetLit("CassetteGold", new Color(0.96f, 0.72f, 0.24f), 0.6f, 0.3f, new Color(0.35f, 0.22f, 0.04f));
            for (int i = 0; i < tapes; i++)
            {
                LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cube, "LoFiTape_" + (i + 1), _cassetteShelfRoot,
                    new Vector3(-0.55f + i * 0.22f, 0.09f, 0f), new Vector3(0.16f, 0.11f, 0.05f), tapeMat);
            }
        }

        CraftGrade InstalledStationCeiling()
        {
            bool hasInfuser = false;
            bool hasCure = false;
            for (int i = 0; i < _world.PlacedItems.Count; i++)
            {
                if (_world.PlacedItems[i].ItemId == "terpene_infuser") hasInfuser = true;
                else if (_world.PlacedItems[i].ItemId == "curing_rack") hasCure = true;
            }
            if (hasInfuser)
                return _world.UnlockedTalents.Contains(GrimoirePrestigeRules.TalentGoldenZone) ? CraftGrade.SPlus : CraftGrade.S;
            if (hasCure)
                return CraftGrade.A;
            return CraftGrade.B;
        }

        void SyncSaveWithWorld(string reason)
        {
            if (_bootstrap == null || _bootstrap.CurrentSave == null)
                return;

            SaveGameData s = _bootstrap.CurrentSave;
            s.MoneyDollars = _world.MoneyDollars;
            if (_world.RunNetWorthEarnedDollars > s.LifetimeNetWorthDollars)
                s.LifetimeNetWorthDollars = _world.RunNetWorthEarnedDollars;
            s.PrestigeCount = _world.PrestigeCount;
            s.AlchemySeals = _world.AlchemySeals;
            s.UnlockedTalentIds = new List<string>(_world.UnlockedTalents);
            _bootstrap.SaveNow(reason);
        }

        void EnsureActivePhoneOrders()
        {
            while (_world.ActiveOrders.Count < 3)
            {
                int serial = _nextOrderId++;
                int slot = (serial - 1) % 3 + 1;
                CraftGrade minG = slot == 1 ? CraftGrade.C : CraftGrade.B;
                int qty = BasementSliceRules.ComputeOrderRequiredPacks(serial, slot);
                _world.ActiveOrders.Add(new ClientPhoneOrder
                {
                    OrderId = serial,
                    ClientNameKey = $"phone.client.{slot}.name",
                    FlavorKey = $"phone.client.{slot}.msg",
                    RequiredCount = qty,
                    MinGrade = minG,
                    BasePricePerPack = 34 + (slot - 1) * 10,
                });
            }
        }

        int CountPackableBuds()
        {
            int count = 0;
            for (int i = 0; i < _world.Batches.Count; i++)
            {
                if (_world.Batches[i].Stage != BatchStage.Packaged)
                    count++;
            }
            return count;
        }

        void RecordManualGrade(CraftGrade g)
        {
            if (g > _bestManualGradeAchieved)
                _bestManualGradeAchieved = g;
        }

        PotStationState FindPotState(int instanceId) =>
            _world.Pots.Find(p => p.InstanceId == instanceId);

        int FindBatchIndexInStage(BatchStage stage) =>
            _world.Batches.FindIndex(b => b.Stage == stage);

        int FindBestPackableBatchIndex()
        {
            // Prefere embalar os mais refinados primeiro (Infused -> Cured -> RawHarvest)
            int inf = FindBatchIndexInStage(BatchStage.Infused);
            if (inf >= 0) return inf;
            int cur = FindBatchIndexInStage(BatchStage.Cured);
            if (cur >= 0) return cur;
            return FindBatchIndexInStage(BatchStage.RawHarvest);
        }

        public static Vector3 CellToWorldCenter(GridCoord c) =>
            new Vector3(c.X + 0.5f, 0f, c.Z + 0.5f);

        public static GridCoord WorldToCell(Vector3 worldPos) =>
            new GridCoord(
                Mathf.Clamp(Mathf.FloorToInt(worldPos.x), 0, RoomWidth - 1),
                Mathf.Clamp(Mathf.FloorToInt(worldPos.z), 0, RoomDepth - 1));
    }
}
