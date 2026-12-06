using System;
using System.Collections.Generic;
using JogoIncremental.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace JogoIncremental
{
    /// <summary>
    /// Interface UI Toolkit "Alquimista Urbano Lo-Fi" (Domínio Carbon):
    /// - Barra superior (Caixa, Estoques, Risco Cozy, Ir ao Beco V, Grimório G, Construir B, Celular Tab, Giro Q/E);
    /// - Janela do Modal 3D deslocada à direita (RenderTexture das 7 Mini-Cenas Especiais);
    /// - Gaveta do Grimório do Alquimista (Prestígio + 4 Talentos Fundadores);
    /// - Celular retrátil com 3 abas: Pedidos (Entrega Rápida ou Beco +30%), Catálogo Matriz e Equipe.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class BasementHudController : MonoBehaviour
    {
        [SerializeField] BasementRoomController roomController;

        UIDocument _uiDoc;
        VisualElement _root;

        // Topo & Barrinha de Necessidades (Energia, Fome, Diversão)
        Label _moneyLabel;
        Label _stockSummaryLabel;
        Label _riskBadgeLabel;
        Button _convenienceToggleBtn;
        Button _alleyToggleBtn;
        Button _grimoireToggleBtn;
        Button _buildToggleBtn;
        Button _phoneToggleBtn;

        VisualElement _energyFill;
        VisualElement _hungerFill;
        VisualElement _funFill;
        Label _energyPctLabel;
        Label _hungerPctLabel;
        Label _funPctLabel;
        Label _moodStatusLabel;
        Label _toastBanner;

        // Gaveta da Loja de Conveniência 24h
        VisualElement _convenienceDrawer;
        Label _convenienceFridgeLabel;
        VisualElement _convenienceItemsContainer;

        // Barra inferior de Construção (The Sims)
        VisualElement _buildToolbar;
        Label _buildHintLabel;

        // Modal 3D de Mini-Cena
        VisualElement _modalWindow;
        Label _modalTitleLabel;
        Label _modalHintLabel;
        Label _modalLiveGradeLabel;
        Image _modalStageImage;

        // Grimório Vivo (Prestígio & Árvore de Talentos)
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

            BuildUiTree();
            if (roomController != null)
                roomController.StateChanged += RefreshAllUi;

            RefreshAllUi();
        }

        void OnDestroy()
        {
            if (roomController != null)
                roomController.StateChanged -= RefreshAllUi;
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
                if (kb.tabKey.wasPressedThisFrame)
                {
                    _isPhoneOpen = !_isPhoneOpen;
                    RefreshAllUi();
                }
                if (kb.gKey.wasPressedThisFrame)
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

            bool overUi = IsPointInVisibleElement(_phoneDrawer, panelPos)
                          || IsPointInVisibleElement(_grimoireDrawer, panelPos)
                          || IsPointInVisibleElement(_convenienceDrawer, panelPos)
                          || IsPointInVisibleElement(_buildToolbar, panelPos)
                          || IsPointInVisibleElement(_modalWindow, panelPos)
                          || panelPos.y <= 92f;
            roomController.IsMouseOverHudUi = overUi;

            MiniSceneModalStage stage = roomController.ModalStage;
            if (stage != null && stage.IsOpen && _modalStageImage != null)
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

            // 1. Barra Superior Lo-Fi
            var topBar = new VisualElement();
            topBar.style.flexDirection = FlexDirection.Row;
            topBar.style.alignItems = Align.Center;
            topBar.style.justifyContent = Justify.SpaceBetween;
            topBar.style.height = 52;
            topBar.style.paddingLeft = 14;
            topBar.style.paddingRight = 14;
            topBar.style.backgroundColor = new Color(0.09f, 0.09f, 0.12f, 0.94f);
            topBar.style.borderBottomWidth = 2;
            topBar.style.borderBottomColor = new Color(0.82f, 0.54f, 0.26f, 0.85f);

            _moneyLabel = CreateStyledLabel(17, new Color(0.98f, 0.82f, 0.42f), bold: true);
            _stockSummaryLabel = CreateStyledLabel(12, new Color(0.84f, 0.86f, 0.90f));
            _riskBadgeLabel = CreateStyledLabel(12, new Color(0.45f, 0.90f, 0.62f), bold: true);

            var rightButtons = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            Button rotQ = CreateActionButton(Loc.Get("hud.rotate_cam_q"), () => roomController?.RotateCameraQuarterTurn(-1));
            Button rotE = CreateActionButton(Loc.Get("hud.rotate_cam_e"), () => roomController?.RotateCameraQuarterTurn(1));
            _convenienceToggleBtn = CreateActionButton(Loc.Get("ui.convenience_go"), () => roomController?.SetConvenienceScreen(!roomController.IsInConvenienceScreen));
            _alleyToggleBtn = CreateActionButton(Loc.Get("ui.alley_go"), () => roomController?.SetAlleyScreen(!roomController.IsInAlleyScreen));
            _grimoireToggleBtn = CreateActionButton(Loc.Get("ui.grimoire_btn"), () =>
            {
                _isGrimoireOpen = !_isGrimoireOpen;
                RefreshAllUi();
            });
            _buildToggleBtn = CreateActionButton(Loc.Get("ui.build_mode"), () => roomController?.SetBuildMode(!roomController.IsBuildMode));
            _phoneToggleBtn = CreateActionButton(Loc.Get("ui.phone"), () =>
            {
                _isPhoneOpen = !_isPhoneOpen;
                RefreshAllUi();
            });

            rightButtons.Add(rotQ);
            rightButtons.Add(rotE);
            rightButtons.Add(_convenienceToggleBtn);
            rightButtons.Add(_alleyToggleBtn);
            rightButtons.Add(_grimoireToggleBtn);
            rightButtons.Add(_buildToggleBtn);
            rightButtons.Add(_phoneToggleBtn);

            topBar.Add(_moneyLabel);
            topBar.Add(_stockSummaryLabel);
            topBar.Add(_riskBadgeLabel);
            topBar.Add(rightButtons);
            _root.Add(topBar);

            // 1.5. Barra compacta de Necessidades Cozy (Energia, Fome, Diversão + Humor + Toast)
            var needsBar = new VisualElement();
            needsBar.style.flexDirection = FlexDirection.Row;
            needsBar.style.alignItems = Align.Center;
            needsBar.style.justifyContent = Justify.SpaceBetween;
            needsBar.style.height = 34;
            needsBar.style.paddingLeft = 14;
            needsBar.style.paddingRight = 14;
            needsBar.style.backgroundColor = new Color(0.08f, 0.09f, 0.12f, 0.88f);
            needsBar.style.borderBottomWidth = 1;
            needsBar.style.borderBottomColor = new Color(1f, 1f, 1f, 0.08f);

            var metersRow = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            metersRow.Add(CreateNeedMeterWidget(Loc.Get("needs.energy"), new Color(0.95f, 0.76f, 0.28f), out _energyFill, out _energyPctLabel));
            metersRow.Add(CreateNeedMeterWidget(Loc.Get("needs.hunger"), new Color(0.36f, 0.86f, 0.54f), out _hungerFill, out _hungerPctLabel));
            metersRow.Add(CreateNeedMeterWidget(Loc.Get("needs.fun"), new Color(0.42f, 0.78f, 0.98f), out _funFill, out _funPctLabel));

            _toastBanner = CreateStyledLabel(12, new Color(1f, 0.86f, 0.42f), bold: true);
            _toastBanner.style.backgroundColor = new Color(0.22f, 0.17f, 0.12f, 0.94f);
            _toastBanner.style.paddingLeft = 10;
            _toastBanner.style.paddingRight = 10;
            _toastBanner.style.paddingTop = 3;
            _toastBanner.style.paddingBottom = 3;
            SetBorder(_toastBanner, 1f, new Color(0.92f, 0.68f, 0.30f, 0.55f));
            SetRadius(_toastBanner, 5f);
            _toastBanner.style.display = DisplayStyle.None;

            _moodStatusLabel = CreateStyledLabel(11, new Color(0.62f, 0.92f, 0.74f), bold: true);

            needsBar.Add(metersRow);
            needsBar.Add(_toastBanner);
            needsBar.Add(_moodStatusLabel);
            _root.Add(needsBar);

            // 2. Área Central
            var middleArea = new VisualElement();
            middleArea.pickingMode = PickingMode.Ignore;
            middleArea.style.flexGrow = 1f;
            middleArea.style.flexDirection = FlexDirection.Row;
            middleArea.style.justifyContent = Justify.FlexEnd;
            middleArea.style.alignItems = Align.Center;
            middleArea.style.paddingRight = 16;
            middleArea.style.paddingTop = 10;
            middleArea.style.paddingBottom = 10;

            // Gaveta do Grimório Vivo (Prestígio & 4 Talentos)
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
            _phoneDrawer.style.width = 335;
            _phoneDrawer.style.height = 470;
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

            // Gaveta da Loja de Conveniência 24h (aparece quando o jogador visita a Conveniência!)
            _convenienceDrawer = new VisualElement();
            _convenienceDrawer.style.width = 360;
            _convenienceDrawer.style.height = 470;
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

            // 3. Barra Inferior do Modo Construção (Matriz The Sims)
            _buildToolbar = new VisualElement();
            _buildToolbar.style.backgroundColor = new Color(0.09f, 0.10f, 0.13f, 0.95f);
            _buildToolbar.style.paddingLeft = 14;
            _buildToolbar.style.paddingRight = 14;
            _buildToolbar.style.paddingTop = 8;
            _buildToolbar.style.paddingBottom = 10;
            _buildToolbar.style.borderTopWidth = 2;
            _buildToolbar.style.borderTopColor = new Color(0.32f, 0.85f, 0.55f);
            _buildToolbar.style.display = DisplayStyle.None;

            _buildHintLabel = CreateStyledLabel(12, new Color(0.75f, 0.92f, 0.80f), text: Loc.Get("hud.build_hint"));
            _buildToolbar.Add(_buildHintLabel);

            var buildRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginTop = 6 } };
            IReadOnlyList<BasementItemSpec> specs = BasementCatalog.AllSpecs;
            for (int i = 0; i < specs.Count; i++)
            {
                BasementItemSpec spec = specs[i];
                BasementItemKind captured = spec.Kind;
                string label = $"{Loc.Get(spec.NameKey)} ({Loc.Money(spec.CostDollars)})";
                buildRow.Add(CreateActionButton(label, () => roomController?.SetBuildMode(true, captured)));
            }
            _buildToolbar.Add(buildRow);
            _root.Add(_buildToolbar);
        }

        void RefreshAllUi()
        {
            if (_root == null || roomController == null)
                return;

            BasementWorldState w = roomController.World;
            _moneyLabel.text = $"{Loc.Get("hud.money")}: {Loc.Money(w.MoneyDollars)}";
            _convenienceToggleBtn.text = Loc.Get(roomController.IsInConvenienceScreen ? "ui.convenience_back_basement" : "ui.convenience_go");
            _alleyToggleBtn.text = Loc.Get(roomController.IsInAlleyScreen ? "ui.alley_back_basement" : "ui.alley_go");

            RefreshNeedsBar(w.PlayerNeeds);

            string toastKey = roomController.ActiveToastKey;
            bool hasToast = !string.IsNullOrEmpty(toastKey);
            _toastBanner.style.display = hasToast ? DisplayStyle.Flex : DisplayStyle.None;
            if (hasToast)
                _toastBanner.text = Loc.Get(toastKey);

            string buildRefusal = roomController.LastBuildGhostRefusalKey;
            _buildHintLabel.text = string.IsNullOrEmpty(buildRefusal)
                ? Loc.Get("hud.build_hint")
                : $"{Loc.Get("hud.build_hint")}   •   {Loc.Get(buildRefusal)}";
            _buildHintLabel.style.color = string.IsNullOrEmpty(buildRefusal)
                ? new Color(0.75f, 0.92f, 0.80f)
                : new Color(1.0f, 0.58f, 0.54f);

            int rawCount = CountStage(w.Batches, BatchStage.RawHarvest);
            int curedCount = CountStage(w.Batches, BatchStage.Cured) + CountStage(w.Batches, BatchStage.Infused);
            int packedCount = CountStage(w.Batches, BatchStage.Packaged);
            _stockSummaryLabel.text =
                $"{Loc.Get("hud.raw_stock")}: {rawCount}  |  {Loc.Get("hud.cured_stock")}: {curedCount}  |  {Loc.Get("hud.packed_stock")}: {packedCount}";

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

            if (modalOpen && _modalStageImage.image != stage.StageTexture)
                _modalStageImage.image = stage.StageTexture;

            if (showConv)
                RebuildConvenienceContent();
            if (_isGrimoireOpen)
                RebuildGrimoireContent();
            RebuildPhoneTabContent();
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
                    marginRight = 16,
                },
            };

            Label lbl = CreateStyledLabel(11, new Color(0.82f, 0.86f, 0.92f), bold: true, text: labelText);
            lbl.style.marginRight = 6;

            var bg = new VisualElement();
            bg.style.width = 76;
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
            pctLabel.style.marginLeft = 5;
            pctLabel.style.width = 30;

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
                for (int i = 0; i < w.ActiveOrders.Count; i++)
                {
                    ClientPhoneOrder ord = w.ActiveOrders[i];
                    int capturedIdx = i;
                    bool canDeliver = packedCount >= ord.RequiredCount;

                    var card = CreateCardContainer(highlighted: canDeliver);
                    var headerRow = CreateCardHeaderRow();
                    headerRow.Add(CreateStyledLabel(13, new Color(0.96f, 0.88f, 0.68f), bold: true, text: Loc.Get(ord.ClientNameKey)));
                    string minGradeTxt = Loc.Get(GrimoirePrestigeRules.LocalizationKeyForGrade(ord.MinGrade));
                    headerRow.Add(CreatePillBadge(
                        Loc.Format("phone.order.min_grade", minGradeTxt),
                        new Color(0.16f, 0.22f, 0.30f),
                        new Color(0.68f, 0.86f, 0.96f)));
                    card.Add(headerRow);

                    Label msg = CreateStyledLabel(12, new Color(0.78f, 0.82f, 0.87f), text: Loc.Get(ord.FlavorKey));
                    msg.style.whiteSpace = WhiteSpace.Normal;
                    msg.style.marginTop = 4;
                    card.Add(msg);

                    card.Add(CreateCardDivider());

                    int estBase = Mathf.RoundToInt(ord.RequiredCount * ord.BasePricePerPack * GrimoirePrestigeRules.PriceMultiplierForGrade(ord.MinGrade));
                    string btnLabel = canDeliver
                        ? Loc.Format("phone.order.deliver_btn", ord.RequiredCount, Loc.Money(estBase) + "+")
                        : Loc.Get("phone.order.need_pack");

                    var actionRow = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };
                    Button btn = CreateActionButton(btnLabel, () => roomController.TryDeliverPhoneOrder(capturedIdx, out _));
                    btn.SetEnabled(canDeliver);
                    actionRow.Add(btn);

                    if (canDeliver)
                    {
                        Button alleyBtn = CreateActionButton(Loc.Get("phone.order.alley_btn"), () => roomController.StartAlleyHandoffForOrder(capturedIdx));
                        alleyBtn.style.backgroundColor = new Color(0.20f, 0.38f, 0.30f);
                        actionRow.Add(alleyBtn);
                    }

                    card.Add(actionRow);
                    _phoneContent.Add(card);
                }
                return;
            }

            if (_activePhoneTab == 1)
            {
                IReadOnlyList<BasementItemSpec> specs = BasementCatalog.AllSpecs;
                for (int i = 0; i < specs.Count; i++)
                {
                    BasementItemSpec spec = specs[i];
                    BasementItemKind kind = spec.Kind;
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
                    Button pickBtn = CreateActionButton(Loc.Get("ui.build_mode"), () => roomController.SetBuildMode(true, kind));
                    card.Add(pickBtn);
                    _phoneContent.Add(card);
                }
                return;
            }

            var crewCard = CreateCardContainer(highlighted: w.HasHiredOperator);
            crewCard.Add(CreateStyledLabel(14, new Color(0.62f, 0.94f, 0.74f), bold: true, text: Loc.Get("phone.crew.botanist_name")));
            Label crewDesc = CreateStyledLabel(12, new Color(0.78f, 0.82f, 0.88f), text: Loc.Get("phone.crew.botanist_desc"));
            crewDesc.style.whiteSpace = WhiteSpace.Normal;
            crewDesc.style.marginTop = 4;
            crewCard.Add(crewDesc);
            crewCard.Add(CreateCardDivider());

            if (w.HasHiredOperator)
            {
                crewCard.Add(CreateStyledLabel(13, new Color(0.45f, 0.92f, 0.62f), bold: true,
                    text: Loc.Format("phone.crew.hired_status", Loc.Get("phone.crew.botanist_name"))));
            }
            else
            {
                Button hireBtn = CreateActionButton(
                    Loc.Format("phone.crew.hire_btn", Loc.Money(BasementSliceRules.HireCostDollars)),
                    () => roomController.TryHireOperator());
                hireBtn.SetEnabled(w.MoneyDollars >= BasementSliceRules.HireCostDollars);
                hireBtn.style.marginTop = 6;
                crewCard.Add(hireBtn);
            }
            _phoneContent.Add(crewCard);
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
            SetRadius(btn, 4f);
            btn.style.marginBottom = 4;
            btn.style.paddingLeft = 8;
            btn.style.paddingRight = 8;
            btn.style.paddingTop = 4;
            btn.style.paddingBottom = 4;
            return btn;
        }

        static int CountStage(IReadOnlyList<ProductBatch> batches, BatchStage st)
        {
            int c = 0;
            for (int i = 0; i < batches.Count; i++)
            {
                if (batches[i].Stage == st)
                    c++;
            }
            return c;
        }
    }
}
