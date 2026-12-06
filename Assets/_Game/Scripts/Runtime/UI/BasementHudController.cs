using System;
using System.Collections.Generic;
using JogoIncremental.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace JogoIncremental
{
    /// <summary>
    /// Interface UI Toolkit "Alquimista Urbano Lo-Fi" — Marco 3 Completo (Domínio Carbon):
    /// - Barra superior limpa com Caixa, Relógio Contínuo Cozy (Dia/Hora/Fase), 3 Quadrados de Categoria de Estante
    ///   (Insumos / Em Processo / Prontos com ícone e atual/máx, clicáveis para abrir o Popover detalhado com ícones),
    ///   Risco Cozy e navegação (Conveniência C, Beco V, Praça P, Grimório G, Construir B, Celular Tab, Menu Esc);
    /// - Barra de Necessidades Cozy (Energia/Fome/Diversão + botão Dormir até a Noite + Toast + Humor/Geladeira);
    /// - Modo Construção estilo The Sims completo (Comprar / Mover / Vender 70% + Reforma 10x8);
    /// - Modal de Chat com o Operador ("O que está travando o turno?" / "Como está seu ritmo?");
    /// - Overlay de Pausa & Opções (Salvar, Carregar, Novo Jogo, Idioma 4 línguas, Fita do Rádio 1-3, Volumes);
    /// - Celular com Interfone do Síndico (3 escolhas), pedidos com Cepa Preferida/VIP/Comestível e Praça (+45%);
    /// - Zero faixas laterais (border-left accent stripes) em todos os cards!
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class BasementHudController : MonoBehaviour
    {
        [SerializeField] BasementRoomController roomController;

        UIDocument _uiDoc;
        VisualElement _root;

        // Barra Superior
        Label _moneyLabel;
        Label _clockLabel;
        Label _riskBadgeLabel;
        Button _convenienceToggleBtn;
        Button _alleyToggleBtn;
        Button _plazaToggleBtn;
        Button _grimoireToggleBtn;
        Button _buildToggleBtn;
        Button _phoneToggleBtn;
        Button _pauseMenuBtn;

        // 3 Quadrados de Categoria de Estante no Topo + Popover Detalhado
        readonly Button[] _categorySquareBtns = new Button[3];
        readonly Label[] _categorySquareCountLabels = new Label[3];
        VisualElement _storagePopover;
        Label _storagePopoverTitle;
        VisualElement _storagePopoverBody;
        StorageCategory? _openStorageCategory;

        // Barra de Necessidades Cozy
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

        // Card da Praça Noturna
        VisualElement _plazaInfoBanner;

        // Barra Inferior de Construção (Comprar / Mover / Vender + Reforma 10x8)
        VisualElement _buildToolbar;
        Label _buildHintLabel;
        Button _buildToolBuyBtn;
        Button _buildToolMoveBtn;
        Button _buildToolSellBtn;
        Button _expandBasementBtn;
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

        // Celular
        VisualElement _phoneDrawer;
        VisualElement _phoneContent;
        bool _isPhoneOpen = true;
        int _activePhoneTab;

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

        public void SetGrimoireOpen(bool open)
        {
            _isGrimoireOpen = open;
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
                          || IsPointInVisibleElement(_storagePopover, panelPos)
                          || IsPointInVisibleElement(_operatorChatCard, panelPos)
                          || IsPointInVisibleElement(_plazaInfoBanner, panelPos)
                          || IsPointInVisibleElement(_buildToolbar, panelPos)
                          || IsPointInVisibleElement(_modalWindow, panelPos)
                          || panelPos.y <= 94f;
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
            // 1. BARRA SUPERIOR LO-FI — LINHA 1 (CAIXA + RELÓGIO + NAVEGAÇÃO FOLGADA!)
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

            var leftCluster = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            _moneyLabel = CreateStyledLabel(16, new Color(0.98f, 0.82f, 0.42f), bold: true);
            _moneyLabel.style.marginRight = 10;
            _clockLabel = CreatePillBadge("Dia 1 • 21:00", new Color(0.16f, 0.18f, 0.25f), new Color(0.84f, 0.90f, 0.98f));
            _clockLabel.style.fontSize = 11;
            _clockLabel.style.marginRight = 10;
            _riskBadgeLabel = CreateStyledLabel(11, new Color(0.45f, 0.90f, 0.62f), bold: true);
            leftCluster.Add(_moneyLabel);
            leftCluster.Add(_clockLabel);
            leftCluster.Add(_riskBadgeLabel);

            var rightButtons = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            Button rotQ = CreateCompactTopButton("Q", () => roomController?.RotateCameraQuarterTurn(-1));
            Button rotE = CreateCompactTopButton("E", () => roomController?.RotateCameraQuarterTurn(1));
            _convenienceToggleBtn = CreateCompactTopButton(Loc.Get("ui.convenience_go"), () => roomController?.SetConvenienceScreen(!roomController.IsInConvenienceScreen));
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
            // 1.5. LINHA 2 — 3 QUADRADOS DE CATEGORIA DE ESTANTE + NECESSIDADES COZY + HUMOR
            // =====================================================================
            var needsBar = new VisualElement();
            needsBar.style.flexDirection = FlexDirection.Row;
            needsBar.style.alignItems = Align.Center;
            needsBar.style.justifyContent = Justify.SpaceBetween;
            needsBar.style.height = 44;
            needsBar.style.paddingLeft = 12;
            needsBar.style.paddingRight = 12;
            needsBar.style.backgroundColor = new Color(0.08f, 0.09f, 0.12f, 0.92f);
            needsBar.style.borderBottomWidth = 2;
            needsBar.style.borderBottomColor = new Color(0.82f, 0.54f, 0.26f, 0.45f);

            var storageRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            storageRow.Add(CreateStorageCategorySquare(StorageCategory.PrimaryInputs, "◆", new Color(0.92f, 0.68f, 0.28f)));
            storageRow.Add(CreateStorageCategorySquare(StorageCategory.IntermediateStock, "✦", new Color(0.42f, 0.86f, 0.48f)));
            storageRow.Add(CreateStorageCategorySquare(StorageCategory.ReadyToSell, "■", new Color(0.32f, 0.84f, 0.96f)));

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

            needsBar.Add(storageRow);
            needsBar.Add(metersRow);
            needsBar.Add(_moodStatusLabel);
            _root.Add(needsBar);

            // Toast Banner flutuante centralizado logo abaixo das duas barras (nunca empurra o layout!)
            _toastBanner = CreateStyledLabel(12, new Color(1f, 0.86f, 0.42f), bold: true);
            _toastBanner.style.position = Position.Absolute;
            _toastBanner.style.top = 98;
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
            // 1.75. POPOVER DETALHADO DE CATEGORIA DE ESTANTE (AO CLICAR NO QUADRADO!)
            // =====================================================================
            _storagePopover = new VisualElement();
            _storagePopover.style.position = Position.Absolute;
            _storagePopover.style.top = 96;
            _storagePopover.style.left = 14;
            _storagePopover.style.width = 390;
            _storagePopover.style.maxHeight = 460;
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

            var popScroll = new ScrollView { style = { flexGrow = 1f, maxHeight = 390 } };
            _storagePopoverBody = popScroll.contentContainer;
            _storagePopover.Add(popScroll);

            // =====================================================================
            // 2. ÁREA CENTRAL (BANNER PRAÇA + CONVENIÊNCIA + GRIMÓRIO + MODAL + CELULAR)
            // =====================================================================
            var middleArea = new VisualElement();
            middleArea.pickingMode = PickingMode.Ignore;
            middleArea.style.flexGrow = 1f;
            middleArea.style.flexDirection = FlexDirection.Row;
            middleArea.style.justifyContent = Justify.FlexEnd;
            middleArea.style.alignItems = Align.Center;
            middleArea.style.paddingRight = 16;
            middleArea.style.paddingTop = 10;
            middleArea.style.paddingBottom = 10;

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

            // Celular Lo-Fi
            _phoneDrawer = new VisualElement();
            _phoneDrawer.style.width = 348;
            _phoneDrawer.style.height = 485;
            _phoneDrawer.style.backgroundColor = new Color(0.10f, 0.11f, 0.15f, 0.98f);
            SetBorder(_phoneDrawer, 1f, new Color(0.42f, 0.56f, 0.78f, 0.45f));
            SetRadius(_phoneDrawer, 8f);
            _phoneDrawer.style.paddingLeft = 10;
            _phoneDrawer.style.paddingRight = 10;
            _phoneDrawer.style.paddingTop = 10;
            _phoneDrawer.style.paddingBottom = 10;

            var phoneTabs = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 8 } };
            phoneTabs.Add(CreateActionButton(Loc.Get("phone.tab.orders"), () => { _activePhoneTab = 0; RefreshAllUi(); }));
            phoneTabs.Add(CreateActionButton(Loc.Get("phone.tab.shop"), () => { _activePhoneTab = 1; RefreshAllUi(); }));
            phoneTabs.Add(CreateActionButton(Loc.Get("phone.tab.crew"), () => { _activePhoneTab = 2; RefreshAllUi(); }));

            var scroll = new ScrollView { style = { flexGrow = 1f } };
            _phoneContent = scroll.contentContainer;

            _phoneDrawer.Add(phoneTabs);
            _phoneDrawer.Add(scroll);

            // Gaveta da Loja de Conveniência 24h
            _convenienceDrawer = new VisualElement();
            _convenienceDrawer.style.width = 365;
            _convenienceDrawer.style.height = 485;
            _convenienceDrawer.style.backgroundColor = new Color(0.10f, 0.13f, 0.14f, 0.98f);
            SetBorder(_convenienceDrawer, 1f, new Color(0.32f, 0.84f, 0.58f, 0.50f));
            SetRadius(_convenienceDrawer, 8f);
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

            middleArea.Add(_convenienceDrawer);
            middleArea.Add(_grimoireDrawer);
            middleArea.Add(_modalWindow);
            middleArea.Add(_phoneDrawer);
            _root.Add(middleArea);

            // =====================================================================
            // 3. BARRA INFERIOR DO MODO CONSTRUÇÃO (COMPRAR / MOVER / VENDER + REFORMA 10x8)
            // =====================================================================
            _buildToolbar = new VisualElement();
            _buildToolbar.style.backgroundColor = new Color(0.09f, 0.10f, 0.13f, 0.96f);
            _buildToolbar.style.paddingLeft = 14;
            _buildToolbar.style.paddingRight = 14;
            _buildToolbar.style.paddingTop = 8;
            _buildToolbar.style.paddingBottom = 10;
            _buildToolbar.style.borderTopWidth = 2;
            _buildToolbar.style.borderTopColor = new Color(0.32f, 0.85f, 0.55f);
            _buildToolbar.style.display = DisplayStyle.None;

            var buildToolsRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexWrap = Wrap.Wrap } };
            _buildToolBuyBtn = CreateActionButton(Loc.Get("build.mode.buy"), () => roomController?.SetBuildToolMode(BuildToolMode.Buy));
            _buildToolMoveBtn = CreateActionButton(Loc.Get("build.mode.move"), () => roomController?.SetBuildToolMode(BuildToolMode.Move));
            _buildToolSellBtn = CreateActionButton(Loc.Get("build.mode.sell"), () => roomController?.SetBuildToolMode(BuildToolMode.Sell));
            _expandBasementBtn = CreateActionButton(
                Loc.Format("expansion.btn_buy", EdiblesAndStrainsRules.BasementExpansionCostDollars),
                () => roomController?.TryPurchaseBasementExpansion());
            _expandBasementBtn.style.backgroundColor = new Color(0.42f, 0.28f, 0.16f);

            _buildHintLabel = CreateStyledLabel(12, new Color(0.75f, 0.92f, 0.80f), text: Loc.Get("hud.build_hint"));
            _buildHintLabel.style.marginLeft = 10;

            buildToolsRow.Add(_buildToolBuyBtn);
            buildToolsRow.Add(_buildToolMoveBtn);
            buildToolsRow.Add(_buildToolSellBtn);
            buildToolsRow.Add(_expandBasementBtn);
            buildToolsRow.Add(_buildHintLabel);
            _buildToolbar.Add(buildToolsRow);

            _buildItemsRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginTop = 6 } };
            _buildToolbar.Add(_buildItemsRow);
            _root.Add(_buildToolbar);

            // Popover por cima da área central
            _root.Add(_storagePopover);

            // =====================================================================
            // 4. OVERLAY DE PAUSA & OPÇÕES (ESC)
            // =====================================================================
            BuildPauseOverlay();
            _root.Add(_pauseOverlay);
        }

        VisualElement CreateStorageCategorySquare(StorageCategory cat, string glyph, Color accentColor)
        {
            int idx = (int)cat;
            var btn = new Button(() =>
            {
                _openStorageCategory = _openStorageCategory == cat ? (StorageCategory?)null : cat;
                RefreshAllUi();
            });
            btn.style.flexDirection = FlexDirection.Row;
            btn.style.alignItems = Align.Center;
            btn.style.backgroundColor = new Color(0.13f, 0.14f, 0.19f, 0.98f);
            btn.style.paddingLeft = 8;
            btn.style.paddingRight = 8;
            btn.style.paddingTop = 4;
            btn.style.paddingBottom = 4;
            btn.style.marginRight = 6;
            SetBorder(btn, 1.5f, new Color(accentColor.r, accentColor.g, accentColor.b, 0.65f));
            SetRadius(btn, 6f);

            var iconBox = new VisualElement();
            iconBox.style.width = 20;
            iconBox.style.height = 20;
            iconBox.style.alignItems = Align.Center;
            iconBox.style.justifyContent = Justify.Center;
            iconBox.style.backgroundColor = new Color(accentColor.r * 0.28f, accentColor.g * 0.28f, accentColor.b * 0.28f, 0.95f);
            iconBox.style.marginRight = 6;
            SetBorder(iconBox, 1f, accentColor);
            SetRadius(iconBox, 4f);
            iconBox.Add(CreateStyledLabel(11, accentColor, bold: true, text: glyph));

            var textCol = new VisualElement { style = { flexDirection = FlexDirection.Column } };
            Label catLbl = CreateStyledLabel(9, new Color(0.76f, 0.80f, 0.88f), bold: true, text: Loc.Get(StorageShelfAndInventoryRules.GetCategoryNameKey(cat)));
            Label countLbl = CreateStyledLabel(11, new Color(0.96f, 0.96f, 0.98f), bold: true, text: "0/0");
            textCol.Add(catLbl);
            textCol.Add(countLbl);

            btn.Add(iconBox);
            btn.Add(textCol);

            _categorySquareBtns[idx] = btn;
            _categorySquareCountLabels[idx] = countLbl;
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
            _alleyToggleBtn.text = Loc.Get(roomController.IsInAlleyScreen ? "ui.alley_back_basement" : "ui.alley_go");
            _plazaToggleBtn.text = Loc.Get(roomController.IsInPlazaScreen ? "nav.plaza_back_basement" : "nav.plaza_btn");

            RefreshStorageCategorySquares(w);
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
            bool showConv = roomController.IsInConvenienceScreen && !modalOpen;
            _convenienceDrawer.style.display = showConv ? DisplayStyle.Flex : DisplayStyle.None;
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
            if (_isGrimoireOpen)
                RebuildGrimoireContent();
            RebuildPhoneTabContent();
        }

        void RefreshStorageCategorySquares(BasementWorldState w)
        {
            Color[] baseAccents =
            {
                new Color(0.92f, 0.68f, 0.28f),
                new Color(0.42f, 0.86f, 0.48f),
                new Color(0.32f, 0.84f, 0.96f),
            };

            for (int i = 0; i < 3; i++)
            {
                StorageCategory cat = (StorageCategory)i;
                int used = StorageShelfAndInventoryRules.GetCategoryUsedCount(w.Storage, w.Batches, cat);
                int max = StorageShelfAndInventoryRules.GetCategoryCapacity(w.Storage, cat);
                bool isFull = used >= max;
                bool isOpen = _openStorageCategory.HasValue && _openStorageCategory.Value == cat;

                if (_categorySquareCountLabels[i] != null)
                {
                    _categorySquareCountLabels[i].text = $"{used}/{max}";
                    _categorySquareCountLabels[i].style.color = isFull
                        ? new Color(1.0f, 0.48f, 0.42f)
                        : new Color(0.96f, 0.96f, 0.98f);
                }

                if (_categorySquareBtns[i] != null)
                {
                    Color borderCol = isFull
                        ? new Color(0.98f, 0.34f, 0.30f, 0.95f)
                        : (isOpen ? Color.white : new Color(baseAccents[i].r, baseAccents[i].g, baseAccents[i].b, 0.68f));
                    SetBorder(_categorySquareBtns[i], isFull || isOpen ? 2f : 1.5f, borderCol);
                    _categorySquareBtns[i].style.backgroundColor = isFull
                        ? new Color(0.26f, 0.12f, 0.13f, 0.98f)
                        : new Color(0.13f, 0.14f, 0.19f, 0.98f);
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
                // Seletor rápido da Cepa ativa para o próximo plantio!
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
                Color[] inputColors =
                {
                    new Color(0.56f, 0.38f, 0.24f), // Terra
                    new Color(0.42f, 0.86f, 0.44f), // Brisa
                    new Color(0.76f, 0.44f, 0.96f), // Névoa
                    new Color(0.96f, 0.72f, 0.26f), // Âmbar
                    new Color(0.32f, 0.78f, 0.62f), // Fertilizante
                    new Color(0.82f, 0.54f, 0.28f), // Base Cozinha
                    new Color(0.42f, 0.84f, 0.96f), // Ziplock
                };
                string[] inputGlyphs = { "▲", "●", "●", "●", "+", "◆", "□" };

                for (int i = 0; i < inputs.Count; i++)
                {
                    PrimaryInputSpec sp = inputs[i];
                    PrimaryInputKind capturedKind = sp.Kind;
                    int qty = w.Storage.GetPrimaryCount(sp.Kind);
                    bool canBuy = w.MoneyDollars >= sp.UnitCostDollars && used + sp.PackQuantity <= max;

                    var row = CreateDetailItemRow(
                        inputGlyphs[i % inputGlyphs.Length],
                        inputColors[i % inputColors.Length],
                        Loc.Get(sp.NameKey),
                        $"x{qty}",
                        Loc.Format("input.buy_btn", sp.UnitCostDollars),
                        canBuy,
                        () => roomController.TryBuyPrimaryInput(capturedKind, out _));
                    _storagePopoverBody.Add(row);
                }
                return;
            }

            if (cat == StorageCategory.IntermediateStock)
            {
                AddBatchGroupRow("✦", new Color(0.46f, 0.82f, 0.42f), Loc.Get("hud.raw_stock"), CountStage(w.Batches, BatchStage.RawHarvest));
                AddBatchGroupRow("◈", new Color(0.66f, 0.90f, 0.46f), Loc.Get("hud.cured_stock"), CountStage(w.Batches, BatchStage.Cured));
                AddBatchGroupRow("★", new Color(0.98f, 0.82f, 0.32f), Loc.Get("item.terpene_infuser.name"), CountStage(w.Batches, BatchStage.Infused));

                // Detalhe por Cepa
                AddStrainBreakdownCards(w.Batches, packagedOnly: false);
                return;
            }

            // ReadyToSell (Prontos para venda: Flores Embaladas + Brownies Artesanais)
            int flowerPacks = 0;
            int brownies = 0;
            for (int i = 0; i < w.Batches.Count; i++)
            {
                if (w.Batches[i].Stage != BatchStage.Packaged)
                    continue;
                if (w.Batches[i].Kind == ProductKind.ArtisanBrownie)
                    brownies++;
                else
                    flowerPacks++;
            }

            AddBatchGroupRow("■", new Color(0.36f, 0.86f, 0.96f), Loc.Get("product.flower"), flowerPacks);
            AddBatchGroupRow("▣", new Color(0.86f, 0.56f, 0.28f), Loc.Get("product.brownie"), brownies);
            AddStrainBreakdownCards(w.Batches, packagedOnly: true);
        }

        void AddBatchGroupRow(string glyph, Color color, string title, int count)
        {
            _storagePopoverBody.Add(CreateDetailItemRow(glyph, color, title, $"x{count}", null, false, null));
        }

        void AddStrainBreakdownCards(IReadOnlyList<ProductBatch> batches, bool packagedOnly)
        {
            Color[] strainColors =
            {
                new Color(0.42f, 0.86f, 0.44f),
                new Color(0.76f, 0.44f, 0.96f),
                new Color(0.96f, 0.72f, 0.26f),
            };
            IReadOnlyList<StrainSpec> strains = EdiblesAndStrainsRules.AllStrains;
            for (int s = 0; s < strains.Count; s++)
            {
                int cnt = 0;
                for (int b = 0; b < batches.Count; b++)
                {
                    bool isPkg = batches[b].Stage == BatchStage.Packaged;
                    if (isPkg == packagedOnly && batches[b].Strain == strains[s].Id)
                        cnt++;
                }
                if (cnt > 0)
                {
                    _storagePopoverBody.Add(CreateDetailItemRow("●", strainColors[s], Loc.Get(strains[s].NameKey), $"x{cnt}", null, false, null));
                }
            }
        }

        static VisualElement CreateDetailItemRow(
            string glyph,
            Color iconColor,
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

            var left = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            var icon = new VisualElement();
            icon.style.width = 22;
            icon.style.height = 22;
            icon.style.alignItems = Align.Center;
            icon.style.justifyContent = Justify.Center;
            icon.style.backgroundColor = new Color(iconColor.r * 0.25f, iconColor.g * 0.25f, iconColor.b * 0.25f, 0.95f);
            icon.style.marginRight = 8;
            SetBorder(icon, 1f, iconColor);
            SetRadius(icon, 4f);
            icon.Add(CreateStyledLabel(11, iconColor, bold: true, text: glyph));

            left.Add(icon);
            left.Add(CreateStyledLabel(12, new Color(0.92f, 0.94f, 0.98f), text: itemTitle));

            var right = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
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
            StyleToolTab(_buildToolSellBtn, tool == BuildToolMode.Sell);

            _expandBasementBtn.style.display = w.IsBasementExpanded10x8 ? DisplayStyle.None : DisplayStyle.Flex;
            _expandBasementBtn.SetEnabled(w.MoneyDollars >= EdiblesAndStrainsRules.BasementExpansionCostDollars);

            string buildRefusal = roomController.LastBuildGhostRefusalKey;
            string baseHint = tool switch
            {
                BuildToolMode.Move => roomController.MovingFurnitureInstanceId > 0
                    ? Loc.Get("build.move.place_hint")
                    : Loc.Get("build.move.pick_hint"),
                BuildToolMode.Sell => Loc.Get("build.sell.hint"),
                _ => Loc.Get("hud.build_hint"),
            };

            _buildHintLabel.text = string.IsNullOrEmpty(buildRefusal)
                ? baseHint
                : $"{baseHint}   •   {Loc.Get(buildRefusal)}";
            _buildHintLabel.style.color = string.IsNullOrEmpty(buildRefusal)
                ? new Color(0.75f, 0.92f, 0.80f)
                : new Color(1.0f, 0.58f, 0.54f);

            _buildItemsRow.style.display = tool == BuildToolMode.Buy ? DisplayStyle.Flex : DisplayStyle.None;
            if (tool == BuildToolMode.Buy && _buildItemsRow.childCount == 0)
                PopulateBuildItemsRow(w);
            else if (tool == BuildToolMode.Buy)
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
                bool locked = spec.Kind == BasementItemKind.EdiblesKitchen && !w.IsBasementExpanded10x8;
                string label = locked
                    ? $"{Loc.Get(spec.NameKey)} ({Loc.Get("expansion.locked_hint")})"
                    : $"{Loc.Get(spec.NameKey)} ({Loc.Money(spec.CostDollars)})";
                Button b = CreateActionButton(label, () => roomController?.SetBuildMode(true, captured, BuildToolMode.Buy));
                b.SetEnabled(!locked);
                if (!locked && roomController.SelectedBuildKind == captured)
                    SetBorder(b, 1.5f, new Color(0.45f, 0.94f, 0.62f));
                _buildItemsRow.Add(b);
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

            // Base de Cozinha (Manteiga/Cacau) também vendida na Conveniência 24h para os Brownies!
            PrimaryInputSpec baseSpec = StorageShelfAndInventoryRules.GetInputSpec(PrimaryInputKind.KitchenBase);
            bool canBuyBase = w.MoneyDollars >= baseSpec.UnitCostDollars
                              && StorageShelfAndInventoryRules.HasRoomInCategory(w.Storage, w.Batches, StorageCategory.PrimaryInputs, baseSpec.PackQuantity);
            var baseCard = CreateCardContainer(highlighted: canBuyBase);
            var bh = CreateCardHeaderRow();
            bh.Add(CreateStyledLabel(13, new Color(0.98f, 0.86f, 0.56f), bold: true, text: Loc.Get(baseSpec.NameKey)));
            bh.Add(CreatePillBadge(Loc.Money(baseSpec.UnitCostDollars), new Color(0.24f, 0.20f, 0.14f), new Color(0.98f, 0.82f, 0.44f)));
            baseCard.Add(bh);
            baseCard.Add(CreateCardDivider());
            Button buyBaseBtn = CreateActionButton(
                Loc.Format("input.buy_btn", baseSpec.UnitCostDollars),
                () => roomController.TryBuyPrimaryInput(PrimaryInputKind.KitchenBase, out _));
            buyBaseBtn.SetEnabled(canBuyBase);
            baseCard.Add(buyBaseBtn);
            _convenienceItemsContainer.Add(baseCard);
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

        void RebuildPhoneTabContent()
        {
            if (_phoneContent == null || roomController == null)
                return;

            _phoneContent.Clear();
            BasementWorldState w = roomController.World;
            int packedCount = CountStage(w.Batches, BatchStage.Packaged);

            if (_activePhoneTab == 0)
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
                    string minGradeTxt = Loc.Get(GrimoirePrestigeRules.LocalizationKeyForGrade(ord.MinGrade));
                    headerRow.Add(CreatePillBadge(
                        Loc.Format("phone.order.min_grade", minGradeTxt),
                        new Color(0.16f, 0.22f, 0.30f),
                        new Color(0.68f, 0.86f, 0.96f)));
                    card.Add(headerRow);

                    string strainName = Loc.Get(EdiblesAndStrainsRules.GetStrain(ord.PreferredStrain).NameKey);
                    string prefLine = ord.WantsEdible
                        ? Loc.Get("phone.order.wants_edible")
                        : (ord.RequiresExactStrain
                            ? Loc.Format("phone.order.requires_strain", strainName)
                            : Loc.Format("phone.order.prefers_strain", strainName));
                    Label prefLbl = CreateStyledLabel(11, ord.WantsEdible ? new Color(0.98f, 0.78f, 0.42f) : new Color(0.62f, 0.92f, 0.72f), bold: true, text: prefLine);
                    prefLbl.style.marginTop = 3;
                    card.Add(prefLbl);

                    Label msg = CreateStyledLabel(11, new Color(0.78f, 0.82f, 0.87f), text: Loc.Get(ord.FlavorKey));
                    msg.style.whiteSpace = WhiteSpace.Normal;
                    msg.style.marginTop = 3;
                    card.Add(msg);

                    card.Add(CreateCardDivider());

                    int estBase = Mathf.RoundToInt(ord.RequiredCount * ord.BasePricePerPack * GrimoirePrestigeRules.PriceMultiplierForGrade(ord.MinGrade));
                    string btnLabel = canDeliver
                        ? Loc.Format("phone.order.deliver_btn", ord.RequiredCount, Loc.Money(estBase) + "+")
                        : Loc.Get("phone.order.need_pack");

                    var actionRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };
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

                    card.Add(actionRow);
                    _phoneContent.Add(card);
                }
                return;
            }

            if (_activePhoneTab == 1)
            {
                if (!w.IsBasementExpanded10x8)
                {
                    var expCard = CreateCardContainer(highlighted: w.MoneyDollars >= EdiblesAndStrainsRules.BasementExpansionCostDollars);
                    expCard.Add(CreateStyledLabel(13, new Color(0.98f, 0.84f, 0.48f), bold: true,
                        text: Loc.Format("expansion.btn_buy", EdiblesAndStrainsRules.BasementExpansionCostDollars)));
                    expCard.Add(CreateCardDivider());
                    Button expBtn = CreateActionButton(
                        Loc.Format("expansion.btn_buy", EdiblesAndStrainsRules.BasementExpansionCostDollars),
                        () => roomController.TryPurchaseBasementExpansion());
                    expBtn.SetEnabled(w.MoneyDollars >= EdiblesAndStrainsRules.BasementExpansionCostDollars);
                    expCard.Add(expBtn);
                    _phoneContent.Add(expCard);
                }

                IReadOnlyList<BasementItemSpec> specs = BasementCatalog.AllSpecs;
                for (int i = 0; i < specs.Count; i++)
                {
                    BasementItemSpec spec = specs[i];
                    BasementItemKind kind = spec.Kind;
                    bool locked = kind == BasementItemKind.EdiblesKitchen && !w.IsBasementExpanded10x8;
                    var card = CreateCardContainer();
                    var headerRow = CreateCardHeaderRow();
                    headerRow.Add(CreateStyledLabel(13, new Color(0.95f, 0.88f, 0.70f), bold: true, text: Loc.Get(spec.NameKey)));
                    headerRow.Add(CreatePillBadge(
                        Loc.Money(spec.CostDollars),
                        new Color(0.22f, 0.20f, 0.14f),
                        new Color(0.98f, 0.84f, 0.46f)));
                    card.Add(headerRow);

                    Label desc = CreateStyledLabel(11, new Color(0.76f, 0.80f, 0.86f), text: Loc.Get($"item.{spec.ItemId}.desc"));
                    desc.style.whiteSpace = WhiteSpace.Normal;
                    desc.style.marginTop = 3;
                    card.Add(desc);

                    card.Add(CreateCardDivider());
                    Button pickBtn = CreateActionButton(
                        locked ? Loc.Get("expansion.locked_hint") : Loc.Get("ui.build_mode"),
                        () => roomController.SetBuildMode(true, kind, BuildToolMode.Buy));
                    pickBtn.SetEnabled(!locked);
                    card.Add(pickBtn);
                    _phoneContent.Add(card);
                }
                return;
            }

            // Aba Equipe (respeita limite do imóvel: 1 no Porão 8x6, 2 no Porão 10x8 + botão Conversar!)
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
            btn.style.fontSize = 11;
            btn.style.marginRight = 4;
            btn.style.paddingLeft = 7;
            btn.style.paddingRight = 7;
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
    }
}
