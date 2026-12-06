using System;
using System.Collections.Generic;
using JogoIncremental.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JogoIncremental
{
    public enum RoomCameraViewMode : byte
    {
        Basement = 0,
        RainyAlley = 1,
        ConvenienceStore = 2,
        NightPlaza = 3,
        HardwareShop = 4,
        UndergroundShop = 5,
    }

    public enum BuildToolMode : byte
    {
        Buy = 0,
        Move = 1,
        Sell = 2,
        Store = 3,
    }

    /// <summary>
    /// Controlador espacial e sistêmico do Porão 8x6 ("Alquimista Urbano Lo-Fi"):
    /// une câmera isométrica FOV 25° + paredes Cutaway URP, Matriz estilo The Sims com ghost fiel do móvel,
    /// Luminária UV de 4 hastes sobre o vaso, Necessidades (Energia/Fome/Diversão), Loja de Conveniência 24h,
    /// Vida Ociosa do boneco do jogador, Operador Téo e Palco 3D dos Mini-Games Especiais!
    /// </summary>
    public sealed class BasementRoomController : MonoBehaviour
    {
        public const int RoomWidth = 8;
        public const int RoomDepth = 6;
        public const float BaseBreakerMaxWatts = 640f;
        public static readonly GridCoord DoorCell = new GridCoord(0, 0);

        sealed class PlacedStationVisual
        {
            public PlacedFurnitureItem Data;
            public BasementItemKind Kind;
            public GameObject Root;
            public Transform PlantDynamicVisual;
            public Renderer StatusBadgeRenderer;
            public Renderer TvScreenRenderer;
            public Light TvGlowLight;
            public Renderer ShelfCategoryBadgeRenderer;
            public readonly List<GameObject> ShelfStockVisuals = new List<GameObject>();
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
        Transform _convenienceGeometryRoot;
        Transform _plazaGeometryRoot;
        Transform _hardwareShopGeometryRoot;
        Transform _undergroundShopGeometryRoot;
        Transform _cassetteShelfRoot;
        Transform _itemsRoot;
        Transform _buildGhostRoot;
        Material _buildGhostMat;
        readonly List<Renderer> _buildGhostRenderers = new List<Renderer>();
        BasementItemKind _buildGhostBuiltKind = (BasementItemKind)255;
        Light _mainWarmLight;
        Light _rainWindowLight;
        Material _rainWindowMat;

        Bootstrap _bootstrap;
        LoFiAudioController _audio;
        AlchemistAvatarView _playerAvatar;
        AlchemistAvatarView _operatorAvatar;
        AlchemistAvatarView _secondOperatorAvatar;
        AlchemistAvatarView _alleyClientAvatar;
        AlchemistAvatarView _plazaClientAvatar;

        int _nextInstanceId = 1;
        int _nextBatchId = 1;
        int _nextOrderId = 1;

        float _cameraYawDeg = IsometricCameraAndCutawayRules.DefaultBaseYawDegrees;
        float _targetCameraYawDeg = IsometricCameraAndCutawayRules.DefaultBaseYawDegrees;
        float _cameraBoomMeters = IsometricCameraAndCutawayRules.ComputeIdealRoomBoomMeters(RoomWidth, RoomDepth);
        float _targetCameraBoomMeters = IsometricCameraAndCutawayRules.ComputeIdealRoomBoomMeters(RoomWidth, RoomDepth);
        Vec2 _currentCameraFocusXZ = new Vec2(4f, 3f);
        RoomCameraViewMode _activeViewMode = RoomCameraViewMode.Basement;

        bool _isBuildMode;
        BuildToolMode _buildToolMode = BuildToolMode.Buy;
        int _movingFurnitureInstanceId;
        BasementItemKind _selectedBuildKind = BasementItemKind.ClayPot;
        int _selectedBuildRotation;
        string _lastBuildGhostRefusalKey = string.Empty;

        bool _breakerTripped;
        bool _isPaused;
        bool _isOperatorChatOpen;
        string _operatorChatReplyKey = "op.chat.reply.working_fine";
        int _playerModalStationId;
        float _operatorWorkTimer;
        OperatorTaskDecision _activeOperatorTask;
        CraftGrade _bestManualGradeAchieved = CraftGrade.C;
        RoomRiskSnapshot _latestRiskSnapshot;
        float _autoSaveTimer;

        // Vida ociosa & atividades cozy do boneco do jogador (nunca trabalha sozinho!)
        float _secondsSincePlayerInput;
        float _lifeActivityRemainingSeconds;
        IdleLifeActionKind _activeLifeActivity = IdleLifeActionKind.None;
        bool _activeLifeFridgeConsumed;
        uint _idleLifeRng = 4207u;
        uint _phoneDealRng = 918273u;
        float _hudNeedsRefreshTimer;
        string _toastFeedbackKey = string.Empty;
        string _toastFormattedOverride = string.Empty;
        float _toastFeedbackRemainingSeconds;

        public int CurrentRoomWidth => _world.IsBasementExpanded10x8 ? EdiblesAndStrainsRules.ExpandedRoomWidth : RoomWidth;
        public int CurrentRoomDepth => _world.IsBasementExpanded10x8 ? EdiblesAndStrainsRules.ExpandedRoomDepth : RoomDepth;
        public BasementWorldState World => _world;
        public MiniSceneModalStage ModalStage => modalStage;
        public LoFiAudioController Audio => _audio;
        public RoomRiskSnapshot LatestRisk => _latestRiskSnapshot;
        public bool IsBuildMode => _isBuildMode;
        public BuildToolMode ActiveBuildToolMode => _buildToolMode;
        public int MovingFurnitureInstanceId => _movingFurnitureInstanceId;
        public RoomCameraViewMode ActiveViewMode => _activeViewMode;
        public bool IsInAlleyScreen => _activeViewMode == RoomCameraViewMode.RainyAlley;
        public bool IsInConvenienceScreen => _activeViewMode == RoomCameraViewMode.ConvenienceStore;
        public bool IsInPlazaScreen => _activeViewMode == RoomCameraViewMode.NightPlaza;
        public bool IsInHardwareShopScreen => _activeViewMode == RoomCameraViewMode.HardwareShop;
        public bool IsInUndergroundShopScreen => _activeViewMode == RoomCameraViewMode.UndergroundShop;
        public BasementItemKind SelectedBuildKind => _selectedBuildKind;
        public int SelectedBuildRotation => _selectedBuildRotation;
        public string LastBuildGhostRefusalKey => _lastBuildGhostRefusalKey;
        public string ActiveToastKey => _toastFeedbackRemainingSeconds > 0f ? _toastFeedbackKey : string.Empty;
        public string ActiveToastFormatted => _toastFeedbackRemainingSeconds > 0f ? _toastFormattedOverride : string.Empty;
        public bool IsBreakerTripped => _breakerTripped;
        public bool IsPaused => _isPaused;
        public bool IsOperatorChatOpen => _isOperatorChatOpen;
        public string OperatorChatReplyKey => _operatorChatReplyKey;
        public CraftGrade BestManualGradeAchieved => _bestManualGradeAchieved;
        public IdleLifeActionKind ActiveLifeActivity => _activeLifeActivity;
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
            BuildConvenienceStoreDioramaGeometry();
            BuildNightPlazaDioramaGeometry();
            BuildHardwareShopDioramaGeometry();
            BuildUndergroundShopDioramaGeometry();

            var audioGo = new GameObject("LoFiAudioController");
            audioGo.transform.SetParent(transform, false);
            _audio = audioGo.AddComponent<LoFiAudioController>();

            var playerGo = new GameObject("AlchemistPlayerAvatar");
            playerGo.transform.SetParent(transform, false);
            playerGo.transform.position = CellToWorldCenter(new GridCoord(2, 1));
            _playerAvatar = playerGo.AddComponent<AlchemistAvatarView>();
            _playerAvatar.BuildVisuals(isOperatorHelper: false);

            modalStage.InitializeStage(onMicroActionPulse: () =>
            {
                _playerAvatar.PulseHandsFromModalAction();
                _audio?.PlaySfx("ui_click", 0.09f);
            });
            BuildPlacementGhost();

            int startCash = GrimoirePrestigeRules.StartingCashForRun(_world.UnlockedTalents);
            _world.MoneyDollars = startCash;
            _world.RunNetWorthEarnedDollars = startCash;
            SpawnStarterBasementLayout();
            RebuildCassetteTrophies();

            EnsureActivePhoneOrders();
            RefreshRisksAndSynergies();
            RefreshAllStorageShelfVisuals();
            UpdateIsometricCamera(0f, snapImmediate: true);
            StateChanged?.Invoke();
        }

        void SpawnStarterBasementLayout()
        {
            // Cantinho de morar (esquerda do porão 8x6): Cama com cabeceira encostada na parede esquerda (-X)!
            PlaceItemInternal(BasementItemKind.Bed, new GridCoord(0, 5), quarterTurns: 0, freeStarter: true);
            PlaceItemInternal(BasementItemKind.Fridge, new GridCoord(0, 2), quarterTurns: 1, freeStarter: true);
            PlaceItemInternal(BasementItemKind.Sofa, new GridCoord(2, 5), quarterTurns: 2, freeStarter: true);
            PlaceItemInternal(BasementItemKind.TvStand, new GridCoord(3, 2), quarterTurns: 0, freeStarter: true);

            // Cantinho de alquimia (direita do porão 8x6): Vaso + Luminária UV 4 hastes + Estante inicial + Bancada!
            PlaceItemInternal(BasementItemKind.ClayPot, new GridCoord(5, 2), quarterTurns: 0, freeStarter: true);
            PlaceItemInternal(BasementItemKind.UvGrowLamp, new GridCoord(5, 2), quarterTurns: 0, freeStarter: true);
            int starterShelfId = PlaceItemInternal(BasementItemKind.StorageShelf, new GridCoord(7, 2), quarterTurns: 3, freeStarter: true);
            StorageShelfAndInventoryRules.RegisterOrAssignShelf(_world.Storage, starterShelfId, StorageCategory.ReadyToSell);
            PlaceItemInternal(BasementItemKind.PackingBench, new GridCoord(6, 5), quarterTurns: 2, freeStarter: true);
        }

        void Update()
        {
            if (_roomGeometryRoot == null)
                return;

            float dt = _isPaused ? 0f : Time.deltaTime;
            if (_toastFeedbackRemainingSeconds > 0f)
            {
                _toastFeedbackRemainingSeconds = Mathf.Max(0f, _toastFeedbackRemainingSeconds - Time.unscaledDeltaTime);
                if (_toastFeedbackRemainingSeconds <= 0f)
                {
                    _toastFormattedOverride = string.Empty;
                    StateChanged?.Invoke();
                }
            }

            HandleHotkeysAndRoomMouse(dt);
            if (_isPaused)
                return;

            TickDayCycleAndLandlord(dt);
            TickPotsAndOperator(dt);
            TickPlayerNeedsAndIdleLife(dt);
            RefreshRisksAndSynergies();
            UpdateIsometricCamera(dt, snapImmediate: false);

            _autoSaveTimer += dt;
            if (_autoSaveTimer >= 45f && !BasementSaveService.IsSaveDisabledByCli())
            {
                _autoSaveTimer = 0f;
                TrySaveGameNow(showToast: false);
            }
        }

        // =====================================================================
        // API PÚBLICA LIMPA (USADA PELA HUD, MOUSE HUMANO E IA PLAYTESTER!)
        // =====================================================================
        public void RotateCameraQuarterTurn(int direction)
        {
            _targetCameraYawDeg += direction >= 0 ? 90f : -90f;
        }

        public void SetBuildMode(bool active, BasementItemKind? selectKind = null, BuildToolMode? toolMode = null)
        {
            if (selectKind.HasValue)
                _selectedBuildKind = selectKind.Value;
            if (toolMode.HasValue)
                _buildToolMode = toolMode.Value;
            else if (active && selectKind.HasValue)
                _buildToolMode = BuildToolMode.Buy;

            if (active && _activeViewMode != RoomCameraViewMode.Basement)
                _activeViewMode = RoomCameraViewMode.Basement;

            _isBuildMode = active;
            _movingFurnitureInstanceId = 0;
            _lastBuildGhostRefusalKey = string.Empty;
            bool showGhost = active && _buildToolMode == BuildToolMode.Buy;
            if (showGhost)
                RebuildBuildGhostForSelectedKind();
            if (_buildGhostRoot != null)
                _buildGhostRoot.gameObject.SetActive(showGhost);
            StateChanged?.Invoke();
        }

        public void SetBuildToolMode(BuildToolMode mode)
        {
            _buildToolMode = mode;
            _movingFurnitureInstanceId = 0;
            _lastBuildGhostRefusalKey = string.Empty;
            if (!_isBuildMode)
                _isBuildMode = true;
            if (_activeViewMode != RoomCameraViewMode.Basement)
                _activeViewMode = RoomCameraViewMode.Basement;

            bool showGhost = mode == BuildToolMode.Buy;
            if (showGhost)
                RebuildBuildGhostForSelectedKind();
            if (_buildGhostRoot != null)
                _buildGhostRoot.gameObject.SetActive(showGhost);
            StateChanged?.Invoke();
        }

        public void SetPaused(bool paused)
        {
            _isPaused = paused;
            StateChanged?.Invoke();
        }

        public void SetPlazaScreen(bool showPlaza)
        {
            if (showPlaza && _isBuildMode)
                SetBuildMode(false);
            _activeViewMode = showPlaza ? RoomCameraViewMode.NightPlaza : RoomCameraViewMode.Basement;
            StateChanged?.Invoke();
        }

        public void SetHardwareShopScreen(bool showShop)
        {
            if (showShop && _isBuildMode)
                SetBuildMode(false);
            _activeViewMode = showShop ? RoomCameraViewMode.HardwareShop : RoomCameraViewMode.Basement;
            StateChanged?.Invoke();
        }

        public void SetUndergroundShopScreen(bool showUnderground)
        {
            if (showUnderground && _isBuildMode)
                SetBuildMode(false);
            _activeViewMode = showUnderground ? RoomCameraViewMode.UndergroundShop : RoomCameraViewMode.Basement;
            StateChanged?.Invoke();
        }

        public void SetViewMode(RoomCameraViewMode mode)
        {
            if (mode != RoomCameraViewMode.Basement && _isBuildMode)
                SetBuildMode(false);
            _activeViewMode = mode;
            StateChanged?.Invoke();
        }

        public bool TryBuyFurnitureToInventory(BasementItemKind kind, out string refusalKey)
        {
            int money = _world.MoneyDollars;
            if (!StorageShelfAndInventoryRules.TryBuyFurnitureToInventory(
                    _world.Storage, kind, _world.IsBasementExpanded10x8, ref money, out refusalKey))
            {
                ShowToast(refusalKey, 2.6f);
                return false;
            }

            _world.MoneyDollars = money;
            _audio?.PlaySfx("cash_register");
            string itemName = Loc.Get(BasementCatalog.GetSpec(kind).NameKey);
            int count = _world.Storage.GetOwnedFurnitureCount(kind);
            ShowToast("shop.bought_to_build", 2.8f, Loc.Format("shop.bought_to_build", itemName, count));
            StateChanged?.Invoke();
            return true;
        }

        public bool TryPlaceOwnedFurniture(BasementItemKind kind, GridCoord origin, int quarterTurns, out string refusalKey)
        {
            if (_world.Storage.GetOwnedFurnitureCount(kind) <= 0)
            {
                refusalKey = "build.err.none_in_inventory";
                ShowToast(refusalKey, 2.6f);
                return false;
            }

            BasementItemSpec spec = BasementCatalog.GetSpec(kind);
            PlacedFurnitureItem candidate = spec.ToPlacedItem(_nextInstanceId, origin, quarterTurns);
            if (!RoomGridRules.CanPlaceItem(CurrentRoomWidth, CurrentRoomDepth, DoorCell, in candidate, _world.PlacedItems, out refusalKey))
            {
                ShowToast(refusalKey, 2.2f);
                return false;
            }

            StorageShelfAndInventoryRules.TryConsumeOwnedFurnitureForBuild(_world.Storage, kind, out _);
            int id = PlaceItemInternal(kind, origin, quarterTurns, freeStarter: false);
            if (kind == BasementItemKind.StorageShelf)
            {
                StorageShelfAndInventoryRules.RegisterOrAssignShelf(_world.Storage, id, StorageCategory.PrimaryInputs);
                RefreshAllStorageShelfVisuals();
            }
            _audio?.PlaySfx("ui_click");
            RefreshRisksAndSynergies();
            StateChanged?.Invoke();
            return true;
        }

        public bool TryStoreFurnitureToInventory(int instanceId, out string refusalKey)
        {
            refusalKey = string.Empty;
            int idx = _world.PlacedItems.FindIndex(p => p.InstanceId == instanceId);
            if (idx < 0)
            {
                refusalKey = "grid.err.not_found";
                return false;
            }

            PlacedFurnitureItem item = _world.PlacedItems[idx];
            if (string.Equals(item.ItemId, "pot_clay", StringComparison.Ordinal) && _world.Pots.Count <= 1)
            {
                refusalKey = "grid.err.cannot_sell_last_core";
                ShowToast(refusalKey, 2.6f);
                return false;
            }
            if (string.Equals(item.ItemId, "packing_bench", StringComparison.Ordinal)
                && _world.PlacedItems.FindAll(p => p.ItemId == "packing_bench").Count <= 1)
            {
                refusalKey = "grid.err.cannot_sell_last_core";
                ShowToast(refusalKey, 2.6f);
                return false;
            }
            if (string.Equals(item.ItemId, "pot_clay", StringComparison.Ordinal))
            {
                PotStationState pot = FindPotState(instanceId);
                if (pot != null && pot.Phase != PotPhase.Empty)
                {
                    refusalKey = "build.err.pot_not_empty";
                    ShowToast(refusalKey, 2.6f);
                    return false;
                }
            }

            if (!BasementCatalog.TryGetSpecByItemId(item.ItemId, out BasementItemSpec spec))
                return false;

            _world.PlacedItems.RemoveAt(idx);
            _world.Pots.RemoveAll(p => p.InstanceId == instanceId);
            StorageShelfAndInventoryRules.RemoveShelf(_world.Storage, instanceId, _world.Batches);
            _world.Storage.AddOwnedFurniture(spec.Kind, 1);

            if (_visualsById.TryGetValue(instanceId, out PlacedStationVisual vis))
            {
                if (vis.Root != null)
                    Destroy(vis.Root);
                _visualsById.Remove(instanceId);
            }

            _audio?.PlaySfx("ui_click");
            ShowToast("build.stored_toast", 2.4f, Loc.Format("build.stored_toast", Loc.Get(spec.NameKey)));
            RefreshRisksAndSynergies();
            RefreshAllStorageShelfVisuals();
            StateChanged?.Invoke();
            return true;
        }

        public void SelectPlantStrain(CannabisStrainId strain)
        {
            _world.Storage.SelectedPlantStrain = strain;
            _audio?.PlaySfx("ui_click");
            StateChanged?.Invoke();
        }

        public bool TryBuyPrimaryInput(PrimaryInputKind kind, out string refusalKey)
        {
            int money = _world.MoneyDollars;
            if (!StorageShelfAndInventoryRules.TryBuyPrimaryInputPack(_world.Storage, kind, ref money, out refusalKey, _world.Batches))
            {
                ShowToast(refusalKey, 2.6f);
                return false;
            }
            _world.MoneyDollars = money;
            _audio?.PlaySfx("cash_register");
            RefreshAllStorageShelfVisuals();
            StateChanged?.Invoke();
            return true;
        }

        public bool TryPurchaseBasementExpansion()
        {
            int money = _world.MoneyDollars;
            bool expanded = _world.IsBasementExpanded10x8;
            if (!EdiblesAndStrainsRules.TryPurchaseBasementExpansion(ref money, ref expanded))
            {
                ShowToast("ui.not_enough_money", 2.4f);
                return false;
            }

            _world.MoneyDollars = money;
            _world.IsBasementExpanded10x8 = expanded;
            RebuildRoomDioramaForCurrentSize();
            _audio?.PlaySfx("cash_register");
            ShowToast("expansion.done_toast", 3.6f);
            TrySaveGameNow(showToast: false);
            StateChanged?.Invoke();
            return true;
        }

        public bool TrySleepUntilNextNight()
        {
            int money = _world.MoneyDollars;
            float watts = _latestRiskSnapshot.PowerLoadRatio * CurrentBreakerCapacityWatts;
            bool rolled = DayCycleAndBillsRules.AdvanceSleepToNextNight(
                _world.DayCycle,
                _world.PlayerNeeds,
                _world.HiredOperatorsCount,
                watts,
                ref money,
                out DailyBillsSummary summary);
            _world.MoneyDollars = money;
            if (rolled)
                NotifyDailyBillsToast(summary);
            TrySaveGameNow(showToast: false);
            StateChanged?.Invoke();
            return true;
        }

        public bool TryResolveLandlordIntercom(LandlordChoiceKind choice)
        {
            int money = _world.MoneyDollars;
            if (!LandlordAndPlazaRules.TryResolveLandlordIntercom(_world.Landlord, choice, ref money, _world.Batches, out string msgKey))
            {
                ShowToast(msgKey, 2.8f);
                return false;
            }

            _world.MoneyDollars = money;
            _audio?.PlaySfx("ui_click");
            ShowToast(msgKey, 3.2f);
            RefreshAllStorageShelfVisuals();
            StateChanged?.Invoke();
            return true;
        }

        public void OpenOperatorChat()
        {
            if (!_world.HasHiredOperator)
                return;

            _isOperatorChatOpen = true;
            AskOperatorWhyBlocked();
            _audio?.PlaySfx("phone_ping");
            StateChanged?.Invoke();
        }

        public void CloseOperatorChat()
        {
            _isOperatorChatOpen = false;
            StateChanged?.Invoke();
        }

        public void AskOperatorWhyBlocked()
        {
            int locked = (modalStage != null && modalStage.IsOpen) ? _playerModalStationId : 0;
            OperatorTaskDecision probe = _world.DecideNextOperatorTask(locked);
            OperatorBlockReason reason = StorageShelfAndInventoryRules.DiagnoseOperatorBlockReason(_world, _breakerTripped, probe);
            _operatorChatReplyKey = StorageShelfAndInventoryRules.GetOperatorChatReplyKey(reason);
            StateChanged?.Invoke();
        }

        public bool TrySaveGameNow(bool showToast = true)
        {
            string lang = Loc.Language;
            float master = _audio != null ? _audio.MasterVolume01 : 0.75f;
            float music = _audio != null ? _audio.MusicVolume01 : 0.65f;
            float sfx = _audio != null ? _audio.SfxVolume01 : 0.85f;
            int tape = _audio != null ? _audio.CurrentTapeIndex : 0;
            bool ok = BasementSaveService.TrySave(_world, lang, master, music, sfx, tape);
            if (ok && showToast)
                ShowToast("menu.saved_toast", 2.2f);
            return ok;
        }

        public bool TryLoadSavedGame()
        {
            if (!BasementSaveService.TryLoadSnapshot(out GameSaveSnapshot snap))
                return false;

            if (!GameSaveRules.ApplySnapshotToWorld(snap, _world))
                return false;

            Loc.SetLanguage(snap.LanguageCode);
            if (_audio != null)
            {
                _audio.SetVolumes(snap.MasterVolume01, snap.MusicVolume01, snap.SfxVolume01);
                _audio.SelectTape(snap.SelectedTapeIndex);
            }

            RebuildSceneFromWorldState();
            ShowToast("menu.loaded_toast", 2.4f);
            StateChanged?.Invoke();
            return true;
        }

        public void StartFreshNewGame()
        {
            BasementSaveService.DeleteSaveSlot();
            _world.MoneyDollars = 150;
            _world.RunNetWorthEarnedDollars = 150;
            _world.PrestigeCount = 0;
            _world.AlchemySeals = 0;
            _world.IsBasementExpanded10x8 = false;
            _world.HiredOperatorsCount = 0;
            _world.StreetHeat01 = 0f;
            _world.DayCycle = new DayCycleState();
            _world.PlayerNeeds = new PlayerNeedsState();
            _world.Storage = new StorageInventoryState();
            _world.Landlord = new LandlordAndPlazaState();
            _world.UnlockedTalents.Clear();
            _world.PlacedItems.Clear();
            _world.Pots.Clear();
            _world.Batches.Clear();
            _world.ActiveOrders.Clear();
            _breakerTripped = false;
            _extraFuseCapacityWatts = 0f;
            _isPaused = false;
            _isOperatorChatOpen = false;

            RebuildRoomDioramaForCurrentSize();
            ClearAllItemVisuals();
            SpawnStarterBasementLayout();
            EnsureActivePhoneOrders();
            RebuildCassetteTrophies();
            RefreshRisksAndSynergies();
            RefreshAllStorageShelfVisuals();
            StateChanged?.Invoke();
        }

        public void RotateSelectedBuildItem()
        {
            _selectedBuildRotation = RoomGridRules.NormalizeQuarterTurns(_selectedBuildRotation + 1);
            if (_buildGhostRoot != null)
                _buildGhostRoot.rotation = Quaternion.Euler(0f, _selectedBuildRotation * 90f, 0f);
        }

        public void SetAlleyScreen(bool showAlley)
        {
            if (showAlley && _isBuildMode)
                SetBuildMode(false);
            _activeViewMode = showAlley ? RoomCameraViewMode.RainyAlley : RoomCameraViewMode.Basement;
            StateChanged?.Invoke();
        }

        public void SetConvenienceScreen(bool showConvenience)
        {
            if (showConvenience && _isBuildMode)
                SetBuildMode(false);
            _activeViewMode = showConvenience ? RoomCameraViewMode.ConvenienceStore : RoomCameraViewMode.Basement;
            StateChanged?.Invoke();
        }

        public bool TryBuyConvenienceSnack(ConvenienceSnackKind kind, out string refusalKey)
        {
            int money = _world.MoneyDollars;
            if (!PlayerNeedsAndLifeRules.TryBuySnackToFridge(ref money, _world.PlayerNeeds, kind, out refusalKey))
            {
                ShowToast(refusalKey, 2.2f);
                return false;
            }

            _world.MoneyDollars = money;
            StateChanged?.Invoke();
            return true;
        }

        void ShowToast(string locKey, float seconds = 2.6f, string formattedOverride = "")
        {
            _toastFeedbackKey = locKey;
            _toastFormattedOverride = formattedOverride ?? string.Empty;
            _toastFeedbackRemainingSeconds = seconds;
            StateChanged?.Invoke();
        }

        void NotifyDailyBillsToast(DailyBillsSummary summary)
        {
            string key = summary.HadShortfall ? "time.bills_shortfall" : "time.bills_paid";
            ShowToast(key, 3.8f, Loc.Format(key, summary.DayClosed, summary.TotalPaidDollars));
        }

        void InterruptIdleLifeForPlayerAction()
        {
            _secondsSincePlayerInput = 0f;
            if (_activeLifeActivity != IdleLifeActionKind.None)
            {
                _activeLifeActivity = IdleLifeActionKind.None;
                _lifeActivityRemainingSeconds = 0f;
                _activeLifeFridgeConsumed = false;
                SetRoomTvActiveVisual(false);
            }
        }

        public bool TryBuyAndPlaceItem(BasementItemKind kind, GridCoord origin, int quarterTurns, out string refusalKey)
        {
            if (kind == BasementItemKind.EdiblesKitchen && !_world.IsBasementExpanded10x8)
            {
                refusalKey = "expansion.locked_hint";
                ShowToast(refusalKey, 2.4f);
                return false;
            }

            BasementItemSpec spec = BasementCatalog.GetSpec(kind);
            if (_world.MoneyDollars < spec.CostDollars)
            {
                refusalKey = "ui.not_enough_money";
                return false;
            }

            PlacedFurnitureItem candidate = spec.ToPlacedItem(_nextInstanceId, origin, quarterTurns);
            if (!RoomGridRules.CanPlaceItem(CurrentRoomWidth, CurrentRoomDepth, DoorCell, in candidate, _world.PlacedItems, out refusalKey))
                return false;

            _world.MoneyDollars -= spec.CostDollars;
            int id = PlaceItemInternal(kind, origin, quarterTurns, freeStarter: false);
            if (kind == BasementItemKind.StorageShelf)
            {
                StorageShelfAndInventoryRules.RegisterOrAssignShelf(_world.Storage, id, StorageCategory.PrimaryInputs);
                RefreshAllStorageShelfVisuals();
            }
            _audio?.PlaySfx("ui_click");
            RefreshRisksAndSynergies();
            StateChanged?.Invoke();
            return true;
        }

        public bool TryMoveFurnitureToCell(int instanceId, GridCoord newOrigin, int newQuarterTurns, out string refusalKey)
        {
            if (!BasementSliceRules.TryMovePlacedItem(
                    CurrentRoomWidth, CurrentRoomDepth, DoorCell, _world.PlacedItems, instanceId, newOrigin, newQuarterTurns, out refusalKey))
            {
                ShowToast(refusalKey, 2.2f);
                return false;
            }

            if (_visualsById.TryGetValue(instanceId, out PlacedStationVisual vis))
            {
                PlacedFurnitureItem updated = _world.PlacedItems.Find(p => p.InstanceId == instanceId);
                vis.Data = updated;
                RoomGridRules.ComputeRotatedFootprint(updated.BaseWidth, updated.BaseDepth, updated.QuarterTurnsClockwise, out int w, out int d);
                vis.Root.transform.position = new Vector3(updated.Origin.X + w * 0.5f, 0f, updated.Origin.Z + d * 0.5f);
                vis.Root.transform.rotation = Quaternion.Euler(0f, updated.QuarterTurnsClockwise * 90f, 0f);
            }

            _movingFurnitureInstanceId = 0;
            if (_buildGhostRoot != null)
                _buildGhostRoot.gameObject.SetActive(false);
            _audio?.PlaySfx("ui_click");
            RefreshRisksAndSynergies();
            StateChanged?.Invoke();
            return true;
        }

        public bool TrySellFurnitureInstance(int instanceId, out int refundedDollars, out string refusalKey)
        {
            int money = _world.MoneyDollars;
            if (!BasementSliceRules.TrySellPlacedItem(_world.PlacedItems, instanceId, ref money, out refundedDollars, out refusalKey))
            {
                ShowToast(refusalKey, 2.6f);
                return false;
            }

            _world.MoneyDollars = money;
            _world.Pots.RemoveAll(p => p.InstanceId == instanceId);
            StorageShelfAndInventoryRules.RemoveShelf(_world.Storage, instanceId, _world.Batches);

            if (_visualsById.TryGetValue(instanceId, out PlacedStationVisual vis))
            {
                if (vis.Root != null)
                    Destroy(vis.Root);
                _visualsById.Remove(instanceId);
            }

            _audio?.PlaySfx("cash_register");
            ShowToast("build.sell.refund_toast", 2.6f, Loc.Format("build.sell.refund_toast", refundedDollars));
            RefreshRisksAndSynergies();
            RefreshAllStorageShelfVisuals();
            StateChanged?.Invoke();
            return true;
        }

        public bool TryResetBreaker()
        {
            if (!_breakerTripped)
                return false;

            InterruptIdleLifeForPlayerAction();
            _extraFuseCapacityWatts += 280f;
            _breakerTripped = false;
            if (_mainWarmLight != null)
                _mainWarmLight.intensity = 2.8f;

            _playerAvatar.CommandWalkAndWork(
                CellToWorldCenter(new GridCoord(0, 3)),
                new Vector3(-0.4f, 1.2f, 3.0f),
                AvatarWorkPose.StandingBench);
            RefreshRisksAndSynergies();
            StateChanged?.Invoke();
            return true;
        }

        float _extraFuseCapacityWatts;
        public float CurrentBreakerCapacityWatts =>
            BaseBreakerMaxWatts + _extraFuseCapacityWatts + GrimoirePrestigeRules.ExtraBreakerWattsFromTalents(_world.UnlockedTalents);

        public bool StartAlleyHandoffForOrder(int orderIndex) =>
            StartExternalHandoffForOrder(orderIndex, SaleVenueKind.RainyAlley);

        public bool StartPlazaHandoffForOrder(int orderIndex) =>
            StartExternalHandoffForOrder(orderIndex, SaleVenueKind.NightPlaza);

        bool StartExternalHandoffForOrder(int orderIndex, SaleVenueKind venue)
        {
            if (orderIndex < 0 || orderIndex >= _world.ActiveOrders.Count)
                return false;

            if (!LandlordAndPlazaRules.IsVenueAvailable(_world.Landlord, venue))
            {
                float rem = venue == SaleVenueKind.NightPlaza ? _world.Landlord.PlazaCooldownSeconds : _world.Landlord.AlleyCooldownSeconds;
                ShowToast("plaza.cooldown_toast", 2.8f, Loc.Format("plaza.cooldown_toast", Mathf.CeilToInt(rem)));
                return false;
            }

            ClientPhoneOrder order = _world.ActiveOrders[orderIndex];
            int packedCount = 0;
            for (int i = 0; i < _world.Batches.Count; i++)
            {
                if (_world.Batches[i].Stage == BatchStage.Packaged)
                    packedCount++;
            }
            if (packedCount < order.RequiredCount)
                return false;

            if (venue == SaleVenueKind.NightPlaza)
                SetPlazaScreen(true);
            else
                SetAlleyScreen(true);

            int targetOrderId = order.OrderId;
            modalStage.OpenMiniGame(ModalMiniGameMode.AlleyHandoff, CraftGrade.SPlus, acc =>
            {
                int idxNow = _world.ActiveOrders.FindIndex(o => o.OrderId == targetOrderId);
                if (idxNow >= 0 && TryDeliverPhoneOrderInternal(idxNow, venue, out int earned))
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
            _activeViewMode = RoomCameraViewMode.Basement;
            _isBuildMode = false;
            _breakerTripped = false;
            _extraFuseCapacityWatts = 0f;
            _playerModalStationId = 0;
            _activeOperatorTask = default;
            _activeLifeActivity = IdleLifeActionKind.None;
            _world.HasHiredOperator = false;
            _world.StreetHeat01 = 0f;
            _world.PlayerNeeds = new PlayerNeedsState();
            _world.Storage = new StorageInventoryState();

            if (_operatorAvatar != null)
            {
                Destroy(_operatorAvatar.gameObject);
                _operatorAvatar = null;
            }
            if (_secondOperatorAvatar != null)
            {
                Destroy(_secondOperatorAvatar.gameObject);
                _secondOperatorAvatar = null;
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

            SpawnStarterBasementLayout();
            EnsureActivePhoneOrders();
            RebuildCassetteTrophies();
            RefreshRisksAndSynergies();
            RefreshAllStorageShelfVisuals();

            SyncSaveWithWorld("prestigio");
            PrestigeExecuted?.Invoke(_world.PrestigeCount, earnedSeals);
            StateChanged?.Invoke();
            return true;
        }

        public bool TryHireOperator()
        {
            int maxOps = _world.MaxOperatorsAllowed;
            if (_world.HiredOperatorsCount >= maxOps)
            {
                ShowToast("op.limit.reached", 3.0f, Loc.Format("op.limit.reached", _world.HiredOperatorsCount, maxOps));
                return false;
            }

            if (_world.MoneyDollars < BasementSliceRules.HireCostDollars)
                return false;

            _world.MoneyDollars -= BasementSliceRules.HireCostDollars;
            _world.HiredOperatorsCount++;
            EnsureOperatorAvatarsMatchCount();
            _audio?.PlaySfx("cash_register");
            StateChanged?.Invoke();
            return true;
        }

        void EnsureOperatorAvatarsMatchCount()
        {
            if (_world.HiredOperatorsCount >= 1 && _operatorAvatar == null)
            {
                var opGo = new GameObject("BotanistOperator_Teo");
                opGo.transform.SetParent(transform, false);
                opGo.transform.position = CellToWorldCenter(DoorCell);
                _operatorAvatar = opGo.AddComponent<AlchemistAvatarView>();
                _operatorAvatar.BuildVisuals(isOperatorHelper: true, operatorSlotIndex: 0);
            }
            else if (_world.HiredOperatorsCount < 1 && _operatorAvatar != null)
            {
                Destroy(_operatorAvatar.gameObject);
                _operatorAvatar = null;
            }

            if (_world.HiredOperatorsCount >= 2 && _secondOperatorAvatar == null)
            {
                var op2Go = new GameObject("BotanistOperator_Mila");
                op2Go.transform.SetParent(transform, false);
                op2Go.transform.position = CellToWorldCenter(new GridCoord(1, 0));
                _secondOperatorAvatar = op2Go.AddComponent<AlchemistAvatarView>();
                _secondOperatorAvatar.BuildVisuals(isOperatorHelper: true, operatorSlotIndex: 1);
            }
            else if (_world.HiredOperatorsCount < 2 && _secondOperatorAvatar != null)
            {
                Destroy(_secondOperatorAvatar.gameObject);
                _secondOperatorAvatar = null;
            }
        }

        public bool TryCounterOfferPhoneOrder(int orderIndex, int priceBoostPct, int extraPacks, out bool accepted)
        {
            accepted = false;
            if (orderIndex < 0 || orderIndex >= _world.ActiveOrders.Count)
                return false;

            ClientPhoneOrder order = _world.ActiveOrders[orderIndex];
            if (!PhoneDealRules.TryEvaluateCounterOffer(order, priceBoostPct, extraPacks, ref _phoneDealRng, out accepted))
                return false;

            _audio?.PlaySfx("ui_click");
            ShowToast(accepted ? "phone.deal.counter_accepted" : "phone.deal.counter_rejected", 2.8f);
            StateChanged?.Invoke();
            return true;
        }

        public bool TryDeclinePhoneOrder(int orderIndex)
        {
            if (orderIndex < 0 || orderIndex >= _world.ActiveOrders.Count)
                return false;

            _world.ActiveOrders.RemoveAt(orderIndex);
            EnsureActivePhoneOrders();
            _audio?.PlaySfx("ui_click");
            StateChanged?.Invoke();
            return true;
        }

        public bool TryDeliverPhoneOrder(int orderIndex, out int earnedDollars) =>
            TryDeliverPhoneOrderInternal(orderIndex, SaleVenueKind.PhoneDelivery, out earnedDollars);

        bool TryDeliverPhoneOrderInternal(int orderIndex, SaleVenueKind venue, out int earnedDollars)
        {
            earnedDollars = 0;
            if (orderIndex < 0 || orderIndex >= _world.ActiveOrders.Count)
                return false;

            ClientPhoneOrder order = _world.ActiveOrders[orderIndex];
            var selectedPacks = new List<ProductBatch>(order.RequiredCount);

            // Escolhe os melhores pacotes embalados compatíveis (Estante Geral primeiro, depois cepa preferida e comestível!)
            for (int n = 0; n < order.RequiredCount; n++)
            {
                int bestIdx = StorageShelfAndInventoryRules.FindBatchIndexWithGeneralPriority(
                    _world.Batches,
                    candidate =>
                    {
                        if (candidate.Stage != BatchStage.Packaged)
                            return false;
                        if (order.RequiresExactStrain && candidate.Strain != order.PreferredStrain)
                            return false;
                        for (int s = 0; s < selectedPacks.Count; s++)
                        {
                            if (selectedPacks[s].BatchId == candidate.BatchId)
                                return false;
                        }
                        return true;
                    },
                    candidate => candidate.QualityScore
                                 + (candidate.Strain == order.PreferredStrain ? 35f : 0f)
                                 + (order.WantsEdible && candidate.Kind == ProductKind.ArtisanBrownie ? 80f : 0f));

                if (bestIdx < 0)
                    return false;

                selectedPacks.Add(_world.Batches[bestIdx]);
            }

            bool allSmellFree = true;
            int basePayout = 0;
            for (int s = 0; s < selectedPacks.Count; s++)
            {
                ProductBatch p = selectedPacks[s];
                if (p.Kind != ProductKind.ArtisanBrownie)
                    allSmellFree = false;
                basePayout += EdiblesAndStrainsRules.ComputePackPayoutDollars(
                    order.BasePricePerPack, p, order.MinGrade, order.PreferredStrain, order.WantsEdible);
                int id = p.BatchId;
                _world.Batches.RemoveAll(b => b.BatchId == id);
            }

            float mult = GrimoirePrestigeRules.VipPayoutBonusMultiplier(_world.UnlockedTalents, _world.PrestigeCount);
            mult *= LandlordAndPlazaRules.GetVenuePriceMultiplier(venue, _world.DayCycle.CurrentPhase);

            earnedDollars = Mathf.Max(1, Mathf.RoundToInt(basePayout * mult));
            _world.MoneyDollars += earnedDollars;
            _world.RunNetWorthEarnedDollars += earnedDollars;
            _world.TotalOrdersDelivered++;

            if (venue == SaleVenueKind.PhoneDelivery)
            {
                _world.StreetHeat01 = Mathf.Clamp01(_world.StreetHeat01 + (allSmellFree ? 0.02f : 0.06f));
            }
            else
            {
                float heat = _world.StreetHeat01;
                LandlordAndPlazaRules.RecordExternalDelivery(_world.Landlord, venue, allSmellFree, ref heat);
                _world.StreetHeat01 = heat;
            }

            _world.ActiveOrders.RemoveAt(orderIndex);
            EnsureActivePhoneOrders();
            RefreshAllStorageShelfVisuals();
            _audio?.PlaySfx("cash_register");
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

            RoomGridRules.TryResolveInteractionCell(CurrentRoomWidth, CurrentRoomDepth, in station.Data, out GridCoord frontCell);
            Vector3 frontWorld = CellToWorldCenter(frontCell);
            Vector3 stationWorld = station.Root.transform.position;

            InterruptIdleLifeForPlayerAction();

            switch (station.Kind)
            {
                case BasementItemKind.Fridge:
                    if (_world.PlayerNeeds.FridgeStockCount <= 0)
                    {
                        ShowToast("convenience.fridge_empty", 3.0f);
                        return false;
                    }
                    StartCozyLivingActivity(IdleLifeActionKind.EatAtFridge, instanceId, frontCell, 3.2f);
                    return true;

                case BasementItemKind.Bed:
                    StartCozyLivingActivity(IdleLifeActionKind.NapOnBed, instanceId, frontCell, 5.2f);
                    return true;

                case BasementItemKind.Sofa:
                    StartCozyLivingActivity(IdleLifeActionKind.WatchTvOnSofa, instanceId, frontCell, 5.2f);
                    return true;

                case BasementItemKind.TvStand:
                {
                    int sofaId = FindFirstVisualIdOfKind(BasementItemKind.Sofa);
                    if (sofaId > 0 && _visualsById.TryGetValue(sofaId, out PlacedStationVisual sofaVis))
                    {
                        RoomGridRules.TryResolveInteractionCell(CurrentRoomWidth, CurrentRoomDepth, in sofaVis.Data, out GridCoord sofaFront);
                        StartCozyLivingActivity(IdleLifeActionKind.WatchTvOnSofa, sofaId, sofaFront, 5.2f);
                        return true;
                    }
                    return false;
                }

                case BasementItemKind.LoFiRadio:
                    if (_audio != null)
                        _audio.SelectTape((_audio.CurrentTapeIndex + 1) % 3);
                    StartCozyLivingActivity(IdleLifeActionKind.VibeByRadio, instanceId, frontCell, 4.2f);
                    return true;

                case BasementItemKind.StorageShelf:
                {
                    StorageCategory nextCat = StorageShelfAndInventoryRules.CycleShelfCategory(_world.Storage, instanceId, _world.Batches);
                    RefreshAllStorageShelfVisuals();
                    _audio?.PlaySfx("ui_click");
                    string catName = Loc.Get(StorageShelfAndInventoryRules.GetCategoryNameKey(nextCat));
                    ShowToast("storage.shelf.cycle_toast", 2.8f, Loc.Format("storage.shelf.cycle_toast", catName));
                    return true;
                }

                case BasementItemKind.EdiblesKitchen:
                {
                    int idxA = FindBestPackableBatchIndex();
                    int idxB = idxA >= 0 ? FindBestPackableBatchIndex(_world.Batches[idxA].BatchId) : -1;
                    if (idxA < 0 || idxB < 0)
                    {
                        ShowToast("kitchen.err.need_buds", 2.8f);
                        return false;
                    }
                    if (_world.Storage.KitchenBases <= 0)
                    {
                        ShowToast("kitchen.err.need_base", 2.8f);
                        return false;
                    }
                    if (!StorageShelfAndInventoryRules.HasRoomForEdiblesCraft(
                            _world.Storage, _world.Batches, _world.Batches[idxA], _world.Batches[idxB]))
                    {
                        ShowToast("storage.err.full_ready", 3.0f);
                        return false;
                    }

                    CannabisStrainId strain = _world.Batches[idxA].Strain;
                    _playerModalStationId = instanceId;
                    _playerAvatar.CommandWalkAndWork(frontWorld, stationWorld, AvatarWorkPose.StandingBench);
                    modalStage.OpenMiniGame(
                        ModalMiniGameMode.EdiblesKitchen,
                        CraftGrade.SPlus,
                        acc =>
                        {
                            _playerModalStationId = 0;
                            int cbIdxA = FindBestPackableBatchIndex();
                            int cbIdxB = cbIdxA >= 0 ? FindBestPackableBatchIndex(_world.Batches[cbIdxA].BatchId) : -1;
                            if (cbIdxA < 0 || cbIdxB < 0)
                            {
                                ShowToast("kitchen.err.need_buds", 2.8f);
                                _playerAvatar.ClearWorkPose();
                                StateChanged?.Invoke();
                                return;
                            }
                            if (_world.Storage.KitchenBases <= 0)
                            {
                                ShowToast("kitchen.err.need_base", 2.8f);
                                _playerAvatar.ClearWorkPose();
                                StateChanged?.Invoke();
                                return;
                            }

                            ProductBatch budA = _world.Batches[cbIdxA];
                            ProductBatch budB = _world.Batches[cbIdxB];
                            if (!StorageShelfAndInventoryRules.HasRoomForEdiblesCraft(_world.Storage, _world.Batches, budA, budB))
                            {
                                ShowToast("storage.err.full_ready", 3.0f);
                                _playerAvatar.ClearWorkPose();
                                StateChanged?.Invoke();
                                return;
                            }

                            int firstRemove = Math.Max(cbIdxA, cbIdxB);
                            int secondRemove = Math.Min(cbIdxA, cbIdxB);
                            _world.Batches.RemoveAt(firstRemove);
                            _world.Batches.RemoveAt(secondRemove);
                            bool baseWasGeneral = _world.Storage.GeneralKitchenBases > 0;
                            StorageShelfAndInventoryRules.TryConsumeKitchenBase(_world.Storage);

                            ProductBatch brownie = EdiblesAndStrainsRules.CraftArtisanBrownie(budA, budB, _nextBatchId++, acc);
                            if (!StorageShelfAndInventoryRules.AssignBatchSlotWithOverflow(_world.Storage, _world.Batches, ref brownie))
                            {
                                _world.Batches.Add(budA);
                                _world.Batches.Add(budB);
                                _world.Storage.SetPrimaryCount(PrimaryInputKind.KitchenBase, _world.Storage.KitchenBases + 1);
                                if (baseWasGeneral)
                                    _world.Storage.SetGeneralPrimaryCount(PrimaryInputKind.KitchenBase, _world.Storage.GeneralKitchenBases + 1);
                                ShowToast("storage.err.full_ready", 3.0f);
                                _playerAvatar.ClearWorkPose();
                                StateChanged?.Invoke();
                                return;
                            }

                            _world.Batches.Add(brownie);
                            RecordManualGrade(brownie.Grade);
                            BatchProduced?.Invoke("brownie", brownie.Grade);
                            _audio?.PlaySfx("oven_ding");
                            RefreshAllStorageShelfVisuals();
                            _playerAvatar.ClearWorkPose();
                            StateChanged?.Invoke();
                        },
                        strain: strain);
                    StateChanged?.Invoke();
                    return true;
                }

                case BasementItemKind.ClayPot:
                {
                    PotStationState pot = FindPotState(instanceId);
                    if (pot == null)
                        return false;

                    if (pot.Phase != PotPhase.Empty && pot.Phase != PotPhase.ReadyToHarvest && !pot.IsWaitingForWater
                        && !_world.HasDirectOverheadUvLamp(station.Data.Origin))
                    {
                        ShowToast("station.pot.needs_uv", 3.0f);
                        return false;
                    }

                    if (pot.Phase == PotPhase.Empty)
                    {
                        CannabisStrainId strainToPlant = _world.Storage.SelectedPlantStrain;
                        if (StorageShelfAndInventoryRules.TryConsumePlantingInputs(_world.Storage, strainToPlant, out CannabisStrainId consumedStrain))
                            strainToPlant = consumedStrain;

                        _playerModalStationId = instanceId;
                        _playerAvatar.CommandWalkAndWork(frontWorld, stationWorld, AvatarWorkPose.CrouchingLowPot);
                        modalStage.OpenMiniGame(ModalMiniGameMode.PotPlant, CraftGrade.B, acc =>
                        {
                            pot.ApplyPlanting(acc, strainToPlant);
                            RefreshStationBadge(station);
                            RefreshAllStorageShelfVisuals();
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
                        }, strain: strainToPlant);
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
                        if (!StorageShelfAndInventoryRules.HasRoomInCategory(
                                _world.Storage, _world.Batches, StorageCategory.IntermediateStock, BasementSliceRules.HarvestBudsPerPot))
                        {
                            ShowToast("storage.err.full_intermediate", 3.2f);
                            return false;
                        }

                        _playerModalStationId = instanceId;
                        _playerAvatar.CommandWalkAndWork(frontWorld, stationWorld, AvatarWorkPose.CrouchingLowPot);
                        modalStage.OpenMiniGame(ModalMiniGameMode.PotHarvest, CraftGrade.B, acc =>
                        {
                            _playerModalStationId = 0;
                            bool hasGolden = _world.UnlockedTalents.Contains(GrimoirePrestigeRules.TalentGoldenZone);
                            var harvested = new List<ProductBatch>(BasementSliceRules.HarvestBudsPerPot);
                            int added = BasementSliceRules.HarvestPotToBuds(
                                pot,
                                ref _nextBatchId,
                                acc,
                                hasGolden,
                                harvested,
                                BasementSliceRules.HarvestBudsPerPot);
                            int storedCount = 0;
                            CraftGrade firstGrade = CraftGrade.C;
                            for (int i = 0; i < harvested.Count; i++)
                            {
                                ProductBatch bud = harvested[i];
                                if (StorageShelfAndInventoryRules.TryStoreBatchWithOverflow(_world.Storage, _world.Batches, bud))
                                {
                                    if (storedCount == 0)
                                        firstGrade = bud.Grade;
                                    storedCount++;
                                }
                            }
                            if (added > 0 && storedCount > 0)
                            {
                                RecordManualGrade(firstGrade);
                                BatchProduced?.Invoke("harvest", firstGrade);
                                _audio?.PlaySfx("snip");
                            }
                            _playerAvatar.ClearWorkPose();
                            RefreshStationBadge(station);
                            RefreshAllStorageShelfVisuals();
                            StateChanged?.Invoke();
                        }, strain: pot.PlantedStrain);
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
                            ProductBatch source = _world.Batches[idxNow];
                            if (!StorageShelfAndInventoryRules.HasRoomForStageTransition(_world.Storage, _world.Batches, source, BatchStage.Cured))
                                break;
                            ProductBatch cured = BasementSliceRules.RefineInCuringRack(source, acc);
                            if (!StorageShelfAndInventoryRules.AssignBatchSlotWithOverflow(_world.Storage, _world.Batches, ref cured, replacingBatchId: source.BatchId))
                                break;
                            _world.Batches[idxNow] = cured;
                            if (cured.Grade > bestCured)
                                bestCured = cured.Grade;
                            curedCount++;
                        }
                        if (curedCount > 0)
                        {
                            RecordManualGrade(bestCured);
                            BatchProduced?.Invoke("cure", bestCured);
                            RefreshAllStorageShelfVisuals();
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
                            ProductBatch source = _world.Batches[idxNow];
                            if (!StorageShelfAndInventoryRules.HasRoomForStageTransition(_world.Storage, _world.Batches, source, BatchStage.Infused))
                                break;
                            ProductBatch infused = BasementSliceRules.RefineInTerpeneInfuser(source, acc, allowSPlus);
                            if (!StorageShelfAndInventoryRules.AssignBatchSlotWithOverflow(_world.Storage, _world.Batches, ref infused, replacingBatchId: source.BatchId))
                                break;
                            _world.Batches[idxNow] = infused;
                            if (infused.Grade > bestInfused)
                                bestInfused = infused.Grade;
                            infusedCount++;
                        }
                        if (infusedCount > 0)
                        {
                            RecordManualGrade(bestInfused);
                            BatchProduced?.Invoke("infuse", bestInfused);
                            RefreshAllStorageShelfVisuals();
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
                    if (!StorageShelfAndInventoryRules.HasRoomForStageTransition(_world.Storage, _world.Batches, _world.Batches[batchIdx], BatchStage.Packaged))
                    {
                        ShowToast("storage.err.full_ready", 3.2f);
                        return false;
                    }

                    CraftGrade ceil = _world.Batches[batchIdx].AllowedCeiling;
                    CannabisStrainId budStrain = _world.Batches[batchIdx].Strain;
                    int dedicatedReadyFree = Mathf.Max(0,
                        StorageShelfAndInventoryRules.GetDedicatedCategoryCapacity(_world.Storage, StorageCategory.ReadyToSell)
                        - StorageShelfAndInventoryRules.GetDedicatedCategoryUsedCount(_world.Storage, _world.Batches, StorageCategory.ReadyToSell));
                    int generalFree = Mathf.Max(0,
                        StorageShelfAndInventoryRules.GetGeneralShelfCapacity(_world.Storage)
                        - StorageShelfAndInventoryRules.GetGeneralShelfUsedCount(_world.Storage, _world.Batches));
                    int generalPackableCount = 0;
                    for (int i = 0; i < _world.Batches.Count; i++)
                    {
                        if (_world.Batches[i].Stage != BatchStage.Packaged && _world.Batches[i].StoredInGeneralShelf)
                            generalPackableCount++;
                    }
                    int freeReadySlots = Mathf.Max(1, dedicatedReadyFree + generalFree + generalPackableCount);
                    int tableBuds = Mathf.Clamp(Mathf.Min(CountPackableBuds(), freeReadySlots), 1, 5);
                    _playerModalStationId = instanceId;
                    _playerAvatar.CommandWalkAndWork(frontWorld, stationWorld, AvatarWorkPose.StandingBench);
                    modalStage.OpenMiniGame(
                        ModalMiniGameMode.PackingBench,
                        ceil,
                        onCompletedWithAccuracy01: _ =>
                        {
                            _playerModalStationId = 0;
                            _playerAvatar.ClearWorkPose();
                            RefreshAllStorageShelfVisuals();
                            StateChanged?.Invoke();
                        },
                        isInitialSeedWatering: false,
                        budsOnTableCount: tableBuds,
                        onSinglePackCompleted: singleAcc =>
                        {
                            int idxNow = FindBestPackableBatchIndex();
                            if (idxNow >= 0)
                            {
                                ProductBatch source = _world.Batches[idxNow];
                                if (StorageShelfAndInventoryRules.HasRoomForStageTransition(_world.Storage, _world.Batches, source, BatchStage.Packaged))
                                {
                                    ProductBatch packed = BasementSliceRules.PackageBatch(source, singleAcc);
                                    if (StorageShelfAndInventoryRules.AssignBatchSlotWithOverflow(
                                            _world.Storage, _world.Batches, ref packed, replacingBatchId: source.BatchId))
                                    {
                                        StorageShelfAndInventoryRules.TryConsumeEmptyZipPouch(_world.Storage);
                                        _world.Batches[idxNow] = packed;
                                        RecordManualGrade(packed.Grade);
                                        BatchProduced?.Invoke("pack", packed.Grade);
                                        _audio?.PlaySfx("zip_seal");
                                        RefreshAllStorageShelfVisuals();
                                        StateChanged?.Invoke();
                                    }
                                }
                            }
                        },
                        strain: budStrain);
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
                    if (_isOperatorChatOpen)
                    {
                        CloseOperatorChat();
                        return;
                    }
                    if (_isBuildMode)
                    {
                        SetBuildMode(false);
                        return;
                    }
                    SetPaused(!_isPaused);
                    return;
                }

                if (_isPaused)
                    return;

                if (kb.qKey.wasPressedThisFrame) RotateCameraQuarterTurn(-1);
                if (kb.eKey.wasPressedThisFrame) RotateCameraQuarterTurn(1);
                if (kb.vKey.wasPressedThisFrame && (modalStage == null || !modalStage.IsOpen))
                    SetAlleyScreen(!IsInAlleyScreen);
                if (kb.pKey.wasPressedThisFrame && (modalStage == null || !modalStage.IsOpen))
                    SetPlazaScreen(!IsInPlazaScreen);
                if (kb.cKey.wasPressedThisFrame && (modalStage == null || !modalStage.IsOpen))
                    SetConvenienceScreen(!IsInConvenienceScreen);
                if (kb.bKey.wasPressedThisFrame && (modalStage == null || !modalStage.IsOpen))
                    SetBuildMode(!_isBuildMode);
                if (kb.rKey.wasPressedThisFrame && _isBuildMode)
                    RotateSelectedBuildItem();
            }

            if (_isPaused || (modalStage != null && modalStage.IsOpen))
            {
                _secondsSincePlayerInput = 0f;
                return;
            }

            Mouse mouse = Mouse.current;
            if (mouse == null || roomCamera == null || IsMouseOverHudUi)
                return;

            if (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)
                _secondsSincePlayerInput = 0f;

            Ray ray = roomCamera.ScreenPointToRay(mouse.position.ReadValue());

            if (_isBuildMode)
            {
                if (mouse.rightButton.wasPressedThisFrame)
                    RotateSelectedBuildItem();

                if (_buildToolMode == BuildToolMode.Sell)
                {
                    if (mouse.leftButton.wasPressedThisFrame && Physics.Raycast(ray, out RaycastHit sellHit, 60f))
                    {
                        foreach (KeyValuePair<int, PlacedStationVisual> kv in _visualsById)
                        {
                            if (sellHit.transform == kv.Value.Root.transform || sellHit.transform.IsChildOf(kv.Value.Root.transform))
                            {
                                TrySellFurnitureInstance(kv.Key, out _, out _);
                                return;
                            }
                        }
                    }
                    return;
                }

                if (_buildToolMode == BuildToolMode.Store)
                {
                    if (mouse.leftButton.wasPressedThisFrame && Physics.Raycast(ray, out RaycastHit storeHit, 60f))
                    {
                        foreach (KeyValuePair<int, PlacedStationVisual> kv in _visualsById)
                        {
                            if (storeHit.transform == kv.Value.Root.transform || storeHit.transform.IsChildOf(kv.Value.Root.transform))
                            {
                                TryStoreFurnitureToInventory(kv.Key, out _);
                                return;
                            }
                        }
                    }
                    return;
                }

                if (_buildToolMode == BuildToolMode.Move && _movingFurnitureInstanceId <= 0)
                {
                    if (mouse.leftButton.wasPressedThisFrame && Physics.Raycast(ray, out RaycastHit pickHit, 60f))
                    {
                        foreach (KeyValuePair<int, PlacedStationVisual> kv in _visualsById)
                        {
                            if (pickHit.transform == kv.Value.Root.transform || pickHit.transform.IsChildOf(kv.Value.Root.transform))
                            {
                                _movingFurnitureInstanceId = kv.Key;
                                _selectedBuildKind = kv.Value.Kind;
                                _selectedBuildRotation = kv.Value.Data.QuarterTurnsClockwise;
                                RebuildBuildGhostForSelectedKind();
                                if (_buildGhostRoot != null)
                                    _buildGhostRoot.gameObject.SetActive(true);
                                _audio?.PlaySfx("ui_click");
                                StateChanged?.Invoke();
                                return;
                            }
                        }
                    }
                    return;
                }

                Plane floorPlane = new Plane(Vector3.up, Vector3.zero);
                if (floorPlane.Raycast(ray, out float dist))
                {
                    Vector3 hit = ray.GetPoint(dist);
                    GridCoord cell = WorldToCell(hit);
                    UpdateBuildGhostVisual(cell);

                    if (mouse.leftButton.wasPressedThisFrame)
                    {
                        if (_buildToolMode == BuildToolMode.Move && _movingFurnitureInstanceId > 0)
                            TryMoveFurnitureToCell(_movingFurnitureInstanceId, cell, _selectedBuildRotation, out _);
                        else
                            TryPlaceOwnedFurniture(_selectedBuildKind, cell, _selectedBuildRotation, out _);
                    }
                }
                return;
            }

            // Zoom suave no scroll fora do modal
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f)
                _targetCameraBoomMeters = Mathf.Clamp(_targetCameraBoomMeters - Mathf.Sign(scroll) * 0.95f, 10.0f, 34.0f);

            // Clique 100% no mouse nas estações, no Operador (abre Chat!), no cliente do Beco/Praça ou no disjuntor!
            if (mouse.leftButton.wasPressedThisFrame && Physics.Raycast(ray, out RaycastHit hitInfo, 60f))
            {
                if (hitInfo.transform != null && hitInfo.transform.name == "BreakerBoxInteractive")
                {
                    TryResetBreaker();
                    return;
                }

                if ((_operatorAvatar != null && (hitInfo.transform == _operatorAvatar.transform || hitInfo.transform.IsChildOf(_operatorAvatar.transform)))
                    || (_secondOperatorAvatar != null && (hitInfo.transform == _secondOperatorAvatar.transform || hitInfo.transform.IsChildOf(_secondOperatorAvatar.transform))))
                {
                    OpenOperatorChat();
                    return;
                }

                if (_alleyClientAvatar != null
                    && (hitInfo.transform == _alleyClientAvatar.transform || hitInfo.transform.IsChildOf(_alleyClientAvatar.transform)))
                {
                    StartAlleyHandoffForOrder(0);
                    return;
                }

                if (_plazaClientAvatar != null
                    && (hitInfo.transform == _plazaClientAvatar.transform || hitInfo.transform.IsChildOf(_plazaClientAvatar.transform)))
                {
                    StartPlazaHandoffForOrder(0);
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

        void TickDayCycleAndLandlord(float dt)
        {
            int money = _world.MoneyDollars;
            bool dayClosed = DayCycleAndBillsRules.TickDayCycle(
                _world.DayCycle,
                dt,
                _world.HiredOperatorsCount,
                _latestRiskSnapshot.PowerLoadRatio * CurrentBreakerCapacityWatts,
                ref money,
                out DailyBillsSummary summary);
            _world.MoneyDollars = money;
            if (dayClosed)
            {
                NotifyDailyBillsToast(summary);
                StateChanged?.Invoke();
            }

            // Atualiza luz e vidro da janela conforme fase do dia (Entardecer -> Noite Chuvosa -> Madrugada -> Amanhecer)
            Color winCol = _world.DayCycle.CurrentPhase switch
            {
                DayPhase.Evening => new Color(0.95f, 0.54f, 0.30f),
                DayPhase.RainyNight => new Color(0.35f, 0.58f, 0.88f),
                DayPhase.LateNight => new Color(0.24f, 0.30f, 0.68f),
                _ => new Color(0.76f, 0.56f, 0.78f),
            };
            if (_rainWindowLight != null)
                _rainWindowLight.color = Color.Lerp(_rainWindowLight.color, winCol, dt * 1.5f);
            if (_rainWindowMat != null)
                _rainWindowMat.color = Color.Lerp(_rainWindowMat.color, winCol, dt * 1.5f);

            bool wasRinging = _world.Landlord.IsIntercomRinging;
            LandlordAndPlazaRules.TickTimers(_world.Landlord, _latestRiskSnapshot.NetSmell01, dt);
            if (!wasRinging && _world.Landlord.IsIntercomRinging)
            {
                _audio?.PlaySfx("intercom_ring");
                StateChanged?.Invoke();
            }
        }

        void TickPotsAndOperator(float dt)
        {
            _world.StreetHeat01 = Mathf.MoveTowards(_world.StreetHeat01, 0f, dt * 0.008f);

            bool radioBoost = _world.HasLoFiRadioBoost();
            float needsMult = PlayerNeedsAndLifeRules.ComputeMovementSpeedMultiplier(_world.PlayerNeeds);
            float opWageMult = _world.DayCycle.IsOperatorSlowedByUnpaidWages ? 0.55f : 1.0f;
            _playerAvatar.SetSpeedBoost(radioBoost, needsMult);
            if (_operatorAvatar != null)
                _operatorAvatar.SetSpeedBoost(radioBoost, opWageMult);
            if (_secondOperatorAvatar != null)
                _secondOperatorAvatar.SetSpeedBoost(radioBoost, opWageMult);

            if (_breakerTripped)
                return;

            bool pausedByLandlord = _world.Landlord.PauseCultivationSecondsRemaining > 0.1f;
            bool extraUvTalent = _world.UnlockedTalents.Contains(GrimoirePrestigeRules.TalentHiddenWiring);
            if (!pausedByLandlord)
            {
                for (int i = 0; i < _world.Pots.Count; i++)
                {
                    PotStationState pot = _world.Pots[i];
                    if (_visualsById.TryGetValue(pot.InstanceId, out PlacedStationVisual vis))
                    {
                        PotPhase before = pot.Phase;
                        bool waitingBefore = pot.IsWaitingForWater;
                        bool hasOverheadUv = _world.HasDirectOverheadUvLamp(vis.Data.Origin);
                        pot.TickGrowth(dt, hasOverheadUv, extraUvTalent);

                        UpdatePotPlantScaleAndBadge(vis, pot);
                        if (before != pot.Phase || waitingBefore != pot.IsWaitingForWater)
                            StateChanged?.Invoke();
                    }
                }
            }

            if (_world.HasHiredOperator && _operatorAvatar != null)
                TickBotanistOperator(dt * (_world.HiredOperatorsCount >= 2 ? 1.55f : 1.0f) * opWageMult, radioBoost);
        }

        void TickPlayerNeedsAndIdleLife(float dt)
        {
            bool modalOpen = modalStage != null && modalStage.IsOpen;
            bool radioActive = _world.HasLoFiRadioBoost();

            // Decaimento suave das 3 necessidades cozy (Energia, Fome, Diversão)
            PlayerNeedsAndLifeRules.TickNeedsDecay(_world.PlayerNeeds, dt, modalOpen, radioActive);

            // Executa rotina de descanso / vida própria ociosa do boneco do jogador (nunca trabalhando!)
            if (_activeLifeActivity != IdleLifeActionKind.None && !modalOpen && !_isBuildMode)
            {
                if (!_playerAvatar.IsMoving)
                {
                    _lifeActivityRemainingSeconds -= dt;
                    switch (_activeLifeActivity)
                    {
                        case IdleLifeActionKind.EatAtFridge:
                            if (!_activeLifeFridgeConsumed)
                            {
                                _activeLifeFridgeConsumed = true;
                                PlayerNeedsAndLifeRules.TryConsumeBestSnackFromFridge(_world.PlayerNeeds, out _);
                                StateChanged?.Invoke();
                            }
                            break;
                        case IdleLifeActionKind.NapOnBed:
                            PlayerNeedsAndLifeRules.TickBedRest(_world.PlayerNeeds, dt);
                            if (_world.PlayerNeeds.Energy01 >= 0.98f)
                                _lifeActivityRemainingSeconds = 0f;
                            break;
                        case IdleLifeActionKind.WatchTvOnSofa:
                            SetRoomTvActiveVisual(true);
                            PlayerNeedsAndLifeRules.TickSofaRelax(_world.PlayerNeeds, _world.HasTvInRoom(), dt);
                            if (_world.PlayerNeeds.Fun01 >= 0.98f)
                                _lifeActivityRemainingSeconds = 0f;
                            break;
                        case IdleLifeActionKind.VibeByRadio:
                            PlayerNeedsAndLifeRules.TickRadioVibe(_world.PlayerNeeds, dt);
                            break;
                    }

                    if (_lifeActivityRemainingSeconds <= 0f)
                    {
                        _activeLifeActivity = IdleLifeActionKind.None;
                        _activeLifeFridgeConsumed = false;
                        _playerAvatar.ClearWorkPose();
                        SetRoomTvActiveVisual(false);
                        _secondsSincePlayerInput = 1.5f; // pequena pausa antes da próxima atividade ociosa
                        StateChanged?.Invoke();
                    }
                }
            }
            else if (!modalOpen && !_isBuildMode && _activeViewMode == RoomCameraViewMode.Basement && !_playerAvatar.IsMoving)
            {
                _secondsSincePlayerInput += dt;
                if (_secondsSincePlayerInput >= 4.5f)
                {
                    IdleLifeDecision decision = PlayerNeedsAndLifeRules.DecideIdleLifeAction(
                        _world.PlayerNeeds,
                        _world.PlacedItems,
                        CurrentRoomWidth,
                        CurrentRoomDepth,
                        ref _idleLifeRng);
                    if (decision.Action != IdleLifeActionKind.None)
                    {
                        StartCozyLivingActivity(
                            decision.Action,
                            decision.TargetFurnitureInstanceId,
                            decision.TargetWalkCell,
                            decision.SuggestedDurationSeconds);
                    }
                }
            }

            _hudNeedsRefreshTimer += dt;
            if (_hudNeedsRefreshTimer >= 0.65f)
            {
                _hudNeedsRefreshTimer = 0f;
                StateChanged?.Invoke();
            }
        }

        void StartCozyLivingActivity(IdleLifeActionKind action, int targetFurnitureId, GridCoord walkCell, float durationSeconds)
        {
            _activeLifeActivity = action;
            _lifeActivityRemainingSeconds = durationSeconds;
            _activeLifeFridgeConsumed = false;
            SetRoomTvActiveVisual(false);

            Vector3 walkWorld = CellToWorldCenter(new GridCoord(
                Mathf.Clamp(walkCell.X, 0, CurrentRoomWidth - 1),
                Mathf.Clamp(walkCell.Z, 0, CurrentRoomDepth - 1)));
            Vector3 lookWorld = new Vector3(CurrentRoomWidth * 0.5f, 0f, CurrentRoomDepth);

            if (targetFurnitureId > 0 && _visualsById.TryGetValue(targetFurnitureId, out PlacedStationVisual vis))
                lookWorld = vis.Root.transform.position;

            if (action == IdleLifeActionKind.WatchTvOnSofa)
            {
                int tvId = FindFirstVisualIdOfKind(BasementItemKind.TvStand);
                if (tvId > 0 && _visualsById.TryGetValue(tvId, out PlacedStationVisual tvVis))
                    lookWorld = tvVis.Root.transform.position;
            }

            AvatarWorkPose pose = action switch
            {
                IdleLifeActionKind.EatAtFridge => AvatarWorkPose.EatingFridge,
                IdleLifeActionKind.NapOnBed => AvatarWorkPose.SleepingBed,
                IdleLifeActionKind.WatchTvOnSofa => AvatarWorkPose.SittingSofa,
                IdleLifeActionKind.VibeByRadio => AvatarWorkPose.VibingRadio,
                _ => AvatarWorkPose.IdleLookAround,
            };

            _playerAvatar.CommandWalkAndWork(walkWorld, lookWorld, pose);
        }

        void SetRoomTvActiveVisual(bool isOn)
        {
            foreach (KeyValuePair<int, PlacedStationVisual> kv in _visualsById)
            {
                if (kv.Value.Kind != BasementItemKind.TvStand)
                    continue;
                if (kv.Value.TvScreenRenderer != null)
                {
                    kv.Value.TvScreenRenderer.material.color = isOn
                        ? new Color(0.42f, 0.72f, 1.0f)
                        : new Color(0.10f, 0.12f, 0.18f);
                }
                if (kv.Value.TvGlowLight != null)
                    kv.Value.TvGlowLight.intensity = isOn ? 2.1f : 0f;
            }
        }

        int FindFirstVisualIdOfKind(BasementItemKind kind)
        {
            foreach (KeyValuePair<int, PlacedStationVisual> kv in _visualsById)
            {
                if (kv.Value.Kind == kind)
                    return kv.Key;
            }
            return 0;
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
                OperatorTaskDecision candidateTask = _world.DecideNextOperatorTask(lockedStationId);
                // Operador respeita silenciosamente a capacidade das estantes (o jogador descobre clicando nele para conversar!)
                if (candidateTask.Kind == OperatorTaskKind.HarvestPot
                    && !StorageShelfAndInventoryRules.HasRoomInCategory(
                        _world.Storage, _world.Batches, StorageCategory.IntermediateStock, BasementSliceRules.HarvestBudsPerPot))
                {
                    _operatorAvatar.ClearWorkPose();
                    return;
                }
                if (candidateTask.Kind == OperatorTaskKind.PackBatch)
                {
                    int targetIdx = _world.Batches.FindIndex(b => b.BatchId == candidateTask.TargetBatchId);
                    bool canPackRoom = targetIdx >= 0
                        ? StorageShelfAndInventoryRules.HasRoomForStageTransition(
                            _world.Storage, _world.Batches, _world.Batches[targetIdx], BatchStage.Packaged)
                        : StorageShelfAndInventoryRules.HasRoomInCategory(
                            _world.Storage, _world.Batches, StorageCategory.ReadyToSell, 1);
                    if (!canPackRoom)
                    {
                        _operatorAvatar.ClearWorkPose();
                        return;
                    }
                }

                _activeOperatorTask = candidateTask;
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
                    RoomGridRules.TryResolveInteractionCell(CurrentRoomWidth, CurrentRoomDepth, in st.Data, out GridCoord front);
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
            RefreshAllStorageShelfVisuals();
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
                    if (pot != null
                        && pot.Phase == PotPhase.ReadyToHarvest
                        && StorageShelfAndInventoryRules.HasRoomInCategory(
                            _world.Storage, _world.Batches, StorageCategory.IntermediateStock, BasementSliceRules.HarvestBudsPerPot))
                    {
                        var harvested = new List<ProductBatch>(BasementSliceRules.HarvestBudsPerPot);
                        BasementSliceRules.HarvestPotToBuds(
                            pot,
                            ref _nextBatchId,
                            opAcc,
                            hasGoldenZoneTalent: false,
                            harvested,
                            BasementSliceRules.HarvestBudsPerPot);
                        for (int i = 0; i < harvested.Count; i++)
                            StorageShelfAndInventoryRules.TryStoreBatchWithOverflow(_world.Storage, _world.Batches, harvested[i]);
                    }
                    break;
                }
                case OperatorTaskKind.CureBatch:
                {
                    for (int k = 0; k < BasementSliceRules.MaxBudsPerRefinementCycle; k++)
                    {
                        int idx = FindBatchIndexInStage(BatchStage.RawHarvest);
                        if (idx < 0)
                            break;
                        ProductBatch source = _world.Batches[idx];
                        if (!StorageShelfAndInventoryRules.HasRoomForStageTransition(_world.Storage, _world.Batches, source, BatchStage.Cured))
                            break;
                        ProductBatch cured = BasementSliceRules.RefineInCuringRack(source, opAcc);
                        if (!StorageShelfAndInventoryRules.AssignBatchSlotWithOverflow(_world.Storage, _world.Batches, ref cured, replacingBatchId: source.BatchId))
                            break;
                        _world.Batches[idx] = cured;
                    }
                    break;
                }
                case OperatorTaskKind.PackBatch:
                {
                    int idx = _world.Batches.FindIndex(b => b.BatchId == task.TargetBatchId && b.Stage != BatchStage.Packaged);
                    if (idx < 0)
                        idx = FindBestPackableBatchIndex();
                    if (idx >= 0)
                    {
                        ProductBatch source = _world.Batches[idx];
                        if (StorageShelfAndInventoryRules.HasRoomForStageTransition(_world.Storage, _world.Batches, source, BatchStage.Packaged))
                        {
                            ProductBatch packed = BasementSliceRules.PackageBatch(source, opAcc);
                            if (StorageShelfAndInventoryRules.AssignBatchSlotWithOverflow(_world.Storage, _world.Batches, ref packed, replacingBatchId: source.BatchId))
                            {
                                StorageShelfAndInventoryRules.TryConsumeEmptyZipPouch(_world.Storage);
                                _world.Batches[idx] = packed;
                            }
                        }
                    }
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
        void RebuildRoomDioramaForCurrentSize()
        {
            if (_roomGeometryRoot != null)
                Destroy(_roomGeometryRoot.gameObject);
            _wallDescriptors.Clear();
            _wallMaterials.Clear();
            _wallCurrentHeights.Clear();
            _cassetteShelfRoot = null;
            _targetCameraBoomMeters = IsometricCameraAndCutawayRules.ComputeIdealRoomBoomMeters(CurrentRoomWidth, CurrentRoomDepth);
            BuildRoomDioramaGeometry();
            RebuildCassetteTrophies();
            UpdateIsometricCamera(0f, snapImmediate: true);
        }

        void ClearAllItemVisuals()
        {
            foreach (KeyValuePair<int, PlacedStationVisual> kv in _visualsById)
            {
                if (kv.Value.Root != null)
                    Destroy(kv.Value.Root);
            }
            _visualsById.Clear();
            EnsureOperatorAvatarsMatchCount();
        }

        void RebuildSceneFromWorldState()
        {
            RebuildRoomDioramaForCurrentSize();
            ClearAllItemVisuals();

            int maxId = 0;
            for (int i = 0; i < _world.PlacedItems.Count; i++)
            {
                PlacedFurnitureItem item = _world.PlacedItems[i];
                if (item.InstanceId > maxId) maxId = item.InstanceId;
                if (!BasementCatalog.TryGetSpecByItemId(item.ItemId, out BasementItemSpec spec))
                    continue;

                RoomGridRules.ComputeRotatedFootprint(item.BaseWidth, item.BaseDepth, item.QuarterTurnsClockwise, out int w, out int d);
                Vector3 worldCenter = new Vector3(item.Origin.X + w * 0.5f, 0f, item.Origin.Z + d * 0.5f);
                var root = new GameObject($"{spec.ItemId}_{item.InstanceId}");
                root.transform.SetParent(_itemsRoot, false);
                root.transform.position = worldCenter;
                root.transform.rotation = Quaternion.Euler(0f, RoomGridRules.NormalizeQuarterTurns(item.QuarterTurnsClockwise) * 90f, 0f);

                var visual = new PlacedStationVisual { Data = item, Kind = spec.Kind, Root = root };
                BuildFurnitureMesh(visual);
                _visualsById[item.InstanceId] = visual;
                if (spec.Kind == BasementItemKind.ClayPot)
                {
                    PotStationState pot = FindPotState(item.InstanceId);
                    if (pot != null) UpdatePotPlantScaleAndBadge(visual, pot);
                }
            }
            _nextInstanceId = maxId + 1;
            int maxBatchId = 0;
            for (int i = 0; i < _world.Batches.Count; i++)
            {
                if (_world.Batches[i].BatchId > maxBatchId)
                    maxBatchId = _world.Batches[i].BatchId;
            }
            _nextBatchId = Math.Max(_nextBatchId, maxBatchId + 1);
            EnsureOperatorAvatarsMatchCount();
            EnsureActivePhoneOrders();
            RefreshRisksAndSynergies();
            RefreshAllStorageShelfVisuals();
        }

        void BuildRoomDioramaGeometry()
        {
            int rw = CurrentRoomWidth;
            int rd = CurrentRoomDepth;
            _roomGeometryRoot = new GameObject($"BasementDiorama_{rw}x{rd}").transform;
            _roomGeometryRoot.SetParent(transform, false);

            if (_itemsRoot == null)
            {
                _itemsRoot = new GameObject("PlacedGridItems").transform;
                _itemsRoot.SetParent(transform, false);
            }

            Material tileA = LoFiMaterialPalette.GetLit("FloorTileA", new Color(0.20f, 0.18f, 0.17f), 0.22f);
            Material tileB = LoFiMaterialPalette.GetLit("FloorTileB", new Color(0.24f, 0.21f, 0.19f), 0.25f);

            for (int z = 0; z < rd; z++)
            {
                for (int x = 0; x < rw; x++)
                {
                    Material mat = ((x + z) & 1) == 0 ? tileA : tileB;
                    LoFiMaterialPalette.CreateStyledPrimitive(
                        PrimitiveType.Cube, $"Tile_{x}_{z}", _roomGeometryRoot,
                        new Vector3(x + 0.5f, -0.05f, z + 0.5f), new Vector3(0.98f, 0.10f, 0.98f), mat, keepCollider: true);
                }
            }

            // 4 paredes com shader IsometricCutawayLit dimensionadas dinamicamente para 8x6 ou 10x8!
            float halfW = rw * 0.5f;
            float halfD = rd * 0.5f;
            Color brickDark = new Color(0.19f, 0.20f, 0.25f, 1f);
            AddCutawayWall("Wall_South", new Vector3(halfW, 1.4f, -0.08f), new Vector3(rw + 0.2f, 2.8f, 0.16f),
                new Vec2(0f, 0f), new Vec2(rw, 0f), new Vec2(0f, -1f), brickDark);
            AddCutawayWall("Wall_North", new Vector3(halfW, 1.4f, rd + 0.08f), new Vector3(rw + 0.2f, 2.8f, 0.16f),
                new Vec2(0f, rd), new Vec2(rw, rd), new Vec2(0f, 1f), brickDark);
            AddCutawayWall("Wall_West", new Vector3(-0.08f, 1.4f, halfD), new Vector3(0.16f, 2.8f, rd + 0.2f),
                new Vec2(0f, 0f), new Vec2(0f, rd), new Vec2(-1f, 0f), brickDark);
            AddCutawayWall("Wall_East", new Vector3(rw + 0.08f, 1.4f, halfD), new Vector3(0.16f, 2.8f, rd + 0.2f),
                new Vec2(rw, 0f), new Vec2(rw, rd), new Vec2(1f, 0f), brickDark);

            // Janelinha alta de chuva (muda cor com o ciclo do dia!) + Quadro de Disjuntores clicável na parede oeste
            _rainWindowMat = LoFiMaterialPalette.CreateUniqueLit("RainWindowDyn", new Color(0.35f, 0.58f, 0.85f), 0.8f, 0.1f, new Color(0.15f, 0.30f, 0.52f));
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "RainBasementWindow", _roomGeometryRoot,
                new Vector3(halfW, 2.15f, rd + 0.01f), new Vector3(1.8f, 0.55f, 0.08f), _rainWindowMat);

            Material breakerMat = LoFiMaterialPalette.GetLit("BreakerSteel", new Color(0.38f, 0.42f, 0.46f), 0.5f, 0.5f);
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "BreakerBoxInteractive", _roomGeometryRoot,
                new Vector3(0.06f, 1.35f, 3.0f), new Vector3(0.14f, 0.48f, 0.36f), breakerMat, keepCollider: true);

            var warmGo = new GameObject("BasementWarmPendantLight");
            warmGo.transform.SetParent(_roomGeometryRoot, false);
            warmGo.transform.localPosition = new Vector3(halfW, 2.68f, halfD);
            _mainWarmLight = warmGo.AddComponent<Light>();
            _mainWarmLight.type = LightType.Point;
            _mainWarmLight.color = new Color(1.0f, 0.76f, 0.48f);
            _mainWarmLight.intensity = 3.1f;
            _mainWarmLight.range = 15f;

            var rainLightGo = new GameObject("RainWindowMoonLight");
            rainLightGo.transform.SetParent(_roomGeometryRoot, false);
            rainLightGo.transform.localPosition = new Vector3(halfW, 2.3f, rd - 0.4f);
            _rainWindowLight = rainLightGo.AddComponent<Light>();
            _rainWindowLight.type = LightType.Point;
            _rainWindowLight.color = new Color(0.38f, 0.62f, 0.95f);
            _rainWindowLight.intensity = 1.55f;
            _rainWindowLight.range = 10f;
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

        int PlaceItemInternal(BasementItemKind kind, GridCoord origin, int quarterTurns, bool freeStarter)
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

            return id;
        }

        void BuildFurnitureMesh(PlacedStationVisual v)
        {
            DetailedFurnitureBuildResult built = RoomFurnitureGrayboxBuilder.BuildDetailedGraybox(
                v.Root.transform,
                v.Kind,
                v.Data.InstanceId,
                isGhostPreview: false);

            v.PlantDynamicVisual = built.PlantDynamicVisual;
            v.StatusBadgeRenderer = built.StatusBadgeRenderer;
            v.TvScreenRenderer = built.TvScreenRenderer;
            v.TvGlowLight = built.TvGlowLight;
            v.ShelfCategoryBadgeRenderer = built.ShelfCategoryBadgeRenderer;
            v.ShelfStockVisuals.Clear();
            v.ShelfStockVisuals.AddRange(built.ShelfStockVisuals);
        }

        void RefreshAllStorageShelfVisuals()
        {
            foreach (KeyValuePair<int, PlacedStationVisual> kv in _visualsById)
            {
                if (kv.Value.Kind != BasementItemKind.StorageShelf)
                    continue;

                StorageCategory cat = StorageShelfAndInventoryRules.GetShelfCategory(_world.Storage, kv.Key);
                if (kv.Value.ShelfCategoryBadgeRenderer != null)
                {
                    kv.Value.ShelfCategoryBadgeRenderer.material.color = cat switch
                    {
                        StorageCategory.PrimaryInputs => new Color(0.95f, 0.72f, 0.24f),     // Âmbar = Insumos
                        StorageCategory.IntermediateStock => new Color(0.32f, 0.86f, 0.44f), // Verde = Em Processo
                        StorageCategory.General => new Color(0.84f, 0.56f, 0.96f),           // Lilás-Violeta = Estante Geral
                        _ => new Color(0.24f, 0.84f, 0.96f),                                 // Ciano = Prontos
                    };
                }

                int used = StorageShelfAndInventoryRules.GetCategoryUsedCount(_world.Storage, _world.Batches, cat);
                int max = Mathf.Max(1, StorageShelfAndInventoryRules.GetCategoryCapacity(_world.Storage, cat));
                int visibleProps = used <= 0 ? 0 : Mathf.Clamp(Mathf.CeilToInt((float)used / max * kv.Value.ShelfStockVisuals.Count), 1, kv.Value.ShelfStockVisuals.Count);
                for (int i = 0; i < kv.Value.ShelfStockVisuals.Count; i++)
                {
                    if (kv.Value.ShelfStockVisuals[i] != null)
                        kv.Value.ShelfStockVisuals[i].SetActive(i < visibleProps);
                }
            }
        }

        void BuildPlacementGhost()
        {
            _buildGhostRoot = new GameObject("BuildModeGhost").transform;
            _buildGhostRoot.SetParent(transform, false);
            _buildGhostMat = LoFiMaterialPalette.CreateUniqueLit("GhostPreviewMat", new Color(0.28f, 0.92f, 0.54f, 1f), 0.55f);
            _buildGhostBuiltKind = (BasementItemKind)255;
            RebuildBuildGhostForSelectedKind();
            _buildGhostRoot.gameObject.SetActive(false);
        }

        void RebuildBuildGhostForSelectedKind()
        {
            if (_buildGhostRoot == null || _buildGhostBuiltKind == _selectedBuildKind)
                return;

            for (int i = _buildGhostRoot.childCount - 1; i >= 0; i--)
            {
                if (Application.isPlaying)
                    Destroy(_buildGhostRoot.GetChild(i).gameObject);
                else
                    DestroyImmediate(_buildGhostRoot.GetChild(i).gameObject);
            }

            _buildGhostRenderers.Clear();
            DetailedFurnitureBuildResult ghost = RoomFurnitureGrayboxBuilder.BuildDetailedGraybox(
                _buildGhostRoot,
                _selectedBuildKind,
                instanceId: 0,
                isGhostPreview: true,
                ghostOverrideMaterial: _buildGhostMat);

            _buildGhostRenderers.AddRange(ghost.AllRenderers);
            _buildGhostBuiltKind = _selectedBuildKind;
            _buildGhostRoot.rotation = Quaternion.Euler(0f, RoomGridRules.NormalizeQuarterTurns(_selectedBuildRotation) * 90f, 0f);
        }

        void UpdateBuildGhostVisual(GridCoord cell)
        {
            if (_buildGhostRoot == null)
                return;

            RebuildBuildGhostForSelectedKind();

            BasementItemSpec spec = BasementCatalog.GetSpec(_selectedBuildKind);
            PlacedFurnitureItem cand = spec.ToPlacedItem(_nextInstanceId, cell, _selectedBuildRotation);
            RoomGridRules.ComputeRotatedFootprint(cand.BaseWidth, cand.BaseDepth, cand.QuarterTurnsClockwise, out int w, out int d);

            string refusal = string.Empty;
            bool isMoving = _buildToolMode == BuildToolMode.Move && _movingFurnitureInstanceId > 0;
            bool hasOwnedOrMoving = isMoving || _world.Storage.GetOwnedFurnitureCount(_selectedBuildKind) > 0;
            bool gridOk;
            if (isMoving)
            {
                var others = new List<PlacedFurnitureItem>(_world.PlacedItems.Count);
                for (int i = 0; i < _world.PlacedItems.Count; i++)
                {
                    if (_world.PlacedItems[i].InstanceId != _movingFurnitureInstanceId)
                        others.Add(_world.PlacedItems[i]);
                }
                gridOk = RoomGridRules.CanPlaceItem(CurrentRoomWidth, CurrentRoomDepth, DoorCell, in cand, others, out refusal);
            }
            else
            {
                gridOk = RoomGridRules.CanPlaceItem(CurrentRoomWidth, CurrentRoomDepth, DoorCell, in cand, _world.PlacedItems, out refusal);
            }
            if (!hasOwnedOrMoving)
                refusal = "build.err.none_in_inventory";

            bool canPlace = hasOwnedOrMoving && gridOk;
            if (!string.Equals(_lastBuildGhostRefusalKey, refusal, StringComparison.Ordinal))
            {
                _lastBuildGhostRefusalKey = refusal;
                StateChanged?.Invoke();
            }

            _buildGhostRoot.position = new Vector3(cell.X + w * 0.5f, 0.02f, cell.Z + d * 0.5f);
            _buildGhostRoot.rotation = Quaternion.Euler(0f, RoomGridRules.NormalizeQuarterTurns(_selectedBuildRotation) * 90f, 0f);

            Color tint = canPlace
                ? new Color(0.24f, 0.92f, 0.54f)
                : new Color(0.95f, 0.30f, 0.28f);
            if (_buildGhostMat != null)
                _buildGhostMat.color = tint;
        }

        void UpdatePotPlantScaleAndBadge(PlacedStationVisual vis, PotStationState pot)
        {
            if (vis.PlantDynamicVisual != null)
            {
                bool showPlant = pot.Phase != PotPhase.Empty && pot.Phase != PotPhase.NeedsInitialWater;
                vis.PlantDynamicVisual.gameObject.SetActive(showPlant);
                if (showPlant)
                {
                    float s = Mathf.Lerp(0.32f, 1.0f, pot.GrowthProgress01);
                    vis.PlantDynamicVisual.localScale = new Vector3(s, s, s);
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

            bool missingUv = pot.Phase != PotPhase.Empty
                             && pot.Phase != PotPhase.ReadyToHarvest
                             && !pot.IsWaitingForWater
                             && !_world.HasDirectOverheadUvLamp(vis.Data.Origin);

            bool needsAction = pot.Phase == PotPhase.Empty || pot.IsWaitingForWater || pot.Phase == PotPhase.ReadyToHarvest || missingUv;
            vis.StatusBadgeRenderer.gameObject.SetActive(needsAction);
            if (!needsAction)
                return;

            Color c = missingUv
                ? new Color(0.84f, 0.40f, 1.0f) // Roxo UV = monte Luminária UV em cima p/ crescer!
                : pot.Phase switch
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

            _cameraBoomMeters = snapImmediate
                ? _targetCameraBoomMeters
                : Mathf.Lerp(_cameraBoomMeters, _targetCameraBoomMeters, Mathf.Clamp01(dt * 8f));

            Vec2 desiredFocus = _activeViewMode switch
            {
                RoomCameraViewMode.RainyAlley => new Vec2(40f, 3f),
                RoomCameraViewMode.ConvenienceStore => new Vec2(80f, 3f),
                RoomCameraViewMode.NightPlaza => new Vec2(120f, 3f),
                RoomCameraViewMode.HardwareShop => new Vec2(160f, 3f),
                RoomCameraViewMode.UndergroundShop => new Vec2(200f, 3f),
                _ => new Vec2(CurrentRoomWidth * 0.5f, CurrentRoomDepth * 0.5f),
            };

            _currentCameraFocusXZ = snapImmediate
                ? desiredFocus
                : IsometricCameraAndCutawayRules.DampVec2(_currentCameraFocusXZ, desiredFocus, 9.5f, dt);

            IsometricCameraPose pose = IsometricCameraAndCutawayRules.ComputeCameraPose(
                focusPointXZ: _currentCameraFocusXZ,
                focusBounds: new RectXZ(0f, 0f, 210f, Mathf.Max(CurrentRoomDepth, 8)),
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
                : new Vec2(CurrentRoomWidth * 0.5f, CurrentRoomDepth * 0.5f);

            for (int i = 0; i < _wallDescriptors.Count; i++)
            {
                CutawayWallDescriptor desc = _wallDescriptors[i];
                float targetH = IsometricCameraAndCutawayRules.ComputeTargetWallHeight(
                    in desc, _cameraYawDeg, new Vec2(CurrentRoomWidth * 0.5f, CurrentRoomDepth * 0.5f), actorPoints);
                _wallCurrentHeights[i] = snapImmediate
                    ? targetH
                    : IsometricCameraAndCutawayRules.StepCutawayHeight(_wallCurrentHeights[i], targetH, dt);
                if (_wallMaterials[i] != null && _wallMaterials[i].HasProperty("_CutawayHeight"))
                    _wallMaterials[i].SetFloat("_CutawayHeight", _wallCurrentHeights[i]);
            }
        }

        bool TryInstantiateDioramaFbx(string resourcePath, string instanceName, Transform parent)
        {
            GameObject prefab = Resources.Load<GameObject>(resourcePath);
            if (prefab == null)
                return false;

            GameObject inst = Instantiate(prefab, parent, false);
            inst.name = instanceName;
            inst.transform.localPosition = new Vector3(3.0f, 0f, 3.0f);
            inst.transform.localRotation = Quaternion.identity;
            return true;
        }

        void BuildConvenienceStoreDioramaGeometry()
        {
            _convenienceGeometryRoot = new GameObject("ConvenienceStoreScreen3D").transform;
            _convenienceGeometryRoot.SetParent(transform, false);
            _convenienceGeometryRoot.position = new Vector3(77f, 0f, 0f);

            if (!TryInstantiateDioramaFbx("Art/Models/Conveniencia24h_Diorama", "Conveniencia24h_DioramaMesh", _convenienceGeometryRoot))
            {
                Material tileFloor = LoFiMaterialPalette.GetLit("MartFloor", new Color(0.24f, 0.25f, 0.28f), 0.45f);
                Material martWall = LoFiMaterialPalette.GetLit("MartWall", new Color(0.18f, 0.22f, 0.24f), 0.25f);
                Material neonGreen = LoFiMaterialPalette.GetLit("MartNeon24h", new Color(0.26f, 0.94f, 0.58f), 0.75f, 0.1f, new Color(0.10f, 0.55f, 0.28f));
                Material coolerGlass = LoFiMaterialPalette.GetLit("MartCoolerGlow", new Color(0.45f, 0.85f, 1.0f), 0.85f, 0.1f, new Color(0.15f, 0.38f, 0.55f));
                Material shelfWood = LoFiMaterialPalette.GetLit("MartShelf", new Color(0.40f, 0.28f, 0.18f), 0.30f);
                Material counterMat = LoFiMaterialPalette.GetLit("MartCounter", new Color(0.32f, 0.34f, 0.38f), 0.40f);

                LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cube, "MartFloorSlab", _convenienceGeometryRoot,
                    new Vector3(3f, -0.05f, 3f), new Vector3(6.8f, 0.10f, 6.2f), tileFloor);
                LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cube, "MartBackWall", _convenienceGeometryRoot,
                    new Vector3(3f, 1.50f, 5.95f), new Vector3(6.8f, 3.0f, 0.20f), martWall);
                LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cube, "MartNeonSign24h", _convenienceGeometryRoot,
                    new Vector3(3.0f, 2.38f, 5.80f), new Vector3(2.2f, 0.26f, 0.08f), neonGreen);

                LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cube, "DrinkCoolerA", _convenienceGeometryRoot,
                    new Vector3(1.2f, 0.95f, 5.45f), new Vector3(1.1f, 1.90f, 0.65f), coolerGlass);
                LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cube, "DrinkCoolerB", _convenienceGeometryRoot,
                    new Vector3(2.45f, 0.95f, 5.45f), new Vector3(1.1f, 1.90f, 0.65f), coolerGlass);
                LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cube, "SnackShelf", _convenienceGeometryRoot,
                    new Vector3(4.5f, 0.72f, 4.9f), new Vector3(1.8f, 1.44f, 0.55f), shelfWood);
                LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cube, "CheckoutCounter", _convenienceGeometryRoot,
                    new Vector3(2.0f, 0.52f, 2.8f), new Vector3(2.2f, 1.04f, 0.75f), counterMat);
            }

            // Atendente da Conveniência 24h atrás do balcão
            var clerkGo = new GameObject("ConvenienceClerkAvatar");
            clerkGo.transform.SetParent(_convenienceGeometryRoot, false);
            clerkGo.transform.localPosition = new Vector3(2.0f, 0f, 3.55f);
            clerkGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var clerk = clerkGo.AddComponent<AlchemistAvatarView>();
            clerk.BuildVisuals(isOperatorHelper: true);

            var martLightGo = new GameObject("MartWarmNeonLight");
            martLightGo.transform.SetParent(_convenienceGeometryRoot, false);
            martLightGo.transform.localPosition = new Vector3(3.0f, 2.65f, 3.4f);
            var ml = martLightGo.AddComponent<Light>();
            ml.type = LightType.Point;
            ml.color = new Color(0.88f, 0.96f, 0.92f);
            ml.intensity = 3.2f;
            ml.range = 11f;
        }

        void BuildAlleyDioramaGeometry()
        {
            _alleyGeometryRoot = new GameObject("RainyAlleyScreen3D").transform;
            _alleyGeometryRoot.SetParent(transform, false);
            _alleyGeometryRoot.position = new Vector3(37f, 0f, 0f);

            if (!TryInstantiateDioramaFbx("Art/Models/BecoChuvoso_Diorama", "BecoChuvoso_DioramaMesh", _alleyGeometryRoot))
            {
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

                LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cylinder, "StreetLampPole", _alleyGeometryRoot,
                    new Vector3(4.5f, 1.55f, 4.8f), new Vector3(0.12f, 1.55f, 0.12f), poleSteel);
                LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Sphere, "StreetLampBulb", _alleyGeometryRoot,
                    new Vector3(4.2f, 2.95f, 4.5f), Vector3.one * 0.26f, sodiumBulb);
            }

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
            var alleyCap = new GameObject("AlleyClientClickCollider");
            alleyCap.transform.SetParent(clientGo.transform, false);
            var ac = alleyCap.AddComponent<CapsuleCollider>();
            ac.center = new Vector3(0f, 0.72f, 0f);
            ac.radius = 0.42f;
            ac.height = 1.45f;
        }

        void BuildNightPlazaDioramaGeometry()
        {
            _plazaGeometryRoot = new GameObject("NightPlazaScreen3D").transform;
            _plazaGeometryRoot.SetParent(transform, false);
            _plazaGeometryRoot.position = new Vector3(117f, 0f, 0f);

            if (!TryInstantiateDioramaFbx("Art/Models/PracaNoturna_Diorama", "PracaNoturna_DioramaMesh", _plazaGeometryRoot))
            {
                Material stone = LoFiMaterialPalette.GetLit("PlazaCobble", new Color(0.16f, 0.17f, 0.21f), 0.52f);
                Material benchWood = LoFiMaterialPalette.GetLit("PlazaBenchWood", new Color(0.42f, 0.28f, 0.18f), 0.30f);

                LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cube, "PlazaGround", _plazaGeometryRoot,
                    new Vector3(3f, -0.05f, 3f), new Vector3(7.6f, 0.10f, 6.8f), stone);
                LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cube, "PlazaBenchSeat", _plazaGeometryRoot,
                    new Vector3(1.5f, 0.36f, 2.2f), new Vector3(1.6f, 0.12f, 0.52f), benchWood);
                LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cube, "PlazaTableTop", _plazaGeometryRoot,
                    new Vector3(4.8f, 0.65f, 2.3f), new Vector3(1.1f, 0.10f, 1.1f), benchWood);
            }

            // Food-Truck Lo-Fi Blender 4.5 (ou fallback graybox) iluminado no fundo da praça!
            GameObject truckPrefab = Resources.Load<GameObject>("Art/Models/FoodTruck_LoFi");
            if (truckPrefab != null)
            {
                GameObject truckInst = Instantiate(truckPrefab, _plazaGeometryRoot, false);
                truckInst.name = "BlenderFoodTruck_LoFi";
                truckInst.transform.localPosition = new Vector3(3.2f, 0f, 5.1f);
                truckInst.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            }
            else
            {
                Material truckBody = LoFiMaterialPalette.GetLit("FoodTruckBody", new Color(0.22f, 0.44f, 0.48f), 0.48f, 0.25f);
                Material awning = LoFiMaterialPalette.GetLit("FoodTruckAwning", new Color(0.92f, 0.56f, 0.22f), 0.30f);
                Material neonAmber = LoFiMaterialPalette.GetLit("PlazaNeonAmber", new Color(1.0f, 0.78f, 0.28f), 0.72f, 0.1f, new Color(0.85f, 0.52f, 0.10f));
                LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cube, "FoodTruckCabin", _plazaGeometryRoot,
                    new Vector3(3.2f, 1.15f, 5.1f), new Vector3(3.8f, 2.1f, 1.8f), truckBody);
                LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cube, "FoodTruckAwning", _plazaGeometryRoot,
                    new Vector3(3.2f, 1.85f, 3.95f), new Vector3(3.4f, 0.14f, 0.75f), awning);
                LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cube, "FoodTruckWindowGlow", _plazaGeometryRoot,
                    new Vector3(3.2f, 1.32f, 4.18f), new Vector3(2.4f, 0.72f, 0.08f), neonAmber);
            }

            var plazaLightGo = new GameObject("PlazaWarmStringLight");
            plazaLightGo.transform.SetParent(_plazaGeometryRoot, false);
            plazaLightGo.transform.localPosition = new Vector3(3.2f, 2.8f, 3.4f);
            var pl = plazaLightGo.AddComponent<Light>();
            pl.type = LightType.Point;
            pl.color = new Color(1.0f, 0.80f, 0.46f);
            pl.intensity = 3.5f;
            pl.range = 12f;

            var clientGo = new GameObject("PlazaVipClient");
            clientGo.transform.SetParent(_plazaGeometryRoot, false);
            clientGo.transform.localPosition = new Vector3(3.2f, 0f, 2.8f);
            clientGo.transform.localRotation = Quaternion.Euler(0f, 185f, 0f);
            _plazaClientAvatar = clientGo.AddComponent<AlchemistAvatarView>();
            _plazaClientAvatar.BuildVisuals(isOperatorHelper: true, operatorSlotIndex: 1);
            var plazaCap = new GameObject("PlazaClientCollider");
            plazaCap.transform.SetParent(clientGo.transform, false);
            var pc = plazaCap.AddComponent<CapsuleCollider>();
            pc.center = new Vector3(0f, 0.72f, 0f);
            pc.radius = 0.42f;
            pc.height = 1.45f;
        }

        void BuildHardwareShopDioramaGeometry()
        {
            _hardwareShopGeometryRoot = new GameObject("HardwareShopScreen3D").transform;
            _hardwareShopGeometryRoot.SetParent(transform, false);
            _hardwareShopGeometryRoot.position = new Vector3(157f, 0f, 0f);

            if (!TryInstantiateDioramaFbx("Art/Models/LojaMoveis_Diorama", "LojaMoveis_DioramaMesh", _hardwareShopGeometryRoot))
            {
                Material floorWood = LoFiMaterialPalette.GetLit("HwFloorWood", new Color(0.45f, 0.30f, 0.19f), 0.34f);
                Material wallBrick = LoFiMaterialPalette.GetLit("HwLightBrick", new Color(0.62f, 0.52f, 0.44f), 0.25f);
                Material counterWood = LoFiMaterialPalette.GetLit("HwCounterWood", new Color(0.38f, 0.25f, 0.16f), 0.35f);
                Material brassSign = LoFiMaterialPalette.GetLit("HwBrassSign", new Color(0.95f, 0.72f, 0.30f), 0.72f, 0.2f, new Color(0.65f, 0.42f, 0.12f));

                LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cube, "HardwareFloorSlab", _hardwareShopGeometryRoot,
                    new Vector3(3f, -0.05f, 3f), new Vector3(7.0f, 0.10f, 6.2f), floorWood);
                LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cube, "HardwareBackWall", _hardwareShopGeometryRoot,
                    new Vector3(3f, 1.50f, 5.95f), new Vector3(7.0f, 3.0f, 0.24f), wallBrick);
                LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cube, "HardwareCounter", _hardwareShopGeometryRoot,
                    new Vector3(2.2f, 0.50f, 2.66f), new Vector3(2.2f, 1.00f, 0.76f), counterWood);
                LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cube, "HardwareSignGlow", _hardwareShopGeometryRoot,
                    new Vector3(2.85f, 2.55f, 5.78f), new Vector3(2.2f, 0.32f, 0.08f), brassSign);
            }

            var clerkGo = new GameObject("HardwareShopClerkAvatar");
            clerkGo.transform.SetParent(_hardwareShopGeometryRoot, false);
            clerkGo.transform.localPosition = new Vector3(2.2f, 0f, 3.50f);
            clerkGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var clerk = clerkGo.AddComponent<AlchemistAvatarView>();
            clerk.BuildVisuals(isOperatorHelper: true, operatorSlotIndex: 0);

            var hwLightGo = new GameObject("HardwareWarmShowroomLight");
            hwLightGo.transform.SetParent(_hardwareShopGeometryRoot, false);
            hwLightGo.transform.localPosition = new Vector3(3.0f, 2.7f, 3.2f);
            var hl = hwLightGo.AddComponent<Light>();
            hl.type = LightType.Point;
            hl.color = new Color(1.0f, 0.86f, 0.62f);
            hl.intensity = 3.4f;
            hl.range = 12f;
        }

        void BuildUndergroundShopDioramaGeometry()
        {
            _undergroundShopGeometryRoot = new GameObject("UndergroundShopScreen3D").transform;
            _undergroundShopGeometryRoot.SetParent(transform, false);
            _undergroundShopGeometryRoot.position = new Vector3(197f, 0f, 0f);

            if (!TryInstantiateDioramaFbx("Art/Models/PontoUnderground_Diorama", "PontoUnderground_DioramaMesh", _undergroundShopGeometryRoot))
            {
                Material darkConcrete = LoFiMaterialPalette.GetLit("UgConcreteFloor", new Color(0.15f, 0.17f, 0.20f), 0.68f, 0.12f);
                Material bunkerWall = LoFiMaterialPalette.GetLit("UgBunkerWall", new Color(0.12f, 0.14f, 0.17f), 0.25f);
                Material steelCase = LoFiMaterialPalette.GetLit("UgSteelCase", new Color(0.18f, 0.21f, 0.26f), 0.55f, 0.65f);
                Material emeraldNeon = LoFiMaterialPalette.GetLit("UgEmeraldNeon", new Color(0.28f, 0.95f, 0.58f), 0.78f, 0.1f, new Color(0.15f, 0.75f, 0.38f));

                LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cube, "UndergroundFloorSlab", _undergroundShopGeometryRoot,
                    new Vector3(3f, -0.05f, 3f), new Vector3(7.0f, 0.10f, 6.2f), darkConcrete);
                LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cube, "UndergroundBackWall", _undergroundShopGeometryRoot,
                    new Vector3(3f, 1.50f, 5.95f), new Vector3(7.0f, 3.0f, 0.24f), bunkerWall);
                LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cube, "UndergroundVitrineCounter", _undergroundShopGeometryRoot,
                    new Vector3(3.0f, 0.45f, 2.82f), new Vector3(2.4f, 0.90f, 0.84f), steelCase);
                LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cube, "UndergroundEmeraldBar", _undergroundShopGeometryRoot,
                    new Vector3(3.0f, 2.50f, 5.78f), new Vector3(2.0f, 0.14f, 0.08f), emeraldNeon);
            }

            var kaelGo = new GameObject("UndergroundContactKaelAvatar");
            kaelGo.transform.SetParent(_undergroundShopGeometryRoot, false);
            kaelGo.transform.localPosition = new Vector3(3.0f, 0f, 3.80f);
            kaelGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var kael = kaelGo.AddComponent<AlchemistAvatarView>();
            kael.BuildVisuals(isOperatorHelper: true, operatorSlotIndex: 1);

            var ugLightGo = new GameObject("UndergroundEmeraldPointLight");
            ugLightGo.transform.SetParent(_undergroundShopGeometryRoot, false);
            ugLightGo.transform.localPosition = new Vector3(3.0f, 2.6f, 3.2f);
            var ul = ugLightGo.AddComponent<Light>();
            ul.type = LightType.Point;
            ul.color = new Color(0.52f, 0.94f, 0.72f);
            ul.intensity = 3.5f;
            ul.range = 12f;
        }

        void RebuildCassetteTrophies()
        {
            if (_cassetteShelfRoot == null && _roomGeometryRoot != null)
            {
                _cassetteShelfRoot = new GameObject("LoFiCassetteTrophyShelf").transform;
                _cassetteShelfRoot.SetParent(_roomGeometryRoot, false);
                _cassetteShelfRoot.localPosition = new Vector3(1.2f, 1.65f, CurrentRoomDepth - 0.12f);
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
                CannabisStrainId prefStrain = (CannabisStrainId)((serial - 1) % 3);
                bool wantsEdible = _world.IsBasementExpanded10x8 && slot == 3 && (serial % 2 == 0);
                bool isVip = slot == 3;
                _world.ActiveOrders.Add(new ClientPhoneOrder
                {
                    OrderId = serial,
                    ClientNameKey = $"phone.client.{slot}.name",
                    FlavorKey = $"phone.client.{slot}.msg",
                    RequiredCount = qty,
                    MinGrade = minG,
                    BasePricePerPack = 34 + (slot - 1) * 10,
                    PreferredStrain = prefStrain,
                    RequiresExactStrain = false, // Bônus +35% ao entregar a cepa preferida sem travar a venda!
                    WantsEdible = wantsEdible,
                    IsVipSubscription = isVip,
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
            StorageShelfAndInventoryRules.FindBatchIndexWithGeneralPriority(
                _world.Batches,
                b => b.Stage == stage,
                _ => 0f);

        int FindBestPackableBatchIndex(int excludeBatchId = 0) =>
            StorageShelfAndInventoryRules.FindBatchIndexWithGeneralPriority(
                _world.Batches,
                b => b.Stage != BatchStage.Packaged && (excludeBatchId == 0 || b.BatchId != excludeBatchId),
                b => (float)b.Stage * 100f + b.QualityScore);

        public static Vector3 CellToWorldCenter(GridCoord c) =>
            new Vector3(c.X + 0.5f, 0f, c.Z + 0.5f);

        public GridCoord WorldToCell(Vector3 worldPos) =>
            new GridCoord(
                Mathf.Clamp(Mathf.FloorToInt(worldPos.x), 0, CurrentRoomWidth - 1),
                Mathf.Clamp(Mathf.FloorToInt(worldPos.z), 0, CurrentRoomDepth - 1));
    }
}
