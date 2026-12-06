using System;
using System.Collections.Generic;
using JogoIncremental.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace JogoIncremental
{
    /// <summary>
    /// Interface UI Toolkit "Alquimista Urbano Lo-Fi" — Onda 5 (Domínio Carbon):
    /// - Header compacto em 3 faixas: TopBar (Caixa / Reputação Rep X/100 / Relógio + 1×/2× / Risco / Navegação),
    ///   NeedsBar com 5 barras minimalistas (Energia, Fome, Diversão, Cheiro 0..100% + Incenso rápido, Watts + pulso amarelo 80..100%),
    ///   e StockBar minimalista (4 pílulas clicáveis + pílula do Teto de Nota E→S+);
    /// - Banners contextuais limpos (Tutorial Cheiro 30%, Margem de Watts ≤ 20%, Apagão / Boleto Vencido);
    /// - Escada E→S+ transparente no popover de Insumos (Teto atual + dica exata + toggles Substrato Orgânico & Fertilizante);
    /// - Celular Schedule I (ALQ-OS, Grade 4×2 sem Operários): Mensagens (c/ estrelas ★), Clientes ★5 & Colecionáveis 3D,
    ///   Boletos & Bicos Rápidos (0W anti-softlock), Lojas, Underground (-15% Frasco Genético), Engenhocas (IN/OUT, Gotejador, Carvão),
    ///   Grimório Contínuo e Mapa & Rádio (c/ indicador Mapa 2: Adega de Cogumelos Rep 100/100);
    /// - Grimório Contínuo sem reset forçado (6 Upgrades Globais Mk.1/Mk.2/Mk.3 + NG+ opcional bloqueado até Rep 100);
    /// - Loja de Móveis & Ferragens com Automação Tier 1, requisito de Rep e insumos não-sementes;
    /// - ESTRITAMENTE ZERO faixas laterais (border-left accent stripes) em todos os cards!
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class BasementHudController : MonoBehaviour
    {
        static readonly PrimaryInputKind[] NonSeedHardwareSupplies =
        {
            PrimaryInputKind.SoilBag,
            PrimaryInputKind.OrganicSoilBag,
            PrimaryInputKind.Fertilizer,
            PrimaryInputKind.CharcoalRefill,
            PrimaryInputKind.IncensePack,
            PrimaryInputKind.KitchenBase,
            PrimaryInputKind.EmptyZipPouch,
        };

        static readonly PrimaryInputKind[] ConvenienceLegitSupplies =
        {
            PrimaryInputKind.KitchenBase,
            PrimaryInputKind.EmptyZipPouch,
            PrimaryInputKind.SoilBag,
            PrimaryInputKind.OrganicSoilBag,
            PrimaryInputKind.Fertilizer,
            PrimaryInputKind.CharcoalRefill,
            PrimaryInputKind.IncensePack,
        };

        static readonly string[] NgPlusPerkIds =
        {
            "ng_perk_headstart",
            "ng_perk_master_touch",
            "ng_perk_wired_grid",
        };

        [SerializeField] BasementRoomController roomController;

        UIDocument _uiDoc;
        VisualElement _root;

        // Linha 1: Barra Superior
        Label _moneyLabel;
        Label _reputationBadge;
        Label _clockLabel;
        Button _timeSpeedBtn;
        Label _riskBadgeLabel;
        Button _convenienceToggleBtn;
        Button _hardwareShopToggleBtn;
        Button _undergroundToggleBtn;
        Button _alleyToggleBtn;
        Button _plazaToggleBtn;
        Button _grimoireToggleBtn;
        Button _buildToggleBtn;
        Button _phoneToggleBtn;
        Button _pauseMenuBtn;

        // Linha 2: 5 Barras Minimalistas (Energia, Fome, Diversão, Cheiro, Watts) + Incenso rápido + Dormir + Humor
        VisualElement _energyFill;
        VisualElement _hungerFill;
        VisualElement _funFill;
        VisualElement _smellFill;
        VisualElement _wattsFill;
        VisualElement _wattsBarBg;
        Label _energyPctLabel;
        Label _hungerPctLabel;
        Label _funPctLabel;
        Label _smellPctLabel;
        Label _wattsPctLabel;
        Button _quickIncenseBtn;
        Label _moodStatusLabel;
        Button _sleepNightBtn;
        bool _isWattsPulsing;

        // Linha 3: Barra Minimalista de Estoque (4 pílulas clicáveis + pílula Teto E→S+) + Popover
        readonly Button[] _categoryPillBtns = new Button[4];
        readonly Label[] _categoryPillCountLabels = new Label[4];
        Button _ceilingPillBtn;
        Label _ceilingPillLabel;
        VisualElement _storagePopover;
        Label _storagePopoverTitle;
        VisualElement _storagePopoverBody;
        StorageCategory? _openStorageCategory;

        // Banners Contextuais Limpos (Tutorial Cheiro 30% + Margem Watts / Apagão / Boleto) + Toast
        VisualElement _contextBannersHost;
        VisualElement _smellTutorialBanner;
        VisualElement _powerWarningBanner;
        Label _powerWarningText;
        Button _powerWarningActionBtn;
        Action _powerWarningAction;
        Label _toastBanner;

        // Gaveta da Loja de Conveniência 24h
        VisualElement _convenienceDrawer;
        Label _convenienceFridgeLabel;
        VisualElement _convenienceItemsContainer;

        // Gaveta da Loja de Móveis & Ferragens (3D HardwareShop)
        VisualElement _hardwareShopDrawer;
        VisualElement _hardwareShopItemsContainer;

        // Gaveta do Ponto Underground (3D UndergroundShop — apenas contatos ativos)
        VisualElement _undergroundShopDrawer;
        VisualElement _undergroundShopItemsContainer;

        // Card da Praça Noturna
        VisualElement _plazaInfoBanner;

        // Barra Inferior de Construção (Inventário / Mover / Guardar / Vender 70% + Reforma 10x8)
        VisualElement _buildToolbar;
        Label _buildHintLabel;
        Button _buildToolBuyBtn;
        Button _buildToolMoveBtn;
        Button _buildToolStoreBtn;
        Button _buildToolSellBtn;
        Button _buildGoShopBtn;
        Button _expandBasementBtn;
        ScrollView _buildItemsScroll;
        VisualElement _buildItemsRow;

        // Modal 3D de Mini-Cena
        VisualElement _modalWindow;
        Label _modalTitleLabel;
        Label _modalHintLabel;
        Label _modalLiveGradeLabel;
        Image _modalStageImage;

        // Grimório Contínuo (Upgrades Globais Mk.1/2/3 + NG+ opcional em Rep 100)
        VisualElement _grimoireDrawer;
        Label _grimoireRepLabel;
        VisualElement _grimoireRepFill;
        VisualElement _grimoireUpgradesContainer;
        bool _isGrimoireOpen;
        string _selectedNgPerk1 = "ng_perk_headstart";
        string _selectedNgPerk2 = "ng_perk_master_touch";

        // Celular Schedule I (ALQ-OS — Grade 4×2)
        VisualElement _phoneDrawer;
        Label _phoneStatusTimeLabel;
        Label _phoneStatusCashLabel;
        Label _phoneStatusHeatLabel;
        VisualElement _phoneAppHeaderBar;
        Label _phoneAppHeaderTitle;
        VisualElement _phoneContent;
        bool _isPhoneOpen = true;
        string _activePhoneApp; // null/empty = Home 4x2

        // Overlay de Menu / Pausa (Esc)
        VisualElement _pauseOverlay;
        Button _pauseLoadBtn;
        Slider _masterVolSlider;
        Slider _musicVolSlider;
        Slider _sfxVolSlider;

        public bool IsGrimoireOpen => _isGrimoireOpen;
        public bool IsPhoneOpen => _isPhoneOpen;

        public void SetGrimoireOpen(bool open)
        {
            _isGrimoireOpen = open;
            RefreshAllUi();
        }

        public void SetPhoneOpen(bool open, string appKey = null)
        {
            _isPhoneOpen = open;
            if (appKey != null)
                _activePhoneApp = appKey;
            RefreshAllUi();
        }

        public void OpenPhoneApp(string appKey)
        {
            _isPhoneOpen = true;
            _activePhoneApp = appKey;
            RefreshAllUi();
        }

        void Awake()
        {
            _uiDoc = GetComponent<UIDocument>();
            if (_uiDoc != null && _uiDoc.panelSettings == null)
            {
                PanelSettings fallbackPs = Resources.Load<PanelSettings>("UI/LoFiPanelSettings");
                if (fallbackPs == null)
                {
                    fallbackPs = ScriptableObject.CreateInstance<PanelSettings>();
                    fallbackPs.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                    fallbackPs.referenceResolution = new Vector2Int(1600, 900);
                }
                _uiDoc.panelSettings = fallbackPs;
            }
        }

        void Start()
        {
            if (roomController == null)
                roomController = FindAnyObjectByType<BasementRoomController>();

            Loc.LanguageChanged += OnLanguageChanged;
            BuildUiTree();
            if (roomController != null)
                roomController.StateChanged += RefreshAllUi;

            RefreshAllUi();
        }

        void OnDestroy()
        {
            Loc.LanguageChanged -= OnLanguageChanged;
            if (roomController != null)
                roomController.StateChanged -= RefreshAllUi;
        }

        void OnLanguageChanged()
        {
            BuildUiTree();
            RefreshAllUi();
        }

        void Update()
        {
            if (roomController == null)
                return;

            if (_root == null && _uiDoc != null && _uiDoc.rootVisualElement != null)
            {
                BuildUiTree();
                RefreshAllUi();
            }

            if (_root == null)
                return;

            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.tabKey.wasPressedThisFrame && !roomController.IsPaused)
                {
                    _isPhoneOpen = !_isPhoneOpen;
                    RefreshAllUi();
                }
                if (kb.gKey.wasPressedThisFrame && !roomController.IsPaused)
                {
                    _isGrimoireOpen = !_isGrimoireOpen;
                    RefreshAllUi();
                }

                bool modalClosed = roomController.ModalStage == null || !roomController.ModalStage.IsOpen;
                if (!roomController.IsPaused && modalClosed)
                {
                    if (kb.mKey.wasPressedThisFrame)
                        roomController.SetHardwareShopScreen(!roomController.IsInHardwareShopScreen);
                    if (kb.uKey.wasPressedThisFrame)
                        roomController.SetUndergroundShopScreen(!roomController.IsInUndergroundShopScreen);
                }
            }

            UpdateWattsPulseVisual();
            UpdatePointerBlockingAndModalInput();
            RefreshModalLiveHeader();
        }

        void UpdateWattsPulseVisual()
        {
            if (_wattsFill == null || _wattsBarBg == null)
                return;

            if (!_isWattsPulsing)
            {
                _wattsFill.style.opacity = 1f;
                return;
            }

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.2f);
            _wattsFill.style.backgroundColor = Color.Lerp(
                new Color(0.92f, 0.72f, 0.16f),
                new Color(1.00f, 0.90f, 0.34f),
                pulse);
            SetBorder(_wattsBarBg, 1f, new Color(0.98f, 0.82f, 0.24f, 0.35f + 0.55f * pulse));
        }

        void UpdatePointerBlockingAndModalInput()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
                return;

            Vector2 screenPos = mouse.position.ReadValue();
            Vector2 panelPos = new Vector2(screenPos.x, Screen.height - screenPos.y);
            if (_root.panel != null)
                panelPos = RuntimePanelUtils.ScreenToPanel(_root.panel, new Vector2(screenPos.x, Screen.height - screenPos.y));

            bool overUi = roomController.IsPaused
                          || IsPointInVisibleElement(_phoneDrawer, panelPos)
                          || IsPointInVisibleElement(_grimoireDrawer, panelPos)
                          || IsPointInVisibleElement(_convenienceDrawer, panelPos)
                          || IsPointInVisibleElement(_hardwareShopDrawer, panelPos)
                          || IsPointInVisibleElement(_undergroundShopDrawer, panelPos)
                          || IsPointInVisibleElement(_storagePopover, panelPos)
                          || IsPointInVisibleElement(_smellTutorialBanner, panelPos)
                          || IsPointInVisibleElement(_powerWarningBanner, panelPos)
                          || IsPointInVisibleElement(_plazaInfoBanner, panelPos)
                          || IsPointInVisibleElement(_buildToolbar, panelPos)
                          || IsPointInVisibleElement(_modalWindow, panelPos)
                          || panelPos.y <= 126f;
            roomController.IsMouseOverHudUi = overUi;

            MiniSceneModalStage stage = roomController.ModalStage;
            if (stage != null && stage.IsOpen && _modalStageImage != null && !roomController.IsPaused)
            {
                Rect r = _modalStageImage.worldBound;
                bool insideImg = r.width > 1f && r.height > 1f && r.Contains(panelPos);
                float u = r.width > 1f ? (panelPos.x - r.xMin) / r.width : 0.5f;
                float v = r.height > 1f ? 1f - ((panelPos.y - r.yMin) / r.height) : 0.5f;
                stage.TickPointerInput(new Vector2(u, v), insideImg, Time.deltaTime);
            }
        }

        static bool IsPointInVisibleElement(VisualElement el, Vector2 panelPos) =>
            el != null && el.resolvedStyle.display != DisplayStyle.None && el.worldBound.Contains(panelPos);

        void BuildUiTree()
        {
            if (_uiDoc == null || _uiDoc.rootVisualElement == null)
                return;

            _root = _uiDoc.rootVisualElement;
            _root.Clear();
            _root.pickingMode = PickingMode.Ignore;
            _root.style.flexGrow = 1f;

            // =====================================================================
            // 1. LINHA 1 — BARRA SUPERIOR (CAIXA + REP X/100 + RELÓGIO 1×/2× + STATUS + NAVEGAÇÃO)
            // =====================================================================
            var topBar = new VisualElement();
            topBar.style.flexDirection = FlexDirection.Row;
            topBar.style.alignItems = Align.Center;
            topBar.style.justifyContent = Justify.SpaceBetween;
            topBar.style.height = 46;
            topBar.style.paddingLeft = 10;
            topBar.style.paddingRight = 10;
            topBar.style.backgroundColor = new Color(0.09f, 0.09f, 0.12f, 0.96f);
            topBar.style.borderBottomWidth = 1;
            topBar.style.borderBottomColor = new Color(0.82f, 0.54f, 0.26f, 0.55f);

            var leftCluster = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexShrink = 1 } };
            _moneyLabel = CreateStyledLabel(14, new Color(0.98f, 0.82f, 0.42f), bold: true);
            _moneyLabel.style.marginRight = 8;

            _reputationBadge = CreatePillBadge("", new Color(0.20f, 0.18f, 0.30f), new Color(0.88f, 0.80f, 1.0f));
            _reputationBadge.style.fontSize = 11;
            _reputationBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
            _reputationBadge.style.marginRight = 8;
            SetBorder(_reputationBadge, 1f, new Color(0.62f, 0.48f, 0.86f, 0.45f));

            _clockLabel = CreatePillBadge("", new Color(0.16f, 0.18f, 0.25f), new Color(0.84f, 0.90f, 0.98f));
            _clockLabel.style.fontSize = 11;
            _clockLabel.style.marginRight = 5;

            _timeSpeedBtn = CreateCompactTopButton(Loc.Get("hud.speed.1x"), ToggleTimeSpeed);
            _timeSpeedBtn.style.marginRight = 8;
            _timeSpeedBtn.style.minWidth = 30;
            _timeSpeedBtn.style.unityFontStyleAndWeight = FontStyle.Bold;

            _riskBadgeLabel = CreateStyledLabel(11, new Color(0.45f, 0.90f, 0.62f), bold: true);
            _riskBadgeLabel.style.maxWidth = 200;
            _riskBadgeLabel.style.overflow = Overflow.Hidden;

            leftCluster.Add(_moneyLabel);
            leftCluster.Add(_reputationBadge);
            leftCluster.Add(_clockLabel);
            leftCluster.Add(_timeSpeedBtn);
            leftCluster.Add(_riskBadgeLabel);

            var rightButtons = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexShrink = 0 } };
            Button rotQ = CreateCompactTopButton("Q", () => roomController?.RotateCameraQuarterTurn(-1));
            Button rotE = CreateCompactTopButton("E", () => roomController?.RotateCameraQuarterTurn(1));
            _convenienceToggleBtn = CreateCompactTopButton(Loc.Get("ui.convenience_go"), () => roomController?.SetConvenienceScreen(!roomController.IsInConvenienceScreen));
            _hardwareShopToggleBtn = CreateCompactTopButton(Loc.Get("nav.hardware_btn"), () => roomController?.SetHardwareShopScreen(!roomController.IsInHardwareShopScreen));
            _undergroundToggleBtn = CreateCompactTopButton(Loc.Get("nav.underground_btn"), () => roomController?.SetUndergroundShopScreen(!roomController.IsInUndergroundShopScreen));
            _alleyToggleBtn = CreateCompactTopButton(Loc.Get("ui.alley_go"), () => roomController?.SetAlleyScreen(!roomController.IsInAlleyScreen));
            _plazaToggleBtn = CreateCompactTopButton(Loc.Get("nav.plaza_btn"), () => roomController?.SetPlazaScreen(!roomController.IsInPlazaScreen));
            _grimoireToggleBtn = CreateCompactTopButton(Loc.Get("ui.grimoire_btn"), () =>
            {
                _isGrimoireOpen = !_isGrimoireOpen;
                RefreshAllUi();
            });
            _buildToggleBtn = CreateCompactTopButton(Loc.Get("ui.build_mode"), () => roomController?.SetBuildMode(!roomController.IsBuildMode));
            _phoneToggleBtn = CreateCompactTopButton(Loc.Get("ui.phone"), () =>
            {
                _isPhoneOpen = !_isPhoneOpen;
                RefreshAllUi();
            });
            _pauseMenuBtn = CreateCompactTopButton(Loc.Get("menu.btn"), () => roomController?.SetPaused(!roomController.IsPaused));

            rightButtons.Add(rotQ);
            rightButtons.Add(rotE);
            rightButtons.Add(_convenienceToggleBtn);
            rightButtons.Add(_hardwareShopToggleBtn);
            rightButtons.Add(_undergroundToggleBtn);
            rightButtons.Add(_alleyToggleBtn);
            rightButtons.Add(_plazaToggleBtn);
            rightButtons.Add(_grimoireToggleBtn);
            rightButtons.Add(_buildToggleBtn);
            rightButtons.Add(_phoneToggleBtn);
            rightButtons.Add(_pauseMenuBtn);

            topBar.Add(leftCluster);
            topBar.Add(rightButtons);
            _root.Add(topBar);

            // =====================================================================
            // 2. LINHA 2 — 5 BARRAS MINIMALISTAS (ENERGIA, FOME, DIVERSÃO, CHEIRO, WATTS)
            // =====================================================================
            var needsBar = new VisualElement();
            needsBar.style.flexDirection = FlexDirection.Row;
            needsBar.style.alignItems = Align.Center;
            needsBar.style.justifyContent = Justify.SpaceBetween;
            needsBar.style.height = 40;
            needsBar.style.paddingLeft = 10;
            needsBar.style.paddingRight = 10;
            needsBar.style.backgroundColor = new Color(0.08f, 0.09f, 0.12f, 0.93f);
            needsBar.style.borderBottomWidth = 1;
            needsBar.style.borderBottomColor = new Color(1f, 1f, 1f, 0.06f);

            var metersRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexShrink = 1 } };
            metersRow.Add(CreateNeedMeterWidget(Loc.Get("needs.energy"), new Color(0.95f, 0.76f, 0.28f), 54f, 30f, out _energyFill, out _energyPctLabel, out _));
            metersRow.Add(CreateNeedMeterWidget(Loc.Get("needs.hunger"), new Color(0.36f, 0.86f, 0.54f), 54f, 30f, out _hungerFill, out _hungerPctLabel, out _));
            metersRow.Add(CreateNeedMeterWidget(Loc.Get("needs.fun"), new Color(0.42f, 0.78f, 0.98f), 54f, 30f, out _funFill, out _funPctLabel, out _));
            metersRow.Add(CreateNeedMeterWidget(Loc.Get("needs.smell"), new Color(0.36f, 0.86f, 0.54f), 56f, 64f, out _smellFill, out _smellPctLabel, out _));

            _quickIncenseBtn = CreateCompactTopButton("", () => roomController?.TryUseIncense());
            _quickIncenseBtn.style.backgroundColor = new Color(0.28f, 0.20f, 0.36f);
            SetBorder(_quickIncenseBtn, 1f, new Color(0.76f, 0.58f, 0.96f, 0.55f));
            _quickIncenseBtn.style.marginRight = 10;
            _quickIncenseBtn.style.display = DisplayStyle.None;
            metersRow.Add(_quickIncenseBtn);

            metersRow.Add(CreateNeedMeterWidget(Loc.Get("needs.watts"), new Color(0.38f, 0.86f, 0.56f), 60f, 66f, out _wattsFill, out _wattsPctLabel, out _wattsBarBg));

            var needsRight = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexShrink = 0 } };
            _sleepNightBtn = CreateCompactTopButton(Loc.Get("bed.sleep_night_btn"), () => roomController?.TrySleepUntilNextNight());
            _sleepNightBtn.style.backgroundColor = new Color(0.24f, 0.20f, 0.36f);
            _sleepNightBtn.style.marginRight = 8;

            _moodStatusLabel = CreateStyledLabel(11, new Color(0.62f, 0.92f, 0.74f), bold: true);
            needsRight.Add(_sleepNightBtn);
            needsRight.Add(_moodStatusLabel);

            needsBar.Add(metersRow);
            needsBar.Add(needsRight);
            _root.Add(needsBar);

            // =====================================================================
            // 3. LINHA 3 — BARRA MINIMALISTA DE ESTOQUE (4 PÍLULAS + PÍLULA TETO E→S+)
            // =====================================================================
            var stockBar = new VisualElement();
            stockBar.style.flexDirection = FlexDirection.Row;
            stockBar.style.alignItems = Align.Center;
            stockBar.style.justifyContent = Justify.SpaceBetween;
            stockBar.style.height = 36;
            stockBar.style.paddingLeft = 10;
            stockBar.style.paddingRight = 10;
            stockBar.style.backgroundColor = new Color(0.08f, 0.09f, 0.12f, 0.90f);
            stockBar.style.borderBottomWidth = 1;
            stockBar.style.borderBottomColor = new Color(0.82f, 0.54f, 0.26f, 0.40f);

            var pillsRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            pillsRow.Add(CreateStorageCategoryPill(StorageCategory.PrimaryInputs, new Color(0.92f, 0.68f, 0.28f)));
            pillsRow.Add(CreateStorageCategoryPill(StorageCategory.IntermediateStock, new Color(0.42f, 0.86f, 0.48f)));
            pillsRow.Add(CreateStorageCategoryPill(StorageCategory.ReadyToSell, new Color(0.32f, 0.84f, 0.96f)));
            pillsRow.Add(CreateStorageCategoryPill(StorageCategory.General, new Color(0.84f, 0.56f, 0.96f)));

            _ceilingPillBtn = new Button(() =>
            {
                _openStorageCategory = _openStorageCategory == StorageCategory.PrimaryInputs
                    ? (StorageCategory?)null
                    : StorageCategory.PrimaryInputs;
                RefreshAllUi();
            });
            _ceilingPillBtn.style.flexDirection = FlexDirection.Row;
            _ceilingPillBtn.style.alignItems = Align.Center;
            _ceilingPillBtn.style.backgroundColor = new Color(0.15f, 0.14f, 0.22f, 0.96f);
            _ceilingPillBtn.style.paddingLeft = 10;
            _ceilingPillBtn.style.paddingRight = 10;
            _ceilingPillBtn.style.paddingTop = 3;
            _ceilingPillBtn.style.paddingBottom = 3;
            SetBorder(_ceilingPillBtn, 1f, new Color(0.76f, 0.62f, 0.96f, 0.50f));
            SetRadius(_ceilingPillBtn, 6f);
            _ceilingPillLabel = CreateStyledLabel(11, new Color(0.96f, 0.88f, 0.60f), bold: true);
            _ceilingPillBtn.Add(_ceilingPillLabel);

            stockBar.Add(pillsRow);
            stockBar.Add(_ceilingPillBtn);
            _root.Add(stockBar);

            // =====================================================================
            // BANNERS CONTEXTUAIS LIMPOS (TUTORIAL CHEIRO 30% + MARGEM WATTS / APAGÃO / BOLETO)
            // =====================================================================
            _contextBannersHost = new VisualElement();
            _contextBannersHost.pickingMode = PickingMode.Ignore;
            _contextBannersHost.style.position = Position.Absolute;
            _contextBannersHost.style.top = 128;
            _contextBannersHost.style.left = 14;
            _contextBannersHost.style.right = 410;
            _contextBannersHost.style.flexDirection = FlexDirection.Column;
            _contextBannersHost.style.alignItems = Align.FlexStart;

            // Banner Tutorial Cheiro 30%
            _smellTutorialBanner = new VisualElement();
            _smellTutorialBanner.style.flexDirection = FlexDirection.Row;
            _smellTutorialBanner.style.alignItems = Align.Center;
            _smellTutorialBanner.style.justifyContent = Justify.SpaceBetween;
            _smellTutorialBanner.style.maxWidth = 760;
            _smellTutorialBanner.style.backgroundColor = new Color(0.14f, 0.13f, 0.10f, 0.96f);
            _smellTutorialBanner.style.paddingLeft = 12;
            _smellTutorialBanner.style.paddingRight = 10;
            _smellTutorialBanner.style.paddingTop = 6;
            _smellTutorialBanner.style.paddingBottom = 6;
            _smellTutorialBanner.style.marginBottom = 6;
            SetBorder(_smellTutorialBanner, 1f, new Color(0.95f, 0.74f, 0.28f, 0.65f));
            SetRadius(_smellTutorialBanner, 7f);
            _smellTutorialBanner.style.display = DisplayStyle.None;

            Label smellTutLbl = CreateStyledLabel(11, new Color(0.98f, 0.92f, 0.74f), text: Loc.Get("hud.banner.smell_tutorial"));
            smellTutLbl.style.whiteSpace = WhiteSpace.Normal;
            smellTutLbl.style.flexShrink = 1;
            smellTutLbl.style.marginRight = 10;
            Button dismissSmellBtn = CreateCompactTopButton(Loc.Get("hud.banner.dismiss"), () => roomController?.DismissSmellTutorial());
            dismissSmellBtn.style.backgroundColor = new Color(0.32f, 0.26f, 0.14f);
            dismissSmellBtn.style.flexShrink = 0;
            _smellTutorialBanner.Add(smellTutLbl);
            _smellTutorialBanner.Add(dismissSmellBtn);
            _contextBannersHost.Add(_smellTutorialBanner);

            // Banner de Aviso Elétrico / Apagão / Boleto
            _powerWarningBanner = new VisualElement();
            _powerWarningBanner.style.flexDirection = FlexDirection.Row;
            _powerWarningBanner.style.alignItems = Align.Center;
            _powerWarningBanner.style.justifyContent = Justify.SpaceBetween;
            _powerWarningBanner.style.maxWidth = 760;
            _powerWarningBanner.style.backgroundColor = new Color(0.18f, 0.11f, 0.11f, 0.96f);
            _powerWarningBanner.style.paddingLeft = 12;
            _powerWarningBanner.style.paddingRight = 10;
            _powerWarningBanner.style.paddingTop = 6;
            _powerWarningBanner.style.paddingBottom = 6;
            _powerWarningBanner.style.marginBottom = 6;
            SetBorder(_powerWarningBanner, 1f, new Color(0.96f, 0.42f, 0.34f, 0.70f));
            SetRadius(_powerWarningBanner, 7f);
            _powerWarningBanner.style.display = DisplayStyle.None;

            _powerWarningText = CreateStyledLabel(11, new Color(0.98f, 0.88f, 0.82f), bold: true);
            _powerWarningText.style.whiteSpace = WhiteSpace.Normal;
            _powerWarningText.style.flexShrink = 1;
            _powerWarningText.style.marginRight = 10;
            _powerWarningActionBtn = CreateCompactTopButton("", () => _powerWarningAction?.Invoke());
            _powerWarningActionBtn.style.flexShrink = 0;
            _powerWarningBanner.Add(_powerWarningText);
            _powerWarningBanner.Add(_powerWarningActionBtn);
            _contextBannersHost.Add(_powerWarningBanner);

            // Toast Banner flutuante centralizado
            _toastBanner = CreateStyledLabel(12, new Color(1f, 0.86f, 0.42f), bold: true);
            _toastBanner.style.position = Position.Absolute;
            _toastBanner.style.top = 132;
            _toastBanner.style.alignSelf = Align.Center;
            _toastBanner.style.backgroundColor = new Color(0.18f, 0.14f, 0.10f, 0.96f);
            _toastBanner.style.paddingLeft = 14;
            _toastBanner.style.paddingRight = 14;
            _toastBanner.style.paddingTop = 5;
            _toastBanner.style.paddingBottom = 5;
            SetBorder(_toastBanner, 1f, new Color(0.92f, 0.68f, 0.30f, 0.70f));
            SetRadius(_toastBanner, 6f);
            _toastBanner.style.display = DisplayStyle.None;
            _root.Add(_toastBanner);

            // =====================================================================
            // 4. POPOVER DETALHADO DE CATEGORIA DE ESTANTE
            // =====================================================================
            _storagePopover = new VisualElement();
            _storagePopover.style.position = Position.Absolute;
            _storagePopover.style.top = 132;
            _storagePopover.style.left = 14;
            _storagePopover.style.width = 430;
            _storagePopover.style.maxHeight = 510;
            _storagePopover.style.backgroundColor = new Color(0.10f, 0.11f, 0.15f, 0.98f);
            SetBorder(_storagePopover, 1f, new Color(0.76f, 0.62f, 0.36f, 0.55f));
            SetRadius(_storagePopover, 8f);
            _storagePopover.style.paddingLeft = 12;
            _storagePopover.style.paddingRight = 12;
            _storagePopover.style.paddingTop = 10;
            _storagePopover.style.paddingBottom = 10;
            _storagePopover.style.display = DisplayStyle.None;

            var popHeader = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 6 } };
            _storagePopoverTitle = CreateStyledLabel(14, new Color(0.98f, 0.86f, 0.54f), bold: true);
            Button closePopBtn = CreateActionButton("×", () =>
            {
                _openStorageCategory = null;
                RefreshAllUi();
            });
            popHeader.Add(_storagePopoverTitle);
            popHeader.Add(closePopBtn);
            _storagePopover.Add(popHeader);

            var popScroll = new ScrollView { style = { flexGrow = 1f, maxHeight = 445 } };
            _storagePopoverBody = popScroll.contentContainer;
            _storagePopover.Add(popScroll);

            // =====================================================================
            // 5. ÁREA CENTRAL (PRAÇA + CONVENIÊNCIA + MÓVEIS + UNDERGROUND + GRIMÓRIO + MODAL + CELULAR)
            // =====================================================================
            var middleArea = new VisualElement();
            middleArea.pickingMode = PickingMode.Ignore;
            middleArea.style.flexGrow = 1f;
            middleArea.style.flexDirection = FlexDirection.Row;
            middleArea.style.justifyContent = Justify.FlexEnd;
            middleArea.style.alignItems = Align.Center;
            middleArea.style.paddingRight = 16;
            middleArea.style.paddingTop = 8;
            middleArea.style.paddingBottom = 8;

            // Banner discreto da Praça Noturna quando visitada
            _plazaInfoBanner = new VisualElement();
            _plazaInfoBanner.style.position = Position.Absolute;
            _plazaInfoBanner.style.top = 12;
            _plazaInfoBanner.style.left = 16;
            _plazaInfoBanner.style.width = 360;
            _plazaInfoBanner.style.backgroundColor = new Color(0.11f, 0.12f, 0.18f, 0.95f);
            SetBorder(_plazaInfoBanner, 1f, new Color(0.96f, 0.62f, 0.28f, 0.55f));
            SetRadius(_plazaInfoBanner, 8f);
            _plazaInfoBanner.style.paddingLeft = 12;
            _plazaInfoBanner.style.paddingRight = 12;
            _plazaInfoBanner.style.paddingTop = 8;
            _plazaInfoBanner.style.paddingBottom = 8;
            _plazaInfoBanner.style.display = DisplayStyle.None;
            _plazaInfoBanner.Add(CreateStyledLabel(14, new Color(1.0f, 0.78f, 0.42f), bold: true, text: Loc.Get("plaza.screen.title")));
            Label plazaDesc = CreateStyledLabel(11, new Color(0.82f, 0.86f, 0.92f), text: Loc.Get("plaza.screen.desc"));
            plazaDesc.style.whiteSpace = WhiteSpace.Normal;
            plazaDesc.style.marginTop = 3;
            _plazaInfoBanner.Add(plazaDesc);
            middleArea.Add(_plazaInfoBanner);

            // Gaveta do Grimório Contínuo (SEM reset forçado!)
            _grimoireDrawer = new VisualElement();
            _grimoireDrawer.style.width = 396;
            _grimoireDrawer.style.height = 496;
            _grimoireDrawer.style.backgroundColor = new Color(0.11f, 0.10f, 0.16f, 0.98f);
            SetBorder(_grimoireDrawer, 1f, new Color(0.62f, 0.46f, 0.84f, 0.55f));
            SetRadius(_grimoireDrawer, 10f);
            _grimoireDrawer.style.paddingLeft = 12;
            _grimoireDrawer.style.paddingRight = 12;
            _grimoireDrawer.style.paddingTop = 10;
            _grimoireDrawer.style.paddingBottom = 10;
            _grimoireDrawer.style.marginRight = 12;
            _grimoireDrawer.style.display = DisplayStyle.None;

            var grimHeader = CreateCardHeaderRow();
            grimHeader.Add(CreateStyledLabel(16, new Color(0.92f, 0.78f, 1.0f), bold: true, text: Loc.Get("grimoire.continuous.title")));
            grimHeader.Add(CreateCompactTopButton("×", () =>
            {
                _isGrimoireOpen = false;
                RefreshAllUi();
            }));
            _grimoireDrawer.Add(grimHeader);

            _grimoireRepLabel = CreateStyledLabel(11, new Color(0.95f, 0.86f, 0.54f), bold: true);
            _grimoireRepLabel.style.marginTop = 4;
            _grimoireDrawer.Add(_grimoireRepLabel);

            var repBarBg = new VisualElement();
            repBarBg.style.height = 8;
            repBarBg.style.marginTop = 4;
            repBarBg.style.marginBottom = 6;
            repBarBg.style.backgroundColor = new Color(0.16f, 0.15f, 0.24f);
            SetBorder(repBarBg, 1f, new Color(1f, 1f, 1f, 0.10f));
            SetRadius(repBarBg, 4f);
            _grimoireRepFill = new VisualElement();
            _grimoireRepFill.style.height = Length.Percent(100f);
            _grimoireRepFill.style.width = Length.Percent(0f);
            _grimoireRepFill.style.backgroundColor = new Color(0.76f, 0.56f, 0.96f);
            SetRadius(_grimoireRepFill, 3f);
            repBarBg.Add(_grimoireRepFill);
            _grimoireDrawer.Add(repBarBg);

            Label grimSub = CreateStyledLabel(10, new Color(0.76f, 0.80f, 0.88f), text: Loc.Get("grimoire.continuous.subtitle"));
            grimSub.style.whiteSpace = WhiteSpace.Normal;
            grimSub.style.marginBottom = 8;
            _grimoireDrawer.Add(grimSub);

            var grimScroll = new ScrollView { style = { flexGrow = 1f } };
            _grimoireUpgradesContainer = grimScroll.contentContainer;
            _grimoireDrawer.Add(grimScroll);

            // Modal 3D das Mini-Cenas Especiais
            _modalWindow = new VisualElement();
            _modalWindow.style.width = 510;
            _modalWindow.style.backgroundColor = new Color(0.11f, 0.11f, 0.15f, 0.98f);
            SetBorder(_modalWindow, 1f, new Color(0.86f, 0.62f, 0.34f, 0.55f));
            SetRadius(_modalWindow, 8f);
            _modalWindow.style.paddingLeft = 12;
            _modalWindow.style.paddingRight = 12;
            _modalWindow.style.paddingTop = 10;
            _modalWindow.style.paddingBottom = 12;
            _modalWindow.style.marginRight = 12;
            _modalWindow.style.display = DisplayStyle.None;

            var modalHeader = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center } };
            _modalTitleLabel = CreateStyledLabel(16, new Color(1f, 0.85f, 0.52f), bold: true);
            Button closeModalBtn = CreateActionButton(Loc.Get("modal.close_esc"), () =>
            {
                roomController?.ModalStage?.CloseModal();
                RefreshAllUi();
            });
            modalHeader.Add(_modalTitleLabel);
            modalHeader.Add(closeModalBtn);

            _modalHintLabel = CreateStyledLabel(13, new Color(0.82f, 0.88f, 0.95f));
            _modalHintLabel.style.marginTop = 4;
            _modalHintLabel.style.marginBottom = 6;
            _modalHintLabel.style.whiteSpace = WhiteSpace.Normal;

            _modalStageImage = new Image
            {
                scaleMode = ScaleMode.StretchToFill,
                style =
                {
                    width = 484,
                    height = 322,
                    backgroundColor = new Color(0.07f, 0.07f, 0.09f),
                },
            };

            _modalLiveGradeLabel = CreateStyledLabel(14, new Color(0.45f, 0.95f, 0.65f), bold: true);
            _modalLiveGradeLabel.style.marginTop = 6;

            _modalWindow.Add(modalHeader);
            _modalWindow.Add(_modalHintLabel);
            _modalWindow.Add(_modalStageImage);
            _modalWindow.Add(_modalLiveGradeLabel);

            // =====================================================================
            // CELULAR SCHEDULE I (ALQ-OS) — MOLDURA ARREDONDADA + STATUS + GRADE 4×2
            // =====================================================================
            BuildPhoneShell();

            // =====================================================================
            // GAVETA DA LOJA DE CONVENIÊNCIA 24h
            // =====================================================================
            _convenienceDrawer = new VisualElement();
            _convenienceDrawer.style.width = 370;
            _convenienceDrawer.style.height = 486;
            _convenienceDrawer.style.backgroundColor = new Color(0.10f, 0.13f, 0.14f, 0.98f);
            SetBorder(_convenienceDrawer, 1f, new Color(0.32f, 0.84f, 0.58f, 0.50f));
            SetRadius(_convenienceDrawer, 10f);
            _convenienceDrawer.style.paddingLeft = 12;
            _convenienceDrawer.style.paddingRight = 12;
            _convenienceDrawer.style.paddingTop = 10;
            _convenienceDrawer.style.paddingBottom = 10;
            _convenienceDrawer.style.marginRight = 12;
            _convenienceDrawer.style.display = DisplayStyle.None;

            _convenienceDrawer.Add(CreateStyledLabel(16, new Color(0.55f, 0.96f, 0.72f), bold: true, text: Loc.Get("convenience.title")));
            Label convSub = CreateStyledLabel(11, new Color(0.76f, 0.84f, 0.82f), text: Loc.Get("convenience.subtitle"));
            convSub.style.whiteSpace = WhiteSpace.Normal;
            convSub.style.marginTop = 2;
            _convenienceDrawer.Add(convSub);

            _convenienceFridgeLabel = CreateStyledLabel(12, new Color(0.95f, 0.85f, 0.52f), bold: true);
            _convenienceFridgeLabel.style.marginTop = 6;
            _convenienceFridgeLabel.style.marginBottom = 8;
            _convenienceDrawer.Add(_convenienceFridgeLabel);

            var convScroll = new ScrollView { style = { flexGrow = 1f } };
            _convenienceItemsContainer = convScroll.contentContainer;
            _convenienceDrawer.Add(convScroll);

            // =====================================================================
            // GAVETA DA LOJA DE MÓVEIS & FERRAGENS (THE SIMS BUILD INVENTORY + AUTOMAÇÃO + INSUMOS)
            // =====================================================================
            _hardwareShopDrawer = new VisualElement();
            _hardwareShopDrawer.style.width = 405;
            _hardwareShopDrawer.style.height = 486;
            _hardwareShopDrawer.style.backgroundColor = new Color(0.12f, 0.11f, 0.14f, 0.98f);
            SetBorder(_hardwareShopDrawer, 1f, new Color(0.94f, 0.72f, 0.34f, 0.55f));
            SetRadius(_hardwareShopDrawer, 10f);
            _hardwareShopDrawer.style.paddingLeft = 12;
            _hardwareShopDrawer.style.paddingRight = 12;
            _hardwareShopDrawer.style.paddingTop = 10;
            _hardwareShopDrawer.style.paddingBottom = 10;
            _hardwareShopDrawer.style.marginRight = 12;
            _hardwareShopDrawer.style.display = DisplayStyle.None;

            var hwHeader = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center } };
            hwHeader.Add(CreateStyledLabel(16, new Color(0.98f, 0.84f, 0.48f), bold: true, text: Loc.Get("shop.hardware.title")));
            hwHeader.Add(CreateCompactTopButton(Loc.Get("nav.hardware_back_basement"), () => roomController?.SetHardwareShopScreen(false)));
            _hardwareShopDrawer.Add(hwHeader);

            Label hwSub = CreateStyledLabel(11, new Color(0.80f, 0.82f, 0.88f), text: Loc.Get("shop.hardware.subtitle"));
            hwSub.style.whiteSpace = WhiteSpace.Normal;
            hwSub.style.marginTop = 3;
            hwSub.style.marginBottom = 8;
            _hardwareShopDrawer.Add(hwSub);

            var hwScroll = new ScrollView { style = { flexGrow = 1f } };
            _hardwareShopItemsContainer = hwScroll.contentContainer;
            _hardwareShopDrawer.Add(hwScroll);

            // =====================================================================
            // GAVETA DO PONTO UNDERGROUND (SEMENTES & CEPAS — CONTATOS ATIVOS)
            // =====================================================================
            _undergroundShopDrawer = new VisualElement();
            _undergroundShopDrawer.style.width = 390;
            _undergroundShopDrawer.style.height = 486;
            _undergroundShopDrawer.style.backgroundColor = new Color(0.08f, 0.11f, 0.12f, 0.98f);
            SetBorder(_undergroundShopDrawer, 1f, new Color(0.32f, 0.92f, 0.62f, 0.55f));
            SetRadius(_undergroundShopDrawer, 10f);
            _undergroundShopDrawer.style.paddingLeft = 12;
            _undergroundShopDrawer.style.paddingRight = 12;
            _undergroundShopDrawer.style.paddingTop = 10;
            _undergroundShopDrawer.style.paddingBottom = 10;
            _undergroundShopDrawer.style.marginRight = 12;
            _undergroundShopDrawer.style.display = DisplayStyle.None;

            var ugHeader = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center } };
            ugHeader.Add(CreateStyledLabel(16, new Color(0.46f, 0.96f, 0.68f), bold: true, text: Loc.Get("shop.underground.title")));
            ugHeader.Add(CreateCompactTopButton(Loc.Get("nav.underground_back_basement"), () => roomController?.SetUndergroundShopScreen(false)));
            _undergroundShopDrawer.Add(ugHeader);

            Label ugSub = CreateStyledLabel(11, new Color(0.76f, 0.86f, 0.82f), text: Loc.Get("shop.underground.subtitle"));
            ugSub.style.whiteSpace = WhiteSpace.Normal;
            ugSub.style.marginTop = 3;
            ugSub.style.marginBottom = 8;
            _undergroundShopDrawer.Add(ugSub);

            var ugScroll = new ScrollView { style = { flexGrow = 1f } };
            _undergroundShopItemsContainer = ugScroll.contentContainer;
            _undergroundShopDrawer.Add(ugScroll);

            middleArea.Add(_convenienceDrawer);
            middleArea.Add(_hardwareShopDrawer);
            middleArea.Add(_undergroundShopDrawer);
            middleArea.Add(_grimoireDrawer);
            middleArea.Add(_modalWindow);
            middleArea.Add(_phoneDrawer);
            _root.Add(middleArea);

            // =====================================================================
            // 6. BARRA INFERIOR DO MODO CONSTRUÇÃO (INVENTÁRIO / MOVER / GUARDAR / VENDER)
            // =====================================================================
            _buildToolbar = new VisualElement();
            _buildToolbar.style.backgroundColor = new Color(0.09f, 0.10f, 0.13f, 0.96f);
            _buildToolbar.style.paddingLeft = 14;
            _buildToolbar.style.paddingRight = 14;
            _buildToolbar.style.paddingTop = 6;
            _buildToolbar.style.paddingBottom = 8;
            _buildToolbar.style.borderTopWidth = 2;
            _buildToolbar.style.borderTopColor = new Color(0.32f, 0.85f, 0.55f);
            _buildToolbar.style.display = DisplayStyle.None;

            var buildToolsRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexWrap = Wrap.Wrap } };
            _buildToolBuyBtn = CreateActionButton(Loc.Get("build.mode.buy"), () => roomController?.SetBuildToolMode(BuildToolMode.Buy));
            _buildToolMoveBtn = CreateActionButton(Loc.Get("build.mode.move"), () => roomController?.SetBuildToolMode(BuildToolMode.Move));
            _buildToolStoreBtn = CreateActionButton(Loc.Get("build.mode.store"), () => roomController?.SetBuildToolMode(BuildToolMode.Store));
            _buildToolSellBtn = CreateActionButton(Loc.Get("build.mode.sell"), () => roomController?.SetBuildToolMode(BuildToolMode.Sell));
            _buildGoShopBtn = CreateActionButton(Loc.Get("build.go_shop_btn"), () => roomController?.SetHardwareShopScreen(true));
            _buildGoShopBtn.style.backgroundColor = new Color(0.32f, 0.25f, 0.16f);

            _expandBasementBtn = CreateActionButton(
                Loc.Format("expansion.btn_buy", EdiblesAndStrainsRules.BasementExpansionCostDollars),
                () => roomController?.TryPurchaseBasementExpansion());
            _expandBasementBtn.style.backgroundColor = new Color(0.42f, 0.28f, 0.16f);

            _buildHintLabel = CreateStyledLabel(11, new Color(0.75f, 0.92f, 0.80f), text: Loc.Get("hud.build_hint_ports"));
            _buildHintLabel.style.marginLeft = 8;

            buildToolsRow.Add(_buildToolBuyBtn);
            buildToolsRow.Add(_buildToolMoveBtn);
            buildToolsRow.Add(_buildToolStoreBtn);
            buildToolsRow.Add(_buildToolSellBtn);
            buildToolsRow.Add(_buildGoShopBtn);
            buildToolsRow.Add(_expandBasementBtn);
            buildToolsRow.Add(_buildHintLabel);
            _buildToolbar.Add(buildToolsRow);

            _buildItemsScroll = new ScrollView(ScrollViewMode.Horizontal);
            _buildItemsScroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            _buildItemsScroll.style.height = 88;
            _buildItemsScroll.style.marginTop = 5;
            _buildItemsRow = _buildItemsScroll.contentContainer;
            _buildItemsRow.style.flexDirection = FlexDirection.Row;
            _buildItemsRow.style.alignItems = Align.Center;
            _buildToolbar.Add(_buildItemsScroll);
            _root.Add(_buildToolbar);

            // Banners contextuais e Popover por cima da área central
            _root.Add(_contextBannersHost);
            _root.Add(_storagePopover);

            // =====================================================================
            // 7. OVERLAY DE PAUSA & OPÇÕES (ESC)
            // =====================================================================
            BuildPauseOverlay();
            _root.Add(_pauseOverlay);
        }

        void ToggleTimeSpeed()
        {
            if (roomController == null)
                return;
            float next = roomController.TimeSpeedMultiplier >= 1.5f ? 1f : 2f;
            roomController.SetTimeSpeedMultiplier(next);
            RefreshAllUi();
        }

        void BuildPhoneShell()
        {
            _phoneDrawer = new VisualElement();
            _phoneDrawer.style.width = 384;
            _phoneDrawer.style.height = 486;
            _phoneDrawer.style.maxHeight = 486;
            _phoneDrawer.style.backgroundColor = new Color(0.08f, 0.09f, 0.13f, 0.98f);
            SetBorder(_phoneDrawer, 2f, new Color(0.32f, 0.36f, 0.46f, 0.85f));
            SetRadius(_phoneDrawer, 18f);
            _phoneDrawer.style.paddingLeft = 10;
            _phoneDrawer.style.paddingRight = 10;
            _phoneDrawer.style.paddingTop = 8;
            _phoneDrawer.style.paddingBottom = 8;

            // Barra de status superior (ALQ-OS | HH:MM | $XXX + Heat)
            var statusBar = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center,
                    justifyContent = Justify.SpaceBetween,
                    height = 26,
                    minHeight = 26,
                    flexShrink = 0,
                    paddingLeft = 4,
                    paddingRight = 4,
                    paddingBottom = 4,
                    marginBottom = 6,
                    borderBottomWidth = 1,
                    borderBottomColor = new Color(1f, 1f, 1f, 0.08f),
                },
            };

            var brandRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            var signalDot = new VisualElement();
            signalDot.style.width = 6;
            signalDot.style.height = 6;
            signalDot.style.marginRight = 5;
            signalDot.style.backgroundColor = new Color(0.38f, 0.92f, 0.58f);
            SetRadius(signalDot, 3f);
            brandRow.Add(signalDot);
            brandRow.Add(CreateStyledLabel(10, new Color(0.76f, 0.84f, 0.96f), bold: true, text: "ALQ-OS"));

            _phoneStatusTimeLabel = CreateStyledLabel(11, new Color(0.96f, 0.96f, 0.98f), bold: true);

            var rightStatus = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            _phoneStatusCashLabel = CreateStyledLabel(10, new Color(0.98f, 0.84f, 0.46f), bold: true);
            _phoneStatusCashLabel.style.marginRight = 5;
            _phoneStatusHeatLabel = CreatePillBadge("0%", new Color(0.16f, 0.22f, 0.28f), new Color(0.62f, 0.92f, 0.72f));
            _phoneStatusHeatLabel.style.fontSize = 9;
            rightStatus.Add(_phoneStatusCashLabel);
            rightStatus.Add(_phoneStatusHeatLabel);

            statusBar.Add(brandRow);
            statusBar.Add(_phoneStatusTimeLabel);
            statusBar.Add(rightStatus);
            _phoneDrawer.Add(statusBar);

            // Cabeçalho de App ativo (< Voltar + Título)
            _phoneAppHeaderBar = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center,
                    justifyContent = Justify.SpaceBetween,
                    height = 30,
                    minHeight = 30,
                    flexShrink = 0,
                    marginBottom = 6,
                    display = DisplayStyle.None,
                },
            };
            Button backBtn = CreateCompactTopButton(Loc.Get("phone.back"), () =>
            {
                _activePhoneApp = null;
                RefreshAllUi();
            });
            _phoneAppHeaderTitle = CreateStyledLabel(12, new Color(0.94f, 0.95f, 0.98f), bold: true);
            _phoneAppHeaderBar.Add(backBtn);
            _phoneAppHeaderBar.Add(_phoneAppHeaderTitle);
            _phoneDrawer.Add(_phoneAppHeaderBar);

            // Corpo da tela
            var scroll = new ScrollView
            {
                style =
                {
                    flexGrow = 1f,
                    flexShrink = 1f,
                    minHeight = 0f,
                    overflow = Overflow.Hidden,
                },
            };
            _phoneContent = scroll.contentContainer;
            _phoneDrawer.Add(scroll);

            // Barra inferior de navegação (Início + Fechar)
            var bottomNav = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center,
                    justifyContent = Justify.SpaceBetween,
                    height = 32,
                    minHeight = 32,
                    flexShrink = 0,
                    paddingTop = 5,
                    marginTop = 4,
                    borderTopWidth = 1,
                    borderTopColor = new Color(1f, 1f, 1f, 0.08f),
                },
            };
            Button homeBtn = CreateCompactTopButton(Loc.Get("phone.home_btn"), () =>
            {
                _activePhoneApp = null;
                RefreshAllUi();
            });
            Button closeBtn = CreateCompactTopButton(Loc.Get("phone.close_btn"), () =>
            {
                _isPhoneOpen = false;
                RefreshAllUi();
            });
            bottomNav.Add(homeBtn);
            bottomNav.Add(closeBtn);
            _phoneDrawer.Add(bottomNav);
        }

        VisualElement CreateStorageCategoryPill(StorageCategory cat, Color accentColor)
        {
            int idx = (int)cat;
            var btn = new Button(() =>
            {
                _openStorageCategory = _openStorageCategory == cat ? (StorageCategory?)null : cat;
                RefreshAllUi();
            });
            btn.style.flexDirection = FlexDirection.Row;
            btn.style.alignItems = Align.Center;
            btn.style.backgroundColor = new Color(0.13f, 0.14f, 0.19f, 0.95f);
            btn.style.paddingLeft = 10;
            btn.style.paddingRight = 10;
            btn.style.paddingTop = 3;
            btn.style.paddingBottom = 3;
            btn.style.marginRight = 8;
            SetBorder(btn, 1f, new Color(accentColor.r, accentColor.g, accentColor.b, 0.45f));
            SetRadius(btn, 6f);

            Image iconImg = UiIconRegistry.CreateIconImage(UiIconRegistry.GetStorageCategoryIcon(cat), 18f, 6f);
            Label catLbl = CreateStyledLabel(11, new Color(0.80f, 0.84f, 0.90f), text: $"- {Loc.Get(StorageShelfAndInventoryRules.GetCategoryNameKey(cat))}");
            Label countLbl = CreateStyledLabel(11, new Color(0.96f, 0.96f, 0.98f), bold: true, text: "0/0");
            countLbl.style.marginLeft = 6;

            btn.Add(iconImg);
            btn.Add(catLbl);
            btn.Add(countLbl);

            _categoryPillBtns[idx] = btn;
            _categoryPillCountLabels[idx] = countLbl;
            return btn;
        }

        void BuildPauseOverlay()
        {
            _pauseOverlay = new VisualElement();
            _pauseOverlay.style.position = Position.Absolute;
            _pauseOverlay.style.left = 0;
            _pauseOverlay.style.right = 0;
            _pauseOverlay.style.top = 0;
            _pauseOverlay.style.bottom = 0;
            _pauseOverlay.style.backgroundColor = new Color(0.04f, 0.04f, 0.07f, 0.78f);
            _pauseOverlay.style.alignItems = Align.Center;
            _pauseOverlay.style.justifyContent = Justify.Center;
            _pauseOverlay.style.display = DisplayStyle.None;

            var panel = new VisualElement();
            panel.style.width = 430;
            panel.style.backgroundColor = new Color(0.11f, 0.11f, 0.16f, 0.99f);
            SetBorder(panel, 1f, new Color(0.84f, 0.60f, 0.32f, 0.65f));
            SetRadius(panel, 10f);
            panel.style.paddingLeft = 18;
            panel.style.paddingRight = 18;
            panel.style.paddingTop = 16;
            panel.style.paddingBottom = 16;

            panel.Add(CreateStyledLabel(18, new Color(0.98f, 0.84f, 0.50f), bold: true, text: Loc.Get("menu.pause_title")));
            Label sub = CreateStyledLabel(11, new Color(0.75f, 0.80f, 0.88f), text: Loc.Get("menu.subtitle"));
            sub.style.marginTop = 2;
            sub.style.marginBottom = 10;
            panel.Add(sub);

            var mainBtns = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginBottom = 8 } };
            Button resumeBtn = CreateActionButton(Loc.Get("menu.resume"), () => roomController?.SetPaused(false));
            resumeBtn.style.backgroundColor = new Color(0.20f, 0.42f, 0.30f);
            Button saveBtn = CreateActionButton(Loc.Get("menu.save_now"), () =>
            {
                roomController?.TrySaveGameNow(showToast: true);
                RefreshAllUi();
            });
            _pauseLoadBtn = CreateActionButton(Loc.Get("menu.load_save"), () =>
            {
                roomController?.TryLoadSavedGame();
                roomController?.SetPaused(false);
            });
            Button newBtn = CreateActionButton(Loc.Get("menu.new_game"), () => roomController?.StartFreshNewGame());
            newBtn.style.backgroundColor = new Color(0.36f, 0.18f, 0.20f);

            mainBtns.Add(resumeBtn);
            mainBtns.Add(saveBtn);
            mainBtns.Add(_pauseLoadBtn);
            mainBtns.Add(newBtn);
            panel.Add(mainBtns);

            panel.Add(CreateCardDivider());

            // Idioma (4 idiomas)
            panel.Add(CreateStyledLabel(12, new Color(0.86f, 0.88f, 0.94f), bold: true, text: Loc.Get("menu.language")));
            var langRow = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 4, marginBottom = 8 } };
            langRow.Add(CreateActionButton("PT-BR", () => Loc.SetLanguage(Loc.Portuguese)));
            langRow.Add(CreateActionButton("EN", () => Loc.SetLanguage(Loc.English)));
            langRow.Add(CreateActionButton("ES", () => Loc.SetLanguage(Loc.Spanish)));
            langRow.Add(CreateActionButton("中文", () => Loc.SetLanguage(Loc.SimplifiedChinese)));
            panel.Add(langRow);

            // Fitas Lo-Fi no Rádio
            panel.Add(CreateStyledLabel(12, new Color(0.86f, 0.88f, 0.94f), bold: true, text: Loc.Get("menu.radio_tape")));
            var tapeRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginTop = 4, marginBottom = 8 } };
            tapeRow.Add(CreateActionButton(Loc.Get("menu.tape.1"), () => roomController?.Audio?.SelectTape(0)));
            tapeRow.Add(CreateActionButton(Loc.Get("menu.tape.2"), () => roomController?.Audio?.SelectTape(1)));
            tapeRow.Add(CreateActionButton(Loc.Get("menu.tape.3"), () => roomController?.Audio?.SelectTape(2)));
            panel.Add(tapeRow);

            // Volumes
            _masterVolSlider = CreateVolumeSliderRow(panel, Loc.Get("menu.volume_master"), 0.75f, ApplySlidersToAudio);
            _musicVolSlider = CreateVolumeSliderRow(panel, Loc.Get("menu.volume_music"), 0.65f, ApplySlidersToAudio);
            _sfxVolSlider = CreateVolumeSliderRow(panel, Loc.Get("menu.volume_sfx"), 0.85f, ApplySlidersToAudio);

            _pauseOverlay.Add(panel);
        }

        static Slider CreateVolumeSliderRow(VisualElement parent, string labelText, float initial, Action onChanged)
        {
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.SpaceBetween, marginTop = 4 } };
            Label lbl = CreateStyledLabel(11, new Color(0.80f, 0.84f, 0.90f), text: labelText);
            lbl.style.width = 140;
            var slider = new Slider(0f, 1f) { value = initial };
            slider.style.flexGrow = 1f;
            slider.RegisterValueChangedCallback(_ => onChanged?.Invoke());
            row.Add(lbl);
            row.Add(slider);
            parent.Add(row);
            return slider;
        }

        void ApplySlidersToAudio()
        {
            if (roomController?.Audio == null || _masterVolSlider == null)
                return;
            roomController.Audio.SetVolumes(_masterVolSlider.value, _musicVolSlider.value, _sfxVolSlider.value);
        }

        void RefreshAllUi()
        {
            if (_root == null || roomController == null)
                return;

            BasementWorldState w = roomController.World;
            _moneyLabel.text = $"{Loc.Get("hud.money")}: {Loc.Money(w.MoneyDollars)}";

            // Badge de Reputação (Rep X/100 + destaque dourado pronto p/ Adega de Cogumelos!)
            int rep = w.GlobalUpgrades != null ? w.GlobalUpgrades.ReputationPoints : 0;
            int repCap = w.GlobalUpgrades != null ? Math.Max(1, w.GlobalUpgrades.ReputationCap) : GlobalUpgradeState.DefaultBasementReputationCap;
            bool repMaxed = rep >= repCap;
            _reputationBadge.text = repMaxed
                ? Loc.Format("hud.rep_ready_badge", rep, repCap)
                : Loc.Format("hud.rep_badge", rep, repCap);
            _reputationBadge.style.backgroundColor = repMaxed
                ? new Color(0.36f, 0.27f, 0.10f)
                : new Color(0.20f, 0.18f, 0.30f);
            _reputationBadge.style.color = repMaxed
                ? new Color(1.00f, 0.88f, 0.36f)
                : new Color(0.88f, 0.80f, 1.00f);
            SetBorder(_reputationBadge, 1f, repMaxed
                ? new Color(0.98f, 0.80f, 0.26f, 0.85f)
                : new Color(0.62f, 0.48f, 0.86f, 0.45f));

            // Relógio + Velocidade 1× / 2×
            string phaseTxt = Loc.Get(DayCycleAndBillsRules.GetPhaseLabelKey(w.DayCycle.CurrentPhase));
            string clockStr = DayCycleAndBillsRules.FormatClock(w.DayCycle.TimeOfDay01);
            _clockLabel.text = Loc.Format("time.day_clock", w.DayCycle.DayNumber, clockStr, phaseTxt);

            bool isFast = roomController.TimeSpeedMultiplier >= 1.5f;
            _timeSpeedBtn.text = Loc.Get(isFast ? "hud.speed.2x" : "hud.speed.1x");
            _timeSpeedBtn.style.backgroundColor = isFast
                ? new Color(0.24f, 0.44f, 0.34f)
                : new Color(0.18f, 0.20f, 0.27f);
            SetBorder(_timeSpeedBtn, 1f, isFast
                ? new Color(0.46f, 0.94f, 0.66f, 0.85f)
                : new Color(1f, 1f, 1f, 0.14f));

            _convenienceToggleBtn.text = Loc.Get(roomController.IsInConvenienceScreen ? "ui.convenience_back_basement" : "ui.convenience_go");
            _hardwareShopToggleBtn.text = Loc.Get(roomController.IsInHardwareShopScreen ? "nav.hardware_back_basement" : "nav.hardware_btn");
            _undergroundToggleBtn.text = Loc.Get(roomController.IsInUndergroundShopScreen ? "nav.underground_back_basement" : "nav.underground_btn");
            _alleyToggleBtn.text = Loc.Get(roomController.IsInAlleyScreen ? "ui.alley_back_basement" : "ui.alley_go");
            _plazaToggleBtn.text = Loc.Get(roomController.IsInPlazaScreen ? "nav.plaza_back_basement" : "nav.plaza_btn");

            RefreshStorageCategoryPills(w);
            RefreshCeilingPill();
            RefreshNeedsAndMetersBar(w);

            // Badge de status na TopBar
            RefreshTopStatusBadge(w);

            MiniSceneModalStage stage = roomController.ModalStage;
            bool modalOpen = stage != null && stage.IsOpen;
            HudOverlayVisibility vis = StationMiniGameContract.ComputeHudOverlayVisibility(
                modalOpen,
                _isPhoneOpen,
                _isGrimoireOpen,
                roomController.IsBuildMode);

            _buildToolbar.style.display = vis.ShowBuildToolbar ? DisplayStyle.Flex : DisplayStyle.None;
            _phoneDrawer.style.display = vis.ShowPhoneDrawer ? DisplayStyle.Flex : DisplayStyle.None;
            _grimoireDrawer.style.display = vis.ShowGrimoireDrawer ? DisplayStyle.Flex : DisplayStyle.None;
            _modalWindow.style.display = vis.ShowModalWindow ? DisplayStyle.Flex : DisplayStyle.None;

            bool showConv = roomController.IsInConvenienceScreen && !modalOpen && !roomController.IsPaused;
            bool showHw = roomController.IsInHardwareShopScreen && !modalOpen && !roomController.IsPaused;
            bool showUg = roomController.IsInUndergroundShopScreen && !modalOpen && !roomController.IsPaused;
            _convenienceDrawer.style.display = showConv ? DisplayStyle.Flex : DisplayStyle.None;
            _hardwareShopDrawer.style.display = showHw ? DisplayStyle.Flex : DisplayStyle.None;
            _undergroundShopDrawer.style.display = showUg ? DisplayStyle.Flex : DisplayStyle.None;
            _plazaInfoBanner.style.display = (roomController.IsInPlazaScreen && !modalOpen) ? DisplayStyle.Flex : DisplayStyle.None;

            // Banners contextuais (Tutorial Cheiro 30% + Margem Watts / Apagão / Boleto)
            RefreshContextBanners(w, modalOpen);

            // Toast banner
            string toastKey = roomController.ActiveToastKey;
            bool hasToast = !string.IsNullOrEmpty(toastKey);
            _toastBanner.style.display = hasToast ? DisplayStyle.Flex : DisplayStyle.None;
            if (hasToast)
            {
                string formatted = roomController.ActiveToastFormatted;
                _toastBanner.text = !string.IsNullOrEmpty(formatted) ? formatted : Loc.Get(toastKey);
            }

            RefreshBuildToolbarState(w);

            // Popover detalhado de categoria de estante
            bool showStoragePop = _openStorageCategory.HasValue && !modalOpen && !roomController.IsPaused;
            _storagePopover.style.display = showStoragePop ? DisplayStyle.Flex : DisplayStyle.None;
            if (showStoragePop)
                RebuildStoragePopover(_openStorageCategory.Value, w);

            // Overlay de Pausa
            _pauseOverlay.style.display = roomController.IsPaused ? DisplayStyle.Flex : DisplayStyle.None;
            if (roomController.IsPaused)
            {
                _pauseLoadBtn?.SetEnabled(BasementSaveService.HasSaveSlot());
                if (roomController.Audio != null && _masterVolSlider != null)
                {
                    _masterVolSlider.SetValueWithoutNotify(roomController.Audio.MasterVolume01);
                    _musicVolSlider.SetValueWithoutNotify(roomController.Audio.MusicVolume01);
                    _sfxVolSlider.SetValueWithoutNotify(roomController.Audio.SfxVolume01);
                }
            }

            if (modalOpen && _modalStageImage.image != stage.StageTexture)
                _modalStageImage.image = stage.StageTexture;

            if (showConv)
                RebuildConvenienceContent();
            if (showHw)
                RebuildHardwareShopContent();
            if (showUg)
                RebuildUndergroundShopContent();
            if (_isGrimoireOpen)
                RebuildGrimoireContent();

            RefreshPhoneStatusBar(w, clockStr);
            RebuildPhoneScreenContent();
        }

        void RefreshTopStatusBadge(BasementWorldState w)
        {
            RoomRiskSnapshot risk = roomController.LatestRisk;
            float smell01 = Mathf.Clamp01(roomController.CurrentSmell01);

            if (roomController.IsPowerCutByUnpaidBill)
            {
                _riskBadgeLabel.text = Loc.Get("risk.power_cut");
                _riskBadgeLabel.style.color = new Color(1.0f, 0.40f, 0.36f);
            }
            else if (roomController.IsBreakerTripped || !roomController.HasEffectivePower)
            {
                _riskBadgeLabel.text = Loc.Get("risk.breaker_tripped");
                _riskBadgeLabel.style.color = new Color(1.0f, 0.44f, 0.36f);
            }
            else if (smell01 >= CozyRiskRules.SmellIntercomThreshold01)
            {
                _riskBadgeLabel.text = Loc.Format("risk.smell_high", Mathf.RoundToInt(smell01 * 100f));
                _riskBadgeLabel.style.color = new Color(1.0f, 0.46f, 0.34f);
            }
            else if (roomController.IsLowWattsMarginWarning)
            {
                _riskBadgeLabel.text = Loc.Get("risk.low_watts");
                _riskBadgeLabel.style.color = new Color(0.98f, 0.84f, 0.30f);
            }
            else if (risk.ActiveAlert == CozyRiskAlert.NeighborCurious)
            {
                _riskBadgeLabel.text = Loc.Get("risk.neighbor_curious");
                _riskBadgeLabel.style.color = new Color(1.0f, 0.62f, 0.32f);
            }
            else if (risk.ActiveAlert == CozyRiskAlert.StreetSpotHot)
            {
                _riskBadgeLabel.text = Loc.Get("risk.street_spot_hot");
                _riskBadgeLabel.style.color = new Color(1.0f, 0.62f, 0.32f);
            }
            else
            {
                _riskBadgeLabel.text = Loc.Get("risk.calm");
                _riskBadgeLabel.style.color = new Color(0.45f, 0.90f, 0.62f);
            }
        }

        void RefreshCeilingPill()
        {
            if (_ceilingPillLabel == null || _ceilingPillBtn == null)
                return;

            CraftGrade ceiling = roomController.CurrentPotPreviewCeiling;
            string gradeShort = GetGradeShortCode(ceiling);
            _ceilingPillLabel.text = Loc.Format("hud.ceiling.pill", gradeShort);

            Color gradeCol = GetGradeAccentColor(ceiling);
            _ceilingPillLabel.style.color = gradeCol;
            SetBorder(_ceilingPillBtn, 1f, new Color(gradeCol.r, gradeCol.g, gradeCol.b, 0.55f));
        }

        void RefreshContextBanners(BasementWorldState w, bool modalOpen)
        {
            bool allowBanners = !modalOpen && !roomController.IsPaused && !_openStorageCategory.HasValue;

            bool showSmellTut = allowBanners && roomController.ShowSmellTutorialBanner;
            _smellTutorialBanner.style.display = showSmellTut ? DisplayStyle.Flex : DisplayStyle.None;

            bool showPowerWarn = false;
            if (allowBanners)
            {
                if (roomController.IsPowerCutByUnpaidBill)
                {
                    showPowerWarn = true;
                    _powerWarningText.text = Loc.Get("hud.banner.power_cut_bill");
                    _powerWarningBanner.style.backgroundColor = new Color(0.22f, 0.10f, 0.11f, 0.96f);
                    SetBorder(_powerWarningBanner, 1f, new Color(0.98f, 0.34f, 0.30f, 0.85f));
                    _powerWarningActionBtn.text = Loc.Get("hud.banner.open_bills_btn");
                    _powerWarningAction = () => OpenPhoneApp("bills");
                }
                else if (roomController.IsBreakerTripped
                         || roomController.CurrentWattsConsumed > roomController.CurrentBreakerMaxWatts + 0.01f)
                {
                    showPowerWarn = true;
                    _powerWarningText.text = Loc.Get("hud.banner.breaker_overload");
                    _powerWarningBanner.style.backgroundColor = new Color(0.22f, 0.11f, 0.10f, 0.96f);
                    SetBorder(_powerWarningBanner, 1f, new Color(0.98f, 0.42f, 0.30f, 0.82f));
                    _powerWarningActionBtn.text = Loc.Get("hud.banner.open_grimoire_btn");
                    _powerWarningAction = () => SetGrimoireOpen(true);
                }
                else if (roomController.IsLowWattsMarginWarning)
                {
                    showPowerWarn = true;
                    _powerWarningText.text = Loc.Get("hud.banner.low_watts_margin");
                    _powerWarningBanner.style.backgroundColor = new Color(0.18f, 0.15f, 0.09f, 0.96f);
                    SetBorder(_powerWarningBanner, 1f, new Color(0.98f, 0.80f, 0.24f, 0.78f));
                    _powerWarningActionBtn.text = Loc.Get("hud.banner.open_grimoire_btn");
                    _powerWarningAction = () => SetGrimoireOpen(true);
                }
                else if (w.WeeklyBills != null && w.WeeklyBills.CurrentBillDueDollars > 0)
                {
                    showPowerWarn = true;
                    _powerWarningText.text = Loc.Format("hud.banner.bill_due", Loc.Money(w.WeeklyBills.CurrentBillDueDollars));
                    _powerWarningBanner.style.backgroundColor = new Color(0.16f, 0.14f, 0.10f, 0.96f);
                    SetBorder(_powerWarningBanner, 1f, new Color(0.92f, 0.70f, 0.30f, 0.65f));
                    _powerWarningActionBtn.text = Loc.Get("hud.banner.open_bills_btn");
                    _powerWarningAction = () => OpenPhoneApp("bills");
                }
            }

            _powerWarningBanner.style.display = showPowerWarn ? DisplayStyle.Flex : DisplayStyle.None;
            int visibleBanners = (showSmellTut ? 1 : 0) + (showPowerWarn ? 1 : 0);
            _toastBanner.style.top = 132 + visibleBanners * 44;
        }

        void RefreshStorageCategoryPills(BasementWorldState w)
        {
            Color[] baseAccents =
            {
                new Color(0.92f, 0.68f, 0.28f), // PrimaryInputs
                new Color(0.42f, 0.86f, 0.48f), // IntermediateStock
                new Color(0.32f, 0.84f, 0.96f), // ReadyToSell
                new Color(0.84f, 0.56f, 0.96f), // General
            };

            for (int i = 0; i < 4; i++)
            {
                StorageCategory cat = (StorageCategory)i;
                int used = StorageShelfAndInventoryRules.GetCategoryUsedCount(w.Storage, w.Batches, cat);
                int max = StorageShelfAndInventoryRules.GetCategoryCapacity(w.Storage, cat);
                bool isFull = used > max || (max > 0 && used >= max);
                bool isDimmedGeneral = cat == StorageCategory.General && max == 0 && used == 0;
                bool isOpen = _openStorageCategory.HasValue && _openStorageCategory.Value == cat;

                if (_categoryPillCountLabels[i] != null)
                {
                    _categoryPillCountLabels[i].text = $"{used}/{max}";
                    _categoryPillCountLabels[i].style.color = isFull
                        ? new Color(1.0f, 0.46f, 0.40f)
                        : (isDimmedGeneral ? new Color(0.62f, 0.64f, 0.70f) : new Color(0.96f, 0.96f, 0.98f));
                }

                if (_categoryPillBtns[i] != null)
                {
                    _categoryPillBtns[i].style.opacity = isDimmedGeneral && !isOpen ? 0.58f : 1.0f;
                    Color borderCol = isFull
                        ? new Color(0.98f, 0.34f, 0.30f, 0.92f)
                        : (isOpen ? Color.white : new Color(baseAccents[i].r, baseAccents[i].g, baseAccents[i].b, 0.48f));
                    SetBorder(_categoryPillBtns[i], isFull || isOpen ? 1.5f : 1f, borderCol);
                    _categoryPillBtns[i].style.backgroundColor = isFull
                        ? new Color(0.25f, 0.12f, 0.13f, 0.95f)
                        : new Color(0.13f, 0.14f, 0.19f, 0.95f);
                }
            }
        }

        void RebuildStoragePopover(StorageCategory cat, BasementWorldState w)
        {
            int used = StorageShelfAndInventoryRules.GetCategoryUsedCount(w.Storage, w.Batches, cat);
            int max = StorageShelfAndInventoryRules.GetCategoryCapacity(w.Storage, cat);
            string catName = Loc.Get(StorageShelfAndInventoryRules.GetCategoryNameKey(cat));
            _storagePopoverTitle.text = Loc.Format("storage.popover.title", catName, used, max);

            _storagePopoverBody.Clear();

            if (cat == StorageCategory.PrimaryInputs)
            {
                // 1) Card Escada de Qualidade E→S+ + Toggles de Substrato Orgânico & Fertilizante
                CraftGrade potCeiling = roomController.CurrentPotPreviewCeiling;
                string ceilingName = Loc.Get(GrimoirePrestigeRules.LocalizationKeyForGrade(potCeiling));
                string hintText = Loc.Get(GrimoirePrestigeRules.GetCeilingUpgradeHintKey(potCeiling));
                Color ceilingColor = GetGradeAccentColor(potCeiling);

                var ladderCard = CreateCardContainer(highlighted: true);
                var ladderHdr = CreateCardHeaderRow();
                ladderHdr.Add(CreateStyledLabel(12, new Color(0.96f, 0.88f, 0.58f), bold: true, text: Loc.Get("hud.ceiling.card_title")));
                ladderHdr.Add(CreatePillBadge(ceilingName, new Color(0.18f, 0.17f, 0.28f), ceilingColor));
                ladderCard.Add(ladderHdr);

                Label nextStepLbl = CreateStyledLabel(10, new Color(0.80f, 0.88f, 0.94f), text: Loc.Format("hud.ceiling.next_step", hintText));
                nextStepLbl.style.whiteSpace = WhiteSpace.Normal;
                nextStepLbl.style.marginTop = 4;
                ladderCard.Add(nextStepLbl);

                ladderCard.Add(CreateCardDivider());

                int organicCount = w.Storage.GetPrimaryCount(PrimaryInputKind.OrganicSoilBag);
                int fertCount = w.Storage.GetPrimaryCount(PrimaryInputKind.Fertilizer);
                bool useOrganic = roomController.UseOrganicSoilForNextPlant;
                bool useFert = roomController.UseFertilizerForNextPlant;

                var togglesRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };

                Button orgToggle = CreateActionButton(Loc.Format("hud.ceiling.toggle_organic", organicCount), () =>
                {
                    roomController.UseOrganicSoilForNextPlant = !roomController.UseOrganicSoilForNextPlant;
                    RefreshAllUi();
                });
                orgToggle.style.fontSize = 10;
                orgToggle.style.marginBottom = 4;
                orgToggle.SetEnabled(organicCount > 0 || useOrganic);
                StyleToggleButton(orgToggle, useOrganic && organicCount > 0);
                togglesRow.Add(orgToggle);

                Button fertToggle = CreateActionButton(Loc.Format("hud.ceiling.toggle_fertilizer", fertCount), () =>
                {
                    roomController.UseFertilizerForNextPlant = !roomController.UseFertilizerForNextPlant;
                    RefreshAllUi();
                });
                fertToggle.style.fontSize = 10;
                fertToggle.style.marginBottom = 4;
                fertToggle.SetEnabled(fertCount > 0 || useFert);
                StyleToggleButton(fertToggle, useFert && fertCount > 0);
                togglesRow.Add(fertToggle);

                int incenseCount = w.Storage.GetPrimaryCount(PrimaryInputKind.IncensePack);
                if (incenseCount > 0)
                {
                    Button incBtn = CreateActionButton(Loc.Format("hud.incense.quick_btn", incenseCount), () => roomController.TryUseIncense());
                    incBtn.style.fontSize = 10;
                    incBtn.style.marginBottom = 4;
                    incBtn.style.backgroundColor = new Color(0.28f, 0.20f, 0.36f);
                    SetBorder(incBtn, 1f, new Color(0.76f, 0.58f, 0.96f, 0.55f));
                    togglesRow.Add(incBtn);
                }

                ladderCard.Add(togglesRow);
                _storagePopoverBody.Add(ladderCard);

                // 2) Seletor rápido da Cepa ativa para o próximo plantio
                var strainCard = CreateCardContainer();
                strainCard.Add(CreateStyledLabel(12, new Color(0.96f, 0.86f, 0.56f), bold: true, text: Loc.Get("strain.selector.label")));
                var strainRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginTop = 5 } };
                IReadOnlyList<StrainSpec> strains = EdiblesAndStrainsRules.AllStrains;
                for (int s = 0; s < strains.Count; s++)
                {
                    StrainSpec sp = strains[s];
                    CannabisStrainId captured = sp.Id;
                    bool selected = w.Storage.SelectedPlantStrain == sp.Id;
                    Button sb = CreateActionButton(Loc.Get(sp.NameKey), () => roomController.SelectPlantStrain(captured));
                    StyleToggleButton(sb, selected);
                    strainRow.Add(sb);
                }
                strainCard.Add(strainRow);
                _storagePopoverBody.Add(strainCard);

                // 3) Lista de todos os insumos (incluindo OrganicSoilBag, CharcoalRefill, IncensePack — sementes SEM compra inline!)
                IReadOnlyList<PrimaryInputSpec> inputs = StorageShelfAndInventoryRules.AllPrimaryInputs;
                for (int i = 0; i < inputs.Count; i++)
                {
                    PrimaryInputSpec sp = inputs[i];
                    PrimaryInputKind capturedKind = sp.Kind;
                    int qty = w.Storage.GetPrimaryCount(sp.Kind);
                    bool isSeed = IsSeedInput(sp.Kind);

                    if (isSeed)
                    {
                        _storagePopoverBody.Add(CreateDetailItemRow(
                            UiIconRegistry.GetPrimaryInputIcon(sp.Kind),
                            Loc.Get(sp.NameKey),
                            $"x{qty}",
                            null,
                            false,
                            null));
                    }
                    else
                    {
                        bool canBuy = w.MoneyDollars >= sp.UnitCostDollars
                                      && StorageShelfAndInventoryRules.HasRoomInCategory(w.Storage, w.Batches, StorageCategory.PrimaryInputs, sp.PackQuantity);

                        _storagePopoverBody.Add(CreateDetailItemRow(
                            UiIconRegistry.GetPrimaryInputIcon(sp.Kind),
                            Loc.Get(sp.NameKey),
                            $"x{qty}",
                            Loc.Format("input.buy_btn", sp.UnitCostDollars),
                            canBuy,
                            () => roomController.TryBuyPrimaryInput(capturedKind, out _)));
                    }
                }

                var ugCard = CreateCardContainer();
                Label ugNote = CreateStyledLabel(11, new Color(0.76f, 0.88f, 0.82f), text: Loc.Get("phone.shops.seed_underground_note"));
                ugNote.style.whiteSpace = WhiteSpace.Normal;
                ugCard.Add(ugNote);
                ugCard.Add(CreateCardDivider());
                Button goUgBtn = CreateActionButton(Loc.Get("phone.orders.go_underground"), () =>
                {
                    _openStorageCategory = null;
                    roomController?.SetUndergroundShopScreen(true);
                });
                goUgBtn.style.backgroundColor = new Color(0.16f, 0.36f, 0.28f);
                ugCard.Add(goUgBtn);
                _storagePopoverBody.Add(ugCard);
                return;
            }

            if (cat == StorageCategory.IntermediateStock)
            {
                Texture2D progIcon = UiIconRegistry.GetStorageCategoryIcon(StorageCategory.IntermediateStock);
                AddBatchGroupRow(progIcon, Loc.Get("hud.raw_stock"), CountDedicatedStage(w.Batches, BatchStage.RawHarvest));
                AddBatchGroupRow(progIcon, Loc.Get("hud.cured_stock"), CountDedicatedStage(w.Batches, BatchStage.Cured));
                AddBatchGroupRow(UiIconRegistry.GetFurnitureIcon(BasementItemKind.TerpeneInfuser), Loc.Get("item.terpene_infuser.name"), CountDedicatedStage(w.Batches, BatchStage.Infused));
                AddStrainBreakdownCards(w.Batches, packagedOnly: false, generalOnly: false);
                return;
            }

            if (cat == StorageCategory.ReadyToSell)
            {
                int flowerPacks = 0;
                int brownies = 0;
                for (int i = 0; i < w.Batches.Count; i++)
                {
                    if (w.Batches[i].StoredInGeneralShelf || w.Batches[i].Stage != BatchStage.Packaged)
                        continue;
                    if (w.Batches[i].Kind == ProductKind.ArtisanBrownie)
                        brownies++;
                    else
                        flowerPacks++;
                }

                AddBatchGroupRow(UiIconRegistry.GetProductIcon(ProductKind.FlowerPack, CannabisStrainId.BrisaVerde), Loc.Get("product.flower"), flowerPacks);
                AddBatchGroupRow(UiIconRegistry.GetProductIcon(ProductKind.ArtisanBrownie, CannabisStrainId.BrisaVerde), Loc.Get("product.brownie"), brownies);
                AddStrainBreakdownCards(w.Batches, packagedOnly: true, generalOnly: false);
                return;
            }

            // Estante Geral (overflow de insumos + lotes com prioridade de consumo)
            if (used <= 0)
            {
                var emptyCard = CreateCardContainer();
                Label emptyLbl = CreateStyledLabel(11, new Color(0.80f, 0.84f, 0.90f), text: Loc.Get("storage.popover.general_empty"));
                emptyLbl.style.whiteSpace = WhiteSpace.Normal;
                emptyCard.Add(emptyLbl);
                _storagePopoverBody.Add(emptyCard);
                return;
            }

            if (w.Storage.TotalGeneralPrimaryInputsCount > 0)
            {
                Label hdr = CreateStyledLabel(11, new Color(0.92f, 0.78f, 0.98f), bold: true, text: Loc.Get("storage.popover.general_inputs_hdr"));
                hdr.style.marginBottom = 4;
                _storagePopoverBody.Add(hdr);

                IReadOnlyList<PrimaryInputSpec> inputs = StorageShelfAndInventoryRules.AllPrimaryInputs;
                for (int i = 0; i < inputs.Count; i++)
                {
                    PrimaryInputSpec sp = inputs[i];
                    int genQty = w.Storage.GetGeneralPrimaryCount(sp.Kind);
                    if (genQty > 0)
                    {
                        _storagePopoverBody.Add(CreateDetailItemRow(
                            UiIconRegistry.GetPrimaryInputIcon(sp.Kind),
                            Loc.Get(sp.NameKey),
                            $"x{genQty}",
                            null,
                            false,
                            null));
                    }
                }
            }

            int genBatches = 0;
            for (int i = 0; i < w.Batches.Count; i++)
            {
                if (w.Batches[i].StoredInGeneralShelf)
                    genBatches++;
            }

            if (genBatches > 0)
            {
                Label bhdr = CreateStyledLabel(11, new Color(0.92f, 0.78f, 0.98f), bold: true, text: Loc.Get("storage.popover.general_batches_hdr"));
                bhdr.style.marginTop = 6;
                bhdr.style.marginBottom = 4;
                _storagePopoverBody.Add(bhdr);

                IReadOnlyList<StrainSpec> strains = EdiblesAndStrainsRules.AllStrains;
                for (int s = 0; s < strains.Count; s++)
                {
                    int flowCnt = 0;
                    int brownieCnt = 0;
                    for (int b = 0; b < w.Batches.Count; b++)
                    {
                        ProductBatch batch = w.Batches[b];
                        if (!batch.StoredInGeneralShelf || batch.Strain != strains[s].Id)
                            continue;
                        if (batch.Kind == ProductKind.ArtisanBrownie)
                            brownieCnt++;
                        else
                            flowCnt++;
                    }

                    if (flowCnt > 0)
                    {
                        _storagePopoverBody.Add(CreateDetailItemRow(
                            UiIconRegistry.GetProductIcon(ProductKind.FlowerPack, strains[s].Id),
                            Loc.Get(strains[s].NameKey),
                            $"x{flowCnt}",
                            null,
                            false,
                            null));
                    }
                    if (brownieCnt > 0)
                    {
                        _storagePopoverBody.Add(CreateDetailItemRow(
                            UiIconRegistry.GetProductIcon(ProductKind.ArtisanBrownie, strains[s].Id),
                            $"{Loc.Get("product.brownie")} ({Loc.Get(strains[s].NameKey)})",
                            $"x{brownieCnt}",
                            null,
                            false,
                            null));
                    }
                }
            }
        }

        void AddBatchGroupRow(Texture2D iconTex, string title, int count)
        {
            _storagePopoverBody.Add(CreateDetailItemRow(iconTex, title, $"x{count}", null, false, null));
        }

        void AddStrainBreakdownCards(IReadOnlyList<ProductBatch> batches, bool packagedOnly, bool generalOnly)
        {
            IReadOnlyList<StrainSpec> strains = EdiblesAndStrainsRules.AllStrains;
            for (int s = 0; s < strains.Count; s++)
            {
                int cnt = 0;
                for (int b = 0; b < batches.Count; b++)
                {
                    if (batches[b].StoredInGeneralShelf != generalOnly)
                        continue;
                    bool isPkg = batches[b].Stage == BatchStage.Packaged;
                    if (isPkg == packagedOnly && batches[b].Strain == strains[s].Id)
                        cnt++;
                }
                if (cnt > 0)
                {
                    _storagePopoverBody.Add(CreateDetailItemRow(
                        UiIconRegistry.GetProductIcon(ProductKind.FlowerPack, strains[s].Id),
                        Loc.Get(strains[s].NameKey),
                        $"x{cnt}",
                        null,
                        false,
                        null));
                }
            }
        }

        static VisualElement CreateDetailItemRow(
            Texture2D iconTex,
            string itemTitle,
            string qtyText,
            string actionBtnText,
            bool actionEnabled,
            Action onAction)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.backgroundColor = new Color(0.14f, 0.15f, 0.20f, 0.95f);
            row.style.paddingLeft = 8;
            row.style.paddingRight = 8;
            row.style.paddingTop = 6;
            row.style.paddingBottom = 6;
            row.style.marginBottom = 5;
            SetBorder(row, 1f, new Color(1f, 1f, 1f, 0.08f));
            SetRadius(row, 6f);

            var left = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexShrink = 1 } };
            Image iconImg = UiIconRegistry.CreateIconImage(iconTex, 22f, 8f);
            Label titleLbl = CreateStyledLabel(12, new Color(0.92f, 0.94f, 0.98f), text: itemTitle);
            titleLbl.style.whiteSpace = WhiteSpace.Normal;
            left.Add(iconImg);
            left.Add(titleLbl);

            var right = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexShrink = 0 } };
            Label qty = CreatePillBadge(qtyText, new Color(0.18f, 0.21f, 0.28f), new Color(0.98f, 0.90f, 0.62f));
            qty.style.fontSize = 11;
            qty.style.marginRight = 6;
            right.Add(qty);

            if (!string.IsNullOrEmpty(actionBtnText) && onAction != null)
            {
                Button b = CreateActionButton(actionBtnText, onAction);
                b.style.fontSize = 10;
                b.SetEnabled(actionEnabled);
                right.Add(b);
            }

            row.Add(left);
            row.Add(right);
            return row;
        }

        void RefreshBuildToolbarState(BasementWorldState w)
        {
            BuildToolMode tool = roomController.ActiveBuildToolMode;
            StyleToolTab(_buildToolBuyBtn, tool == BuildToolMode.Buy);
            StyleToolTab(_buildToolMoveBtn, tool == BuildToolMode.Move);
            StyleToolTab(_buildToolStoreBtn, tool == BuildToolMode.Store);
            StyleToolTab(_buildToolSellBtn, tool == BuildToolMode.Sell);

            _expandBasementBtn.style.display = w.IsBasementExpanded10x8 ? DisplayStyle.None : DisplayStyle.Flex;
            _expandBasementBtn.SetEnabled(w.MoneyDollars >= EdiblesAndStrainsRules.BasementExpansionCostDollars);

            string buildRefusal = roomController.LastBuildGhostRefusalKey;
            string baseHint = tool switch
            {
                BuildToolMode.Move => roomController.MovingFurnitureInstanceId > 0
                    ? Loc.Get("build.move.place_hint")
                    : Loc.Get("build.move.pick_hint"),
                BuildToolMode.Store => Loc.Get("build.store.hint"),
                BuildToolMode.Sell => Loc.Get("build.sell.hint"),
                _ => Loc.Get("hud.build_hint_ports"),
            };

            _buildHintLabel.text = string.IsNullOrEmpty(buildRefusal)
                ? baseHint
                : $"{baseHint}   •   {Loc.Get(buildRefusal)}";
            _buildHintLabel.style.color = string.IsNullOrEmpty(buildRefusal)
                ? new Color(0.75f, 0.92f, 0.80f)
                : new Color(1.0f, 0.58f, 0.54f);

            bool showStrip = tool == BuildToolMode.Buy;
            _buildItemsScroll.style.display = showStrip ? DisplayStyle.Flex : DisplayStyle.None;
            if (showStrip)
                PopulateBuildItemsRow(w);
        }

        void PopulateBuildItemsRow(BasementWorldState w)
        {
            _buildItemsRow.Clear();
            IReadOnlyList<BasementItemSpec> specs = BasementCatalog.AllSpecs;
            int rep = w.GlobalUpgrades != null ? w.GlobalUpgrades.ReputationPoints : 0;

            for (int i = 0; i < specs.Count; i++)
            {
                BasementItemSpec spec = specs[i];
                if (spec.Kind == BasementItemKind.BreakerBox)
                    continue;

                BasementItemKind captured = spec.Kind;
                int owned = w.Storage.GetOwnedFurnitureCount(captured);
                bool lockedExpansion = spec.Kind == BasementItemKind.EdiblesKitchen && !w.IsBasementExpanded10x8;
                bool lockedRep = spec.MinReputationRequired > 0 && rep < spec.MinReputationRequired && owned <= 0;
                bool locked = lockedExpansion || lockedRep;
                bool selected = roomController.SelectedBuildKind == captured;

                var cardBtn = new Button(() => roomController?.SetBuildMode(true, captured, BuildToolMode.Buy));
                cardBtn.style.width = 116;
                cardBtn.style.height = 78;
                cardBtn.style.flexShrink = 0;
                cardBtn.style.flexDirection = FlexDirection.Column;
                cardBtn.style.alignItems = Align.Center;
                cardBtn.style.justifyContent = Justify.FlexStart;
                cardBtn.style.marginRight = 6;
                cardBtn.style.paddingLeft = 4;
                cardBtn.style.paddingRight = 4;
                cardBtn.style.paddingTop = 6;
                cardBtn.style.paddingBottom = 4;
                cardBtn.style.backgroundColor = selected
                    ? new Color(0.18f, 0.30f, 0.24f, 0.98f)
                    : new Color(0.15f, 0.16f, 0.21f, 0.96f);
                cardBtn.style.opacity = (!locked && owned > 0) ? 1.0f : 0.45f;
                SetRadius(cardBtn, 6f);
                SetBorder(cardBtn, selected ? 1.5f : 1f, selected ? new Color(0.45f, 0.94f, 0.62f) : new Color(1f, 1f, 1f, 0.12f));

                Image iconImg = UiIconRegistry.CreateIconImage(UiIconRegistry.GetFurnitureIcon(captured), 34f, 0f);
                Label nameLbl = CreateStyledLabel(9, new Color(0.92f, 0.94f, 0.98f), text: Loc.Get(spec.NameKey));
                nameLbl.style.fontSize = 9.5f;
                nameLbl.style.whiteSpace = WhiteSpace.Normal;
                nameLbl.style.width = 106;
                nameLbl.style.height = 26;
                nameLbl.style.overflow = Overflow.Hidden;
                nameLbl.style.unityTextAlign = TextAnchor.MiddleCenter;
                nameLbl.style.marginTop = 2;

                string badgeTxt = lockedExpansion
                    ? "10×8"
                    : (lockedRep ? Loc.Format("shop.hardware.rep_badge", spec.MinReputationRequired) : Loc.Format("build.owned_count", owned));
                Label badge = CreatePillBadge(
                    badgeTxt,
                    owned > 0 && !locked ? new Color(0.18f, 0.36f, 0.24f) : new Color(0.22f, 0.20f, 0.24f),
                    owned > 0 && !locked ? new Color(0.62f, 0.98f, 0.72f) : new Color(0.76f, 0.76f, 0.82f));
                badge.style.position = Position.Absolute;
                badge.style.top = 2;
                badge.style.right = 2;
                badge.style.fontSize = 9;

                cardBtn.Add(iconImg);
                cardBtn.Add(nameLbl);
                cardBtn.Add(badge);
                _buildItemsRow.Add(cardBtn);
            }
        }

        static void StyleToolTab(Button btn, bool active)
        {
            if (btn == null)
                return;
            btn.style.backgroundColor = active
                ? new Color(0.22f, 0.44f, 0.34f)
                : new Color(0.20f, 0.22f, 0.28f);
            SetBorder(btn, active ? 1.5f : 1f, active ? new Color(0.48f, 0.94f, 0.66f) : new Color(1f, 1f, 1f, 0.10f));
        }

        static void StyleToggleButton(Button btn, bool active)
        {
            if (btn == null)
                return;
            btn.style.backgroundColor = active
                ? new Color(0.22f, 0.44f, 0.32f)
                : new Color(0.20f, 0.22f, 0.29f);
            SetBorder(btn, active ? 1.5f : 1f, active ? new Color(0.48f, 0.96f, 0.64f) : new Color(1f, 1f, 1f, 0.12f));
        }

        void RefreshNeedsAndMetersBar(BasementWorldState w)
        {
            PlayerNeedsState needs = w.PlayerNeeds;
            if (needs != null)
            {
                UpdateNeedMeter(_energyFill, _energyPctLabel, needs.Energy01);
                UpdateNeedMeter(_hungerFill, _hungerPctLabel, needs.Hunger01);
                UpdateNeedMeter(_funFill, _funPctLabel, needs.Fun01);

                CozyMoodStatus mood = PlayerNeedsAndLifeRules.ComputeMoodStatus(needs);
                string moodKey = mood switch
                {
                    CozyMoodStatus.InTheFlow => "mood.in_flow",
                    CozyMoodStatus.NeedEnergy => "mood.need_energy",
                    CozyMoodStatus.NeedFood => "mood.need_food",
                    CozyMoodStatus.NeedFun => "mood.need_fun",
                    _ => "mood.balanced",
                };
                _moodStatusLabel.text = $"{Loc.Get(moodKey)}  •  {Loc.Format("convenience.fridge_stock", needs.FridgeStockCount, PlayerNeedsAndLifeRules.MaxFridgeCapacity)}";
                _moodStatusLabel.style.color = mood == CozyMoodStatus.InTheFlow
                    ? new Color(0.46f, 0.94f, 0.66f)
                    : (mood == CozyMoodStatus.Balanced ? new Color(0.78f, 0.84f, 0.90f) : new Color(1.0f, 0.68f, 0.36f));
            }

            // 4ª barra: Cheiro (0..100%) com escala verde / âmbar / laranja (+Xd/3d) / vermelho + Incenso rápido
            float smell01 = Mathf.Clamp01(roomController.CurrentSmell01);
            int smellPct = Mathf.RoundToInt(smell01 * 100f);
            int smellDays = w.WeeklyBills != null ? w.WeeklyBills.SmellOver50ConsecutiveDays : 0;

            Color smellCol;
            if (smell01 >= CozyRiskRules.SmellIntercomThreshold01)
                smellCol = new Color(0.96f, 0.34f, 0.32f);
            else if (smell01 >= CozyRiskRules.SmellHazeThreshold01)
                smellCol = new Color(0.98f, 0.56f, 0.24f);
            else if (smell01 >= CozyRiskRules.SmellTutorialThreshold01)
                smellCol = new Color(0.95f, 0.78f, 0.28f);
            else
                smellCol = new Color(0.36f, 0.86f, 0.54f);

            if (_smellFill != null)
            {
                _smellFill.style.width = Length.Percent(smell01 * 100f);
                _smellFill.style.backgroundColor = smellCol;
            }
            if (_smellPctLabel != null)
            {
                _smellPctLabel.text = (smell01 >= CozyRiskRules.SmellHazeThreshold01 && smellDays > 0)
                    ? Loc.Format("hud.smell.days_counter", smellPct, smellDays)
                    : $"{smellPct}%";
                _smellPctLabel.style.color = smell01 >= CozyRiskRules.SmellHazeThreshold01 ? smellCol : new Color(0.78f, 0.84f, 0.90f);
            }

            int incenseCount = w.Storage != null ? w.Storage.GetPrimaryCount(PrimaryInputKind.IncensePack) : 0;
            if (_quickIncenseBtn != null)
            {
                _quickIncenseBtn.style.display = incenseCount > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                if (incenseCount > 0)
                    _quickIncenseBtn.text = Loc.Format("hud.incense.quick_btn", incenseCount);
            }

            // 5ª barra: Watts (usado / maxW) — verde <80%, amarelo pulsante 80..100%, vermelho >100% ou apagão/boleto
            float usedW = Mathf.Max(0f, roomController.CurrentWattsConsumed);
            float maxW = Mathf.Max(1f, roomController.CurrentBreakerMaxWatts);
            float ratio = usedW / maxW;
            bool powerCutOrOver = roomController.IsPowerCutByUnpaidBill
                                  || roomController.IsBreakerTripped
                                  || ratio > 1.0f;
            bool lowMargin = !powerCutOrOver && (roomController.IsLowWattsMarginWarning || ratio >= CozyRiskRules.LowPowerMarginThreshold01);
            _isWattsPulsing = lowMargin;

            Color wattsCol = powerCutOrOver
                ? new Color(0.96f, 0.32f, 0.30f)
                : (lowMargin ? new Color(0.98f, 0.82f, 0.24f) : new Color(0.38f, 0.86f, 0.56f));

            if (_wattsFill != null)
            {
                _wattsFill.style.width = Length.Percent(Mathf.Clamp01(ratio) * 100f);
                _wattsFill.style.backgroundColor = wattsCol;
            }
            if (_wattsBarBg != null && !lowMargin)
            {
                SetBorder(_wattsBarBg, 1f, powerCutOrOver
                    ? new Color(0.98f, 0.36f, 0.30f, 0.80f)
                    : new Color(1f, 1f, 1f, 0.10f));
            }
            if (_wattsPctLabel != null)
            {
                _wattsPctLabel.text = Loc.Format("hud.watts.readout", Mathf.RoundToInt(usedW), Mathf.RoundToInt(maxW));
                _wattsPctLabel.style.color = powerCutOrOver || lowMargin ? wattsCol : new Color(0.78f, 0.84f, 0.90f);
            }
        }

        static VisualElement CreateNeedMeterWidget(
            string labelText,
            Color barColor,
            float barWidthPx,
            float readoutWidthPx,
            out VisualElement fillEl,
            out Label pctLabel,
            out VisualElement bgEl)
        {
            var container = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center,
                    marginRight = 10,
                },
            };

            Label lbl = CreateStyledLabel(10, new Color(0.82f, 0.86f, 0.92f), bold: true, text: labelText);
            lbl.style.marginRight = 4;

            bgEl = new VisualElement();
            bgEl.style.width = barWidthPx;
            bgEl.style.height = 9;
            bgEl.style.backgroundColor = new Color(0.16f, 0.18f, 0.23f);
            SetBorder(bgEl, 1f, new Color(1f, 1f, 1f, 0.10f));
            SetRadius(bgEl, 4f);

            fillEl = new VisualElement();
            fillEl.style.height = Length.Percent(100f);
            fillEl.style.width = Length.Percent(85f);
            fillEl.style.backgroundColor = barColor;
            SetRadius(fillEl, 3f);
            bgEl.Add(fillEl);

            pctLabel = CreateStyledLabel(10, new Color(0.76f, 0.82f, 0.88f), text: "0%");
            pctLabel.style.marginLeft = 4;
            pctLabel.style.minWidth = readoutWidthPx;

            container.Add(lbl);
            container.Add(bgEl);
            container.Add(pctLabel);
            return container;
        }

        static void UpdateNeedMeter(VisualElement fillEl, Label pctLabel, float val01)
        {
            float clamped = Mathf.Clamp01(val01);
            if (fillEl != null)
                fillEl.style.width = Length.Percent(clamped * 100f);
            if (pctLabel != null)
                pctLabel.text = $"{Mathf.RoundToInt(clamped * 100f)}%";
        }

        void RebuildConvenienceContent()
        {
            if (_convenienceItemsContainer == null || roomController == null)
                return;

            BasementWorldState w = roomController.World;
            _convenienceFridgeLabel.text = Loc.Format(
                "convenience.fridge_stock",
                w.PlayerNeeds.FridgeStockCount,
                PlayerNeedsAndLifeRules.MaxFridgeCapacity);

            _convenienceItemsContainer.Clear();
            IReadOnlyList<ConvenienceSnackSpec> snacks = ConvenienceCatalog.AllSnacks;
            for (int i = 0; i < snacks.Count; i++)
            {
                ConvenienceSnackSpec snack = snacks[i];
                ConvenienceSnackKind captured = snack.Kind;
                bool canBuy = w.MoneyDollars >= snack.CostDollars
                              && w.PlayerNeeds.FridgeStockCount < PlayerNeedsAndLifeRules.MaxFridgeCapacity;

                var card = CreateCardContainer(highlighted: canBuy);
                var headerRow = CreateCardHeaderRow();
                headerRow.Add(CreateStyledLabel(13, new Color(0.94f, 0.96f, 0.90f), bold: true, text: Loc.Get(snack.NameKey)));
                headerRow.Add(CreatePillBadge(
                    Loc.Money(snack.CostDollars),
                    new Color(0.18f, 0.26f, 0.20f),
                    new Color(0.56f, 0.96f, 0.68f)));
                card.Add(headerRow);

                Label desc = CreateStyledLabel(11, new Color(0.76f, 0.82f, 0.86f), text: Loc.Get(snack.DescKey));
                desc.style.whiteSpace = WhiteSpace.Normal;
                desc.style.marginTop = 3;
                card.Add(desc);

                card.Add(CreateCardDivider());
                Button buyBtn = CreateActionButton(
                    Loc.Format("convenience.buy_btn", Loc.Money(snack.CostDollars)),
                    () => roomController.TryBuyConvenienceSnack(captured, out _));
                buyBtn.SetEnabled(canBuy);
                card.Add(buyBtn);

                _convenienceItemsContainer.Add(card);
            }

            // Suprimentos legítimos da Conveniência 24h (inclui Substrato Orgânico, Carvão e Incenso — SEM sementes!)
            for (int i = 0; i < ConvenienceLegitSupplies.Length; i++)
            {
                PrimaryInputKind kind = ConvenienceLegitSupplies[i];
                PrimaryInputSpec sp = StorageShelfAndInventoryRules.GetInputSpec(kind);
                bool canBuy = w.MoneyDollars >= sp.UnitCostDollars
                              && StorageShelfAndInventoryRules.HasRoomInCategory(w.Storage, w.Batches, StorageCategory.PrimaryInputs, sp.PackQuantity);

                var supCard = CreateCardContainer(highlighted: canBuy);
                var sh = CreateCardHeaderRow();
                var titleRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
                titleRow.Add(UiIconRegistry.CreateIconImage(UiIconRegistry.GetPrimaryInputIcon(kind), 24f, 8f));
                titleRow.Add(CreateStyledLabel(12, new Color(0.98f, 0.86f, 0.56f), bold: true, text: Loc.Get(sp.NameKey)));
                sh.Add(titleRow);
                sh.Add(CreatePillBadge(
                    $"{Loc.Money(sp.UnitCostDollars)} • x{w.Storage.GetPrimaryCount(kind)}",
                    new Color(0.24f, 0.20f, 0.14f),
                    new Color(0.98f, 0.82f, 0.44f)));
                supCard.Add(sh);
                supCard.Add(CreateCardDivider());
                Button buySupBtn = CreateActionButton(
                    Loc.Format("input.buy_btn", sp.UnitCostDollars),
                    () => roomController.TryBuyPrimaryInput(kind, out _));
                buySupBtn.SetEnabled(canBuy);
                supCard.Add(buySupBtn);
                _convenienceItemsContainer.Add(supCard);
            }
        }

        void RebuildHardwareShopContent()
        {
            if (_hardwareShopItemsContainer == null || roomController == null)
                return;

            BasementWorldState w = roomController.World;
            int rep = w.GlobalUpgrades != null ? w.GlobalUpgrades.ReputationPoints : 0;
            _hardwareShopItemsContainer.Clear();

            if (!w.IsBasementExpanded10x8)
            {
                bool canExpand = w.MoneyDollars >= EdiblesAndStrainsRules.BasementExpansionCostDollars;
                var expCard = CreateCardContainer(highlighted: canExpand);
                expCard.Add(CreateStyledLabel(13, new Color(0.98f, 0.84f, 0.48f), bold: true,
                    text: Loc.Format("shop.hardware.expand_btn", Loc.Money(EdiblesAndStrainsRules.BasementExpansionCostDollars))));
                expCard.Add(CreateCardDivider());
                Button expBtn = CreateActionButton(
                    Loc.Format("shop.hardware.expand_btn", Loc.Money(EdiblesAndStrainsRules.BasementExpansionCostDollars)),
                    () => roomController.TryPurchaseBasementExpansion());
                expBtn.style.backgroundColor = new Color(0.42f, 0.28f, 0.16f);
                expBtn.SetEnabled(canExpand);
                expCard.Add(expBtn);
                _hardwareShopItemsContainer.Add(expCard);
            }

            // Seção 1: Móveis, Clima & Engenhocas (Automação Tier 1 com requisito de Rep)
            Label furnHdr = CreateStyledLabel(12, new Color(0.96f, 0.84f, 0.52f), bold: true, text: Loc.Get("shop.hardware.furniture_section"));
            furnHdr.style.marginBottom = 6;
            _hardwareShopItemsContainer.Add(furnHdr);

            IReadOnlyList<BasementItemSpec> specs = BasementCatalog.AllSpecs;
            for (int i = 0; i < specs.Count; i++)
            {
                BasementItemSpec spec = specs[i];
                if (spec.Kind == BasementItemKind.BreakerBox)
                    continue;

                BasementItemKind captured = spec.Kind;
                int owned = w.Storage.GetOwnedFurnitureCount(captured);
                bool lockedExpansion = captured == BasementItemKind.EdiblesKitchen && !w.IsBasementExpanded10x8;
                bool lockedRep = spec.MinReputationRequired > 0 && rep < spec.MinReputationRequired;
                bool canBuy = !lockedExpansion && !lockedRep && w.MoneyDollars >= spec.CostDollars;

                var card = CreateCardContainer(highlighted: canBuy);
                if (lockedRep || lockedExpansion)
                    card.style.opacity = 0.78f;

                var header = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.SpaceBetween } };
                var left = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexShrink = 1 } };
                left.Add(UiIconRegistry.CreateIconImage(UiIconRegistry.GetFurnitureIcon(captured), 38f, 10f));

                var nameCol = new VisualElement { style = { flexDirection = FlexDirection.Column } };
                nameCol.Add(CreateStyledLabel(12, new Color(0.96f, 0.90f, 0.72f), bold: true, text: Loc.Get(spec.NameKey)));

                string specMeta = FormatItemSpecMeta(spec);
                string ownedStr = Loc.Format("shop.hardware.owned_badge", owned);
                nameCol.Add(CreateStyledLabel(10, new Color(0.68f, 0.86f, 0.78f), text: string.IsNullOrEmpty(specMeta) ? ownedStr : $"{ownedStr} • {specMeta}"));
                left.Add(nameCol);

                var badgesCol = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexShrink = 0 } };
                if (spec.MinReputationRequired > 0)
                {
                    Label repPill = CreatePillBadge(
                        Loc.Format("shop.hardware.rep_badge", spec.MinReputationRequired),
                        lockedRep ? new Color(0.36f, 0.18f, 0.18f) : new Color(0.20f, 0.18f, 0.30f),
                        lockedRep ? new Color(1.0f, 0.64f, 0.56f) : new Color(0.84f, 0.76f, 1.0f));
                    repPill.style.marginRight = 5;
                    badgesCol.Add(repPill);
                }
                badgesCol.Add(CreatePillBadge(Loc.Money(spec.CostDollars), new Color(0.24f, 0.20f, 0.14f), new Color(0.98f, 0.84f, 0.48f)));

                header.Add(left);
                header.Add(badgesCol);
                card.Add(header);

                Label desc = CreateStyledLabel(11, new Color(0.78f, 0.82f, 0.88f), text: Loc.Get($"item.{spec.ItemId}.desc"));
                desc.style.whiteSpace = WhiteSpace.Normal;
                desc.style.marginTop = 5;
                card.Add(desc);

                card.Add(CreateCardDivider());
                string buyLabel = lockedExpansion
                    ? Loc.Get("expansion.locked_hint")
                    : (lockedRep ? Loc.Format("shop.hardware.rep_locked_btn", spec.MinReputationRequired) : Loc.Get("shop.hardware.buy_btn"));
                Button buyBtn = CreateActionButton(buyLabel, () => roomController.TryBuyFurnitureToInventory(captured, out _));
                buyBtn.SetEnabled(canBuy);
                card.Add(buyBtn);
                _hardwareShopItemsContainer.Add(card);
            }

            // Seção 2: Insumos & Manutenção (Não-sementes — sementes ficam exclusivamente no Ponto Underground!)
            Label supHdr = CreateStyledLabel(12, new Color(0.62f, 0.92f, 0.78f), bold: true, text: Loc.Get("shop.hardware.supplies_section"));
            supHdr.style.marginTop = 8;
            supHdr.style.marginBottom = 6;
            _hardwareShopItemsContainer.Add(supHdr);

            for (int i = 0; i < NonSeedHardwareSupplies.Length; i++)
            {
                PrimaryInputKind kind = NonSeedHardwareSupplies[i];
                PrimaryInputSpec sp = StorageShelfAndInventoryRules.GetInputSpec(kind);
                int qty = w.Storage.GetPrimaryCount(kind);
                bool canBuy = w.MoneyDollars >= sp.UnitCostDollars
                              && StorageShelfAndInventoryRules.HasRoomInCategory(w.Storage, w.Batches, StorageCategory.PrimaryInputs, sp.PackQuantity);

                _hardwareShopItemsContainer.Add(CreateDetailItemRow(
                    UiIconRegistry.GetPrimaryInputIcon(kind),
                    Loc.Get(sp.NameKey),
                    $"x{qty}",
                    Loc.Format("input.buy_btn", sp.UnitCostDollars),
                    canBuy,
                    () => roomController.TryBuyPrimaryInput(kind, out _)));
            }
        }

        static string FormatItemSpecMeta(BasementItemSpec spec)
        {
            string wattsPart = Loc.Format("shop.hardware.spec_watts", Mathf.RoundToInt(spec.WattsDelta));
            if (spec.SmellDelta < -0.5f)
                return $"{wattsPart} • {Loc.Format("shop.hardware.spec_smell_reduce", Mathf.RoundToInt(-spec.SmellDelta))}";
            if (spec.SmellDelta > 0.5f)
                return $"{wattsPart} • {Loc.Format("shop.hardware.spec_smell_emit", Mathf.RoundToInt(spec.SmellDelta))}";
            return wattsPart;
        }

        void RebuildUndergroundShopContent()
        {
            if (_undergroundShopItemsContainer == null || roomController == null)
                return;

            BasementWorldState w = roomController.World;
            _undergroundShopItemsContainer.Clear();

            bool hasGeneticVial = roomController.HasCollectible(CollectibleId.GeneticVial);
            float discountMult = AutomationAndUpgradesRules.GetUndergroundDiscountMultiplier(w.ClientLoyalty);
            if (hasGeneticVial)
            {
                var discCard = CreateCardContainer(highlighted: true);
                discCard.style.backgroundColor = new Color(0.14f, 0.24f, 0.20f, 0.96f);
                SetBorder(discCard, 1f, new Color(0.46f, 0.96f, 0.68f, 0.70f));
                discCard.Add(CreateStyledLabel(12, new Color(0.62f, 0.98f, 0.76f), bold: true, text: Loc.Get("shop.underground.discount_badge")));
                _undergroundShopItemsContainer.Add(discCard);
            }

            IReadOnlyList<UndergroundContactSpec> activeContacts = UndergroundShopRules.GetActiveContacts();
            for (int c = 0; c < activeContacts.Count; c++)
            {
                UndergroundContactSpec contact = activeContacts[c];
                var contactCard = CreateCardContainer(highlighted: true);
                var ch = CreateCardHeaderRow();
                ch.Add(CreateStyledLabel(14, new Color(0.46f, 0.96f, 0.68f), bold: true, text: Loc.Get(contact.NameKey)));
                ch.Add(CreatePillBadge(Loc.Get(contact.RoleKey), new Color(0.14f, 0.28f, 0.22f), new Color(0.62f, 0.96f, 0.76f)));
                contactCard.Add(ch);

                Label pitch = CreateStyledLabel(11, new Color(0.80f, 0.86f, 0.84f), text: Loc.Get(contact.PitchKey));
                pitch.style.whiteSpace = WhiteSpace.Normal;
                pitch.style.marginTop = 4;
                contactCard.Add(pitch);
                _undergroundShopItemsContainer.Add(contactCard);

                for (int i = 0; i < contact.OfferedInputs.Length; i++)
                {
                    PrimaryInputKind seedKind = contact.OfferedInputs[i];
                    PrimaryInputSpec sp = StorageShelfAndInventoryRules.GetInputSpec(seedKind);
                    CannabisStrainId strainId = StrainForSeedInput(seedKind);
                    StrainSpec strainSpec = EdiblesAndStrainsRules.GetStrain(strainId);

                    int effectiveCost = Mathf.Max(1, Mathf.RoundToInt(sp.UnitCostDollars * discountMult));
                    int owned = w.Storage.GetPrimaryCount(seedKind);
                    bool isActiveStrain = w.Storage.SelectedPlantStrain == strainId;
                    bool canBuy = w.MoneyDollars >= effectiveCost
                                  && StorageShelfAndInventoryRules.HasRoomInCategory(w.Storage, w.Batches, StorageCategory.PrimaryInputs, sp.PackQuantity);

                    var seedCard = CreateCardContainer(highlighted: isActiveStrain);
                    var topRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.SpaceBetween } };
                    var left = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexShrink = 1 } };
                    left.Add(UiIconRegistry.CreateIconImage(UiIconRegistry.GetPrimaryInputIcon(seedKind), 40f, 10f));

                    var infoCol = new VisualElement { style = { flexDirection = FlexDirection.Column } };
                    infoCol.Add(CreateStyledLabel(13, new Color(0.95f, 0.96f, 0.98f), bold: true, text: Loc.Get(sp.NameKey)));
                    infoCol.Add(CreateStyledLabel(10, new Color(0.68f, 0.92f, 0.76f), text: Loc.Format("shop.underground.owned_seeds", owned)));
                    left.Add(infoCol);

                    topRow.Add(left);
                    topRow.Add(CreatePillBadge(Loc.Money(effectiveCost), new Color(0.16f, 0.28f, 0.20f), new Color(0.56f, 0.96f, 0.68f)));
                    seedCard.Add(topRow);

                    Label statsLbl = CreateStyledLabel(
                        11,
                        new Color(0.80f, 0.84f, 0.90f),
                        text: Loc.Format(
                            "shop.underground.seed_stats",
                            strainSpec.PriceMultiplier.ToString("F2", Loc.Culture),
                            strainSpec.GrowthSpeedMultiplier.ToString("F2", Loc.Culture),
                            strainSpec.SmellMultiplier.ToString("F2", Loc.Culture)));
                    statsLbl.style.marginTop = 5;
                    seedCard.Add(statsLbl);

                    seedCard.Add(CreateCardDivider());
                    var btnRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };
                    Button buyBtn = CreateActionButton(
                        Loc.Format("shop.underground.buy_seed_btn", sp.PackQuantity, Loc.Money(effectiveCost)),
                        () => roomController.TryBuyPrimaryInput(seedKind, out _));
                    buyBtn.SetEnabled(canBuy);
                    btnRow.Add(buyBtn);

                    Button activeBtn = CreateActionButton(
                        Loc.Get(isActiveStrain ? "shop.underground.active_strain" : "shop.underground.select_strain"),
                        () => roomController.SelectPlantStrain(strainId));
                    StyleToggleButton(activeBtn, isActiveStrain);
                    btnRow.Add(activeBtn);

                    seedCard.Add(btnRow);
                    _undergroundShopItemsContainer.Add(seedCard);
                }
            }
        }

        // =====================================================================
        // GRIMÓRIO CONTÍNUO (UPGRADES GLOBAIS MK.1/MK.2/MK.3 + NG+ OPCIONAL EM REP 100)
        // =====================================================================
        void RebuildGrimoireContent()
        {
            BasementWorldState w = roomController.World;
            GlobalUpgradeState upg = w.GlobalUpgrades ?? new GlobalUpgradeState();
            int rep = upg.ReputationPoints;
            int repCap = Math.Max(1, upg.ReputationCap);
            float repRatio = Mathf.Clamp01((float)rep / repCap);

            _grimoireRepLabel.text = Loc.Format("grimoire.continuous.rep_goal", rep, repCap);
            if (_grimoireRepFill != null)
            {
                _grimoireRepFill.style.width = Length.Percent(repRatio * 100f);
                _grimoireRepFill.style.backgroundColor = rep >= repCap
                    ? new Color(0.98f, 0.80f, 0.28f)
                    : new Color(0.76f, 0.56f, 0.96f);
            }

            _grimoireUpgradesContainer.Clear();

            // 6 Categorias de Upgrades Globais retroativos (ZERO border-left!)
            for (int i = 0; i < GlobalUpgradeState.CategoryCount; i++)
            {
                GlobalUpgradeCategory cat = (GlobalUpgradeCategory)i;
                int lv = upg.GetLevel(cat);
                int maxLv = cat == GlobalUpgradeCategory.BreakerPanel
                    ? GlobalUpgradeState.MaxBreakerPanelLevel
                    : GlobalUpgradeState.MaxUpgradeLevel;
                int mkTier = AutomationAndUpgradesRules.GetMilestoneTier(lv);
                bool isMax = lv >= maxLv;

                AutomationAndUpgradesRules.GetUpgradeCost(cat, lv, out int costDollars, out int minRep);
                bool canBuy = !isMax && w.MoneyDollars >= costDollars && rep >= minRep;

                var card = CreateCardContainer(highlighted: canBuy || isMax);
                var header = CreateCardHeaderRow();
                header.Add(CreateStyledLabel(13, new Color(0.96f, 0.92f, 1.0f), bold: true, text: Loc.Get(GetUpgradeCategoryNameKey(cat))));

                Color mkBg = mkTier >= 3
                    ? new Color(0.36f, 0.26f, 0.10f)
                    : (mkTier == 2 ? new Color(0.22f, 0.20f, 0.36f) : new Color(0.18f, 0.20f, 0.26f));
                Color mkFg = mkTier >= 3
                    ? new Color(1.00f, 0.86f, 0.36f)
                    : (mkTier == 2 ? new Color(0.84f, 0.74f, 1.0f) : new Color(0.80f, 0.86f, 0.94f));
                header.Add(CreatePillBadge(Loc.Format("grimoire.upgrade.level_badge", lv, maxLv, mkTier), mkBg, mkFg));
                card.Add(header);

                Label desc = CreateStyledLabel(11, new Color(0.78f, 0.82f, 0.90f), text: Loc.Get(GetUpgradeCategoryDescKey(cat)));
                desc.style.whiteSpace = WhiteSpace.Normal;
                desc.style.marginTop = 3;
                card.Add(desc);

                card.Add(CreateCardDivider());
                if (isMax)
                {
                    Button maxBtn = CreateActionButton(Loc.Get("grimoire.upgrade.max_btn"), null);
                    maxBtn.SetEnabled(false);
                    card.Add(maxBtn);
                }
                else
                {
                    GlobalUpgradeCategory capturedCat = cat;
                    Button buyBtn = CreateActionButton(
                        Loc.Format("grimoire.upgrade.btn", Loc.Money(costDollars), minRep),
                        () => roomController.TryBuyGlobalUpgrade(capturedCat));
                    buyBtn.style.backgroundColor = canBuy ? new Color(0.34f, 0.22f, 0.48f) : new Color(0.20f, 0.20f, 0.26f);
                    buyBtn.SetEnabled(canBuy);
                    card.Add(buyBtn);
                }

                _grimoireUpgradesContainer.Add(card);
            }

            // Seção NG+ / Nova Temporada Opcional (bloqueada até Rep 100 — sem reset forçado!)
            bool ngUnlocked = upg.HasUnlockedNgPlus || rep >= repCap;
            var ngCard = CreateCardContainer(highlighted: ngUnlocked);
            var ngHdr = CreateCardHeaderRow();
            ngHdr.Add(CreateStyledLabel(13, ngUnlocked ? new Color(1.0f, 0.86f, 0.40f) : new Color(0.78f, 0.80f, 0.88f), bold: true,
                text: Loc.Get("grimoire.ngplus.title")));
            ngHdr.Add(CreatePillBadge(
                Loc.Format("hud.rep_badge", rep, repCap),
                ngUnlocked ? new Color(0.34f, 0.26f, 0.10f) : new Color(0.20f, 0.19f, 0.26f),
                ngUnlocked ? new Color(1.0f, 0.88f, 0.40f) : new Color(0.76f, 0.78f, 0.86f)));
            ngCard.Add(ngHdr);

            if (!ngUnlocked)
            {
                Label lockedLbl = CreateStyledLabel(11, new Color(0.76f, 0.80f, 0.86f),
                    text: Loc.Format("grimoire.ngplus.locked", rep, repCap));
                lockedLbl.style.whiteSpace = WhiteSpace.Normal;
                lockedLbl.style.marginTop = 4;
                ngCard.Add(lockedLbl);
            }
            else
            {
                Label readyLbl = CreateStyledLabel(11, new Color(0.86f, 0.94f, 0.88f), text: Loc.Get("grimoire.ngplus.ready_desc"));
                readyLbl.style.whiteSpace = WhiteSpace.Normal;
                readyLbl.style.marginTop = 4;
                ngCard.Add(readyLbl);

                var perksRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginTop = 6 } };
                for (int p = 0; p < NgPlusPerkIds.Length; p++)
                {
                    string perkId = NgPlusPerkIds[p];
                    bool isSelected = string.Equals(_selectedNgPerk1, perkId, StringComparison.Ordinal)
                                      || string.Equals(_selectedNgPerk2, perkId, StringComparison.Ordinal);
                    Button pb = CreateActionButton(Loc.Get("grimoire.ngplus." + perkId.Substring("ng_".Length)), () => SelectNgPerk(perkId));
                    pb.style.fontSize = 10;
                    pb.style.marginBottom = 4;
                    StyleToggleButton(pb, isSelected);
                    perksRow.Add(pb);
                }
                ngCard.Add(perksRow);

                ngCard.Add(CreateCardDivider());
                Button startNgBtn = CreateActionButton(Loc.Get("grimoire.ngplus.start_btn"),
                    () => roomController.TryStartNgPlusSeason(_selectedNgPerk1, _selectedNgPerk2));
                startNgBtn.style.backgroundColor = new Color(0.42f, 0.28f, 0.12f);
                SetBorder(startNgBtn, 1f, new Color(0.98f, 0.78f, 0.30f, 0.75f));
                ngCard.Add(startNgBtn);
            }

            _grimoireUpgradesContainer.Add(ngCard);
        }

        void SelectNgPerk(string perkId)
        {
            if (string.Equals(_selectedNgPerk1, perkId, StringComparison.Ordinal)
                || string.Equals(_selectedNgPerk2, perkId, StringComparison.Ordinal))
            {
                return;
            }
            _selectedNgPerk1 = _selectedNgPerk2;
            _selectedNgPerk2 = perkId;
            RefreshAllUi();
        }

        void RefreshModalLiveHeader()
        {
            if (roomController == null)
                return;

            MiniSceneModalStage stage = roomController.ModalStage;
            bool modalOpen = stage != null && stage.IsOpen;
            HudOverlayVisibility vis = StationMiniGameContract.ComputeHudOverlayVisibility(
                modalOpen,
                _isPhoneOpen,
                _isGrimoireOpen,
                roomController.IsBuildMode);

            SetElementDisplayIfChanged(_modalWindow, vis.ShowModalWindow);
            SetElementDisplayIfChanged(_phoneDrawer, vis.ShowPhoneDrawer);
            SetElementDisplayIfChanged(_grimoireDrawer, vis.ShowGrimoireDrawer);
            SetElementDisplayIfChanged(_buildToolbar, vis.ShowBuildToolbar);

            if (!modalOpen)
                return;

            if (_modalStageImage != null && _modalStageImage.image != stage.StageTexture)
                _modalStageImage.image = stage.StageTexture;

            _modalTitleLabel.text = Loc.Get(stage.CurrentTitleKey);
            _modalHintLabel.text = string.Equals(stage.CurrentHintKey, "modal.infuse.hint_step", StringComparison.Ordinal)
                ? Loc.Format("modal.infuse.hint_step", stage.CurrentInfuserHits)
                : Loc.Get(stage.CurrentHintKey);

            int pct = Mathf.RoundToInt(stage.CurrentLiveAccuracy01 * 100f);
            float estScore = 20f + stage.CurrentLiveAccuracy01 * (GrimoirePrestigeRules.MaxScoreCeilingForGrade(stage.PreviewCeilingGrade) - 20f);
            CraftGrade previewGrade = GrimoirePrestigeRules.ScoreToGrade(estScore, stage.PreviewCeilingGrade);
            string gradeName = Loc.Get(GrimoirePrestigeRules.LocalizationKeyForGrade(previewGrade));
            string capShort = GetGradeShortCode(stage.PreviewCeilingGrade);
            _modalLiveGradeLabel.text = Loc.Format("modal.score_preview_cap", pct, gradeName, capShort);
        }

        static void SetElementDisplayIfChanged(VisualElement el, bool show)
        {
            if (el == null)
                return;
            DisplayStyle target = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (el.style.display != target)
                el.style.display = target;
        }

        // =====================================================================
        // CELULAR ALQ-OS (GRADE 4×2 — 8 APPS, SEM OPERÁRIOS)
        // =====================================================================
        void RefreshPhoneStatusBar(BasementWorldState w, string clockStr)
        {
            if (_phoneStatusTimeLabel != null)
                _phoneStatusTimeLabel.text = clockStr;
            if (_phoneStatusCashLabel != null)
                _phoneStatusCashLabel.text = Loc.Money(w.MoneyDollars);
            if (_phoneStatusHeatLabel != null)
            {
                int heatPct = Mathf.RoundToInt(Mathf.Clamp01(w.StreetHeat01) * 100f);
                _phoneStatusHeatLabel.text = $"{heatPct}%";
                _phoneStatusHeatLabel.style.color = heatPct >= 65
                    ? new Color(1.0f, 0.48f, 0.42f)
                    : new Color(0.62f, 0.92f, 0.72f);
            }
        }

        void RebuildPhoneScreenContent()
        {
            if (_phoneContent == null || roomController == null)
                return;

            _phoneContent.Clear();
            BasementWorldState w = roomController.World;
            int packedCount = CountStage(w.Batches, BatchStage.Packaged);

            if (string.IsNullOrEmpty(_activePhoneApp))
            {
                _phoneAppHeaderBar.style.display = DisplayStyle.None;
                BuildPhoneHomeGrid(w);
                return;
            }

            _phoneAppHeaderBar.style.display = DisplayStyle.Flex;
            _phoneAppHeaderTitle.text = GetPhoneAppTitle(_activePhoneApp);

            switch (_activePhoneApp)
            {
                case "orders":
                    BuildPhoneOrdersApp(w, packedCount);
                    break;
                case "clients":
                case "crew":
                    BuildPhoneClientsAndCollectiblesApp(w);
                    break;
                case "bills":
                case "products":
                    BuildPhoneBillsAndOddJobsApp(w);
                    break;
                case "shops":
                    BuildPhoneShopsApp(w);
                    break;
                case "underground":
                    BuildPhoneUndergroundApp(w);
                    break;
                case "automation":
                    BuildPhoneAutomationApp(w);
                    break;
                case "grimoire":
                    BuildPhoneGrimoireApp(w);
                    break;
                case "map":
                case "radio":
                    BuildPhoneMapAndRadioApp(w);
                    break;
                default:
                    _activePhoneApp = null;
                    _phoneAppHeaderBar.style.display = DisplayStyle.None;
                    BuildPhoneHomeGrid(w);
                    break;
            }
        }

        static string GetPhoneAppTitle(string appKey) => appKey switch
        {
            "orders" => Loc.Get("phone.app.orders"),
            "clients" or "crew" => Loc.Get("phone.app.clients"),
            "bills" or "products" => Loc.Get("phone.app.bills"),
            "shops" => Loc.Get("phone.app.shops"),
            "underground" => Loc.Get("phone.app.underground"),
            "automation" => Loc.Get("phone.app.automation"),
            "grimoire" => Loc.Get("phone.app.grimoire"),
            "map" or "radio" => Loc.Get("phone.app.map_radio"),
            _ => Loc.Get("phone.home.title"),
        };

        void BuildPhoneHomeGrid(BasementWorldState w)
        {
            _phoneContent.Add(CreateStyledLabel(11, new Color(0.76f, 0.82f, 0.92f), bold: true, text: Loc.Get("phone.home.title")));

            var grid = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    flexWrap = Wrap.Wrap,
                    justifyContent = Justify.FlexStart,
                    paddingTop = 10,
                },
            };

            bool ring = w.Landlord != null && w.Landlord.IsIntercomRinging;
            string ordersBadge = ring ? "!" : (w.ActiveOrders.Count > 0 ? w.ActiveOrders.Count.ToString() : null);

            int unlockedCols = w.ClientLoyalty?.UnlockedCollectibles != null ? w.ClientLoyalty.UnlockedCollectibles.Count : 0;
            string clientsBadge = unlockedCols > 0 ? $"{unlockedCols}/6" : null;

            bool billUrgent = roomController.IsPowerCutByUnpaidBill
                              || (w.WeeklyBills != null && w.WeeklyBills.CurrentBillDueDollars > 0);
            string billsBadge = roomController.IsPowerCutByUnpaidBill
                ? "!"
                : (w.WeeklyBills != null && w.WeeklyBills.CurrentBillDueDollars > 0 ? "$" : null);

            int drippersActive = w.Automation?.DripperPotInstanceIds != null ? w.Automation.DripperPotInstanceIds.Count : 0;
            int transitCount = w.Automation?.TransitItems != null ? w.Automation.TransitItems.Count : 0;
            string autoBadge = (drippersActive + transitCount) > 0 ? (drippersActive + transitCount).ToString() : null;

            int rep = w.GlobalUpgrades != null ? w.GlobalUpgrades.ReputationPoints : 0;
            string grimBadge = rep > 0 ? rep.ToString() : null;

            // Grade 4×2 limpa (8 apps)
            grid.Add(CreatePhoneAppTile("orders", "orders", Loc.Get("phone.app.orders"), ordersBadge, ring));
            grid.Add(CreatePhoneAppTile("clients", "reputation", Loc.Get("phone.app.clients"), clientsBadge, false));
            grid.Add(CreatePhoneAppTile("bills", "mail", Loc.Get("phone.app.bills"), billsBadge, billUrgent));
            grid.Add(CreatePhoneAppTile("shops", "shops", Loc.Get("phone.app.shops"), null, false));
            grid.Add(CreatePhoneAppTile("underground", "underground", Loc.Get("phone.app.underground"), null, false));
            grid.Add(CreatePhoneAppTile("automation", "catalog", Loc.Get("phone.app.automation"), autoBadge, false));
            grid.Add(CreatePhoneAppTile("grimoire", "grimoire", Loc.Get("phone.app.grimoire"), grimBadge, false));
            grid.Add(CreatePhoneAppTile("map", "map", Loc.Get("phone.app.map_radio"), null, false));

            _phoneContent.Add(grid);
        }

        Button CreatePhoneAppTile(string appKey, string iconKey, string title, string badgeText, bool urgentBadge)
        {
            var tile = new Button(() =>
            {
                _activePhoneApp = appKey;
                RefreshAllUi();
            });
            tile.style.width = 82;
            tile.style.height = 88;
            tile.style.flexDirection = FlexDirection.Column;
            tile.style.alignItems = Align.Center;
            tile.style.justifyContent = Justify.Center;
            tile.style.marginRight = 6;
            tile.style.marginBottom = 8;
            tile.style.paddingLeft = 3;
            tile.style.paddingRight = 3;
            tile.style.paddingTop = 6;
            tile.style.paddingBottom = 4;
            tile.style.backgroundColor = new Color(0.13f, 0.15f, 0.21f, 0.96f);
            SetRadius(tile, 12f);
            SetBorder(tile, 1f, new Color(0.45f, 0.56f, 0.78f, 0.28f));

            tile.Add(UiIconRegistry.CreateIconImage(UiIconRegistry.GetPhoneAppIcon(iconKey), 40f, 0f));
            Label lbl = CreateStyledLabel(9, new Color(0.90f, 0.92f, 0.98f), bold: true, text: title);
            lbl.style.fontSize = 9.5f;
            lbl.style.whiteSpace = WhiteSpace.NoWrap;
            lbl.style.width = 76;
            lbl.style.overflow = Overflow.Hidden;
            lbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            lbl.style.marginTop = 5;
            tile.Add(lbl);

            if (!string.IsNullOrEmpty(badgeText))
            {
                Label badge = CreatePillBadge(
                    badgeText,
                    urgentBadge ? new Color(0.84f, 0.22f, 0.20f) : new Color(0.22f, 0.42f, 0.34f),
                    Color.white);
                badge.style.position = Position.Absolute;
                badge.style.top = 3;
                badge.style.right = 3;
                badge.style.fontSize = 9;
                tile.Add(badge);
            }

            return tile;
        }

        // App 1: Mensagens (Pedidos + Contra-Proposta + Interfone + Estrelas ★ do Cliente)
        void BuildPhoneOrdersApp(BasementWorldState w, int packedCount)
        {
            if (w.Landlord != null && w.Landlord.IsIntercomRinging)
            {
                var intercomCard = CreateCardContainer(highlighted: true);
                intercomCard.style.backgroundColor = new Color(0.24f, 0.14f, 0.14f, 0.98f);
                SetBorder(intercomCard, 1.5f, new Color(0.98f, 0.56f, 0.30f, 0.85f));
                intercomCard.Add(CreateStyledLabel(13, new Color(1.0f, 0.78f, 0.42f), bold: true, text: Loc.Get("landlord.intercom.title")));
                Label body = CreateStyledLabel(11, new Color(0.94f, 0.90f, 0.86f), text: Loc.Get("landlord.intercom.body"));
                body.style.whiteSpace = WhiteSpace.Normal;
                body.style.marginTop = 4;
                intercomCard.Add(body);
                intercomCard.Add(CreateCardDivider());

                var cCol = new VisualElement { style = { flexDirection = FlexDirection.Column } };
                Button tipBtn = CreateActionButton(Loc.Get("landlord.choice.tip"), () => roomController.TryResolveLandlordIntercom(LandlordChoiceKind.PayTip));
                tipBtn.SetEnabled(w.MoneyDollars >= LandlordAndPlazaRules.LandlordTipCostDollars);
                tipBtn.style.marginBottom = 4;
                Button sampleBtn = CreateActionButton(Loc.Get("landlord.choice.sample"), () => roomController.TryResolveLandlordIntercom(LandlordChoiceKind.OfferSample));
                sampleBtn.SetEnabled(packedCount >= 1);
                sampleBtn.style.marginBottom = 4;
                Button pauseBtn = CreateActionButton(Loc.Get("landlord.choice.pause"), () => roomController.TryResolveLandlordIntercom(LandlordChoiceKind.PauseCultivation));

                cCol.Add(tipBtn);
                cCol.Add(sampleBtn);
                cCol.Add(pauseBtn);
                intercomCard.Add(cCol);
                _phoneContent.Add(intercomCard);
            }

            Button goUg = CreateActionButton(Loc.Get("phone.orders.go_underground"), () => roomController.SetUndergroundShopScreen(true));
            goUg.style.backgroundColor = new Color(0.16f, 0.34f, 0.26f);
            goUg.style.marginBottom = 8;
            _phoneContent.Add(goUg);

            for (int i = 0; i < w.ActiveOrders.Count; i++)
            {
                ClientPhoneOrder ord = w.ActiveOrders[i];
                int capturedIdx = i;
                int matchingCount = CountMatchingPacksForOrder(w.Batches, ord);
                bool canDeliver = matchingCount >= ord.RequiredCount;
                CityClientId clientId = ResolveClientIdFromNameKey(ord.ClientNameKey);
                int clientStars = roomController.GetClientStars(clientId);

                var card = CreateCardContainer(highlighted: canDeliver);
                var headerRow = CreateCardHeaderRow();
                headerRow.Add(CreateStyledLabel(12, new Color(0.96f, 0.88f, 0.68f), bold: true,
                    text: Loc.Format("phone.orders.client_stars", Loc.Get(ord.ClientNameKey), FormatStars(clientStars))));

                var rightBadges = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
                if (ord.IsVipSubscription)
                {
                    Label vip = CreatePillBadge(Loc.Get("phone.order.vip_badge"), new Color(0.36f, 0.22f, 0.44f), new Color(0.96f, 0.78f, 1.0f));
                    vip.style.marginRight = 4;
                    rightBadges.Add(vip);
                }
                rightBadges.Add(CreatePillBadge(
                    Loc.Format("phone.orders.ready_ratio", Mathf.Min(matchingCount, ord.RequiredCount), ord.RequiredCount),
                    canDeliver ? new Color(0.16f, 0.34f, 0.24f) : new Color(0.22f, 0.22f, 0.28f),
                    canDeliver ? new Color(0.56f, 0.96f, 0.68f) : new Color(0.84f, 0.86f, 0.92f)));
                headerRow.Add(rightBadges);
                card.Add(headerRow);

                string minGradeTxt = Loc.Get(GrimoirePrestigeRules.LocalizationKeyForGrade(ord.MinGrade));
                Label gradeLbl = CreateStyledLabel(10, new Color(0.68f, 0.86f, 0.96f), text: Loc.Format("phone.order.min_grade", minGradeTxt));
                gradeLbl.style.marginTop = 2;
                card.Add(gradeLbl);

                string strainName = Loc.Get(EdiblesAndStrainsRules.GetStrain(ord.PreferredStrain).NameKey);
                string prefLine = ord.WantsEdible
                    ? Loc.Get("phone.order.wants_edible")
                    : (ord.RequiresExactStrain
                        ? Loc.Format("phone.order.requires_strain", strainName)
                        : Loc.Format("phone.order.prefers_strain", strainName));
                Label prefLbl = CreateStyledLabel(11, ord.WantsEdible ? new Color(0.98f, 0.78f, 0.42f) : new Color(0.62f, 0.92f, 0.72f), bold: true, text: prefLine);
                prefLbl.style.marginTop = 2;
                card.Add(prefLbl);

                if (ord.CounterOfferAttempted)
                {
                    Label dealBadge = CreatePillBadge(
                        ord.CounterOfferAccepted
                            ? Loc.Format("phone.deal.counter_badge_ok", ord.CounterOfferBonusPct)
                            : Loc.Get("phone.deal.counter_badge_no"),
                        ord.CounterOfferAccepted ? new Color(0.16f, 0.36f, 0.24f) : new Color(0.32f, 0.18f, 0.18f),
                        ord.CounterOfferAccepted ? new Color(0.56f, 0.98f, 0.70f) : new Color(0.96f, 0.66f, 0.62f));
                    dealBadge.style.marginTop = 4;
                    dealBadge.style.alignSelf = Align.FlexStart;
                    card.Add(dealBadge);
                }

                Label msg = CreateStyledLabel(11, new Color(0.78f, 0.82f, 0.87f), text: Loc.Get(ord.FlavorKey));
                msg.style.whiteSpace = WhiteSpace.Normal;
                msg.style.marginTop = 3;
                card.Add(msg);

                card.Add(CreateCardDivider());

                var actionRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };

                if (!ord.CounterOfferAttempted)
                {
                    Button c10 = CreateActionButton(Loc.Format("phone.deal.counter_offer", "+10%"), () => roomController.TryCounterOfferPhoneOrder(capturedIdx, 10, 0, out _));
                    c10.style.fontSize = 10;
                    c10.style.marginBottom = 4;
                    c10.style.backgroundColor = new Color(0.24f, 0.28f, 0.38f);
                    actionRow.Add(c10);

                    Button c20 = CreateActionButton(Loc.Format("phone.deal.counter_offer", "+20%"), () => roomController.TryCounterOfferPhoneOrder(capturedIdx, 20, 0, out _));
                    c20.style.fontSize = 10;
                    c20.style.marginBottom = 4;
                    c20.style.backgroundColor = new Color(0.28f, 0.24f, 0.38f);
                    actionRow.Add(c20);
                }

                int estBase = Mathf.RoundToInt(ord.RequiredCount * ord.BasePricePerPack * GrimoirePrestigeRules.PriceMultiplierForGrade(ord.MinGrade));
                string btnLabel = canDeliver
                    ? Loc.Format("phone.order.deliver_btn", ord.RequiredCount, Loc.Money(estBase) + "+")
                    : Loc.Get("phone.order.need_pack");

                Button btn = CreateActionButton(btnLabel, () => roomController.TryDeliverPhoneOrder(capturedIdx, out _));
                btn.SetEnabled(canDeliver);
                btn.style.marginBottom = 4;
                actionRow.Add(btn);

                if (canDeliver)
                {
                    Button alleyBtn = CreateActionButton(Loc.Get("phone.deliver_alley_btn"), () => roomController.StartAlleyHandoffForOrder(capturedIdx));
                    alleyBtn.style.backgroundColor = new Color(0.20f, 0.38f, 0.30f);
                    alleyBtn.style.marginBottom = 4;
                    actionRow.Add(alleyBtn);

                    Button plazaBtn = CreateActionButton(Loc.Get("phone.deliver_plaza_btn"), () => roomController.StartPlazaHandoffForOrder(capturedIdx));
                    plazaBtn.style.backgroundColor = new Color(0.36f, 0.24f, 0.42f);
                    plazaBtn.style.marginBottom = 4;
                    actionRow.Add(plazaBtn);
                }

                Button declineBtn = CreateActionButton(Loc.Get("phone.deal.decline"), () => roomController.TryDeclinePhoneOrder(capturedIdx));
                declineBtn.style.fontSize = 10;
                declineBtn.style.backgroundColor = new Color(0.32f, 0.16f, 0.18f);
                declineBtn.style.marginBottom = 4;
                actionRow.Add(declineBtn);

                card.Add(actionRow);
                _phoneContent.Add(card);
            }
        }

        // App 2: Clientes & Troféus (★1–★5 dos 5 clientes + Vitrine dos 6 Colecionáveis 3D Permanentes)
        void BuildPhoneClientsAndCollectiblesApp(BasementWorldState w)
        {
            Label clientsHdr = CreateStyledLabel(12, new Color(0.96f, 0.88f, 0.62f), bold: true, text: Loc.Get("phone.clients.title"));
            clientsHdr.style.marginBottom = 6;
            _phoneContent.Add(clientsHdr);

            for (int c = 0; c < ClientLoyaltyState.ClientCount; c++)
            {
                CityClientId client = (CityClientId)c;
                int stars = roomController.GetClientStars(client);
                int deliveries = roomController.GetClientDeliveries(client);
                bool isMax = stars >= ClientLoyaltyState.MaxStars;
                int nextGoal = isMax
                    ? ClientLoyaltyState.DeliveriesForStar[ClientLoyaltyState.MaxStars - 1]
                    : ClientLoyaltyState.DeliveriesForStar[Mathf.Clamp(stars, 1, ClientLoyaltyState.MaxStars - 1)];
                float progress01 = isMax ? 1f : Mathf.Clamp01(nextGoal > 0 ? (float)deliveries / nextGoal : 1f);

                var card = CreateCardContainer(highlighted: isMax);
                var hdr = CreateCardHeaderRow();
                hdr.Add(CreateStyledLabel(12, new Color(0.96f, 0.94f, 0.98f), bold: true, text: Loc.Get(GetClientNameKey(client))));
                hdr.Add(CreatePillBadge(
                    FormatStars(stars),
                    isMax ? new Color(0.36f, 0.26f, 0.10f) : new Color(0.18f, 0.20f, 0.28f),
                    new Color(1.00f, 0.86f, 0.34f)));
                card.Add(hdr);

                Label roleLbl = CreateStyledLabel(10, new Color(0.76f, 0.82f, 0.90f), text: Loc.Get(GetClientRoleKey(client)));
                roleLbl.style.marginTop = 2;
                card.Add(roleLbl);

                var progBg = new VisualElement();
                progBg.style.height = 6;
                progBg.style.marginTop = 5;
                progBg.style.backgroundColor = new Color(0.16f, 0.18f, 0.24f);
                SetBorder(progBg, 1f, new Color(1f, 1f, 1f, 0.08f));
                SetRadius(progBg, 3f);
                var progFill = new VisualElement();
                progFill.style.height = Length.Percent(100f);
                progFill.style.width = Length.Percent(progress01 * 100f);
                progFill.style.backgroundColor = isMax ? new Color(0.98f, 0.82f, 0.30f) : new Color(0.42f, 0.86f, 0.62f);
                SetRadius(progFill, 2f);
                progBg.Add(progFill);
                card.Add(progBg);

                Label progTxt = CreateStyledLabel(
                    10,
                    isMax ? new Color(1.0f, 0.88f, 0.44f) : new Color(0.70f, 0.84f, 0.90f),
                    text: isMax ? Loc.Get("phone.clients.max_stars") : Loc.Format("phone.clients.progress", deliveries, nextGoal));
                progTxt.style.marginTop = 3;
                card.Add(progTxt);

                _phoneContent.Add(card);
            }

            // Vitrine dos 6 Colecionáveis 3D Permanentes
            int unlockedTotal = w.ClientLoyalty?.UnlockedCollectibles != null ? w.ClientLoyalty.UnlockedCollectibles.Count : 0;
            Label colHdr = CreateStyledLabel(12, new Color(0.98f, 0.84f, 0.46f), bold: true,
                text: Loc.Format("phone.clients.collectibles_title", unlockedTotal));
            colHdr.style.marginTop = 6;
            colHdr.style.marginBottom = 6;
            _phoneContent.Add(colHdr);

            for (int k = 0; k < 6; k++)
            {
                CollectibleId colId = (CollectibleId)k;
                bool unlocked = roomController.HasCollectible(colId);

                var colCard = CreateCardContainer(highlighted: unlocked);
                if (!unlocked)
                    colCard.style.opacity = 0.62f;

                var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
                Image iconImg = UiIconRegistry.CreateIconImage(UiIconRegistry.GetCollectibleIcon(colId), 36f, 10f);
                if (!unlocked)
                    iconImg.style.opacity = 0.45f;
                row.Add(iconImg);

                var info = new VisualElement { style = { flexDirection = FlexDirection.Column, flexShrink = 1, flexGrow = 1 } };
                var titleRow = CreateCardHeaderRow();
                titleRow.Add(CreateStyledLabel(11, unlocked ? new Color(1.0f, 0.88f, 0.48f) : new Color(0.84f, 0.86f, 0.92f), bold: true,
                    text: Loc.Get(GetCollectibleNameKey(colId))));
                titleRow.Add(CreatePillBadge(
                    Loc.Get(unlocked ? "phone.clients.collectible_unlocked" : "phone.clients.collectible_locked"),
                    unlocked ? new Color(0.18f, 0.36f, 0.24f) : new Color(0.22f, 0.22f, 0.28f),
                    unlocked ? new Color(0.56f, 0.98f, 0.70f) : new Color(0.76f, 0.78f, 0.86f)));
                info.Add(titleRow);

                Label desc = CreateStyledLabel(10, new Color(0.78f, 0.84f, 0.90f), text: Loc.Get(GetCollectibleDescKey(colId)));
                desc.style.whiteSpace = WhiteSpace.Normal;
                desc.style.marginTop = 2;
                info.Add(desc);

                row.Add(info);
                colCard.Add(row);
                _phoneContent.Add(colCard);
            }
        }

        // App 3: Boletos & Bicos Rápidos (Boleto Semanal + 3 Bicos 0W anti-softlock)
        void BuildPhoneBillsAndOddJobsApp(BasementWorldState w)
        {
            WeeklyBillState bill = w.WeeklyBills ?? new WeeklyBillState();
            bool hasDue = bill.CurrentBillDueDollars > 0;
            bool powerCut = roomController.IsPowerCutByUnpaidBill || bill.IsPowerCutByUnpaidBill;

            var billCard = CreateCardContainer(highlighted: hasDue || powerCut);
            if (powerCut)
            {
                billCard.style.backgroundColor = new Color(0.24f, 0.12f, 0.13f, 0.98f);
                SetBorder(billCard, 1.5f, new Color(0.98f, 0.36f, 0.32f, 0.85f));
            }

            billCard.Add(CreateStyledLabel(13, new Color(0.98f, 0.86f, 0.54f), bold: true, text: Loc.Get("phone.bills.title")));
            Label cycleLbl = CreateStyledLabel(
                10,
                new Color(0.78f, 0.84f, 0.90f),
                text: Loc.Format(
                    "phone.bills.cycle_info",
                    bill.DaysSinceLastBill,
                    Loc.Money(WeeklyBillState.WeeklyCondoBaseDollars),
                    Loc.Money(bill.AccruedPowerDollars),
                    Loc.Money(bill.AccruedCondoFinesDollars)));
            cycleLbl.style.whiteSpace = WhiteSpace.Normal;
            cycleLbl.style.marginTop = 3;
            billCard.Add(cycleLbl);

            if (powerCut)
            {
                Label cutLbl = CreateStyledLabel(11, new Color(1.0f, 0.46f, 0.40f), bold: true, text: Loc.Get("phone.bills.power_cut_status"));
                cutLbl.style.whiteSpace = WhiteSpace.Normal;
                cutLbl.style.marginTop = 5;
                billCard.Add(cutLbl);
            }

            if (hasDue)
            {
                Label dueLbl = CreateStyledLabel(13, new Color(1.0f, 0.78f, 0.42f), bold: true,
                    text: Loc.Format("phone.bills.current_due", Loc.Money(bill.CurrentBillDueDollars)));
                dueLbl.style.marginTop = 5;
                billCard.Add(dueLbl);

                if (bill.OverdueDays > 0)
                {
                    Label ovLbl = CreateStyledLabel(10, new Color(1.0f, 0.54f, 0.42f),
                        text: Loc.Format("phone.bills.overdue_warn", bill.OverdueDays));
                    ovLbl.style.whiteSpace = WhiteSpace.Normal;
                    ovLbl.style.marginTop = 2;
                    billCard.Add(ovLbl);
                }

                billCard.Add(CreateCardDivider());
                var payRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };
                Button payFullBtn = CreateActionButton(
                    Loc.Format("phone.bills.pay_full_btn", Loc.Money(bill.CurrentBillDueDollars)),
                    () => roomController.TryPayWeeklyBill(0));
                payFullBtn.style.backgroundColor = new Color(0.20f, 0.42f, 0.30f);
                payFullBtn.style.marginBottom = 4;
                payFullBtn.SetEnabled(w.MoneyDollars > 0);
                payRow.Add(payFullBtn);

                int partialCap = Math.Min(50, bill.CurrentBillDueDollars);
                Button payPartialBtn = CreateActionButton(
                    Loc.Format("phone.bills.pay_partial_btn", Loc.Money(partialCap)),
                    () => roomController.TryPayWeeklyBill(50));
                payPartialBtn.style.marginBottom = 4;
                payPartialBtn.SetEnabled(w.MoneyDollars > 0);
                payRow.Add(payPartialBtn);

                billCard.Add(payRow);
            }
            else
            {
                Label okLbl = CreateStyledLabel(11, new Color(0.56f, 0.94f, 0.68f), bold: true, text: Loc.Get("phone.bills.all_clear"));
                okLbl.style.marginTop = 5;
                billCard.Add(okLbl);
            }

            _phoneContent.Add(billCard);

            // Seção 2: 3 Bicos Rápidos Sem Energia (0W, garantia anti-softlock!)
            Label jobsHdr = CreateStyledLabel(12, new Color(0.62f, 0.94f, 0.78f), bold: true, text: Loc.Get("phone.jobs.title"));
            jobsHdr.style.marginTop = 4;
            _phoneContent.Add(jobsHdr);

            Label jobsSub = CreateStyledLabel(10, new Color(0.76f, 0.82f, 0.88f), text: Loc.Get("phone.jobs.subtitle"));
            jobsSub.style.whiteSpace = WhiteSpace.Normal;
            jobsSub.style.marginTop = 2;
            jobsSub.style.marginBottom = 6;
            _phoneContent.Add(jobsSub);

            bool hasEnergy = w.PlayerNeeds == null || w.PlayerNeeds.Energy01 >= 0.05f;
            OddJobKind[] jobs =
            {
                OddJobKind.FoodTruckShift,
                OddJobKind.AlleyCourier,
                OddJobKind.ConvenienceRestock,
            };

            for (int i = 0; i < jobs.Length; i++)
            {
                OddJobKind kind = jobs[i];
                int payout = DayCycleAndBillsRules.GetOddJobPayoutDollars(kind);

                var jobCard = CreateCardContainer(highlighted: hasEnergy);
                var jh = CreateCardHeaderRow();
                jh.Add(CreateStyledLabel(12, new Color(0.96f, 0.94f, 0.98f), bold: true, text: Loc.Get(GetOddJobNameKey(kind))));
                jh.Add(CreatePillBadge("+" + Loc.Money(payout), new Color(0.18f, 0.34f, 0.24f), new Color(0.58f, 0.98f, 0.70f)));
                jobCard.Add(jh);

                Label jDesc = CreateStyledLabel(10, new Color(0.78f, 0.84f, 0.90f), text: Loc.Get(GetOddJobDescKey(kind)));
                jDesc.style.whiteSpace = WhiteSpace.Normal;
                jDesc.style.marginTop = 3;
                jobCard.Add(jDesc);

                jobCard.Add(CreateCardDivider());
                Button doBtn = CreateActionButton(
                    hasEnergy ? Loc.Format("phone.jobs.do_btn", Loc.Money(payout)) : Loc.Get("phone.jobs.need_energy"),
                    () => roomController.TryPerformOddJob(kind));
                doBtn.SetEnabled(hasEnergy);
                jobCard.Add(doBtn);
                _phoneContent.Add(jobCard);
            }
        }

        // App 4: Lojas (Atalhos 3D + Restock não-sementes incluindo os 3 novos insumos)
        void BuildPhoneShopsApp(BasementWorldState w)
        {
            _phoneContent.Add(CreateStyledLabel(12, new Color(0.96f, 0.88f, 0.62f), bold: true, text: Loc.Get("phone.shops.title")));

            var navCard = CreateCardContainer();
            var navRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };
            Button convBtn = CreateActionButton(Loc.Get("convenience.title"), () => roomController.SetConvenienceScreen(true));
            convBtn.style.marginBottom = 4;
            Button hwBtn = CreateActionButton(Loc.Get("shop.hardware.title"), () => roomController.SetHardwareShopScreen(true));
            hwBtn.style.marginBottom = 4;
            Button ugShortcutBtn = CreateActionButton(Loc.Get("shop.underground.title"), () => roomController.SetUndergroundShopScreen(true));
            ugShortcutBtn.style.backgroundColor = new Color(0.16f, 0.34f, 0.26f);
            ugShortcutBtn.style.marginBottom = 4;
            navRow.Add(convBtn);
            navRow.Add(hwBtn);
            navRow.Add(ugShortcutBtn);
            navCard.Add(navRow);
            _phoneContent.Add(navCard);

            Label restockHdr = CreateStyledLabel(11, new Color(0.82f, 0.88f, 0.94f), bold: true, text: Loc.Get("phone.shops.restock_title"));
            restockHdr.style.marginTop = 4;
            restockHdr.style.marginBottom = 4;
            _phoneContent.Add(restockHdr);

            for (int i = 0; i < NonSeedHardwareSupplies.Length; i++)
            {
                PrimaryInputKind kind = NonSeedHardwareSupplies[i];
                PrimaryInputSpec sp = StorageShelfAndInventoryRules.GetInputSpec(kind);
                int qty = w.Storage.GetPrimaryCount(kind);
                bool canBuy = w.MoneyDollars >= sp.UnitCostDollars
                              && StorageShelfAndInventoryRules.HasRoomInCategory(w.Storage, w.Batches, StorageCategory.PrimaryInputs, sp.PackQuantity);

                _phoneContent.Add(CreateDetailItemRow(
                    UiIconRegistry.GetPrimaryInputIcon(kind),
                    Loc.Get(sp.NameKey),
                    $"x{qty}",
                    Loc.Format("input.buy_btn", sp.UnitCostDollars),
                    canBuy,
                    () => roomController.TryBuyPrimaryInput(kind, out _)));
            }

            var ugHintCard = CreateCardContainer();
            Label ugNote = CreateStyledLabel(10, new Color(0.74f, 0.88f, 0.80f), text: Loc.Get("phone.shops.seed_underground_note"));
            ugNote.style.whiteSpace = WhiteSpace.Normal;
            ugHintCard.Add(ugNote);
            ugHintCard.Add(CreateCardDivider());
            Button ugBtn = CreateActionButton(Loc.Get("phone.orders.go_underground"), () => roomController.SetUndergroundShopScreen(true));
            ugBtn.style.backgroundColor = new Color(0.16f, 0.34f, 0.26f);
            ugHintCard.Add(ugBtn);
            _phoneContent.Add(ugHintCard);
        }

        // App 5: Underground (Kael + Desconto 15% se tiver GeneticVial + Resumo de Cepas)
        void BuildPhoneUndergroundApp(BasementWorldState w)
        {
            Button openDioramaBtn = CreateActionButton(Loc.Get("nav.underground_btn"), () => roomController.SetUndergroundShopScreen(true));
            openDioramaBtn.style.backgroundColor = new Color(0.16f, 0.38f, 0.28f);
            openDioramaBtn.style.marginBottom = 8;
            _phoneContent.Add(openDioramaBtn);

            if (roomController.HasCollectible(CollectibleId.GeneticVial))
            {
                var discCard = CreateCardContainer(highlighted: true);
                discCard.style.backgroundColor = new Color(0.14f, 0.24f, 0.20f, 0.96f);
                SetBorder(discCard, 1f, new Color(0.46f, 0.96f, 0.68f, 0.70f));
                discCard.Add(CreateStyledLabel(11, new Color(0.62f, 0.98f, 0.76f), bold: true, text: Loc.Get("shop.underground.discount_badge")));
                _phoneContent.Add(discCard);
            }

            IReadOnlyList<UndergroundContactSpec> activeContacts = UndergroundShopRules.GetActiveContacts();
            for (int i = 0; i < activeContacts.Count; i++)
            {
                UndergroundContactSpec c = activeContacts[i];
                var card = CreateCardContainer(highlighted: true);
                var header = CreateCardHeaderRow();
                header.Add(CreateStyledLabel(13, new Color(0.48f, 0.96f, 0.68f), bold: true, text: Loc.Get(c.NameKey)));
                header.Add(CreatePillBadge(Loc.Get(c.RoleKey), new Color(0.14f, 0.28f, 0.22f), new Color(0.62f, 0.96f, 0.76f)));
                card.Add(header);

                Label pitch = CreateStyledLabel(11, new Color(0.80f, 0.86f, 0.84f), text: Loc.Get(c.PitchKey));
                pitch.style.whiteSpace = WhiteSpace.Normal;
                pitch.style.marginTop = 4;
                card.Add(pitch);
                _phoneContent.Add(card);
            }

            // Resumo de cepas + seleção rápida
            IReadOnlyList<StrainSpec> strains = EdiblesAndStrainsRules.AllStrains;
            for (int i = 0; i < strains.Count; i++)
            {
                StrainSpec sp = strains[i];
                CannabisStrainId captured = sp.Id;
                bool active = w.Storage.SelectedPlantStrain == captured;
                PrimaryInputKind seedKind = StorageShelfAndInventoryRules.SeedInputForStrain(captured);
                int seedQty = w.Storage.GetPrimaryCount(seedKind);
                int pkgQty = CountPackagedByStrainAndKind(w.Batches, ProductKind.FlowerPack, captured);

                var card = CreateCardContainer(highlighted: active);
                var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
                row.Add(UiIconRegistry.CreateIconImage(UiIconRegistry.GetProductIcon(ProductKind.FlowerPack, captured), 32f, 8f));
                var col = new VisualElement { style = { flexDirection = FlexDirection.Column, flexShrink = 1 } };
                col.Add(CreateStyledLabel(12, new Color(0.95f, 0.96f, 0.98f), bold: true, text: Loc.Get(sp.NameKey)));
                col.Add(CreateStyledLabel(10, new Color(0.68f, 0.92f, 0.76f), text: Loc.Format("phone.products.seeds_stock", seedQty, pkgQty)));
                row.Add(col);
                card.Add(row);

                card.Add(CreateCardDivider());
                Button selBtn = CreateActionButton(
                    Loc.Get(active ? "shop.underground.active_strain" : "shop.underground.select_strain"),
                    () => roomController.SelectPlantStrain(captured));
                StyleToggleButton(selBtn, active);
                card.Add(selBtn);
                _phoneContent.Add(card);
            }
        }

        // App 6: Engenhocas (Portas IN/OUT, Gotejador de Cobre em Vasos, Recarga de Filtro de Carvão)
        void BuildPhoneAutomationApp(BasementWorldState w)
        {
            AutomationState auto = w.Automation ?? new AutomationState();
            int dripperStock = w.Storage != null ? w.Storage.GetOwnedFurnitureCount(BasementItemKind.CopperDripper) : 0;
            int charcoalStock = w.Storage != null ? w.Storage.GetPrimaryCount(PrimaryInputKind.CharcoalRefill) : 0;
            int activeDrippers = auto.DripperPotInstanceIds != null ? auto.DripperPotInstanceIds.Count : 0;
            int transitCount = auto.TransitItems != null ? auto.TransitItems.Count : 0;

            var guideCard = CreateCardContainer(highlighted: true);
            guideCard.Add(CreateStyledLabel(12, new Color(0.62f, 0.92f, 0.98f), bold: true, text: Loc.Get("phone.auto.title")));
            Label guideTxt = CreateStyledLabel(10, new Color(0.82f, 0.88f, 0.94f), text: Loc.Get("phone.auto.ports_guide"));
            guideTxt.style.whiteSpace = WhiteSpace.Normal;
            guideTxt.style.marginTop = 3;
            guideCard.Add(guideTxt);

            Label sumTxt = CreateStyledLabel(10, new Color(0.96f, 0.86f, 0.56f), bold: true,
                text: Loc.Format("phone.auto.summary", activeDrippers, transitCount, dripperStock, charcoalStock));
            sumTxt.style.whiteSpace = WhiteSpace.Normal;
            sumTxt.style.marginTop = 5;
            guideCard.Add(sumTxt);
            _phoneContent.Add(guideCard);

            // Seção Vasos & Gotejadores de Cobre (0W)
            Label potsHdr = CreateStyledLabel(11, new Color(0.62f, 0.94f, 0.74f), bold: true, text: Loc.Get("phone.auto.pots_title"));
            potsHdr.style.marginBottom = 4;
            _phoneContent.Add(potsHdr);

            if (w.Pots == null || w.Pots.Count == 0)
            {
                var emptyCard = CreateCardContainer();
                emptyCard.Add(CreateStyledLabel(10, new Color(0.76f, 0.80f, 0.86f), text: Loc.Get("phone.auto.no_pots")));
                _phoneContent.Add(emptyCard);
            }
            else
            {
                for (int i = 0; i < w.Pots.Count; i++)
                {
                    PotStationState pot = w.Pots[i];
                    int potId = pot.InstanceId;
                    bool hasDripper = auto.DripperPotInstanceIds != null && auto.DripperPotInstanceIds.Contains(potId);

                    var potCard = CreateCardContainer(highlighted: hasDripper);
                    var row = CreateCardHeaderRow();
                    var left = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
                    left.Add(UiIconRegistry.CreateIconImage(UiIconRegistry.GetFurnitureIcon(BasementItemKind.CopperDripper), 22f, 6f));
                    left.Add(CreateStyledLabel(11, new Color(0.94f, 0.95f, 0.98f), bold: true, text: Loc.Format("phone.auto.pot_label", potId)));
                    row.Add(left);

                    if (hasDripper)
                    {
                        row.Add(CreatePillBadge(Loc.Get("phone.auto.dripper_active"), new Color(0.16f, 0.36f, 0.24f), new Color(0.58f, 0.98f, 0.70f)));
                    }
                    else
                    {
                        Button attachBtn = CreateActionButton(Loc.Get("phone.auto.attach_dripper_btn"),
                            () => roomController.TryAttachCopperDripperToPot(potId));
                        attachBtn.style.fontSize = 10;
                        attachBtn.SetEnabled(dripperStock > 0);
                        row.Add(attachBtn);
                    }

                    potCard.Add(row);
                    _phoneContent.Add(potCard);
                }
            }

            // Seção Filtros de Carvão & Recarga
            Label filtersHdr = CreateStyledLabel(11, new Color(0.96f, 0.84f, 0.56f), bold: true, text: Loc.Get("phone.auto.filters_title"));
            filtersHdr.style.marginTop = 6;
            filtersHdr.style.marginBottom = 4;
            _phoneContent.Add(filtersHdr);

            int filterCount = 0;
            if (w.PlacedItems != null)
            {
                for (int i = 0; i < w.PlacedItems.Count; i++)
                {
                    PlacedFurnitureItem item = w.PlacedItems[i];
                    if (!string.Equals(item.ItemId, "carbon_filter", StringComparison.Ordinal))
                        continue;

                    filterCount++;
                    int filterId = item.InstanceId;
                    int charges = AutomationState.DefaultCarbonFilterCharges;
                    if (auto.FilterRefillChargesByInstanceId != null
                        && auto.FilterRefillChargesByInstanceId.TryGetValue(filterId, out int stored))
                    {
                        charges = stored;
                    }
                    bool depleted = charges <= 0;

                    var fCard = CreateCardContainer(highlighted: depleted);
                    var row = CreateCardHeaderRow();
                    var left = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexShrink = 1 } };
                    left.Add(UiIconRegistry.CreateIconImage(UiIconRegistry.GetFurnitureIcon(BasementItemKind.CarbonFilter), 22f, 6f));
                    left.Add(CreateStyledLabel(11, depleted ? new Color(1.0f, 0.56f, 0.46f) : new Color(0.94f, 0.95f, 0.98f), bold: true,
                        text: Loc.Format("phone.auto.filter_label", filterId, charges, AutomationState.DefaultCarbonFilterCharges)));
                    row.Add(left);

                    if (depleted)
                        row.Add(CreatePillBadge(Loc.Get("phone.auto.filter_low"), new Color(0.38f, 0.16f, 0.16f), new Color(1.0f, 0.62f, 0.54f)));

                    Button refillBtn = CreateActionButton(Loc.Get("phone.auto.refill_filter_btn"),
                        () => roomController.TryRefillCarbonFilter(filterId));
                    refillBtn.style.fontSize = 10;
                    refillBtn.SetEnabled(charcoalStock > 0 && charges < AutomationState.DefaultCarbonFilterCharges);
                    row.Add(refillBtn);

                    fCard.Add(row);
                    _phoneContent.Add(fCard);
                }
            }

            if (filterCount == 0)
            {
                var noFilterCard = CreateCardContainer();
                Label nfLbl = CreateStyledLabel(10, new Color(0.76f, 0.80f, 0.86f), text: Loc.Get("phone.auto.no_filters"));
                nfLbl.style.whiteSpace = WhiteSpace.Normal;
                noFilterCard.Add(nfLbl);
                _phoneContent.Add(noFilterCard);
            }
        }

        // App 7: Grimório (Atalho para o Grimório Contínuo)
        void BuildPhoneGrimoireApp(BasementWorldState w)
        {
            GlobalUpgradeState upg = w.GlobalUpgrades ?? new GlobalUpgradeState();
            int totalLv = 0;
            for (int i = 0; i < GlobalUpgradeState.CategoryCount; i++)
                totalLv += upg.GetLevel((GlobalUpgradeCategory)i);

            var card = CreateCardContainer(highlighted: true);
            card.Add(CreateStyledLabel(13, new Color(0.92f, 0.78f, 1.0f), bold: true, text: Loc.Get("grimoire.continuous.title")));
            Label sum = CreateStyledLabel(11, new Color(0.84f, 0.88f, 0.96f),
                text: Loc.Format("phone.grimoire.summary", upg.ReputationPoints, upg.ReputationCap, totalLv));
            sum.style.marginTop = 4;
            card.Add(sum);

            Label sub = CreateStyledLabel(10, new Color(0.76f, 0.84f, 0.90f), text: Loc.Get("grimoire.continuous.subtitle"));
            sub.style.whiteSpace = WhiteSpace.Normal;
            sub.style.marginTop = 4;
            card.Add(sub);

            card.Add(CreateCardDivider());
            Button openBtn = CreateActionButton(Loc.Get("phone.grimoire.open_full"), () =>
            {
                _isGrimoireOpen = !_isGrimoireOpen;
                RefreshAllUi();
            });
            openBtn.style.backgroundColor = new Color(0.38f, 0.22f, 0.56f);
            card.Add(openBtn);
            _phoneContent.Add(card);
        }

        // App 8: Mapa & Rádio (Destinos 3D + Mapa 2: Adega de Cogumelos Rep 100/100 + Fita Lo-Fi + Estatísticas)
        void BuildPhoneMapAndRadioApp(BasementWorldState w)
        {
            _phoneContent.Add(CreateStyledLabel(12, new Color(0.96f, 0.88f, 0.62f), bold: true, text: Loc.Get("phone.map.title")));

            int heatPct = Mathf.RoundToInt(Mathf.Clamp01(w.StreetHeat01) * 100f);
            Label heatLbl = CreateStyledLabel(11, heatPct >= 60 ? new Color(1.0f, 0.54f, 0.42f) : new Color(0.62f, 0.92f, 0.72f),
                text: Loc.Format("phone.map.heat_status", heatPct));
            heatLbl.style.marginTop = 3;
            heatLbl.style.marginBottom = 6;
            _phoneContent.Add(heatLbl);

            AddMapVenueRow(RoomCameraViewMode.Basement, Loc.Get("phone.map.venue.basement"), 0f);
            AddMapVenueRow(RoomCameraViewMode.RainyAlley, Loc.Get("phone.map.venue.alley"), w.Landlord != null ? w.Landlord.AlleyCooldownSeconds : 0f);
            AddMapVenueRow(RoomCameraViewMode.NightPlaza, Loc.Get("phone.map.venue.plaza"), w.Landlord != null ? w.Landlord.PlazaCooldownSeconds : 0f);
            AddMapVenueRow(RoomCameraViewMode.ConvenienceStore, Loc.Get("phone.map.venue.convenience"), 0f);
            AddMapVenueRow(RoomCameraViewMode.HardwareShop, Loc.Get("phone.map.venue.hardware"), 0f);
            AddMapVenueRow(RoomCameraViewMode.UndergroundShop, Loc.Get("phone.map.venue.underground"), 0f);

            // Card do Mapa 2: Adega de Cogumelos (Rep 100/100)
            int rep = w.GlobalUpgrades != null ? w.GlobalUpgrades.ReputationPoints : 0;
            int repCap = w.GlobalUpgrades != null ? Math.Max(1, w.GlobalUpgrades.ReputationCap) : GlobalUpgradeState.DefaultBasementReputationCap;
            bool cellarReady = rep >= repCap;

            var nextMapCard = CreateCardContainer(highlighted: cellarReady);
            var nmHdr = CreateCardHeaderRow();
            nmHdr.Add(CreateStyledLabel(12, cellarReady ? new Color(1.0f, 0.88f, 0.40f) : new Color(0.86f, 0.82f, 0.96f), bold: true,
                text: Loc.Get("phone.map.next_map_title")));
            nmHdr.Add(CreatePillBadge(
                Loc.Format("hud.rep_badge", rep, repCap),
                cellarReady ? new Color(0.36f, 0.26f, 0.10f) : new Color(0.20f, 0.18f, 0.30f),
                cellarReady ? new Color(1.0f, 0.88f, 0.40f) : new Color(0.84f, 0.78f, 1.0f)));
            nextMapCard.Add(nmHdr);

            Label nmDesc = CreateStyledLabel(10, cellarReady ? new Color(0.96f, 0.90f, 0.62f) : new Color(0.76f, 0.80f, 0.88f),
                text: Loc.Format(cellarReady ? "phone.map.next_map_ready" : "phone.map.next_map_locked", rep, repCap));
            nmDesc.style.whiteSpace = WhiteSpace.Normal;
            nmDesc.style.marginTop = 3;
            nextMapCard.Add(nmDesc);
            _phoneContent.Add(nextMapCard);

            // Seletor de Fita Lo-Fi
            var tapeCard = CreateCardContainer();
            tapeCard.Add(CreateStyledLabel(12, new Color(0.96f, 0.88f, 0.62f), bold: true, text: Loc.Get("menu.radio_tape")));
            tapeCard.Add(CreateCardDivider());

            int currentTape = roomController.Audio != null ? roomController.Audio.CurrentTapeIndex : 0;
            for (int t = 0; t < 3; t++)
            {
                int captured = t;
                Button tb = CreateActionButton(Loc.Get($"menu.tape.{t + 1}"), () =>
                {
                    roomController.Audio?.SelectTape(captured);
                    RefreshAllUi();
                });
                tb.style.marginBottom = 4;
                StyleToggleButton(tb, currentTape == t);
                tapeCard.Add(tb);
            }
            _phoneContent.Add(tapeCard);

            // Estatísticas da safra
            var statsCard = CreateCardContainer();
            statsCard.Add(CreateStyledLabel(12, new Color(0.68f, 0.88f, 0.98f), bold: true, text: Loc.Get("phone.radio.stats_title")));
            string bestGrade = Loc.Get(GrimoirePrestigeRules.LocalizationKeyForGrade(roomController.BestManualGradeAchieved));
            Label body = CreateStyledLabel(
                11,
                new Color(0.82f, 0.86f, 0.92f),
                text: Loc.Format("phone.radio.stats_body", bestGrade, w.TotalOrdersDelivered, Loc.Money(w.RunNetWorthEarnedDollars)));
            body.style.whiteSpace = WhiteSpace.Normal;
            body.style.marginTop = 4;
            statsCard.Add(body);
            _phoneContent.Add(statsCard);
        }

        void AddMapVenueRow(RoomCameraViewMode mode, string title, float cooldownSec)
        {
            bool here = roomController.ActiveViewMode == mode;
            var card = CreateCardContainer(highlighted: here);
            var row = CreateCardHeaderRow();
            var left = new VisualElement { style = { flexDirection = FlexDirection.Column, flexShrink = 1 } };
            left.Add(CreateStyledLabel(12, new Color(0.94f, 0.95f, 0.98f), bold: true, text: title));
            if (cooldownSec > 0.1f)
                left.Add(CreateStyledLabel(10, new Color(1.0f, 0.64f, 0.42f), text: Loc.Format("phone.map.cooldown_label", Mathf.CeilToInt(cooldownSec))));
            row.Add(left);

            Button goBtn = CreateActionButton(
                Loc.Get(here ? "phone.map.here" : "phone.map.go"),
                () => roomController.SetViewMode(mode));
            goBtn.SetEnabled(!here);
            row.Add(goBtn);
            card.Add(row);
            _phoneContent.Add(card);
        }

        // =====================================================================
        // HELPERS DE CHAVES, ESTRELAS, NOTAS E COMPONENTES VISUAIS CARBON
        // =====================================================================
        static CityClientId ResolveClientIdFromNameKey(string clientNameKey)
        {
            if (string.IsNullOrEmpty(clientNameKey))
                return CityClientId.Maya;

            if (clientNameKey.Contains(".2.", StringComparison.Ordinal) || clientNameKey.Contains("leo", StringComparison.OrdinalIgnoreCase))
                return CityClientId.Leo;
            if (clientNameKey.Contains(".3.", StringComparison.Ordinal) || clientNameKey.Contains("clarice", StringComparison.OrdinalIgnoreCase))
                return CityClientId.Clarice;
            if (clientNameKey.Contains(".4.", StringComparison.Ordinal) || clientNameKey.Contains("bruno", StringComparison.OrdinalIgnoreCase))
                return CityClientId.ChefBruno;
            if (clientNameKey.Contains(".5.", StringComparison.Ordinal) || clientNameKey.Contains("sombra", StringComparison.OrdinalIgnoreCase))
                return CityClientId.Sombra;
            return CityClientId.Maya;
        }

        static string FormatStars(int stars)
        {
            int filled = Mathf.Clamp(stars, 1, ClientLoyaltyState.MaxStars);
            return new string('★', filled) + new string('☆', ClientLoyaltyState.MaxStars - filled);
        }

        static string GetClientNameKey(CityClientId client) => client switch
        {
            CityClientId.Maya => "client.maya.name",
            CityClientId.Leo => "client.leo.name",
            CityClientId.Clarice => "client.clarice.name",
            CityClientId.ChefBruno => "client.bruno.name",
            _ => "client.sombra.name",
        };

        static string GetClientRoleKey(CityClientId client) => client switch
        {
            CityClientId.Maya => "client.maya.role",
            CityClientId.Leo => "client.leo.role",
            CityClientId.Clarice => "client.clarice.role",
            CityClientId.ChefBruno => "client.bruno.role",
            _ => "client.sombra.role",
        };

        static string GetCollectibleNameKey(CollectibleId id) => id switch
        {
            CollectibleId.VinylGolden => "collectible.vinyl_golden.name",
            CollectibleId.VintageLantern => "collectible.vintage_lantern.name",
            CollectibleId.MasterKey => "collectible.master_key.name",
            CollectibleId.CopperSpatula => "collectible.copper_spatula.name",
            CollectibleId.GeneticVial => "collectible.genetic_vial.name",
            _ => "collectible.legend_plaque.name",
        };

        static string GetCollectibleDescKey(CollectibleId id) => id switch
        {
            CollectibleId.VinylGolden => "collectible.vinyl_golden.desc",
            CollectibleId.VintageLantern => "collectible.vintage_lantern.desc",
            CollectibleId.MasterKey => "collectible.master_key.desc",
            CollectibleId.CopperSpatula => "collectible.copper_spatula.desc",
            CollectibleId.GeneticVial => "collectible.genetic_vial.desc",
            _ => "collectible.legend_plaque.desc",
        };

        static string GetOddJobNameKey(OddJobKind kind) => kind switch
        {
            OddJobKind.FoodTruckShift => "job.food_truck.name",
            OddJobKind.AlleyCourier => "job.alley_courier.name",
            _ => "job.convenience_restock.name",
        };

        static string GetOddJobDescKey(OddJobKind kind) => kind switch
        {
            OddJobKind.FoodTruckShift => "job.food_truck.desc",
            OddJobKind.AlleyCourier => "job.alley_courier.desc",
            _ => "job.convenience_restock.desc",
        };

        static string GetUpgradeCategoryNameKey(GlobalUpgradeCategory cat) => cat switch
        {
            GlobalUpgradeCategory.Pots => "grimoire.upgrade.pots.name",
            GlobalUpgradeCategory.UvLamps => "grimoire.upgrade.uv.name",
            GlobalUpgradeCategory.Exhaust => "grimoire.upgrade.exhaust.name",
            GlobalUpgradeCategory.InfusionAndPacking => "grimoire.upgrade.infusion.name",
            GlobalUpgradeCategory.Automation => "grimoire.upgrade.automation.name",
            _ => "grimoire.upgrade.breaker.name",
        };

        static string GetUpgradeCategoryDescKey(GlobalUpgradeCategory cat) => cat switch
        {
            GlobalUpgradeCategory.Pots => "grimoire.upgrade.pots.desc",
            GlobalUpgradeCategory.UvLamps => "grimoire.upgrade.uv.desc",
            GlobalUpgradeCategory.Exhaust => "grimoire.upgrade.exhaust.desc",
            GlobalUpgradeCategory.InfusionAndPacking => "grimoire.upgrade.infusion.desc",
            GlobalUpgradeCategory.Automation => "grimoire.upgrade.automation.desc",
            _ => "grimoire.upgrade.breaker.desc",
        };

        static string GetGradeShortCode(CraftGrade grade) => grade switch
        {
            CraftGrade.E => "E",
            CraftGrade.D => "D",
            CraftGrade.C => "C",
            CraftGrade.B => "B",
            CraftGrade.A => "A",
            CraftGrade.S => "S",
            _ => "S+",
        };

        static Color GetGradeAccentColor(CraftGrade grade) => grade switch
        {
            CraftGrade.E => new Color(0.80f, 0.78f, 0.72f),
            CraftGrade.D => new Color(0.92f, 0.74f, 0.44f),
            CraftGrade.C => new Color(0.56f, 0.90f, 0.62f),
            CraftGrade.B => new Color(0.46f, 0.84f, 0.98f),
            CraftGrade.A => new Color(0.84f, 0.66f, 1.00f),
            CraftGrade.S => new Color(1.00f, 0.84f, 0.34f),
            _ => new Color(1.00f, 0.62f, 0.90f),
        };

        static bool IsSeedInput(PrimaryInputKind kind) =>
            kind == PrimaryInputKind.SeedBrisaVerde
            || kind == PrimaryInputKind.SeedNevoaRoxa
            || kind == PrimaryInputKind.SeedAmbarLoFi;

        static CannabisStrainId StrainForSeedInput(PrimaryInputKind kind) => kind switch
        {
            PrimaryInputKind.SeedNevoaRoxa => CannabisStrainId.NevoaRoxa,
            PrimaryInputKind.SeedAmbarLoFi => CannabisStrainId.AmbarLoFi,
            _ => CannabisStrainId.BrisaVerde,
        };

        static int CountMatchingPacksForOrder(IReadOnlyList<ProductBatch> batches, ClientPhoneOrder ord)
        {
            int count = 0;
            for (int i = 0; i < batches.Count; i++)
            {
                ProductBatch b = batches[i];
                if (b.Stage != BatchStage.Packaged)
                    continue;
                if (ord.RequiresExactStrain && b.Strain != ord.PreferredStrain)
                    continue;
                count++;
            }
            return count;
        }

        static int CountPackagedByStrainAndKind(IReadOnlyList<ProductBatch> batches, ProductKind kind, CannabisStrainId strain)
        {
            int count = 0;
            for (int i = 0; i < batches.Count; i++)
            {
                if (batches[i].Stage == BatchStage.Packaged && batches[i].Kind == kind && batches[i].Strain == strain)
                    count++;
            }
            return count;
        }

        static void SetBorder(VisualElement el, float width, Color color)
        {
            el.style.borderTopWidth = width;
            el.style.borderBottomWidth = width;
            el.style.borderLeftWidth = width;
            el.style.borderRightWidth = width;
            el.style.borderTopColor = color;
            el.style.borderBottomColor = color;
            el.style.borderLeftColor = color;
            el.style.borderRightColor = color;
        }

        static void SetRadius(VisualElement el, float radius)
        {
            el.style.borderTopLeftRadius = radius;
            el.style.borderTopRightRadius = radius;
            el.style.borderBottomLeftRadius = radius;
            el.style.borderBottomRightRadius = radius;
        }

        static VisualElement CreateCardContainer(bool highlighted = false)
        {
            var card = new VisualElement();
            card.style.backgroundColor = highlighted
                ? new Color(0.14f, 0.18f, 0.21f, 0.97f)
                : new Color(0.14f, 0.15f, 0.19f, 0.96f);
            card.style.paddingLeft = 10;
            card.style.paddingRight = 10;
            card.style.paddingTop = 9;
            card.style.paddingBottom = 9;
            card.style.marginBottom = 8;
            Color hairline = highlighted
                ? new Color(0.36f, 0.78f, 0.56f, 0.38f)
                : new Color(1f, 1f, 1f, 0.08f);
            SetBorder(card, 1f, hairline);
            SetRadius(card, 6f);
            return card;
        }

        static VisualElement CreateCardHeaderRow()
        {
            return new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    justifyContent = Justify.SpaceBetween,
                    alignItems = Align.Center,
                    flexWrap = Wrap.Wrap,
                },
            };
        }

        static VisualElement CreateCardDivider()
        {
            return new VisualElement
            {
                style =
                {
                    height = 1f,
                    backgroundColor = new Color(1f, 1f, 1f, 0.06f),
                    marginTop = 7f,
                    marginBottom = 7f,
                },
            };
        }

        static Label CreatePillBadge(string text, Color bg, Color fg)
        {
            var pill = new Label(text);
            pill.style.fontSize = 10;
            pill.style.color = fg;
            pill.style.backgroundColor = bg;
            pill.style.paddingLeft = 6;
            pill.style.paddingRight = 6;
            pill.style.paddingTop = 2;
            pill.style.paddingBottom = 2;
            SetRadius(pill, 4f);
            return pill;
        }

        static Label CreateStyledLabel(int fontSize, Color color, bool bold = false, string text = "")
        {
            var lbl = new Label(text);
            lbl.style.fontSize = fontSize;
            lbl.style.color = color;
            if (bold)
                lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            return lbl;
        }

        static Button CreateActionButton(string text, Action onClick)
        {
            var btn = new Button(onClick) { text = text };
            btn.style.backgroundColor = new Color(0.21f, 0.23f, 0.30f);
            btn.style.color = new Color(0.96f, 0.94f, 0.90f);
            btn.style.marginRight = 5;
            btn.style.paddingLeft = 8;
            btn.style.paddingRight = 8;
            btn.style.paddingTop = 4;
            btn.style.paddingBottom = 4;
            SetBorder(btn, 1f, new Color(1f, 1f, 1f, 0.10f));
            SetRadius(btn, 5f);
            return btn;
        }

        static Button CreateCompactTopButton(string text, Action onClick)
        {
            Button btn = CreateActionButton(text, onClick);
            btn.style.fontSize = 10;
            btn.style.marginRight = 3;
            btn.style.paddingLeft = 5;
            btn.style.paddingRight = 5;
            btn.style.paddingTop = 3;
            btn.style.paddingBottom = 3;
            return btn;
        }

        static int CountStage(IReadOnlyList<ProductBatch> batches, BatchStage stage)
        {
            int count = 0;
            for (int i = 0; i < batches.Count; i++)
            {
                if (batches[i].Stage == stage)
                    count++;
            }
            return count;
        }

        static int CountDedicatedStage(IReadOnlyList<ProductBatch> batches, BatchStage stage)
        {
            int count = 0;
            for (int i = 0; i < batches.Count; i++)
            {
                if (!batches[i].StoredInGeneralShelf && batches[i].Stage == stage)
                    count++;
            }
            return count;
        }
    }
}
