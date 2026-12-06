using System;
using System.Collections.Generic;
using JogoIncremental.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace JogoIncremental
{
    /// <summary>
    /// Interface UI Toolkit "Alquimista Urbano Lo-Fi" — Marco 4 (Domínio Carbon + Neon):
    /// - Header compacto em 3 faixas: TopBar (Caixa/Relógio/Risco/Navegação) + NeedsBar + StockBar minimalista (4 pílulas c/ PNGs + Estante Geral);
    /// - Popover detalhado de estoque com ícones PNG 3D/Flow e sem bypass inline de compra de sementes;
    /// - Celular Schedule I (ALQ-OS) com barra de status, Grade 4×2 de Apps (8 apps funcionais) e Contra-Proposta/Recusa em Mensagens;
    /// - Lojas 3D (Conveniência 24h, Loja de Móveis p/ inventário, Ponto Underground com contato Kael);
    /// - Modo Construção The Sims com 4 ferramentas (Inventário / Mover / Guardar / Vender) + faixa horizontal compacta com ícones 3D e badges xN;
    /// - Zero faixas laterais (border-left accent stripes) em todos os cards!
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class BasementHudController : MonoBehaviour
    {
        [SerializeField] BasementRoomController roomController;

        UIDocument _uiDoc;
        VisualElement _root;

        // Barra Superior (Linha 1)
        Label _moneyLabel;
        Label _clockLabel;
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

        // Linha 3: Barra Minimalista de Estoque (4 pílulas clicáveis) + Popover
        readonly Button[] _categoryPillBtns = new Button[4];
        readonly Label[] _categoryPillCountLabels = new Label[4];
        VisualElement _storagePopover;
        Label _storagePopoverTitle;
        VisualElement _storagePopoverBody;
        StorageCategory? _openStorageCategory;

        // Linha 2: Barra de Necessidades Cozy
        VisualElement _energyFill;
        VisualElement _hungerFill;
        VisualElement _funFill;
        Label _energyPctLabel;
        Label _hungerPctLabel;
        Label _funPctLabel;
        Label _moodStatusLabel;
        Label _toastBanner;
        Button _sleepNightBtn;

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

        // Grimório Vivo
        VisualElement _grimoireDrawer;
        Label _grimoireHeaderLabel;
        Button _prestigeActionBtn;
        VisualElement _grimoireTalentsContainer;
        bool _isGrimoireOpen;

        // Celular Schedule I (ALQ-OS)
        VisualElement _phoneDrawer;
        Label _phoneStatusTimeLabel;
        Label _phoneStatusCashLabel;
        Label _phoneStatusHeatLabel;
        VisualElement _phoneAppHeaderBar;
        Label _phoneAppHeaderTitle;
        VisualElement _phoneContent;
        bool _isPhoneOpen = true;
        string _activePhoneApp; // null/empty = Home 4x2

        // Card de Chat com o Operador
        VisualElement _operatorChatCard;
        Label _operatorChatTitle;
        Label _operatorChatBody;
        bool _operatorChatShowingStatus;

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

            UpdatePointerBlockingAndModalInput();
            RefreshModalLiveHeader();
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
                          || IsPointInVisibleElement(_operatorChatCard, panelPos)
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
            // 1. LINHA 1 — BARRA SUPERIOR (CAIXA + RELÓGIO + RISCO + NAVEGAÇÃO)
            // =====================================================================
            var topBar = new VisualElement();
            topBar.style.flexDirection = FlexDirection.Row;
            topBar.style.alignItems = Align.Center;
            topBar.style.justifyContent = Justify.SpaceBetween;
            topBar.style.height = 46;
            topBar.style.paddingLeft = 12;
            topBar.style.paddingRight = 12;
            topBar.style.backgroundColor = new Color(0.09f, 0.09f, 0.12f, 0.96f);
            topBar.style.borderBottomWidth = 1;
            topBar.style.borderBottomColor = new Color(0.82f, 0.54f, 0.26f, 0.55f);

            var leftCluster = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexShrink = 0 } };
            _moneyLabel = CreateStyledLabel(15, new Color(0.98f, 0.82f, 0.42f), bold: true);
            _moneyLabel.style.marginRight = 8;
            _clockLabel = CreatePillBadge("Dia 1 • 21:00", new Color(0.16f, 0.18f, 0.25f), new Color(0.84f, 0.90f, 0.98f));
            _clockLabel.style.fontSize = 11;
            _clockLabel.style.marginRight = 8;
            _riskBadgeLabel = CreateStyledLabel(11, new Color(0.45f, 0.90f, 0.62f), bold: true);
            leftCluster.Add(_moneyLabel);
            leftCluster.Add(_clockLabel);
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
            // 2. LINHA 2 — NECESSIDADES COZY + DORMIR ATÉ A NOITE + HUMOR/GELADEIRA
            // =====================================================================
            var needsBar = new VisualElement();
            needsBar.style.flexDirection = FlexDirection.Row;
            needsBar.style.alignItems = Align.Center;
            needsBar.style.justifyContent = Justify.SpaceBetween;
            needsBar.style.height = 40;
            needsBar.style.paddingLeft = 12;
            needsBar.style.paddingRight = 12;
            needsBar.style.backgroundColor = new Color(0.08f, 0.09f, 0.12f, 0.92f);
            needsBar.style.borderBottomWidth = 1;
            needsBar.style.borderBottomColor = new Color(1f, 1f, 1f, 0.06f);

            var metersRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            metersRow.Add(CreateNeedMeterWidget(Loc.Get("needs.energy"), new Color(0.95f, 0.76f, 0.28f), out _energyFill, out _energyPctLabel));
            metersRow.Add(CreateNeedMeterWidget(Loc.Get("needs.hunger"), new Color(0.36f, 0.86f, 0.54f), out _hungerFill, out _hungerPctLabel));
            metersRow.Add(CreateNeedMeterWidget(Loc.Get("needs.fun"), new Color(0.42f, 0.78f, 0.98f), out _funFill, out _funPctLabel));

            _sleepNightBtn = CreateActionButton(Loc.Get("bed.sleep_night_btn"), () => roomController?.TrySleepUntilNextNight());
            _sleepNightBtn.style.fontSize = 10;
            _sleepNightBtn.style.paddingTop = 2;
            _sleepNightBtn.style.paddingBottom = 2;
            _sleepNightBtn.style.backgroundColor = new Color(0.24f, 0.20f, 0.36f);
            metersRow.Add(_sleepNightBtn);

            _moodStatusLabel = CreateStyledLabel(11, new Color(0.62f, 0.92f, 0.74f), bold: true);

            needsBar.Add(metersRow);
            needsBar.Add(_moodStatusLabel);
            _root.Add(needsBar);

            // =====================================================================
            // 3. LINHA 3 — BARRA MINIMALISTA DE ESTOQUE (4 PÍLULAS C/ ÍCONES PNG)
            // =====================================================================
            var stockBar = new VisualElement();
            stockBar.style.flexDirection = FlexDirection.Row;
            stockBar.style.alignItems = Align.Center;
            stockBar.style.height = 34;
            stockBar.style.paddingLeft = 12;
            stockBar.style.paddingRight = 12;
            stockBar.style.backgroundColor = new Color(0.08f, 0.09f, 0.12f, 0.90f);
            stockBar.style.borderBottomWidth = 1;
            stockBar.style.borderBottomColor = new Color(0.82f, 0.54f, 0.26f, 0.40f);

            stockBar.Add(CreateStorageCategoryPill(StorageCategory.PrimaryInputs, new Color(0.92f, 0.68f, 0.28f)));
            stockBar.Add(CreateStorageCategoryPill(StorageCategory.IntermediateStock, new Color(0.42f, 0.86f, 0.48f)));
            stockBar.Add(CreateStorageCategoryPill(StorageCategory.ReadyToSell, new Color(0.32f, 0.84f, 0.96f)));
            stockBar.Add(CreateStorageCategoryPill(StorageCategory.General, new Color(0.84f, 0.56f, 0.96f)));
            _root.Add(stockBar);

            // Toast Banner flutuante centralizado logo abaixo das 3 barras (nunca empurra o layout!)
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
            // 4. POPOVER DETALHADO DE CATEGORIA DE ESTANTE (AO CLICAR NA PÍLULA!)
            // =====================================================================
            _storagePopover = new VisualElement();
            _storagePopover.style.position = Position.Absolute;
            _storagePopover.style.top = 132;
            _storagePopover.style.left = 14;
            _storagePopover.style.width = 400;
            _storagePopover.style.maxHeight = 450;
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

            var popScroll = new ScrollView { style = { flexGrow = 1f, maxHeight = 380 } };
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

            // Card de Chat com o Operador (canto inferior esquerdo da área central)
            _operatorChatCard = new VisualElement();
            _operatorChatCard.style.position = Position.Absolute;
            _operatorChatCard.style.bottom = 14;
            _operatorChatCard.style.left = 16;
            _operatorChatCard.style.width = 380;
            _operatorChatCard.style.backgroundColor = new Color(0.11f, 0.13f, 0.16f, 0.98f);
            SetBorder(_operatorChatCard, 1f, new Color(0.36f, 0.84f, 0.62f, 0.58f));
            SetRadius(_operatorChatCard, 8f);
            _operatorChatCard.style.paddingLeft = 12;
            _operatorChatCard.style.paddingRight = 12;
            _operatorChatCard.style.paddingTop = 10;
            _operatorChatCard.style.paddingBottom = 10;
            _operatorChatCard.style.display = DisplayStyle.None;

            _operatorChatTitle = CreateStyledLabel(14, new Color(0.56f, 0.95f, 0.72f), bold: true);
            _operatorChatBody = CreateStyledLabel(12, new Color(0.90f, 0.92f, 0.96f));
            _operatorChatBody.style.whiteSpace = WhiteSpace.Normal;
            _operatorChatBody.style.marginTop = 6;
            _operatorChatBody.style.marginBottom = 8;

            var opBtnRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };
            opBtnRow.Add(CreateActionButton(Loc.Get("op.chat.ask_why"), () =>
            {
                _operatorChatShowingStatus = false;
                roomController?.AskOperatorWhyBlocked();
                RefreshAllUi();
            }));
            opBtnRow.Add(CreateActionButton(Loc.Get("op.chat.ask_status"), () =>
            {
                _operatorChatShowingStatus = true;
                RefreshAllUi();
            }));
            opBtnRow.Add(CreateActionButton(Loc.Get("op.chat.close"), () =>
            {
                _operatorChatShowingStatus = false;
                roomController?.CloseOperatorChat();
            }));
            _operatorChatCard.Add(_operatorChatTitle);
            _operatorChatCard.Add(_operatorChatBody);
            _operatorChatCard.Add(CreateCardDivider());
            _operatorChatCard.Add(opBtnRow);
            middleArea.Add(_operatorChatCard);

            // Gaveta do Grimório Vivo
            _grimoireDrawer = new VisualElement();
            _grimoireDrawer.style.width = 360;
            _grimoireDrawer.style.height = 470;
            _grimoireDrawer.style.backgroundColor = new Color(0.12f, 0.10f, 0.17f, 0.98f);
            SetBorder(_grimoireDrawer, 1f, new Color(0.62f, 0.44f, 0.82f, 0.55f));
            SetRadius(_grimoireDrawer, 8f);
            _grimoireDrawer.style.paddingLeft = 12;
            _grimoireDrawer.style.paddingRight = 12;
            _grimoireDrawer.style.paddingTop = 10;
            _grimoireDrawer.style.paddingBottom = 10;
            _grimoireDrawer.style.marginRight = 12;
            _grimoireDrawer.style.display = DisplayStyle.None;

            _grimoireDrawer.Add(CreateStyledLabel(16, new Color(0.92f, 0.78f, 1.0f), bold: true, text: Loc.Get("ui.grimoire")));
            _grimoireHeaderLabel = CreateStyledLabel(12, new Color(0.82f, 0.86f, 0.94f));
            _grimoireHeaderLabel.style.marginTop = 4;
            _grimoireHeaderLabel.style.marginBottom = 8;
            _grimoireDrawer.Add(_grimoireHeaderLabel);

            _prestigeActionBtn = CreateActionButton("", () => roomController?.TryExecutePrestige(out _));
            _prestigeActionBtn.style.backgroundColor = new Color(0.45f, 0.24f, 0.62f);
            _prestigeActionBtn.style.marginBottom = 10;
            _grimoireDrawer.Add(_prestigeActionBtn);

            var grimScroll = new ScrollView { style = { flexGrow = 1f } };
            _grimoireTalentsContainer = grimScroll.contentContainer;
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
            _convenienceDrawer.style.width = 365;
            _convenienceDrawer.style.height = 470;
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
            // GAVETA DA LOJA DE MÓVEIS & FERRAGENS (THE SIMS BUILD INVENTORY)
            // =====================================================================
            _hardwareShopDrawer = new VisualElement();
            _hardwareShopDrawer.style.width = 385;
            _hardwareShopDrawer.style.height = 470;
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
            _undergroundShopDrawer.style.width = 385;
            _undergroundShopDrawer.style.height = 470;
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

            _buildHintLabel = CreateStyledLabel(11, new Color(0.75f, 0.92f, 0.80f), text: Loc.Get("hud.build_hint"));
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
            _buildItemsScroll.style.height = 88;
            _buildItemsScroll.style.marginTop = 5;
            _buildItemsRow = _buildItemsScroll.contentContainer;
            _buildItemsRow.style.flexDirection = FlexDirection.Row;
            _buildItemsRow.style.alignItems = Align.Center;
            _buildToolbar.Add(_buildItemsScroll);
            _root.Add(_buildToolbar);

            // Popover por cima da área central
            _root.Add(_storagePopover);

            // =====================================================================
            // 7. OVERLAY DE PAUSA & OPÇÕES (ESC)
            // =====================================================================
            BuildPauseOverlay();
            _root.Add(_pauseOverlay);
        }

        void BuildPhoneShell()
        {
            _phoneDrawer = new VisualElement();
            _phoneDrawer.style.width = 368;
            _phoneDrawer.style.height = 470;
            _phoneDrawer.style.maxHeight = 470;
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

            _phoneStatusTimeLabel = CreateStyledLabel(11, new Color(0.96f, 0.96f, 0.98f), bold: true, text: "21:00");

            var rightStatus = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            _phoneStatusCashLabel = CreateStyledLabel(10, new Color(0.98f, 0.84f, 0.46f), bold: true, text: "$150");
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

            string phaseTxt = Loc.Get(DayCycleAndBillsRules.GetPhaseLabelKey(w.DayCycle.CurrentPhase));
            string clockStr = DayCycleAndBillsRules.FormatClock(w.DayCycle.TimeOfDay01);
            _clockLabel.text = Loc.Format("time.day_clock", w.DayCycle.DayNumber, clockStr, phaseTxt);

            _convenienceToggleBtn.text = Loc.Get(roomController.IsInConvenienceScreen ? "ui.convenience_back_basement" : "ui.convenience_go");
            _hardwareShopToggleBtn.text = Loc.Get(roomController.IsInHardwareShopScreen ? "nav.hardware_back_basement" : "nav.hardware_btn");
            _undergroundToggleBtn.text = Loc.Get(roomController.IsInUndergroundShopScreen ? "nav.underground_back_basement" : "nav.underground_btn");
            _alleyToggleBtn.text = Loc.Get(roomController.IsInAlleyScreen ? "ui.alley_back_basement" : "ui.alley_go");
            _plazaToggleBtn.text = Loc.Get(roomController.IsInPlazaScreen ? "nav.plaza_back_basement" : "nav.plaza_btn");

            RefreshStorageCategoryPills(w);
            RefreshNeedsBar(w.PlayerNeeds);

            string toastKey = roomController.ActiveToastKey;
            bool hasToast = !string.IsNullOrEmpty(toastKey);
            _toastBanner.style.display = hasToast ? DisplayStyle.Flex : DisplayStyle.None;
            if (hasToast)
            {
                string formatted = roomController.ActiveToastFormatted;
                _toastBanner.text = !string.IsNullOrEmpty(formatted) ? formatted : Loc.Get(toastKey);
            }

            RefreshBuildToolbarState(w);

            RoomRiskSnapshot risk = roomController.LatestRisk;
            string riskKey = roomController.IsBreakerTripped
                ? "risk.breaker_tripped"
                : risk.ActiveAlert switch
                {
                    CozyRiskAlert.NeighborCurious => "risk.neighbor_curious",
                    CozyRiskAlert.StreetSpotHot => "risk.street_spot_hot",
                    _ => "risk.calm",
                };
            _riskBadgeLabel.text = Loc.Get(riskKey);
            _riskBadgeLabel.style.color = (roomController.IsBreakerTripped || risk.ActiveAlert != CozyRiskAlert.Calm)
                ? new Color(1f, 0.62f, 0.32f)
                : new Color(0.45f, 0.90f, 0.62f);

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

            // Popover detalhado de categoria de estante
            bool showStoragePop = _openStorageCategory.HasValue && !modalOpen && !roomController.IsPaused;
            _storagePopover.style.display = showStoragePop ? DisplayStyle.Flex : DisplayStyle.None;
            if (showStoragePop)
                RebuildStoragePopover(_openStorageCategory.Value, w);

            // Card de Chat com o Operador
            bool showOpChat = roomController.IsOperatorChatOpen && !modalOpen && !roomController.IsPaused;
            _operatorChatCard.style.display = showOpChat ? DisplayStyle.Flex : DisplayStyle.None;
            if (showOpChat)
                RefreshOperatorChatCard(w);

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
                // Seletor rápido da Cepa ativa para o próximo plantio
                var strainCard = CreateCardContainer(highlighted: true);
                strainCard.Add(CreateStyledLabel(12, new Color(0.96f, 0.86f, 0.56f), bold: true, text: Loc.Get("strain.selector.label")));
                var strainRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginTop = 5 } };
                IReadOnlyList<StrainSpec> strains = EdiblesAndStrainsRules.AllStrains;
                for (int s = 0; s < strains.Count; s++)
                {
                    StrainSpec sp = strains[s];
                    CannabisStrainId captured = sp.Id;
                    bool selected = w.Storage.SelectedPlantStrain == sp.Id;
                    Button sb = CreateActionButton(Loc.Get(sp.NameKey), () => roomController.SelectPlantStrain(captured));
                    if (selected)
                    {
                        sb.style.backgroundColor = new Color(0.24f, 0.46f, 0.32f);
                        SetBorder(sb, 1.5f, new Color(0.48f, 0.96f, 0.64f));
                    }
                    strainRow.Add(sb);
                }
                strainCard.Add(strainRow);
                _storagePopoverBody.Add(strainCard);

                IReadOnlyList<PrimaryInputSpec> inputs = StorageShelfAndInventoryRules.AllPrimaryInputs;
                for (int i = 0; i < inputs.Count; i++)
                {
                    PrimaryInputSpec sp = inputs[i];
                    PrimaryInputKind capturedKind = sp.Kind;
                    int qty = w.Storage.GetPrimaryCount(sp.Kind);
                    bool isSeed = IsSeedInput(sp.Kind);

                    if (isSeed)
                    {
                        // Sem bypass de compra inline de sementes: compra somente no Ponto Underground!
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

        void RefreshOperatorChatCard(BasementWorldState w)
        {
            string opName = Loc.Get("phone.crew.botanist_name");
            _operatorChatTitle.text = Loc.Format("op.chat.title", opName);

            if (_operatorChatShowingStatus)
            {
                bool hasTemplate = w.UnlockedTalents.Contains(GrimoirePrestigeRules.TalentAlchemistTemplate);
                CraftGrade cap = hasTemplate ? CraftGrade.S : CraftGrade.B;
                _operatorChatBody.text = Loc.Format(
                    "op.chat.status_body",
                    w.HiredOperatorsCount,
                    w.MaxOperatorsAllowed,
                    Loc.Get(GrimoirePrestigeRules.LocalizationKeyForGrade(cap)));
            }
            else
            {
                _operatorChatBody.text = Loc.Get(roomController.OperatorChatReplyKey);
            }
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
                _ => Loc.Get("hud.build_hint"),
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
            for (int i = 0; i < specs.Count; i++)
            {
                BasementItemSpec spec = specs[i];
                BasementItemKind captured = spec.Kind;
                int owned = w.Storage.GetOwnedFurnitureCount(captured);
                bool locked = spec.Kind == BasementItemKind.EdiblesKitchen && !w.IsBasementExpanded10x8;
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

                Label badge = CreatePillBadge(
                    locked ? "10×8" : Loc.Format("build.owned_count", owned),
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

        void RefreshNeedsBar(PlayerNeedsState needs)
        {
            if (needs == null)
                return;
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

        static VisualElement CreateNeedMeterWidget(string labelText, Color barColor, out VisualElement fillEl, out Label pctLabel)
        {
            var container = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center,
                    marginRight = 14,
                },
            };

            Label lbl = CreateStyledLabel(11, new Color(0.82f, 0.86f, 0.92f), bold: true, text: labelText);
            lbl.style.marginRight = 5;

            var bg = new VisualElement();
            bg.style.width = 70;
            bg.style.height = 10;
            bg.style.backgroundColor = new Color(0.16f, 0.18f, 0.23f);
            SetBorder(bg, 1f, new Color(1f, 1f, 1f, 0.10f));
            SetRadius(bg, 4f);

            fillEl = new VisualElement();
            fillEl.style.height = Length.Percent(100f);
            fillEl.style.width = Length.Percent(85f);
            fillEl.style.backgroundColor = barColor;
            SetRadius(fillEl, 3f);
            bg.Add(fillEl);

            pctLabel = CreateStyledLabel(10, new Color(0.76f, 0.82f, 0.88f), text: "85%");
            pctLabel.style.marginLeft = 4;
            pctLabel.style.width = 28;

            container.Add(lbl);
            container.Add(bg);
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

            // Suprimentos legítimos da Conveniência 24h (Base de Cozinha, Ziplock, Terra, Fertilizante — SEM sementes!)
            PrimaryInputKind[] legitSupplies =
            {
                PrimaryInputKind.KitchenBase,
                PrimaryInputKind.EmptyZipPouch,
                PrimaryInputKind.SoilBag,
                PrimaryInputKind.Fertilizer,
            };
            for (int i = 0; i < legitSupplies.Length; i++)
            {
                PrimaryInputKind kind = legitSupplies[i];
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

            IReadOnlyList<BasementItemSpec> specs = BasementCatalog.AllSpecs;
            for (int i = 0; i < specs.Count; i++)
            {
                BasementItemSpec spec = specs[i];
                BasementItemKind captured = spec.Kind;
                int owned = w.Storage.GetOwnedFurnitureCount(captured);
                bool locked = captured == BasementItemKind.EdiblesKitchen && !w.IsBasementExpanded10x8;
                bool canBuy = !locked && w.MoneyDollars >= spec.CostDollars;

                var card = CreateCardContainer(highlighted: canBuy);
                var header = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.SpaceBetween } };
                var left = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexShrink = 1 } };
                left.Add(UiIconRegistry.CreateIconImage(UiIconRegistry.GetFurnitureIcon(captured), 40f, 10f));

                var nameCol = new VisualElement { style = { flexDirection = FlexDirection.Column } };
                nameCol.Add(CreateStyledLabel(13, new Color(0.96f, 0.90f, 0.72f), bold: true, text: Loc.Get(spec.NameKey)));
                nameCol.Add(CreateStyledLabel(10, new Color(0.66f, 0.88f, 0.74f), text: Loc.Format("shop.hardware.owned_badge", owned)));
                left.Add(nameCol);

                header.Add(left);
                header.Add(CreatePillBadge(Loc.Money(spec.CostDollars), new Color(0.24f, 0.20f, 0.14f), new Color(0.98f, 0.84f, 0.48f)));
                card.Add(header);

                Label desc = CreateStyledLabel(11, new Color(0.78f, 0.82f, 0.88f), text: Loc.Get($"item.{spec.ItemId}.desc"));
                desc.style.whiteSpace = WhiteSpace.Normal;
                desc.style.marginTop = 5;
                card.Add(desc);

                card.Add(CreateCardDivider());
                Button buyBtn = CreateActionButton(
                    locked ? Loc.Get("expansion.locked_hint") : Loc.Get("shop.hardware.buy_btn"),
                    () => roomController.TryBuyFurnitureToInventory(captured, out _));
                buyBtn.SetEnabled(canBuy);
                card.Add(buyBtn);
                _hardwareShopItemsContainer.Add(card);
            }
        }

        void RebuildUndergroundShopContent()
        {
            if (_undergroundShopItemsContainer == null || roomController == null)
                return;

            BasementWorldState w = roomController.World;
            _undergroundShopItemsContainer.Clear();

            // Exibe APENAS os contatos ativos nesta entrega (Kael — Sementes & Cepas)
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

                    int owned = w.Storage.GetPrimaryCount(seedKind);
                    bool isActiveStrain = w.Storage.SelectedPlantStrain == strainId;
                    bool canBuy = w.MoneyDollars >= sp.UnitCostDollars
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
                    topRow.Add(CreatePillBadge(Loc.Money(sp.UnitCostDollars), new Color(0.16f, 0.28f, 0.20f), new Color(0.56f, 0.96f, 0.68f)));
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
                        Loc.Format("shop.underground.buy_seed_btn", sp.PackQuantity, Loc.Money(sp.UnitCostDollars)),
                        () => roomController.TryBuyPrimaryInput(seedKind, out _));
                    buyBtn.SetEnabled(canBuy);
                    btnRow.Add(buyBtn);

                    Button activeBtn = CreateActionButton(
                        Loc.Get(isActiveStrain ? "shop.underground.active_strain" : "shop.underground.select_strain"),
                        () => roomController.SelectPlantStrain(strainId));
                    if (isActiveStrain)
                    {
                        activeBtn.style.backgroundColor = new Color(0.22f, 0.44f, 0.32f);
                        SetBorder(activeBtn, 1.5f, new Color(0.48f, 0.96f, 0.64f));
                    }
                    btnRow.Add(activeBtn);

                    seedCard.Add(btnRow);
                    _undergroundShopItemsContainer.Add(seedCard);
                }
            }
        }

        void RebuildGrimoireContent()
        {
            BasementWorldState w = roomController.World;
            _grimoireHeaderLabel.text = Loc.Format("grimoire.header", w.AlchemySeals, w.PrestigeCount);

            long goal = GrimoirePrestigeRules.GetPrestigeThresholdDollars(w.PrestigeCount);
            int sealsGain = GrimoirePrestigeRules.CalculateEarnedSeals(
                w.RunNetWorthEarnedDollars, 1, w.HasHiredOperator ? 1 : 0, w.PrestigeCount);

            bool canPrestige = sealsGain > 0;
            _prestigeActionBtn.SetEnabled(canPrestige);
            _prestigeActionBtn.text = canPrestige
                ? Loc.Format("grimoire.prestige_ready", sealsGain)
                : Loc.Format("grimoire.prestige_locked", Loc.Money(w.RunNetWorthEarnedDollars), Loc.Money(goal));

            _grimoireTalentsContainer.Clear();
            IReadOnlyList<GrimoireTalentSpec> talents = GrimoirePrestigeRules.AllTalents;
            for (int i = 0; i < talents.Count; i++)
            {
                GrimoireTalentSpec t = talents[i];
                string tid = t.TalentId;
                bool unlocked = w.UnlockedTalents.Contains(tid);

                var card = CreateCardContainer(highlighted: unlocked);
                var headerRow = CreateCardHeaderRow();
                headerRow.Add(CreateStyledLabel(13, new Color(0.95f, 0.91f, 0.99f), bold: true, text: Loc.Get(t.NameKey)));
                if (unlocked)
                {
                    headerRow.Add(CreatePillBadge(
                        Loc.Get("grimoire.talent_unlocked"),
                        new Color(0.16f, 0.34f, 0.24f),
                        new Color(0.52f, 0.96f, 0.68f)));
                }
                card.Add(headerRow);

                Label desc = CreateStyledLabel(11, new Color(0.78f, 0.82f, 0.88f), text: Loc.Get(t.DescKey));
                desc.style.whiteSpace = WhiteSpace.Normal;
                desc.style.marginTop = 3;
                card.Add(desc);

                if (!unlocked)
                {
                    card.Add(CreateCardDivider());
                    Button buyBtn = CreateActionButton(Loc.Format("grimoire.talent_buy", t.SealCost), () => roomController.TryUnlockGrimoireTalent(tid));
                    buyBtn.SetEnabled(w.AlchemySeals >= t.SealCost);
                    card.Add(buyBtn);
                }
                _grimoireTalentsContainer.Add(card);
            }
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
            _modalLiveGradeLabel.text = Loc.Format("modal.score_preview", pct, gradeName);
        }

        static void SetElementDisplayIfChanged(VisualElement el, bool show)
        {
            if (el == null)
                return;
            DisplayStyle target = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (el.style.display != target)
                el.style.display = target;
        }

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
                BuildPhoneHomeGrid(w, packedCount);
                return;
            }

            _phoneAppHeaderBar.style.display = DisplayStyle.Flex;
            _phoneAppHeaderTitle.text = Loc.Get("phone.app." + _activePhoneApp);

            switch (_activePhoneApp)
            {
                case "orders":
                    BuildPhoneOrdersApp(w, packedCount);
                    break;
                case "products":
                    BuildPhoneProductsApp(w);
                    break;
                case "shops":
                    BuildPhoneShopsApp(w);
                    break;
                case "underground":
                    BuildPhoneUndergroundApp();
                    break;
                case "crew":
                    BuildPhoneCrewApp(w);
                    break;
                case "map":
                    BuildPhoneMapApp(w);
                    break;
                case "grimoire":
                    BuildPhoneGrimoireApp(w);
                    break;
                case "radio":
                    BuildPhoneRadioApp(w);
                    break;
                default:
                    _activePhoneApp = null;
                    _phoneAppHeaderBar.style.display = DisplayStyle.None;
                    BuildPhoneHomeGrid(w, packedCount);
                    break;
            }
        }

        void BuildPhoneHomeGrid(BasementWorldState w, int packedCount)
        {
            _phoneContent.Add(CreateStyledLabel(11, new Color(0.76f, 0.82f, 0.92f), bold: true, text: Loc.Get("phone.home.title")));

            var grid = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    flexWrap = Wrap.Wrap,
                    justifyContent = Justify.FlexStart,
                    paddingTop = 8,
                },
            };

            bool ring = w.Landlord != null && w.Landlord.IsIntercomRinging;
            string ordersBadge = ring ? "!" : (w.ActiveOrders.Count > 0 ? w.ActiveOrders.Count.ToString() : null);

            grid.Add(CreatePhoneAppTile("orders", Loc.Get("phone.app.orders"), ordersBadge, ring));
            grid.Add(CreatePhoneAppTile("products", Loc.Get("phone.app.products"), packedCount > 0 ? packedCount.ToString() : null, false));
            grid.Add(CreatePhoneAppTile("shops", Loc.Get("phone.app.shops"), null, false));
            grid.Add(CreatePhoneAppTile("underground", Loc.Get("phone.app.underground"), null, false));
            grid.Add(CreatePhoneAppTile("crew", Loc.Get("phone.app.crew"), w.HasHiredOperator ? $"{w.HiredOperatorsCount}/{w.MaxOperatorsAllowed}" : null, false));
            grid.Add(CreatePhoneAppTile("map", Loc.Get("phone.app.map"), null, false));
            grid.Add(CreatePhoneAppTile("grimoire", Loc.Get("phone.app.grimoire"), w.AlchemySeals > 0 ? w.AlchemySeals.ToString() : null, false));
            grid.Add(CreatePhoneAppTile("radio", Loc.Get("phone.app.radio"), null, false));

            _phoneContent.Add(grid);
        }

        Button CreatePhoneAppTile(string appKey, string title, string badgeText, bool urgentBadge)
        {
            var tile = new Button(() =>
            {
                _activePhoneApp = appKey;
                RefreshAllUi();
            });
            tile.style.width = 104;
            tile.style.height = 84;
            tile.style.flexDirection = FlexDirection.Column;
            tile.style.alignItems = Align.Center;
            tile.style.justifyContent = Justify.Center;
            tile.style.marginRight = 6;
            tile.style.marginBottom = 8;
            tile.style.paddingLeft = 4;
            tile.style.paddingRight = 4;
            tile.style.paddingTop = 6;
            tile.style.paddingBottom = 4;
            tile.style.backgroundColor = new Color(0.13f, 0.15f, 0.21f, 0.96f);
            SetRadius(tile, 12f);
            SetBorder(tile, 1f, new Color(0.45f, 0.56f, 0.78f, 0.28f));

            tile.Add(UiIconRegistry.CreateIconImage(UiIconRegistry.GetPhoneAppIcon(appKey), 44f, 0f));
            Label lbl = CreateStyledLabel(10, new Color(0.90f, 0.92f, 0.98f), bold: true, text: title);
            lbl.style.whiteSpace = WhiteSpace.NoWrap;
            lbl.style.width = 96;
            lbl.style.overflow = Overflow.Hidden;
            lbl.style.unityTextAlign = TextAnchor.MiddleCenter;
            lbl.style.marginTop = 4;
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

        void BuildPhoneOrdersApp(BasementWorldState w, int packedCount)
        {
            // Banner do Interfone do Síndico quando Aroma alto aciona a portaria!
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

            // Atalho rápido para o Underground quando precisar de sementes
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

                var card = CreateCardContainer(highlighted: canDeliver);
                var headerRow = CreateCardHeaderRow();
                headerRow.Add(CreateStyledLabel(13, new Color(0.96f, 0.88f, 0.68f), bold: true, text: Loc.Get(ord.ClientNameKey)));
                if (ord.IsVipSubscription)
                    headerRow.Add(CreatePillBadge(Loc.Get("phone.order.vip_badge"), new Color(0.36f, 0.22f, 0.44f), new Color(0.96f, 0.78f, 1.0f)));

                headerRow.Add(CreatePillBadge(
                    Loc.Format("phone.orders.ready_ratio", Mathf.Min(matchingCount, ord.RequiredCount), ord.RequiredCount),
                    canDeliver ? new Color(0.16f, 0.34f, 0.24f) : new Color(0.22f, 0.22f, 0.28f),
                    canDeliver ? new Color(0.56f, 0.96f, 0.68f) : new Color(0.84f, 0.86f, 0.92f)));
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

        void BuildPhoneProductsApp(BasementWorldState w)
        {
            _phoneContent.Add(CreateStyledLabel(12, new Color(0.96f, 0.88f, 0.62f), bold: true, text: Loc.Get("phone.products.title")));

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
                var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.SpaceBetween } };
                var left = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexShrink = 1 } };
                left.Add(UiIconRegistry.CreateIconImage(UiIconRegistry.GetProductIcon(ProductKind.FlowerPack, captured), 36f, 8f));
                var col = new VisualElement { style = { flexDirection = FlexDirection.Column } };
                col.Add(CreateStyledLabel(12, new Color(0.95f, 0.96f, 0.98f), bold: true, text: Loc.Get(sp.NameKey)));
                col.Add(CreateStyledLabel(10, new Color(0.76f, 0.84f, 0.90f),
                    text: Loc.Format("phone.products.stats", sp.PriceMultiplier.ToString("F2", Loc.Culture), sp.GrowthSpeedMultiplier.ToString("F2", Loc.Culture))));
                col.Add(CreateStyledLabel(10, new Color(0.68f, 0.92f, 0.76f),
                    text: Loc.Format("phone.products.seeds_stock", seedQty, pkgQty)));
                left.Add(col);
                row.Add(left);
                card.Add(row);

                card.Add(CreateCardDivider());
                Button selBtn = CreateActionButton(
                    Loc.Get(active ? "shop.underground.active_strain" : "shop.underground.select_strain"),
                    () => roomController.SelectPlantStrain(captured));
                if (active)
                {
                    selBtn.style.backgroundColor = new Color(0.22f, 0.44f, 0.32f);
                    SetBorder(selBtn, 1.5f, new Color(0.48f, 0.96f, 0.64f));
                }
                card.Add(selBtn);
                _phoneContent.Add(card);
            }

            int brownieCount = 0;
            for (int i = 0; i < w.Batches.Count; i++)
            {
                if (w.Batches[i].Stage == BatchStage.Packaged && w.Batches[i].Kind == ProductKind.ArtisanBrownie)
                    brownieCount++;
            }
            var brownieCard = CreateCardContainer();
            var brRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            brRow.Add(UiIconRegistry.CreateIconImage(UiIconRegistry.GetProductIcon(ProductKind.ArtisanBrownie, CannabisStrainId.BrisaVerde), 36f, 8f));
            var brCol = new VisualElement { style = { flexDirection = FlexDirection.Column } };
            brCol.Add(CreateStyledLabel(12, new Color(0.98f, 0.84f, 0.56f), bold: true, text: Loc.Get("product.brownie")));
            brCol.Add(CreateStyledLabel(10, new Color(0.80f, 0.84f, 0.90f), text: Loc.Format("phone.products.brownie_stats", brownieCount)));
            brRow.Add(brCol);
            brownieCard.Add(brRow);
            _phoneContent.Add(brownieCard);
        }

        void BuildPhoneShopsApp(BasementWorldState w)
        {
            _phoneContent.Add(CreateStyledLabel(12, new Color(0.96f, 0.88f, 0.62f), bold: true, text: Loc.Get("phone.shops.title")));

            var navCard = CreateCardContainer();
            var navRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };
            navRow.Add(CreateActionButton(Loc.Get("convenience.title"), () => roomController.SetConvenienceScreen(true)));
            Button hwBtn = CreateActionButton(Loc.Get("shop.hardware.title"), () => roomController.SetHardwareShopScreen(true));
            hwBtn.style.marginTop = 4;
            navRow.Add(hwBtn);
            navCard.Add(navRow);
            _phoneContent.Add(navCard);

            Label restockHdr = CreateStyledLabel(11, new Color(0.82f, 0.88f, 0.94f), bold: true, text: Loc.Get("phone.shops.restock_title"));
            restockHdr.style.marginTop = 4;
            restockHdr.style.marginBottom = 4;
            _phoneContent.Add(restockHdr);

            // Restock SOMENTE de suprimentos legítimos (Terra, Fertilizante, Base Cozinha, Ziplock) — SEM sementes!
            PrimaryInputKind[] legitSupplies =
            {
                PrimaryInputKind.SoilBag,
                PrimaryInputKind.EmptyZipPouch,
                PrimaryInputKind.Fertilizer,
                PrimaryInputKind.KitchenBase,
            };

            for (int i = 0; i < legitSupplies.Length; i++)
            {
                PrimaryInputKind kind = legitSupplies[i];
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

        void BuildPhoneUndergroundApp()
        {
            Button openDioramaBtn = CreateActionButton(Loc.Get("nav.underground_btn"), () => roomController.SetUndergroundShopScreen(true));
            openDioramaBtn.style.backgroundColor = new Color(0.16f, 0.38f, 0.28f);
            openDioramaBtn.style.marginBottom = 8;
            _phoneContent.Add(openDioramaBtn);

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
                card.Add(CreateCardDivider());
                card.Add(CreateActionButton(Loc.Get("phone.orders.go_underground"), () => roomController.SetUndergroundShopScreen(true)));
                _phoneContent.Add(card);
            }
        }

        void BuildPhoneCrewApp(BasementWorldState w)
        {
            var crewCard = CreateCardContainer(highlighted: w.HasHiredOperator);
            var crewHeader = CreateCardHeaderRow();
            crewHeader.Add(CreateStyledLabel(14, new Color(0.62f, 0.94f, 0.74f), bold: true, text: Loc.Get("phone.crew.botanist_name")));
            crewHeader.Add(CreatePillBadge($"{w.HiredOperatorsCount}/{w.MaxOperatorsAllowed}", new Color(0.16f, 0.28f, 0.24f), new Color(0.56f, 0.96f, 0.74f)));
            crewCard.Add(crewHeader);

            Label crewDesc = CreateStyledLabel(12, new Color(0.78f, 0.82f, 0.88f), text: Loc.Get("phone.crew.botanist_desc"));
            crewDesc.style.whiteSpace = WhiteSpace.Normal;
            crewDesc.style.marginTop = 4;
            crewCard.Add(crewDesc);
            crewCard.Add(CreateCardDivider());

            if (w.HiredOperatorsCount < w.MaxOperatorsAllowed)
            {
                Button hireBtn = CreateActionButton(
                    Loc.Format("phone.crew.hire_btn", Loc.Money(BasementSliceRules.HireCostDollars)),
                    () => roomController.TryHireOperator());
                hireBtn.SetEnabled(w.MoneyDollars >= BasementSliceRules.HireCostDollars);
                hireBtn.style.marginBottom = 6;
                crewCard.Add(hireBtn);
            }
            else
            {
                Label limitLbl = CreateStyledLabel(11, new Color(0.95f, 0.80f, 0.46f),
                    text: Loc.Format("op.limit.reached", w.HiredOperatorsCount, w.MaxOperatorsAllowed));
                limitLbl.style.whiteSpace = WhiteSpace.Normal;
                limitLbl.style.marginBottom = 6;
                crewCard.Add(limitLbl);
            }

            if (w.HasHiredOperator)
            {
                Button talkBtn = CreateActionButton(Loc.Get("op.chat.open_btn"), () => roomController.OpenOperatorChat());
                talkBtn.style.backgroundColor = new Color(0.20f, 0.36f, 0.32f);
                crewCard.Add(talkBtn);
            }

            _phoneContent.Add(crewCard);
        }

        void BuildPhoneMapApp(BasementWorldState w)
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

        void BuildPhoneGrimoireApp(BasementWorldState w)
        {
            long goal = GrimoirePrestigeRules.GetPrestigeThresholdDollars(w.PrestigeCount);
            var card = CreateCardContainer(highlighted: true);
            card.Add(CreateStyledLabel(13, new Color(0.92f, 0.78f, 1.0f), bold: true, text: Loc.Get("ui.grimoire")));
            Label hdr = CreateStyledLabel(11, new Color(0.84f, 0.88f, 0.96f), text: Loc.Format("grimoire.header", w.AlchemySeals, w.PrestigeCount));
            hdr.style.marginTop = 4;
            card.Add(hdr);
            Label prog = CreateStyledLabel(11, new Color(0.76f, 0.90f, 0.82f),
                text: Loc.Format("grimoire.prestige_locked", Loc.Money(w.RunNetWorthEarnedDollars), Loc.Money(goal)));
            prog.style.marginTop = 4;
            card.Add(prog);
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

        void BuildPhoneRadioApp(BasementWorldState w)
        {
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
                if (currentTape == t)
                {
                    tb.style.backgroundColor = new Color(0.22f, 0.42f, 0.34f);
                    SetBorder(tb, 1.5f, new Color(0.48f, 0.94f, 0.66f));
                }
                tapeCard.Add(tb);
            }
            _phoneContent.Add(tapeCard);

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
            btn.style.paddingLeft = 6;
            btn.style.paddingRight = 6;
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
