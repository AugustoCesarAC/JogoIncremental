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
            public Light UvHaloLight;
            public Renderer ShelfCategoryBadgeRenderer;
            public GameObject PortIndicatorRoot;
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
        Transform _collectiblesShelfRoot;
        Transform _conveyorTransitRoot;
        readonly List<GameObject> _conveyorTransitPool = new List<GameObject>();
        Transform _smellHazeRoot;
        Material _smellHazeMat;
        Renderer _breakerPilotRenderer;
        Light _breakerPilotLight;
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
        float _breakerGraceSeconds;
        bool _alleySmellLockdownActive;
        bool _isPaused;
        bool _isOperatorChatOpen;
        string _operatorChatReplyKey = "automation.no_operators_hint";
        int _playerModalStationId;
        CraftGrade _bestManualGradeAchieved = CraftGrade.E;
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

        // =====================================================================
        // CONTRATO PÚBLICO ONDA 5 (HUD, Automação Tier 1, Boletos & Clientes ★5)
        // =====================================================================
        public float CurrentBreakerMaxWatts => AutomationAndUpgradesRules.GetRegionMaxBreakerWatts(_world);
        public float CurrentWattsConsumed { get; private set; }
        public float CurrentSmell01 => _latestRiskSnapshot.NetSmell01;
        public bool IsPowerCutByUnpaidBill => _world.WeeklyBills != null && _world.WeeklyBills.IsPowerCutByUnpaidBill;
        public bool HasEffectivePower => !_breakerTripped && !IsPowerCutByUnpaidBill;
        public bool ShowSmellTutorialBanner { get; private set; }
        public bool IsLowWattsMarginWarning => _latestRiskSnapshot.IsLowPowerMargin;
        public float TimeSpeedMultiplier => _world.TimeSpeedMultiplier;
        public bool UseOrganicSoilForNextPlant { get; set; } = true;
        public bool UseFertilizerForNextPlant { get; set; } = true;
        public CraftGrade CurrentPotPreviewCeiling
        {
            get
            {
                bool hasOrganic = UseOrganicSoilForNextPlant && _world.Storage != null && _world.Storage.OrganicSoilBags > 0;
                bool hasFert = UseFertilizerForNextPlant && _world.Storage != null && _world.Storage.FertilizerPacks > 0;
                CannabisStrainId strain = _world.Storage != null ? _world.Storage.SelectedPlantStrain : CannabisStrainId.BrisaVerde;
                int potLv = _world.GlobalUpgrades?.GetLevel(GlobalUpgradeCategory.Pots) ?? 0;
                int uvLv = _world.GlobalUpgrades?.GetLevel(GlobalUpgradeCategory.UvLamps) ?? 0;
                return GrimoirePrestigeRules.ComputePotAllowedCeiling(
                    hasOrganic,
                    hasFert,
                    strain,
                    potLv,
                    uvLv,
                    isWindowEmergency: !HasEffectivePower);
            }
        }

        public event Action StateChanged;
        public event Action<string, CraftGrade> BatchProduced;
        public event Action<int, int> OrderDelivered;
        public event Action<int, int> AlleySaleCompleted;
        public event Action<int, int> PrestigeExecuted;
        public event Action<string> TalentUnlocked;
#pragma warning disable CS0067
        public event Action<CraftGrade> OperatorUsedTemplate;
#pragma warning restore CS0067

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
            _world.HiredOperatorsCount = 0;
            _world.TimeSpeedMultiplier = _world.TimeSpeedMultiplier > 0f ? _world.TimeSpeedMultiplier : 1f;
            SpawnStarterBasementLayout();
            RebuildCassetteTrophies();
            RebuildCollectiblesShelfVisuals();

            EnsureActivePhoneOrders();
            RefreshRisksAndSynergies(0f);
            RefreshAllStorageShelfVisuals();
            RefreshAllPortIndicatorsVisibility();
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

            float speedMult = Mathf.Clamp(_world.TimeSpeedMultiplier > 0f ? _world.TimeSpeedMultiplier : 1f, 0.5f, 4f);
            float scaledDt = dt * speedMult;

            TickDayCycleAndLandlord(scaledDt);
            AutomationAndUpgradesRules.TickAutomation(_world, scaledDt, HasEffectivePower, ref _nextBatchId);
            TickPotsAndOperator(scaledDt);
            RefreshConveyorTransitVisuals();
            TickPlayerNeedsAndIdleLife(scaledDt);
            RefreshRisksAndSynergies(dt);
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
            RefreshAllPortIndicatorsVisibility();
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
            RefreshAllPortIndicatorsVisibility();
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

        // =====================================================================
        // MÉTODOS PÚBLICOS ONDA 5 (Upgrades Globais, Boletos, Bicos, Incenso, Gotejador, Clientes ★5, NG+)
        // =====================================================================

        public void DismissSmellTutorial()
        {
            ShowSmellTutorialBanner = false;
            if (_world.WeeklyBills != null)
                _world.WeeklyBills.SmellTutorialShown = true;
            StateChanged?.Invoke();
        }

        public void SetTimeSpeedMultiplier(float multiplier)
        {
            _world.TimeSpeedMultiplier = Mathf.Clamp(multiplier, 0.5f, 4f);
            _audio?.PlaySfx("ui_click");
            StateChanged?.Invoke();
        }

        public bool TryBuyGlobalUpgrade(GlobalUpgradeCategory category)
        {
            if (!AutomationAndUpgradesRules.TryBuyGlobalUpgrade(_world, category, out string reasonKey))
            {
                if (!string.IsNullOrEmpty(reasonKey))
                    ShowToast(reasonKey, 2.6f);
                return false;
            }

            _audio?.PlaySfx("cash_register");
            RefreshRisksAndSynergies(0f);
            if (category == GlobalUpgradeCategory.BreakerPanel && _breakerTripped && _latestRiskSnapshot.PowerLoadRatio <= 1.0f)
            {
                _breakerTripped = false;
                RefreshPowerVisuals();
            }

            ShowToast("upgrade.bought_toast", 2.6f);
            StateChanged?.Invoke();
            return true;
        }

        public bool TryPayWeeklyBill(int maxAmountDollars = 0)
        {
            if (_world.WeeklyBills == null || _world.WeeklyBills.CurrentBillDueDollars <= 0)
                return false;

            if (!DayCycleAndBillsRules.TryPayWeeklyBill(_world, maxAmountDollars, out int actualPaid))
            {
                ShowToast("ui.not_enough_money", 2.4f);
                return false;
            }

            _audio?.PlaySfx("cash_register");
            RefreshPowerVisuals();
            ShowToast("bill.paid_toast", 2.8f, Loc.Format("bill.paid_toast", actualPaid));
            StateChanged?.Invoke();
            return true;
        }

        public bool TryPerformOddJob(OddJobKind kind)
        {
            if (!DayCycleAndBillsRules.TryPerformOddJob(_world, kind, out int earnedDollars))
            {
                ShowToast("oddjob.need_energy", 2.6f);
                return false;
            }

            _audio?.PlaySfx("cash_register");
            ShowToast("oddjob.completed_toast", 2.8f, Loc.Format("oddjob.completed_toast", earnedDollars));
            StateChanged?.Invoke();
            return true;
        }

        public bool TryUseIncense()
        {
            if (!StorageShelfAndInventoryRules.TryUseIncense(_world))
            {
                ShowToast("incense.none_in_stock", 2.4f);
                return false;
            }

            _audio?.PlaySfx("ui_click");
            RefreshRisksAndSynergies(0f);
            RefreshAllStorageShelfVisuals();
            ShowToast("incense.lit_toast", 2.8f);
            StateChanged?.Invoke();
            return true;
        }

        public bool TryAttachCopperDripperToPot(int potInstanceId)
        {
            if (!AutomationAndUpgradesRules.TryAttachCopperDripper(_world, potInstanceId))
            {
                bool alreadyHas = _world.Automation != null && _world.Automation.DripperPotInstanceIds.Contains(potInstanceId);
                ShowToast(alreadyHas ? "automation.dripper.already_attached" : "build.err.none_in_inventory", 2.6f);
                return false;
            }

            if (_visualsById.TryGetValue(potInstanceId, out PlacedStationVisual vis) && vis.Root != null)
                RoomFurnitureGrayboxBuilder.AttachCopperDripperVisual(vis.Root.transform);

            _audio?.PlaySfx("ui_click");
            ShowToast("automation.dripper.attached_toast", 2.6f);
            StateChanged?.Invoke();
            return true;
        }

        public bool TryRefillCarbonFilter(int filterInstanceId)
        {
            if (!AutomationAndUpgradesRules.TryRefillCarbonFilter(_world, filterInstanceId))
            {
                ShowToast("filter.err.no_charcoal", 2.6f);
                return false;
            }

            _audio?.PlaySfx("ui_click");
            RefreshRisksAndSynergies(0f);
            RefreshAllStorageShelfVisuals();
            ShowToast("filter.refilled_toast", 2.6f);
            StateChanged?.Invoke();
            return true;
        }

        public bool TryStartNgPlusSeason(string perk1, string perk2)
        {
            _world.GlobalUpgrades ??= new GlobalUpgradeState();
            bool eligible = _world.GlobalUpgrades.HasUnlockedNgPlus
                            || _world.GlobalUpgrades.ReputationPoints >= _world.GlobalUpgrades.ReputationCap
                            || GrimoirePrestigeRules.CanPrestige(_world.RunNetWorthEarnedDollars, discoveredRecipesCount: 1, _world.PrestigeCount);
            if (!eligible)
            {
                ShowToast("ngplus.locked_hint", 3.0f);
                return false;
            }

            if (modalStage != null && modalStage.IsOpen)
                modalStage.CloseModal();

            int earnedSeals = Math.Max(
                2,
                GrimoirePrestigeRules.CalculateEarnedSeals(
                    _world.RunNetWorthEarnedDollars,
                    discoveredRecipesCount: 1,
                    loyalVipClientsCount: AutomationAndUpgradesRules.CountIndividualCollectibles(_world.ClientLoyalty),
                    currentPrestigeCount: _world.PrestigeCount));

            _world.AlchemySeals += earnedSeals;
            _world.PrestigeCount++;
            _world.GlobalUpgrades.HasUnlockedNgPlus = true;
            _world.GlobalUpgrades.ActiveNgPlusPerks ??= new HashSet<string>(StringComparer.Ordinal);
            if (!string.IsNullOrWhiteSpace(perk1))
                _world.GlobalUpgrades.ActiveNgPlusPerks.Add(perk1.Trim());
            if (!string.IsNullOrWhiteSpace(perk2))
                _world.GlobalUpgrades.ActiveNgPlusPerks.Add(perk2.Trim());

            // Nova Temporada mantém Colecionáveis 3D e Fidelidade de Clientes ★1..★5 intactos!
            _activeViewMode = RoomCameraViewMode.Basement;
            _isBuildMode = false;
            _breakerTripped = false;
            _breakerGraceSeconds = 0f;
            _alleySmellLockdownActive = false;
            _playerModalStationId = 0;
            _activeLifeActivity = IdleLifeActionKind.None;
            _world.HiredOperatorsCount = 0;
            _world.StreetHeat01 = 0f;
            _world.TemporarySmellRelief = 0f;
            _world.TemporarySmellReliefSecondsRemaining = 0f;
            _world.PlayerNeeds = new PlayerNeedsState();
            _world.Storage = new StorageInventoryState();
            _world.WeeklyBills = new WeeklyBillState { SmellTutorialShown = true };
            _world.Automation = new AutomationState();

            ClearAllItemVisuals();
            _world.PlacedItems.Clear();
            _world.Pots.Clear();
            _world.Batches.Clear();
            _world.ActiveOrders.Clear();

            int startCash = GrimoirePrestigeRules.StartingCashForRun(_world.UnlockedTalents);
            _world.MoneyDollars = startCash;
            _world.RunNetWorthEarnedDollars = startCash;

            SpawnStarterBasementLayout();
            EnsureActivePhoneOrders();
            RebuildCassetteTrophies();
            RebuildCollectiblesShelfVisuals();
            RefreshRisksAndSynergies(0f);
            RefreshAllStorageShelfVisuals();
            RefreshAllPortIndicatorsVisibility();

            SyncSaveWithWorld("ng_plus_season");
            PrestigeExecuted?.Invoke(_world.PrestigeCount, earnedSeals);
            StateChanged?.Invoke();
            return true;
        }

        public int GetClientStars(CityClientId client) =>
            _world.ClientLoyalty != null ? _world.ClientLoyalty.GetStars(client) : ClientLoyaltyState.MinStars;

        public int GetClientDeliveries(CityClientId client) =>
            _world.ClientLoyalty != null ? _world.ClientLoyalty.GetDeliveries(client) : 0;

        public bool HasCollectible(CollectibleId id) =>
            _world.ClientLoyalty != null && _world.ClientLoyalty.HasCollectible(id);

        public bool TryBuyFurnitureToInventory(BasementItemKind kind) =>
            TryBuyFurnitureToInventory(kind, out _);

        public bool TryBuyFurnitureToInventory(BasementItemKind kind, out string refusalKey)
        {
            int money = _world.MoneyDollars;
            int currentRep = _world.GlobalUpgrades != null ? _world.GlobalUpgrades.ReputationPoints : 0;
            if (!StorageShelfAndInventoryRules.TryBuyFurnitureToInventory(
                    _world.Storage, kind, _world.IsBasementExpanded10x8, currentRep, ref money, out refusalKey))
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
            RefreshRisksAndSynergies(0f);
            RefreshAllPortIndicatorsVisibility();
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
            if (_world.Automation != null)
            {
                if (_world.Automation.DripperPotInstanceIds.Remove(instanceId))
                    _world.Storage.AddOwnedFurniture(BasementItemKind.CopperDripper, 1);
                _world.Automation.FilterRefillChargesByInstanceId.Remove(instanceId);
            }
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
            RefreshRisksAndSynergies(0f);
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

        public bool TryBuyPrimaryInput(PrimaryInputKind kind) =>
            TryBuyPrimaryInput(kind, out _);

        public bool TryBuyPrimaryInput(PrimaryInputKind kind, out string refusalKey)
        {
            refusalKey = string.Empty;
            PrimaryInputSpec spec = StorageShelfAndInventoryRules.GetInputSpec(kind);
            bool isSeed = kind == PrimaryInputKind.SeedBrisaVerde
                          || kind == PrimaryInputKind.SeedNevoaRoxa
                          || kind == PrimaryInputKind.SeedAmbarLoFi;
            float discountMult = isSeed
                ? AutomationAndUpgradesRules.GetUndergroundDiscountMultiplier(_world.ClientLoyalty)
                : 1.0f;
            int effectiveCost = Mathf.Max(1, Mathf.RoundToInt(spec.UnitCostDollars * discountMult));

            if (_world.MoneyDollars < effectiveCost)
            {
                refusalKey = "ui.err.no_money";
                ShowToast(refusalKey, 2.6f);
                return false;
            }

            if (!StorageShelfAndInventoryRules.TryAddPrimaryInputWithOverflow(
                    _world.Storage, _world.Batches, kind, spec.PackQuantity, out _, out _))
            {
                refusalKey = "storage.err.full_primary";
                ShowToast(refusalKey, 2.6f);
                return false;
            }

            _world.MoneyDollars -= effectiveCost;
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
            if (_world.PlayerNeeds != null)
                _world.PlayerNeeds.Energy01 = 1f;

            float deltaToNextNight = (1f - _world.DayCycle.TimeOfDay01) + 0.22f;
            bool rolled = DayCycleAndBillsRules.TickCozyDayAndWeeklyBill(
                _world,
                deltaToNextNight * DayCycleState.DefaultDayDurationSeconds,
                CurrentWattsConsumed,
                CurrentSmell01,
                out DailyBillsSummary summary,
                out bool triggeredSmell3Day,
                out bool generatedBill);

            if (rolled)
                NotifyDayRolloverToast(summary, triggeredSmell3Day, generatedBill);
            RefreshRisksAndSynergies(0f);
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
            // Onda 5: zero operários humanos — direciona para Engenhocas de Automação Tier 1.
            _isOperatorChatOpen = false;
            ShowToast("automation.no_operators_hint", 3.4f);
        }

        public void CloseOperatorChat()
        {
            _isOperatorChatOpen = false;
            StateChanged?.Invoke();
        }

        public void AskOperatorWhyBlocked()
        {
            _operatorChatReplyKey = "automation.no_operators_hint";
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
            _world.GlobalUpgrades = new GlobalUpgradeState();
            _world.ClientLoyalty = new ClientLoyaltyState();
            _world.WeeklyBills = new WeeklyBillState();
            _world.Automation = new AutomationState();
            _world.TemporarySmellRelief = 0f;
            _world.TemporarySmellReliefSecondsRemaining = 0f;
            _world.TimeSpeedMultiplier = 1f;
            _world.UnlockedTalents.Clear();
            _world.PlacedItems.Clear();
            _world.Pots.Clear();
            _world.Batches.Clear();
            _world.ActiveOrders.Clear();
            _breakerTripped = false;
            _breakerGraceSeconds = 0f;
            _alleySmellLockdownActive = false;
            ShowSmellTutorialBanner = false;
            _isPaused = false;
            _isOperatorChatOpen = false;

            RebuildRoomDioramaForCurrentSize();
            ClearAllItemVisuals();
            SpawnStarterBasementLayout();
            EnsureActivePhoneOrders();
            RebuildCassetteTrophies();
            RebuildCollectiblesShelfVisuals();
            RefreshRisksAndSynergies(0f);
            RefreshAllStorageShelfVisuals();
            RefreshAllPortIndicatorsVisibility();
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

        void NotifyDayRolloverToast(DailyBillsSummary summary, bool triggeredSmell3Day, bool generatedWeeklyBill)
        {
            if (triggeredSmell3Day)
            {
                ShowToast("smell.3day_fine_toast", 3.8f);
                return;
            }

            if (generatedWeeklyBill && _world.WeeklyBills != null)
            {
                ShowToast("bill.generated_toast", 3.8f, Loc.Format("bill.generated_toast", _world.WeeklyBills.CurrentBillDueDollars));
                return;
            }

            if (_world.WeeklyBills != null && _world.WeeklyBills.IsPowerCutByUnpaidBill)
            {
                ShowToast("bill.power_cut_toast", 3.8f);
                return;
            }

            if (_world.WeeklyBills != null && _world.WeeklyBills.IsDueWarningActive && _world.WeeklyBills.CurrentBillDueDollars == 0)
            {
                ShowToast("bill.due_tomorrow_toast", 3.2f);
                return;
            }

            _ = summary;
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
            int currentRep = _world.GlobalUpgrades != null ? _world.GlobalUpgrades.ReputationPoints : 0;
            if (currentRep < spec.MinReputationRequired)
            {
                refusalKey = "upgrade.err.need_reputation";
                ShowToast(refusalKey, 2.4f);
                return false;
            }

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
            RefreshRisksAndSynergies(0f);
            RefreshAllPortIndicatorsVisibility();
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
            RefreshRisksAndSynergies(0f);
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
            if (_world.Automation != null)
            {
                if (_world.Automation.DripperPotInstanceIds.Remove(instanceId))
                    _world.Storage.AddOwnedFurniture(BasementItemKind.CopperDripper, 1);
                _world.Automation.FilterRefillChargesByInstanceId.Remove(instanceId);
            }
            StorageShelfAndInventoryRules.RemoveShelf(_world.Storage, instanceId, _world.Batches);

            if (_visualsById.TryGetValue(instanceId, out PlacedStationVisual vis))
            {
                if (vis.Root != null)
                    Destroy(vis.Root);
                _visualsById.Remove(instanceId);
            }

            _audio?.PlaySfx("cash_register");
            ShowToast("build.sell.refund_toast", 2.6f, Loc.Format("build.sell.refund_toast", refundedDollars));
            RefreshRisksAndSynergies(0f);
            RefreshAllStorageShelfVisuals();
            StateChanged?.Invoke();
            return true;
        }

        public bool TryResetBreaker()
        {
            if (IsPowerCutByUnpaidBill)
            {
                ShowToast("bill.power_cut_toast", 3.2f);
                return false;
            }

            if (!_breakerTripped)
                return false;

            InterruptIdleLifeForPlayerAction();
            _breakerTripped = false;
            _breakerGraceSeconds = 12f;

            _playerAvatar.CommandWalkAndWork(
                CellToWorldCenter(new GridCoord(0, 3)),
                new Vector3(-0.4f, 1.2f, 3.0f),
                AvatarWorkPose.StandingBench);
            RefreshRisksAndSynergies(0f);
            if (_latestRiskSnapshot.PowerLoadRatio > 1.0f)
                ShowToast("breaker.overload_warning", 3.2f);
            StateChanged?.Invoke();
            return true;
        }

        public float CurrentBreakerCapacityWatts => CurrentBreakerMaxWatts;

        public bool StartAlleyHandoffForOrder(int orderIndex) =>
            StartExternalHandoffForOrder(orderIndex, SaleVenueKind.RainyAlley);

        public bool StartPlazaHandoffForOrder(int orderIndex) =>
            StartExternalHandoffForOrder(orderIndex, SaleVenueKind.NightPlaza);

        bool StartExternalHandoffForOrder(int orderIndex, SaleVenueKind venue)
        {
            if (orderIndex < 0 || orderIndex >= _world.ActiveOrders.Count)
                return false;

            if (venue == SaleVenueKind.RainyAlley && (_alleySmellLockdownActive || CurrentSmell01 >= CozyRiskRules.SmellLockdownThreshold01))
            {
                _alleySmellLockdownActive = true;
                ShowToast("smell.lockdown_alley_blocked", 3.4f);
                return false;
            }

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
            RefreshRisksAndSynergies(0f);
            TalentUnlocked?.Invoke(talentId);
            StateChanged?.Invoke();
            return true;
        }

        public bool TryExecutePrestige(out int earnedSeals)
        {
            earnedSeals = GrimoirePrestigeRules.CalculateEarnedSeals(
                _world.RunNetWorthEarnedDollars,
                discoveredRecipesCount: 1,
                loyalVipClientsCount: AutomationAndUpgradesRules.CountIndividualCollectibles(_world.ClientLoyalty),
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
            _breakerGraceSeconds = 0f;
            _alleySmellLockdownActive = false;
            _playerModalStationId = 0;
            _activeLifeActivity = IdleLifeActionKind.None;
            _world.HiredOperatorsCount = 0;
            _world.StreetHeat01 = 0f;
            _world.TemporarySmellRelief = 0f;
            _world.TemporarySmellReliefSecondsRemaining = 0f;
            _world.PlayerNeeds = new PlayerNeedsState();
            _world.Storage = new StorageInventoryState();
            _world.Automation = new AutomationState();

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

            SpawnStarterBasementLayout();
            EnsureActivePhoneOrders();
            RebuildCassetteTrophies();
            RebuildCollectiblesShelfVisuals();
            RefreshRisksAndSynergies(0f);
            RefreshAllStorageShelfVisuals();
            RefreshAllPortIndicatorsVisibility();

            SyncSaveWithWorld("prestigio");
            PrestigeExecuted?.Invoke(_world.PrestigeCount, earnedSeals);
            StateChanged?.Invoke();
            return true;
        }

        public bool HireOperator() => TryHireOperator();

        public bool TryHireOperator()
        {
            // Onda 5: zero operários humanos! Automação é 100% por Engenhocas (Gotejador, Esteiras e Funis).
            _world.HiredOperatorsCount = 0;
            ShowToast("automation.no_operators_hint", 3.4f);
            StateChanged?.Invoke();
            return false;
        }

        static CityClientId ResolveClientIdForOrder(ClientPhoneOrder order)
        {
            if (order == null)
                return CityClientId.Maya;
            if (order.WantsEdible)
                return CityClientId.ChefBruno;
            int idx = Math.Abs(order.OrderId - 1) % ClientLoyaltyState.ClientCount;
            return (CityClientId)idx;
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
            bool exceededGrade = false;
            int basePayout = 0;
            for (int s = 0; s < selectedPacks.Count; s++)
            {
                ProductBatch p = selectedPacks[s];
                if (p.Kind != ProductKind.ArtisanBrownie)
                    allSmellFree = false;
                if (p.Grade > order.MinGrade)
                    exceededGrade = true;
                basePayout += EdiblesAndStrainsRules.ComputePackPayoutDollars(
                    order.BasePricePerPack, p, order.MinGrade, order.PreferredStrain, order.WantsEdible);
                int id = p.BatchId;
                _world.Batches.RemoveAll(b => b.BatchId == id);
            }

            float mult = GrimoirePrestigeRules.VipPayoutBonusMultiplier(_world.UnlockedTalents, _world.PrestigeCount);
            mult *= LandlordAndPlazaRules.GetVenuePriceMultiplier(venue, _world.DayCycle.CurrentPhase);
            mult *= AutomationAndUpgradesRules.GetDeliveryPayoutSetBonusMultiplier(_world.ClientLoyalty);

            earnedDollars = Mathf.Max(1, Mathf.RoundToInt(basePayout * mult));
            _world.MoneyDollars += earnedDollars;
            _world.RunNetWorthEarnedDollars += earnedDollars;
            _world.TotalOrdersDelivered++;

            // Fidelidade do cliente (★1 -> ★5) + Colecionáveis 3D Permanentes + Reputação (Rep Cap 100)
            CityClientId clientId = ResolveClientIdForOrder(order);
            int starsBefore = GetClientStars(clientId);
            _world.ClientLoyalty ??= new ClientLoyaltyState();
            AutomationAndUpgradesRules.RecordClientDelivery(
                _world.ClientLoyalty,
                clientId,
                exceededGrade,
                out int newStars,
                out CollectibleId? newlyUnlockedCollectible,
                out bool unlockedLegendPlaque);

            int repGain = 2 + selectedPacks.Count + (exceededGrade ? 1 : 0) + (venue != SaleVenueKind.PhoneDelivery ? 1 : 0);
            float smellRepMult = CozyRiskRules.GetReputationGainMultiplierForSmell(_latestRiskSnapshot.SmellTier);
            AutomationAndUpgradesRules.AddReputation(_world, repGain, smellRepMult);

            if (newlyUnlockedCollectible.HasValue || unlockedLegendPlaque)
            {
                RebuildCollectiblesShelfVisuals();
                ShowToast("collectible.unlocked_toast", 3.6f);
            }
            else if (newStars > starsBefore)
            {
                ShowToast("client.star_up_toast", 3.0f, Loc.Format("client.star_up_toast", newStars));
            }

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

            bool isElectricWorkStation = station.Kind == BasementItemKind.CuringRack
                                         || station.Kind == BasementItemKind.TerpeneInfuser
                                         || station.Kind == BasementItemKind.PackingBench
                                         || station.Kind == BasementItemKind.EdiblesKitchen;

            if (_breakerTripped && isElectricWorkStation)
                return TryResetBreaker();

            if (IsPowerCutByUnpaidBill && isElectricWorkStation)
            {
                ShowToast("bill.power_cut_toast", 3.2f);
                return false;
            }

            RoomGridRules.TryResolveInteractionCell(CurrentRoomWidth, CurrentRoomDepth, in station.Data, out GridCoord frontCell);
            Vector3 frontWorld = CellToWorldCenter(frontCell);
            Vector3 stationWorld = station.Root.transform.position;

            InterruptIdleLifeForPlayerAction();

            switch (station.Kind)
            {
                case BasementItemKind.CarbonFilter:
                    return TryRefillCarbonFilter(instanceId);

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

                            // Colecionável Espátula de Cobre (Chef Bruno ★5): +1 brownie extra na fornada!
                            int extraBrownies = AutomationAndUpgradesRules.GetExtraBrowniesCount(_world.ClientLoyalty);
                            for (int eb = 0; eb < extraBrownies; eb++)
                            {
                                ProductBatch bonusBrownie = brownie;
                                bonusBrownie.BatchId = _nextBatchId++;
                                StorageShelfAndInventoryRules.TryStoreBatchWithOverflow(_world.Storage, _world.Batches, bonusBrownie);
                            }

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

                    int emergencyPotId = !HasEffectivePower ? FindWindowEmergencyPotId() : 0;
                    bool isWindowEmergencyPot = !HasEffectivePower && instanceId == emergencyPotId;
                    bool hasEffectiveUv = HasEffectivePower && _world.HasDirectOverheadUvLamp(station.Data.Origin);

                    if (pot.Phase != PotPhase.Empty && pot.Phase != PotPhase.ReadyToHarvest && !pot.IsWaitingForWater
                        && !hasEffectiveUv && !isWindowEmergencyPot)
                    {
                        ShowToast(HasEffectivePower ? "station.pot.needs_uv" : "bill.power_cut_toast", 3.0f);
                        return false;
                    }

                    int potLv = _world.GlobalUpgrades?.GetLevel(GlobalUpgradeCategory.Pots) ?? 0;
                    int uvLv = _world.GlobalUpgrades?.GetLevel(GlobalUpgradeCategory.UvLamps) ?? 0;

                    if (pot.Phase == PotPhase.Empty)
                    {
                        CannabisStrainId strainToPlant = _world.Storage.SelectedPlantStrain;
                        bool preferOrganic = UseOrganicSoilForNextPlant && _world.Storage.OrganicSoilBags > 0;
                        bool usedOrganicSoil = false;
                        if (StorageShelfAndInventoryRules.TryConsumePlantingInputs(
                                _world.Storage, strainToPlant, preferOrganic, out CannabisStrainId consumedStrain, out usedOrganicSoil))
                        {
                            strainToPlant = consumedStrain;
                        }

                        bool usedFertilizer = UseFertilizerForNextPlant
                                              && _world.Storage.FertilizerPacks > 0
                                              && StorageShelfAndInventoryRules.TryConsumePrimaryInputUnit(_world.Storage, PrimaryInputKind.Fertilizer);

                        CraftGrade potCeiling = GrimoirePrestigeRules.ComputePotAllowedCeiling(
                            usedOrganicSoil,
                            usedFertilizer,
                            strainToPlant,
                            potLv,
                            uvLv,
                            isWindowEmergency: isWindowEmergencyPot);

                        _playerModalStationId = instanceId;
                        _playerAvatar.CommandWalkAndWork(frontWorld, stationWorld, AvatarWorkPose.CrouchingLowPot);
                        modalStage.OpenMiniGame(ModalMiniGameMode.PotPlant, potCeiling, acc =>
                        {
                            pot.ApplyPlanting(acc, strainToPlant, usedOrganicSoil, usedFertilizer);
                            pot.IsWindowEmergency = isWindowEmergencyPot;
                            RefreshStationBadge(station);
                            RefreshAllStorageShelfVisuals();
                            StateChanged?.Invoke();

                            // Encadeia automaticamente a 1ª Rega já no começo, logo após plantar e fechar as terrinhas!
                            if (pot.Phase == PotPhase.NeedsInitialWater)
                            {
                                _playerModalStationId = instanceId;
                                modalStage.OpenMiniGame(
                                    ModalMiniGameMode.PotWater,
                                    potCeiling,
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
                        CraftGrade potCeiling = GrimoirePrestigeRules.ComputePotAllowedCeiling(
                            pot.UsedOrganicSoil, pot.UsedFertilizer, pot.PlantedStrain, potLv, uvLv, pot.IsWindowEmergency || isWindowEmergencyPot);

                        _playerModalStationId = instanceId;
                        _playerAvatar.CommandWalkAndWork(frontWorld, stationWorld, AvatarWorkPose.CrouchingLowPot);
                        modalStage.OpenMiniGame(
                            ModalMiniGameMode.PotWater,
                            potCeiling,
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
                        int budsPerPlant = BasementSliceRules.HarvestBudsPerPot
                                           + AutomationAndUpgradesRules.GetExtraHarvestBudsCount(_world.ClientLoyalty);
                        if (!StorageShelfAndInventoryRules.HasRoomInCategory(
                                _world.Storage, _world.Batches, StorageCategory.IntermediateStock, budsPerPlant))
                        {
                            ShowToast("storage.err.full_intermediate", 3.2f);
                            return false;
                        }

                        CraftGrade potCeiling = GrimoirePrestigeRules.ComputePotAllowedCeiling(
                            pot.UsedOrganicSoil, pot.UsedFertilizer, pot.PlantedStrain, potLv, uvLv, pot.IsWindowEmergency);

                        _playerModalStationId = instanceId;
                        _playerAvatar.CommandWalkAndWork(frontWorld, stationWorld, AvatarWorkPose.CrouchingLowPot);
                        modalStage.OpenMiniGame(ModalMiniGameMode.PotHarvest, potCeiling, acc =>
                        {
                            _playerModalStationId = 0;
                            bool hasGolden = _world.UnlockedTalents.Contains(GrimoirePrestigeRules.TalentGoldenZone);
                            int storedCount = 0;
                            CraftGrade firstGrade = CraftGrade.E;
                            if (pot.TryHarvest(_nextBatchId, acc, potCeiling, hasGolden, out ProductBatch firstBud))
                            {
                                _nextBatchId++;
                                int count = Math.Clamp(budsPerPlant, 1, 6);
                                for (int i = 0; i < count; i++)
                                {
                                    ProductBatch bud = firstBud;
                                    if (i > 0)
                                        bud.BatchId = _nextBatchId++;
                                    if (StorageShelfAndInventoryRules.TryStoreBatchWithOverflow(_world.Storage, _world.Batches, bud))
                                    {
                                        if (storedCount == 0)
                                            firstGrade = bud.Grade;
                                        storedCount++;
                                    }
                                }
                            }
                            if (storedCount > 0)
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

                    int infusionLv = _world.GlobalUpgrades?.GetLevel(GlobalUpgradeCategory.InfusionAndPacking) ?? 0;
                    bool hasCollectibleBonus = AutomationAndUpgradesRules.CountIndividualCollectibles(_world.ClientLoyalty) > 0;
                    CraftGrade previewCeiling = GrimoirePrestigeRules.ComputeRefinementCeiling(
                        _world.Batches[batchIdx].AllowedCeiling,
                        BasementItemKind.CuringRack,
                        miniGameAccuracy01: 0.95f,
                        infusionLv,
                        hasCollectibleBonus);

                    _playerModalStationId = instanceId;
                    _playerAvatar.CommandWalkAndWork(frontWorld, stationWorld, AvatarWorkPose.StandingBench);
                    modalStage.OpenMiniGame(ModalMiniGameMode.CuringRack, previewCeiling, acc =>
                    {
                        _playerModalStationId = 0;
                        int curedCount = 0;
                        CraftGrade bestCured = CraftGrade.E;
                        int curInfusionLv = _world.GlobalUpgrades?.GetLevel(GlobalUpgradeCategory.InfusionAndPacking) ?? 0;
                        bool curColBonus = AutomationAndUpgradesRules.CountIndividualCollectibles(_world.ClientLoyalty) > 0;
                        for (int k = 0; k < BasementSliceRules.MaxBudsPerRefinementCycle; k++)
                        {
                            int idxNow = FindBatchIndexInStage(BatchStage.RawHarvest);
                            if (idxNow < 0)
                                break;
                            ProductBatch source = _world.Batches[idxNow];
                            if (!StorageShelfAndInventoryRules.HasRoomForStageTransition(_world.Storage, _world.Batches, source, BatchStage.Cured))
                                break;
                            ProductBatch cured = BasementSliceRules.RefineInCuringRack(source, acc, curInfusionLv, curColBonus);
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

                    int infusionLv = _world.GlobalUpgrades?.GetLevel(GlobalUpgradeCategory.InfusionAndPacking) ?? 0;
                    bool hasCollectibleBonus = AutomationAndUpgradesRules.CountIndividualCollectibles(_world.ClientLoyalty) > 0;
                    CraftGrade previewCeiling = GrimoirePrestigeRules.ComputeRefinementCeiling(
                        _world.Batches[batchIdx].AllowedCeiling,
                        BasementItemKind.TerpeneInfuser,
                        miniGameAccuracy01: 0.96f,
                        infusionLv,
                        hasCollectibleBonus);

                    _playerModalStationId = instanceId;
                    _playerAvatar.CommandWalkAndWork(frontWorld, stationWorld, AvatarWorkPose.StandingBench);
                    modalStage.OpenMiniGame(ModalMiniGameMode.TerpeneInfuser, previewCeiling, acc =>
                    {
                        _playerModalStationId = 0;
                        int curInfusionLv = _world.GlobalUpgrades?.GetLevel(GlobalUpgradeCategory.InfusionAndPacking) ?? 0;
                        bool curColBonus = AutomationAndUpgradesRules.CountIndividualCollectibles(_world.ClientLoyalty) > 0;
                        int infusedCount = 0;
                        CraftGrade bestInfused = CraftGrade.E;
                        for (int k = 0; k < BasementSliceRules.MaxBudsPerRefinementCycle; k++)
                        {
                            int idxNow = FindBatchIndexInStage(BatchStage.Cured);
                            if (idxNow < 0)
                                break;
                            ProductBatch source = _world.Batches[idxNow];
                            if (!StorageShelfAndInventoryRules.HasRoomForStageTransition(_world.Storage, _world.Batches, source, BatchStage.Infused))
                                break;
                            ProductBatch infused = BasementSliceRules.RefineInTerpeneInfuser(source, acc, curInfusionLv, curColBonus);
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
                    if (mouse.leftButton.wasPressedThisFrame && Physics.Raycast(ray, out RaycastHit sellHit, 60f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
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
                    if (mouse.leftButton.wasPressedThisFrame && Physics.Raycast(ray, out RaycastHit storeHit, 60f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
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
                    if (mouse.leftButton.wasPressedThisFrame && Physics.Raycast(ray, out RaycastHit pickHit, 60f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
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
                        if (_buildToolMode == BuildToolMode.Buy && _selectedBuildKind == BasementItemKind.CopperDripper)
                        {
                            int targetPotId = 0;
                            if (Physics.Raycast(ray, out RaycastHit potHit, 60f))
                            {
                                foreach (KeyValuePair<int, PlacedStationVisual> kv in _visualsById)
                                {
                                    if (kv.Value.Kind == BasementItemKind.ClayPot
                                        && (potHit.transform == kv.Value.Root.transform || potHit.transform.IsChildOf(kv.Value.Root.transform)))
                                    {
                                        targetPotId = kv.Key;
                                        break;
                                    }
                                }
                            }
                            if (targetPotId <= 0)
                                targetPotId = FindPotIdAtCell(cell);

                            if (targetPotId > 0)
                                TryAttachCopperDripperToPot(targetPotId);
                            else
                                ShowToast("automation.dripper.click_pot_hint", 2.6f);
                        }
                        else if (_buildToolMode == BuildToolMode.Move && _movingFurnitureInstanceId > 0)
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

            // Clique 100% no mouse nas estações, no cliente do Beco/Praça ou no quadro disjuntor!
            if (mouse.leftButton.wasPressedThisFrame && Physics.Raycast(ray, out RaycastHit hitInfo, 60f))
            {
                if (hitInfo.transform != null
                    && (hitInfo.transform.name == "BreakerBoxInteractive"
                        || (hitInfo.transform.parent != null && hitInfo.transform.parent.name == "BreakerBoxInteractive")))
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
            bool dayClosed = DayCycleAndBillsRules.TickCozyDayAndWeeklyBill(
                _world,
                dt,
                CurrentWattsConsumed,
                CurrentSmell01,
                out DailyBillsSummary summary,
                out bool triggeredSmell3Day,
                out bool generatedWeeklyBill);
            if (dayClosed)
            {
                NotifyDayRolloverToast(summary, triggeredSmell3Day, generatedWeeklyBill);
                RefreshPowerVisuals();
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
            float radioColMult = radioBoost
                ? AutomationAndUpgradesRules.GetRadioSpeedCollectibleMultiplier(_world.ClientLoyalty)
                : 1.0f;
            _playerAvatar.SetSpeedBoost(radioBoost, needsMult * radioColMult);

            bool pausedByLandlord = _world.Landlord.PauseCultivationSecondsRemaining > 0.1f;
            bool extraUvTalent = _world.UnlockedTalents.Contains(GrimoirePrestigeRules.TalentHiddenWiring);
            int uvUpgradeLv = _world.GlobalUpgrades?.GetLevel(GlobalUpgradeCategory.UvLamps) ?? 0;
            float uvSpeedMult = 1f + uvUpgradeLv * 0.06f;

            // Durante apagão (sobrecarga OU boleto vencido), o vaso mais próximo do basculante entra em modo emergência (0W, 50% vel., Nota E)!
            int emergencyWindowPotId = !HasEffectivePower ? FindWindowEmergencyPotId() : 0;

            if (!pausedByLandlord)
            {
                for (int i = 0; i < _world.Pots.Count; i++)
                {
                    PotStationState pot = _world.Pots[i];
                    if (_visualsById.TryGetValue(pot.InstanceId, out PlacedStationVisual vis))
                    {
                        PotPhase before = pot.Phase;
                        bool waitingBefore = pot.IsWaitingForWater;
                        bool hasEffectiveUv = HasEffectivePower && _world.HasDirectOverheadUvLamp(vis.Data.Origin);
                        bool isWindowEmergency = !HasEffectivePower && pot.InstanceId == emergencyWindowPotId;
                        float potDt = hasEffectiveUv ? dt * uvSpeedMult : dt;

                        pot.TickGrowth(potDt, hasEffectiveUv, extraUvTalent, isWindowEmergencyMode: isWindowEmergency);

                        UpdatePotPlantScaleAndBadge(vis, pot);
                        if (before != pot.Phase || waitingBefore != pot.IsWaitingForWater)
                            StateChanged?.Invoke();
                    }
                }
            }
        }

        void TickPlayerNeedsAndIdleLife(float dt)
        {
            bool modalOpen = modalStage != null && modalStage.IsOpen;
            bool radioActive = _world.HasLoFiRadioBoost();

            // Decaimento suave das 3 necessidades cozy (com bônus do Vinil Dourado ★5 reduzindo gasto de Energia em 25%!)
            float energyBefore = _world.PlayerNeeds != null ? _world.PlayerNeeds.Energy01 : 1f;
            PlayerNeedsAndLifeRules.TickNeedsDecay(_world.PlayerNeeds, dt, modalOpen, radioActive);
            float energyDrainMult = AutomationAndUpgradesRules.GetEnergyDrainCollectibleMultiplier(_world.ClientLoyalty);
            if (_world.PlayerNeeds != null && energyDrainMult < 0.999f)
            {
                float drained = Mathf.Max(0f, energyBefore - _world.PlayerNeeds.Energy01);
                _world.PlayerNeeds.Energy01 = Mathf.Clamp01(energyBefore - drained * energyDrainMult);
            }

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

        void RefreshRisksAndSynergies(float dt = 0f)
        {
            if (_breakerGraceSeconds > 0f && dt > 0f)
                _breakerGraceSeconds = Mathf.Max(0f, _breakerGraceSeconds - dt);

            _latestRiskSnapshot = BasementSliceRules.EvaluateBasementRisk(_world);

            // Calcula Watts consumidos exatos (com redução do Lampião Vintage ★5)
            float rawWatts = 0f;
            if (_world.PlacedItems != null)
            {
                for (int i = 0; i < _world.PlacedItems.Count; i++)
                {
                    if (BasementCatalog.TryGetSpecByItemId(_world.PlacedItems[i].ItemId, out BasementItemSpec spec))
                        rawWatts += spec.WattsDelta;
                }
            }
            CurrentWattsConsumed = rawWatts * AutomationAndUpgradesRules.GetWattsReductionCollectibleMultiplier(_world.ClientLoyalty);

            // Histerese do bloqueio de vendas no Beco por cheiro (>= 90% bloqueia até baixar abaixo de 60%)
            if (CurrentSmell01 >= CozyRiskRules.SmellLockdownThreshold01)
                _alleySmellLockdownActive = true;
            else if (CurrentSmell01 < 0.60f)
                _alleySmellLockdownActive = false;

            // Tutorial contextual de cheiro ao cruzar 30% pela primeira vez
            if (CurrentSmell01 >= CozyRiskRules.SmellTutorialThreshold01
                && _world.WeeklyBills != null
                && !_world.WeeklyBills.SmellTutorialShown)
            {
                _world.WeeklyBills.SmellTutorialShown = true;
                ShowSmellTutorialBanner = true;
                StateChanged?.Invoke();
            }

            if (!_breakerTripped && _breakerGraceSeconds <= 0f && _latestRiskSnapshot.ActiveAlert == CozyRiskAlert.BreakerTripped)
            {
                _breakerTripped = true;
                StateChanged?.Invoke();
            }
            else if (_breakerGraceSeconds > 0f && _latestRiskSnapshot.ActiveAlert == CozyRiskAlert.BreakerTripped)
            {
                // Durante a janela de graça pós-religar, reporta margem baixa em vez de travar em BreakerTripped
                _latestRiskSnapshot = new RoomRiskSnapshot(
                    _latestRiskSnapshot.NetSmell01,
                    _latestRiskSnapshot.PowerLoadRatio,
                    _latestRiskSnapshot.StreetHeat01,
                    CozyRiskAlert.Calm,
                    _latestRiskSnapshot.SmellTier,
                    isLowPowerMargin: true);
            }

            RefreshPowerVisuals();
            UpdateSmellHazeVisual(dt);
        }

        void RefreshPowerVisuals()
        {
            bool hasPower = HasEffectivePower;

            if (_mainWarmLight != null)
                _mainWarmLight.intensity = hasPower ? 3.1f : 0.35f;

            foreach (KeyValuePair<int, PlacedStationVisual> kv in _visualsById)
            {
                if (kv.Value.UvHaloLight != null)
                    kv.Value.UvHaloLight.enabled = hasPower;
            }

            // Luz piloto do Quadro de Disjuntor 3D (verde < 80%, amarela 80..100%, vermelha piscante no apagão)
            Color pilotCol;
            if (!hasPower)
            {
                float blink = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 8f);
                pilotCol = new Color(0.98f * blink, 0.16f, 0.16f);
            }
            else if (IsLowWattsMarginWarning)
            {
                pilotCol = new Color(0.98f, 0.78f, 0.22f);
            }
            else
            {
                pilotCol = new Color(0.24f, 0.94f, 0.44f);
            }

            if (_breakerPilotRenderer != null && _breakerPilotRenderer.material != null)
            {
                _breakerPilotRenderer.material.color = pilotCol;
                if (_breakerPilotRenderer.material.HasProperty("_EmissionColor"))
                    _breakerPilotRenderer.material.SetColor("_EmissionColor", pilotCol * 1.35f);
            }

            if (_breakerPilotLight != null)
            {
                _breakerPilotLight.color = pilotCol;
                _breakerPilotLight.intensity = hasPower ? 0.65f : 1.15f;
            }
        }

        void UpdateSmellHazeVisual(float dt)
        {
            if (_smellHazeRoot == null || _smellHazeMat == null)
                return;

            bool showHaze = CurrentSmell01 >= CozyRiskRules.SmellHazeThreshold01;
            if (_smellHazeRoot.gameObject.activeSelf != showHaze)
                _smellHazeRoot.gameObject.SetActive(showHaze);

            if (!showHaze)
                return;

            float t = Mathf.InverseLerp(CozyRiskRules.SmellHazeThreshold01, 1.0f, CurrentSmell01);
            float alpha = Mathf.Lerp(0.06f, 0.24f, t);
            Color hazeCol = Color.Lerp(new Color(0.56f, 0.78f, 0.44f, alpha), new Color(0.74f, 0.80f, 0.34f, alpha), t);
            if (_smellHazeMat.HasProperty("_BaseColor"))
                _smellHazeMat.SetColor("_BaseColor", hazeCol);
            if (_smellHazeMat.HasProperty("_Color"))
                _smellHazeMat.SetColor("_Color", hazeCol);

            // Deriva sutil das nuvens de aroma no ar
            if (dt > 0f)
            {
                float sway = Mathf.Sin(Time.time * 0.45f) * 0.16f;
                _smellHazeRoot.localPosition = new Vector3(sway, 1.35f + Mathf.Sin(Time.time * 0.7f) * 0.06f, 0f);
            }
        }

        void RefreshConveyorTransitVisuals()
        {
            if (_world.Automation == null || _world.Automation.TransitItems == null)
                return;

            if (_conveyorTransitRoot == null)
            {
                _conveyorTransitRoot = new GameObject("ConveyorTransitVisuals").transform;
                _conveyorTransitRoot.SetParent(transform, false);
            }

            List<ConveyorTransitItem> transits = _world.Automation.TransitItems;
            int activeCount = 0;

            for (int i = 0; i < transits.Count; i++)
            {
                ConveyorTransitItem transit = transits[i];
                if (transit == null || !_visualsById.TryGetValue(transit.ConveyorInstanceId, out PlacedStationVisual conv) || conv.Root == null)
                    continue;

                GameObject prop = GetOrCreateTransitVisual(activeCount++);
                prop.SetActive(true);

                float p = Mathf.Clamp01(transit.Progress01);
                Vector3 localIn = new Vector3(0f, 0.28f, -0.44f);
                Vector3 localPos;
                if (conv.Kind == BasementItemKind.ConveyorCorner)
                {
                    Vector3 localMid = new Vector3(0f, 0.28f, 0f);
                    Vector3 localOut = new Vector3(0.44f, 0.28f, 0f);
                    float inv = 1f - p;
                    localPos = inv * inv * localIn + 2f * inv * p * localMid + p * p * localOut;
                }
                else
                {
                    Vector3 localOut = new Vector3(0f, 0.28f, 0.44f);
                    localPos = Vector3.Lerp(localIn, localOut, p);
                }

                prop.transform.position = conv.Root.transform.TransformPoint(localPos);
                prop.transform.rotation = conv.Root.transform.rotation;

                Color itemCol;
                Vector3 itemScale;
                if (transit.PayloadKind == ConveyorPayloadKind.ProductBatch)
                {
                    if (transit.Batch.Kind == ProductKind.ArtisanBrownie)
                    {
                        itemCol = new Color(0.46f, 0.26f, 0.14f);
                        itemScale = new Vector3(0.24f, 0.12f, 0.24f);
                    }
                    else if (transit.Batch.Stage == BatchStage.Packaged)
                    {
                        itemCol = new Color(0.32f, 0.86f, 0.74f);
                        itemScale = new Vector3(0.22f, 0.18f, 0.10f);
                    }
                    else
                    {
                        itemCol = transit.Batch.Strain switch
                        {
                            CannabisStrainId.NevoaRoxa => new Color(0.62f, 0.36f, 0.86f),
                            CannabisStrainId.AmbarLoFi => new Color(0.88f, 0.64f, 0.22f),
                            _ => new Color(0.36f, 0.78f, 0.36f),
                        };
                        itemScale = new Vector3(0.22f, 0.18f, 0.22f);
                    }
                }
                else
                {
                    itemCol = new Color(0.72f, 0.52f, 0.26f);
                    itemScale = new Vector3(0.26f, 0.16f, 0.20f);
                }

                prop.transform.localScale = itemScale;
                if (prop.TryGetComponent(out Renderer rend) && rend.material != null)
                    rend.material.color = itemCol;
            }

            for (int i = activeCount; i < _conveyorTransitPool.Count; i++)
            {
                if (_conveyorTransitPool[i] != null)
                    _conveyorTransitPool[i].SetActive(false);
            }
        }

        GameObject GetOrCreateTransitVisual(int index)
        {
            while (_conveyorTransitPool.Count <= index)
            {
                Material mat = LoFiMaterialPalette.CreateUniqueLit("TransitItem_" + _conveyorTransitPool.Count, new Color(0.40f, 0.80f, 0.42f), 0.45f);
                GameObject go = LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cube, "TransitProp_" + _conveyorTransitPool.Count, _conveyorTransitRoot,
                    Vector3.zero, new Vector3(0.22f, 0.16f, 0.22f), mat);
                go.SetActive(false);
                _conveyorTransitPool.Add(go);
            }
            return _conveyorTransitPool[index];
        }

        void RefreshAllPortIndicatorsVisibility()
        {
            foreach (KeyValuePair<int, PlacedStationVisual> kv in _visualsById)
            {
                if (kv.Value.PortIndicatorRoot != null)
                    kv.Value.PortIndicatorRoot.SetActive(_isBuildMode);
            }
        }

        int FindWindowEmergencyPotId()
        {
            if (_world.Pots == null || _world.Pots.Count == 0)
                return 0;

            Vector2 windowPos = new Vector2(CurrentRoomWidth * 0.5f, CurrentRoomDepth - 0.5f);
            int bestId = 0;
            float bestDistSq = float.MaxValue;

            for (int i = 0; i < _world.Pots.Count; i++)
            {
                PotStationState pot = _world.Pots[i];
                if (pot == null || !_visualsById.TryGetValue(pot.InstanceId, out PlacedStationVisual vis))
                    continue;

                Vector2 potPos = new Vector2(vis.Data.Origin.X + 0.5f, vis.Data.Origin.Z + 0.5f);
                float dSq = (potPos - windowPos).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestId = pot.InstanceId;
                }
            }

            return bestId;
        }

        int FindPotIdAtCell(GridCoord cell)
        {
            foreach (KeyValuePair<int, PlacedStationVisual> kv in _visualsById)
            {
                if (kv.Value.Kind == BasementItemKind.ClayPot && kv.Value.Data.Origin.Equals(cell))
                    return kv.Key;
            }
            return 0;
        }

        // =====================================================================
        // CONSTRUÇÃO GEOMÉTRICA DO DIORAMA 8x6 / 10x8 + MÓVEIS ESTILIZADOS LO-FI
        // =====================================================================
        void RebuildRoomDioramaForCurrentSize()
        {
            if (_roomGeometryRoot != null)
                Destroy(_roomGeometryRoot.gameObject);
            _wallDescriptors.Clear();
            _wallMaterials.Clear();
            _wallCurrentHeights.Clear();
            _cassetteShelfRoot = null;
            _collectiblesShelfRoot = null;
            _smellHazeRoot = null;
            _breakerPilotRenderer = null;
            _breakerPilotLight = null;
            _targetCameraBoomMeters = IsometricCameraAndCutawayRules.ComputeIdealRoomBoomMeters(CurrentRoomWidth, CurrentRoomDepth);
            BuildRoomDioramaGeometry();
            RebuildCassetteTrophies();
            RebuildCollectiblesShelfVisuals();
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
        }

        void RebuildSceneFromWorldState()
        {
            _world.HiredOperatorsCount = 0;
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
                    if (_world.Automation != null && _world.Automation.DripperPotInstanceIds.Contains(item.InstanceId))
                        RoomFurnitureGrayboxBuilder.AttachCopperDripperVisual(root.transform);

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
            EnsureActivePhoneOrders();
            RebuildCollectiblesShelfVisuals();
            RefreshRisksAndSynergies(0f);
            RefreshAllStorageShelfVisuals();
            RefreshAllPortIndicatorsVisibility();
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

            // Janelinha alta de chuva (muda cor com o ciclo do dia + fio de luz anti-softlock!)
            _rainWindowMat = LoFiMaterialPalette.CreateUniqueLit("RainWindowDyn", new Color(0.35f, 0.58f, 0.85f), 0.8f, 0.1f, new Color(0.15f, 0.30f, 0.52f));
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "RainBasementWindow", _roomGeometryRoot,
                new Vector3(halfW, 2.15f, rd + 0.01f), new Vector3(1.8f, 0.55f, 0.08f), _rainWindowMat);

            // Quadro de Disjuntor 3D (QuadroDisjuntor_LoFi.fbx ou fallback) montado na parede norte fixa entre a estante de fitas e a janela!
            var breakerHolder = new GameObject("BreakerBoxInteractive");
            breakerHolder.transform.SetParent(_roomGeometryRoot, false);
            breakerHolder.transform.localPosition = new Vector3(2.55f, 1.45f, rd - 0.08f);
            breakerHolder.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var breakerBoxCol = breakerHolder.AddComponent<BoxCollider>();
            breakerBoxCol.center = new Vector3(0f, 0.05f, 0.08f);
            breakerBoxCol.size = new Vector3(0.46f, 0.58f, 0.24f);

            GameObject breakerPrefab = Resources.Load<GameObject>("Art/Models/QuadroDisjuntor_LoFi");
            if (breakerPrefab != null)
            {
                GameObject breakerMesh = Instantiate(breakerPrefab, breakerHolder.transform, false);
                breakerMesh.name = "QuadroDisjuntor_LoFi";
                breakerMesh.transform.localPosition = new Vector3(0f, -0.25f, 0f);
                breakerMesh.transform.localRotation = Quaternion.identity;
                RoomFurnitureGrayboxBuilder.ApplyUrpGlassAndLiquidTransparency(breakerMesh);
            }
            else
            {
                Material breakerMat = LoFiMaterialPalette.GetLit("BreakerSteel", new Color(0.38f, 0.42f, 0.46f), 0.5f, 0.5f);
                LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cube, "BreakerFallbackBody", breakerHolder.transform,
                    Vector3.zero, new Vector3(0.36f, 0.48f, 0.14f), breakerMat);
            }

            Material pilotMat = LoFiMaterialPalette.CreateUniqueLit("BreakerPilotDyn", new Color(0.24f, 0.94f, 0.44f), 0.8f, 0.1f, new Color(0.24f, 0.94f, 0.44f));
            GameObject pilotOrb = LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Sphere, "BreakerPilotLamp", breakerHolder.transform,
                new Vector3(0.10f, 0.22f, 0.12f), Vector3.one * 0.08f, pilotMat);
            _breakerPilotRenderer = pilotOrb.GetComponent<Renderer>();

            var pilotLightGo = new GameObject("BreakerPilotGlow");
            pilotLightGo.transform.SetParent(breakerHolder.transform, false);
            pilotLightGo.transform.localPosition = new Vector3(0.10f, 0.22f, 0.22f);
            _breakerPilotLight = pilotLightGo.AddComponent<Light>();
            _breakerPilotLight.type = LightType.Point;
            _breakerPilotLight.color = new Color(0.24f, 0.94f, 0.44f);
            _breakerPilotLight.intensity = 0.65f;
            _breakerPilotLight.range = 1.8f;

            // Névoa de Cheiro 3D (volume translúcido sutil visível apenas quando CurrentSmell01 >= 50%)
            _smellHazeRoot = new GameObject("BasementSmellHaze3D").transform;
            _smellHazeRoot.SetParent(_roomGeometryRoot, false);
            _smellHazeRoot.localPosition = new Vector3(0f, 1.35f, 0f);
            Material refTrans = Resources.Load<Material>("Shaders/Ref_UrpLitTransparent");
            _smellHazeMat = refTrans != null
                ? new Material(refTrans) { name = "BasementSmellHazeMat" }
                : new Material(LoFiMaterialPalette.GetTransparentLit("SmellHazeBase", new Color(0.56f, 0.78f, 0.44f, 0.12f), 0.15f)) { name = "BasementSmellHazeMat" };
            if (_smellHazeMat.HasProperty("_BaseColor"))
                _smellHazeMat.SetColor("_BaseColor", new Color(0.56f, 0.78f, 0.44f, 0.10f));
            for (int h = 0; h < 3; h++)
            {
                float hx = Mathf.Lerp(rw * 0.25f, rw * 0.78f, h / 2f);
                float hz = Mathf.Lerp(rd * 0.28f, rd * 0.72f, (h % 2 == 0) ? 0.25f : 0.75f);
                LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Sphere, "SmellCloud_" + h, _smellHazeRoot,
                    new Vector3(hx, h * 0.18f, hz), new Vector3(rw * 0.52f, 0.68f, rd * 0.48f), _smellHazeMat);
            }
            _smellHazeRoot.gameObject.SetActive(false);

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
            v.UvHaloLight = built.UvHaloLight;
            v.ShelfCategoryBadgeRenderer = built.ShelfCategoryBadgeRenderer;
            v.PortIndicatorRoot = built.PortIndicatorRoot;
            if (v.PortIndicatorRoot != null)
                v.PortIndicatorRoot.SetActive(_isBuildMode);
            if (v.UvHaloLight != null)
                v.UvHaloLight.enabled = HasEffectivePower;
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
            if (!isMoving && _selectedBuildKind == BasementItemKind.CopperDripper)
            {
                int potId = FindPotIdAtCell(cell);
                bool potCanReceive = potId > 0 && (_world.Automation == null || !_world.Automation.DripperPotInstanceIds.Contains(potId));
                gridOk = potCanReceive;
                if (!potCanReceive)
                    refusal = potId > 0 ? "automation.dripper.already_attached" : "automation.dripper.click_pot_hint";
            }
            else if (isMoving)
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

            Vector3 ghostOffset = (!isMoving && _selectedBuildKind == BasementItemKind.CopperDripper)
                ? new Vector3(0.32f, 0.02f, 0f)
                : new Vector3(0f, 0.02f, 0f);
            _buildGhostRoot.position = new Vector3(cell.X + w * 0.5f, 0f, cell.Z + d * 0.5f) + ghostOffset;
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

            bool isWindowEmergency = !HasEffectivePower && vis.Data.InstanceId == FindWindowEmergencyPotId();
            bool hasEffectiveLight = (HasEffectivePower && _world.HasDirectOverheadUvLamp(vis.Data.Origin)) || isWindowEmergency;
            bool missingUv = pot.Phase != PotPhase.Empty
                             && pot.Phase != PotPhase.ReadyToHarvest
                             && !pot.IsWaitingForWater
                             && !hasEffectiveLight;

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

        public void RebuildCollectiblesShelfVisuals()
        {
            if (_collectiblesShelfRoot == null && _roomGeometryRoot != null)
            {
                _collectiblesShelfRoot = new GameObject("CollectiblesTrophyShelf").transform;
                _collectiblesShelfRoot.SetParent(_roomGeometryRoot, false);
                _collectiblesShelfRoot.localPosition = new Vector3(CurrentRoomWidth - 1.65f, 1.62f, CurrentRoomDepth - 0.14f);
                LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cube, "CollectiblesWoodPlank", _collectiblesShelfRoot,
                    Vector3.zero, new Vector3(2.60f, 0.06f, 0.28f),
                    LoFiMaterialPalette.GetLit("CollectibleShelfWood", new Color(0.34f, 0.22f, 0.14f), 0.34f));
            }

            if (_collectiblesShelfRoot == null)
                return;

            for (int i = _collectiblesShelfRoot.childCount - 1; i >= 1; i--)
            {
                if (Application.isPlaying)
                    Destroy(_collectiblesShelfRoot.GetChild(i).gameObject);
                else
                    DestroyImmediate(_collectiblesShelfRoot.GetChild(i).gameObject);
            }

            if (_world.ClientLoyalty == null || _world.ClientLoyalty.UnlockedCollectibles == null)
                return;

            const int totalSlots = 6;
            for (int i = 0; i < totalSlots; i++)
            {
                CollectibleId colId = (CollectibleId)i;
                if (!_world.ClientLoyalty.HasCollectible(colId))
                    continue;

                var slotGo = new GameObject("CollectibleSlot_" + colId);
                slotGo.transform.SetParent(_collectiblesShelfRoot, false);
                slotGo.transform.localPosition = new Vector3(-1.00f + i * 0.40f, 0.03f, 0f);
                slotGo.transform.localScale = Vector3.one * 0.88f;
                RoomFurnitureGrayboxBuilder.BuildCollectibleVisual(slotGo.transform, colId);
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
                int rep = _world.GlobalUpgrades != null ? _world.GlobalUpgrades.ReputationPoints : 0;
                CraftGrade minG = rep < 15
                    ? (slot == 1 ? CraftGrade.E : CraftGrade.D)
                    : (slot == 1 ? CraftGrade.C : CraftGrade.B);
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
