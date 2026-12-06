using System;
using System.Collections.Generic;
using JogoIncremental.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace JogoIncremental
{
    public enum ModalMiniGameMode : byte
    {
        None = 0,
        PotPlant = 1,
        PotWater = 2,
        PotHarvest = 3,
        CuringRack = 4,
        TerpeneInfuser = 5,
        PackingBench = 6,
        AlleyHandoff = 7,
        EdiblesKitchen = 8,
    }

    /// <summary>
    /// Palco 3D isolado dos Mini-Games Especiais (Domínio Carbon):
    /// renderiza um mini-estúdio quente Lo-Fi em RenderTexture (zero obstrução de paredes do cômodo!)
    /// onde o jogador manipula fisicamente o saco de terra (cortar abas + inclinar + sacudir), tubinho + 3 montinhos,
    /// regador em anéis móveis, poda giratória 360°, varal de cura (B-&gt;A), infusor (A-&gt;S/S+) e ziplock!
    /// </summary>
    public sealed class MiniSceneModalStage : MonoBehaviour
    {
        enum PlantSubPhase : byte { SnipBag = 0, PourSoil = 1, SowAndCover = 2 }
        enum KitchenSubPhase : byte { StirButter = 0, AddBuds = 1, BakeOven = 2 }

        Camera _stageCamera;
        RenderTexture _renderTexture;
        Transform _stageRoot;
        Transform _propsRoot;

        ModalMiniGameMode _activeMode;
        PlantSubPhase _plantSubPhase;
        CraftGrade _previewCeilingGrade = CraftGrade.B;
        Action<float> _onCompletedWithAccuracy01;
        Action<float> _onSinglePackCompleted;
        Action _onMicroActionPulse;
        bool _isInitialSeedWatering;
        int _requestedBudsOnTableCount = 3;

        // Estados puros de Game.Core
        PourBagStepState _pourBagState;
        SeedSowStepState _seedState;
        WaterBullseyeStepState _waterState;
        TurntableHarvestStepState _harvestState;
        CuringRackStepState _cureState;
        ZipPackStepState _zipState;
        AlleyHandoffStepState _alleyState;
        float _pourSavedScore01;
        int _infuserHits;
        int _infuserMisses;
        float _infuserPulsePhase;

        // Referências visuais dinâmicas do palco 3D
        static Mesh s_hollowPotOuterMesh;
        static Mesh s_hollowPotInnerMesh;
        static Mesh s_concaveSoilMesh;
        static Mesh s_hollowRingMesh;

        Transform _potVisual;
        Transform _soilSurfaceDisk;
        Transform _seedDimpleMarker;
        Material _soilDynamicMat;
        Transform _targetBandRing;
        Transform _soilBagRoot;
        readonly List<Transform> _bagTabs = new List<Transform>();
        Transform _vialRoot;
        Transform _vialCap;
        Transform _seedSphere;
        bool _seedDropVisualSpawned;
        float _seedLandingAngleRad;
        float _seedDropHeightOffset;
        readonly List<Transform> _soilChunks = new List<Transform>();
        readonly Vector3[] _soilChunkClosedTargets = new Vector3[3];
        Transform _wateringCanRoot;
        Transform _waterAimDot;
        readonly List<Transform> _waterRings = new List<Transform>();
        readonly List<Renderer> _waterRingRenderers = new List<Renderer>();
        Transform _waterProgressDisc;
        Transform _turntablePlantRoot;
        readonly List<Transform> _harvestBranches = new List<Transform>();
        readonly List<Transform> _cureBranches = new List<Transform>();
        Transform _airflowNeedle;
        Transform _pipetteRoot;
        Transform _pipetteBulb;
        Transform _harmonicRing;
        Renderer _harmonicRingRenderer;
        readonly List<Renderer> _infuserBudRenderers = new List<Renderer>();
        readonly List<Renderer> _infuserDropLamps = new List<Renderer>();
        float _pipetteSqueeze01;
        readonly List<Transform> _packBuds = new List<Transform>();
        readonly List<Vector3> _packBudHomePositions = new List<Vector3>();
        readonly List<Quaternion> _packBudHomeRotations = new List<Quaternion>();
        readonly List<bool> _packBudUsed = new List<bool>();
        int _draggedBudIdx = -1;
        int _fallingBudIdx = -1;
        float _fallingBudVelY;
        bool _fallingBudIntoPouch;
        float _pouchBounce01;
        bool _isDraggingSealedPouch;
        float _packAccumulatedScore;
        Transform _zipSliderKnob;
        Transform _zipTopSealBar;
        Transform _zipSealedProgressBar;
        Transform _pouchFrontWallPivot;
        Transform _pouchBody;
        Transform _packOutputTray;
        readonly List<Transform> _alleyBills = new List<Transform>();
        Transform _alleyPouch;

        // 8º Mini-Game: Cozinha de Comestíveis Artesanais (Infundir manteiga -> Misturar 2 brotos -> Assar no ponto dourado)
        KitchenSubPhase _kitchenSubPhase;
        float _kitchenButterStir01;
        int _kitchenBudsAdded;
        float _kitchenOvenTemp01;
        float _kitchenOvenDir = 1f;
        float _kitchenAccuracyAcc;
        Transform _kitchenSpoonPivot;
        Renderer _kitchenButterRenderer;
        readonly List<Transform> _kitchenBuds = new List<Transform>();
        Transform _kitchenOvenNeedle;
        Renderer _kitchenBrownieTrayRenderer;
        CannabisStrainId _activeModalStrain = CannabisStrainId.BrisaVerde;

        readonly List<Transform> _dropletPool = new List<Transform>();
        int _nextDropletIdx;
        float _dropletSpawnTimer;
        Vector2 _lastPointerUv;

        static readonly Vector3 StageOrigin = new Vector3(0f, -60f, 0f);
        static readonly Vector3[] BullseyeOffsets =
        {
            new Vector3(-0.112f, 0.016f, -0.058f),
            new Vector3(0.112f, 0.016f, -0.058f),
            new Vector3(0.0f, 0.016f, 0.124f),
        };

        public bool IsOpen => _activeMode != ModalMiniGameMode.None;
        public ModalMiniGameMode ActiveMode => _activeMode;
        public RenderTexture StageTexture => _renderTexture;
        public string CurrentTitleKey { get; private set; } = string.Empty;
        public string CurrentHintKey { get; private set; } = string.Empty;
        public int CurrentInfuserHits => _infuserHits;
        public float CurrentLiveAccuracy01 { get; private set; } = 1.0f;
        public CraftGrade PreviewCeilingGrade => _previewCeilingGrade;

        public void InitializeStage(Action onMicroActionPulse)
        {
            _onMicroActionPulse = onMicroActionPulse;
            bool hasGpu = SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
            if (hasGpu && _renderTexture == null)
            {
                _renderTexture = new RenderTexture(900, 600, 24, RenderTextureFormat.ARGB32)
                {
                    name = "LoFiMiniSceneRT",
                    antiAliasing = 4,
                };
                _renderTexture.Create();
            }

            if (_stageRoot != null)
                return;

            _stageRoot = new GameObject("MiniSceneStage3D").transform;
            _stageRoot.SetParent(transform, false);
            _stageRoot.position = StageOrigin;

            // Câmera dedicada enxergando apenas o palco isolado a Y = -60
            var camGo = new GameObject("MiniSceneStageCamera");
            camGo.transform.SetParent(_stageRoot, false);
            camGo.transform.localPosition = new Vector3(0f, 1.55f, -1.85f);
            camGo.transform.localRotation = Quaternion.Euler(34f, 0f, 0f);
            _stageCamera = camGo.AddComponent<Camera>();
            _stageCamera.clearFlags = CameraClearFlags.SolidColor;
            _stageCamera.backgroundColor = new Color(0.11f, 0.10f, 0.14f, 1f);
            _stageCamera.fieldOfView = 34f;
            _stageCamera.nearClipPlane = 0.1f;
            _stageCamera.farClipPlane = 12f;
            if (hasGpu && _renderTexture != null)
                _stageCamera.targetTexture = _renderTexture;
            _stageCamera.enabled = false;

            // Tampo de madeira escura + fundo de bancada Lo-Fi + 2 luzes quentes/violeta
            Material woodMat = LoFiMaterialPalette.GetLit("StageBenchWood", new Color(0.24f, 0.18f, 0.14f), 0.32f);
            Material backMat = LoFiMaterialPalette.GetLit("StageBackdrop", new Color(0.14f, 0.13f, 0.18f), 0.15f);
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "WorkbenchTop", _stageRoot,
                new Vector3(0f, -0.08f, 0.15f), new Vector3(3.2f, 0.14f, 2.2f), woodMat);
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "WorkbenchBack", _stageRoot,
                new Vector3(0f, 0.9f, 1.15f), new Vector3(3.4f, 2.2f, 0.12f), backMat);

            var warmLightGo = new GameObject("WarmDeskLamp");
            warmLightGo.transform.SetParent(_stageRoot, false);
            warmLightGo.transform.localPosition = new Vector3(-0.9f, 1.8f, -0.6f);
            var warmLight = warmLightGo.AddComponent<Light>();
            warmLight.type = LightType.Point;
            warmLight.color = new Color(1.0f, 0.78f, 0.52f);
            warmLight.intensity = 3.6f;
            warmLight.range = 6.5f;

            var rimLightGo = new GameObject("LoFiRimLight");
            rimLightGo.transform.SetParent(_stageRoot, false);
            rimLightGo.transform.localPosition = new Vector3(1.1f, 1.5f, 0.6f);
            var rimLight = rimLightGo.AddComponent<Light>();
            rimLight.type = LightType.Point;
            rimLight.color = new Color(0.62f, 0.48f, 0.95f);
            rimLight.intensity = 2.2f;
            rimLight.range = 5.5f;

            _propsRoot = new GameObject("ActiveMiniGameProps").transform;
            _propsRoot.SetParent(_stageRoot, false);

            // Pool zero-GC de gotas/partículas de terra/água
            Material dropMat = LoFiMaterialPalette.GetLit("SoilParticle", new Color(0.22f, 0.16f, 0.12f), 0.15f);
            for (int i = 0; i < 18; i++)
            {
                GameObject p = LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Sphere, "Particle_" + i, _stageRoot,
                    new Vector3(0f, -5f, 0f), Vector3.one * 0.045f, dropMat);
                p.SetActive(false);
                _dropletPool.Add(p.transform);
            }
        }

        public void OpenMiniGame(
            ModalMiniGameMode mode,
            CraftGrade ceilingGrade,
            Action<float> onCompletedWithAccuracy01,
            bool isInitialSeedWatering = false,
            int budsOnTableCount = 3,
            Action<float> onSinglePackCompleted = null,
            CannabisStrainId strain = CannabisStrainId.BrisaVerde)
        {
            ClearProps();
            _activeMode = mode;
            _activeModalStrain = strain;
            _previewCeilingGrade = ceilingGrade;
            _onCompletedWithAccuracy01 = onCompletedWithAccuracy01;
            _onSinglePackCompleted = onSinglePackCompleted;
            _isInitialSeedWatering = isInitialSeedWatering;
            _requestedBudsOnTableCount = Mathf.Clamp(budsOnTableCount, 1, 5);
            _pilotElapsedSeconds = 0f;
            if (_stageCamera != null && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                _stageCamera.enabled = true;
            CurrentLiveAccuracy01 = 1.0f;

            switch (mode)
            {
                case ModalMiniGameMode.PotPlant:
                    SetStageCameraPose(new Vector3(0f, 1.88f, -1.42f), pitchDeg: 49f, fovDeg: 33f);
                    SetupPotPlantScene();
                    break;
                case ModalMiniGameMode.PotWater:
                    SetStageCameraPose(new Vector3(0f, 2.24f, -1.00f), pitchDeg: 62f, fovDeg: 31f);
                    SetupPotWaterScene();
                    break;
                case ModalMiniGameMode.PotHarvest:
                    SetStageCameraPose(new Vector3(0f, 1.62f, -1.78f), pitchDeg: 36f, fovDeg: 34f);
                    SetupPotHarvestScene();
                    break;
                case ModalMiniGameMode.CuringRack:
                    SetStageCameraPose(new Vector3(0f, 1.55f, -1.85f), pitchDeg: 34f, fovDeg: 34f);
                    SetupCuringRackScene();
                    break;
                case ModalMiniGameMode.TerpeneInfuser:
                    SetStageCameraPose(new Vector3(0f, 2.08f, -1.16f), pitchDeg: 58f, fovDeg: 32f);
                    SetupTerpeneInfuserScene();
                    break;
                case ModalMiniGameMode.PackingBench:
                    SetStageCameraPose(new Vector3(0f, 1.18f, -1.96f), pitchDeg: 26f, fovDeg: 33f);
                    SetupPackingBenchScene();
                    break;
                case ModalMiniGameMode.AlleyHandoff:
                    SetStageCameraPose(new Vector3(0f, 1.60f, -1.75f), pitchDeg: 36f, fovDeg: 34f);
                    SetupAlleyHandoffScene();
                    break;
                case ModalMiniGameMode.EdiblesKitchen:
                    SetStageCameraPose(new Vector3(0f, 1.72f, -1.62f), pitchDeg: 42f, fovDeg: 34f);
                    SetupEdiblesKitchenScene();
                    break;
            }
        }

        void SetStageCameraPose(Vector3 localPos, float pitchDeg, float fovDeg)
        {
            if (_stageCamera == null)
                return;
            _stageCamera.transform.localPosition = localPos;
            _stageCamera.transform.localRotation = Quaternion.Euler(pitchDeg, 0f, 0f);
            _stageCamera.fieldOfView = fovDeg;
        }

        public void CloseModal()
        {
            _activeMode = ModalMiniGameMode.None;
            _onCompletedWithAccuracy01 = null;
            _onSinglePackCompleted = null;
            _draggedBudIdx = -1;
            _fallingBudIdx = -1;
            _isDraggingSealedPouch = false;
            if (_stageCamera != null)
                _stageCamera.enabled = false;
            ClearProps();
        }

        void OnDestroy()
        {
            if (_renderTexture != null)
            {
                _renderTexture.Release();
                Destroy(_renderTexture);
            }
        }

        float _pilotElapsedSeconds;

        /// <summary>
        /// Condução autônoma passo a passo (para a IA Playtester em -batchmode -nographics sem mexer no cursor do SO):
        /// exercita os estados reais do mini-game aberto, pulsa as mãos do boneco 3D e conclui com a precisão da persona.
        /// </summary>
        public bool StepAutonomousPilot(float targetAccuracy01, float dt)
        {
            if (!IsOpen)
                return false;

            _pilotElapsedSeconds += dt;
            CurrentLiveAccuracy01 = Mathf.Clamp01(targetAccuracy01);
            _onMicroActionPulse?.Invoke();
            UpdateFallingParticles(dt);

            if (_pilotElapsedSeconds < 0.45f)
                return false;

            if (_activeMode == ModalMiniGameMode.PackingBench && _onSinglePackCompleted != null)
            {
                int remaining = Mathf.Max(1, _zipState.TotalBudsOnTable - _zipState.CompletedPacksInTrayCount);
                for (int i = 0; i < remaining; i++)
                    _onSinglePackCompleted.Invoke(CurrentLiveAccuracy01);
            }

            CompleteCurrentMiniGame(CurrentLiveAccuracy01);
            return true;
        }

        /// <summary>
        /// Chamado por frame pela HUD passando a posição UV [0..1] do mouse dentro da janela do Modal
        /// (0,0 = canto inferior esquerdo; 1,1 = canto superior direito).
        /// </summary>
        public void TickPointerInput(Vector2 pointerUv, bool isPointerInsideModal, float dt)
        {
            if (!IsOpen || _stageCamera == null)
                return;

            Mouse mouse = Mouse.current;
            Keyboard kb = Keyboard.current;
            bool leftDown = isPointerInsideModal && mouse != null && mouse.leftButton.wasPressedThisFrame;
            bool leftHeld = isPointerInsideModal && mouse != null && mouse.leftButton.isPressed;
            bool leftUp = mouse != null && mouse.leftButton.wasReleasedThisFrame;
            bool rightHeld = isPointerInsideModal && mouse != null && mouse.rightButton.isPressed;
            float scrollY = isPointerInsideModal && mouse != null ? mouse.scroll.ReadValue().y : 0f;
            TickPointerWithButtons(pointerUv, leftDown, leftHeld, leftUp, rightHeld, scrollY, kb, dt);
        }

        public void TickPointerWithButtons(
            Vector2 pointerUv,
            bool leftDown,
            bool leftHeld,
            bool leftUp,
            bool rightHeld,
            float scrollY,
            Keyboard kb,
            float dt)
        {
            if (!IsOpen || _stageCamera == null)
                return;

            float verticalSpeed01 = Mathf.Clamp01(Mathf.Abs(pointerUv.y - _lastPointerUv.y) / Mathf.Max(0.001f, dt) * 0.45f);
            float horizDelta = pointerUv.x - _lastPointerUv.x;
            _lastPointerUv = pointerUv;

            Ray ray = _stageCamera.ViewportPointToRay(new Vector3(
                Mathf.Clamp01(pointerUv.x),
                Mathf.Clamp01(pointerUv.y),
                0f));

            UpdateFallingParticles(dt);

            switch (_activeMode)
            {
                case ModalMiniGameMode.PotPlant:
                    TickPotPlant(ray, pointerUv, horizDelta, leftDown, leftHeld, leftUp, verticalSpeed01, kb, dt);
                    break;
                case ModalMiniGameMode.PotWater:
                    TickPotWater(ray, leftHeld, kb, dt);
                    break;
                case ModalMiniGameMode.PotHarvest:
                    TickPotHarvest(ray, leftDown, rightHeld, horizDelta, scrollY, kb, dt);
                    break;
                case ModalMiniGameMode.CuringRack:
                    TickCuringRack(ray, leftDown, leftHeld, scrollY, horizDelta, dt);
                    break;
                case ModalMiniGameMode.TerpeneInfuser:
                    TickTerpeneInfuser(leftDown, kb, dt);
                    break;
                case ModalMiniGameMode.PackingBench:
                    TickPackingBench(ray, pointerUv, leftDown, leftHeld, leftUp, dt);
                    break;
                case ModalMiniGameMode.AlleyHandoff:
                    TickAlleyHandoff(ray, pointerUv, leftDown, leftHeld);
                    break;
                case ModalMiniGameMode.EdiblesKitchen:
                    TickEdiblesKitchen(ray, pointerUv, leftDown, leftHeld, kb, dt);
                    break;
            }
        }

        // =====================================================================
        // 1. VASO OCO: ARRASTAR LACRE -> VIRAR C/ A/D -> VIRAR SEMENTE C/ A/D -> 3 TERRINHAS
        // =====================================================================
        void SetupPotPlantScene()
        {
            _plantSubPhase = PlantSubPhase.SnipBag;
            _pourBagState = new PourBagStepState { TotalTopSegments = 4 };
            _seedState = new SeedSowStepState();
            _seedDropVisualSpawned = false;
            CurrentTitleKey = "modal.pot.title_plant";
            CurrentHintKey = "modal.pot.hint_snip";

            BuildClayPotOnWorkbench(initialSoilFill01: 0.02f, showTargetBand: true);

            // Saco de substrato com lacre superior contínuo para rasgar arrastando!
            _soilBagRoot = new GameObject("SoilBag").transform;
            _soilBagRoot.SetParent(_propsRoot, false);
            _soilBagRoot.localPosition = new Vector3(-0.56f, 0.44f, -0.04f);

            Material bagMat = LoFiMaterialPalette.GetLit("KraftBag", new Color(0.58f, 0.44f, 0.28f), 0.25f);
            Material innerBagMat = LoFiMaterialPalette.GetLit("KraftBagInner", new Color(0.22f, 0.15f, 0.10f), 0.10f);
            Material tabMat = LoFiMaterialPalette.GetLit("SnipTab", new Color(0.95f, 0.72f, 0.28f), 0.35f, 0.05f, new Color(0.32f, 0.20f, 0.04f));

            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "BagBody", _soilBagRoot,
                Vector3.zero, new Vector3(0.36f, 0.46f, 0.20f), bagMat, keepCollider: true);

            // Interior escuro da boca do saco (aparece quando o lacre é rasgado!)
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "BagOpenMouth", _soilBagRoot,
                new Vector3(0f, 0.225f, 0f), new Vector3(0.32f, 0.025f, 0.16f), innerBagMat);

            _bagTabs.Clear();
            for (int i = 0; i < 4; i++)
            {
                float x = -0.12f + i * 0.08f;
                GameObject tab = LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cube, "BagTab_" + i, _soilBagRoot,
                    new Vector3(x, 0.265f, 0f), new Vector3(0.082f, 0.075f, 0.21f), tabMat, keepCollider: true);
                _bagTabs.Add(tab.transform);
            }
        }

        static float ReadKeyboardHorizontalTiltAxis(Keyboard kb)
        {
            if (kb == null)
                return 0f;
            float axis = 0f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed)
                axis -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed)
                axis += 1f;
            return axis;
        }

        void TickPotPlant(
            Ray ray,
            Vector2 pointerUv,
            float horizDelta,
            bool leftDown,
            bool leftHeld,
            bool leftUp,
            float verticalShake01,
            Keyboard kb,
            float dt)
        {
            if (_plantSubPhase == PlantSubPhase.SnipBag)
            {
                if (leftHeld)
                {
                    // Arrastar o mouse segurando o clique sobre/perto do topo do saquinho rasga o lacre de ponta a ponta!
                    bool hitSeal = false;
                    if (Physics.Raycast(ray, out RaycastHit hit, 8f))
                    {
                        for (int i = 0; i < _bagTabs.Count; i++)
                        {
                            Transform tab = _bagTabs[i];
                            if (tab != null && tab.gameObject.activeSelf && hit.transform == tab)
                            {
                                tab.gameObject.SetActive(false);
                                StationMiniGameContract.TrySnipNextBagSegment(ref _pourBagState);
                                _onMicroActionPulse?.Invoke();
                                SpawnBurstParticle(tab.position, new Color(0.85f, 0.65f, 0.30f));
                                hitSeal = true;
                                break;
                            }
                        }
                    }

                    // Também permite simplesmente arrastar horizontalmente pela metade esquerda/superior onde está o saco
                    if (!hitSeal && pointerUv.x <= 0.62f && pointerUv.y >= 0.30f && Mathf.Abs(horizDelta) > 0.0005f)
                    {
                        int newlyTorn = StationMiniGameContract.StepDragTearBagTop(ref _pourBagState, Mathf.Abs(horizDelta) * 3.4f);
                        if (newlyTorn > 0)
                        {
                            SyncBagTabsToCutCount(_pourBagState.CutSegmentsCount);
                            _onMicroActionPulse?.Invoke();
                        }
                    }
                }

                if (_pourBagState.IsBagOpened)
                {
                    SyncBagTabsToCutCount(_pourBagState.TotalTopSegments);
                    _plantSubPhase = PlantSubPhase.PourSoil;
                    CurrentHintKey = "modal.pot.hint_pour";
                }
                return;
            }

            if (_plantSubPhase == PlantSubPhase.PourSoil)
            {
                // O mouse APENAS move/posiciona o saquinho sobre o vaso oco (nunca gira sozinho!)
                Plane dragPlane = new Plane(Vector3.back, _stageRoot.position + new Vector3(0f, 0.68f, 0f));
                if (dragPlane.Raycast(ray, out float enter))
                {
                    Vector3 worldPt = ray.GetPoint(enter);
                    Vector3 localPt = _stageRoot.InverseTransformPoint(worldPt);
                    localPt.x = Mathf.Clamp(localPt.x, -0.78f, 0.78f);
                    localPt.y = Mathf.Clamp(localPt.y, 0.60f, 0.98f);
                    _soilBagRoot.localPosition = Vector3.Lerp(_soilBagRoot.localPosition, new Vector3(localPt.x, localPt.y, 0f), dt * 15f);
                }

                // A e D inclinam o saquinho: A inclina p/ esquerda (+Z), D inclina p/ direita (-Z)!
                float keyAxis = ReadKeyboardHorizontalTiltAxis(kb);
                _pourBagState.SignedTiltDegrees = StationMiniGameContract.StepSignedTiltInput(
                    _pourBagState.SignedTiltDegrees,
                    keyAxis,
                    dt,
                    maxAbsTiltDeg: 108f);
                _pourBagState.TiltAngleDegrees = Mathf.Abs(_pourBagState.SignedTiltDegrees);
                _pourBagState.ShakeVelocity01 = Mathf.Abs(keyAxis) > 0.01f ? verticalShake01 : 0f;

                // Rotação visual: keyAxis > 0 (D) -> gira para a direita (-Z); keyAxis < 0 (A) -> gira para a esquerda (+Z)
                _soilBagRoot.localRotation = Quaternion.Euler(0f, 0f, -_pourBagState.SignedTiltDegrees);

                // Calcula a quina superior para onde a terra está escorrendo
                float cornerLocalX = _pourBagState.SignedTiltDegrees >= 0f ? 0.16f : -0.16f;
                Vector3 spoutWorld = _soilBagRoot.TransformPoint(new Vector3(cornerLocalX, 0.23f, 0f));
                Vector3 spoutStageLocal = _stageRoot.InverseTransformPoint(spoutWorld);
                bool overPot = Mathf.Abs(spoutStageLocal.x) <= 0.245f;
                _pourBagState.IsCursorOverOpening = overPot;

                float poured = StationMiniGameContract.StepTiltAndShakePour(ref _pourBagState, dt);
                if (poured > 0f || (_pourBagState.TiltAngleDegrees >= StationMiniGameContract.MinPourTiltDegrees && !overPot))
                {
                    _dropletSpawnTimer += dt;
                    if (_dropletSpawnTimer >= 0.038f)
                    {
                        _dropletSpawnTimer = 0f;
                        SpawnBurstParticle(spoutWorld, new Color(0.26f, 0.17f, 0.11f));
                        _onMicroActionPulse?.Invoke();
                    }
                }

                UpdateSoilHeightVisual(_pourBagState.ContainerFill01);
                CurrentLiveAccuracy01 = StationMiniGameContract.EvaluatePourStepScore01(in _pourBagState);

                // Quando a terra alcança a faixa verde interna (>= 0.75) e o jogador solta A/D (ou enche até 0.90), avança p/ a Semente!
                bool stoppedTilting = Mathf.Abs(keyAxis) < 0.01f && Mathf.Abs(_pourBagState.SignedTiltDegrees) <= 28f;
                if ((_pourBagState.ContainerFill01 >= 0.75f && stoppedTilting) || _pourBagState.ContainerFill01 >= 0.90f)
                {
                    _pourSavedScore01 = CurrentLiveAccuracy01;
                    _soilBagRoot.gameObject.SetActive(false);
                    if (_targetBandRing != null)
                        _targetBandRing.gameObject.SetActive(false);
                    SetupSeedSubPhase();
                }
                return;
            }

            // Subfase 3: Pote de Semente (vira com A ou D -> semente cai na terra e escorre pro meio -> fecha as 3 terrinhas!)
            TickSeedSowAndCover(ray, leftDown, leftHeld, kb, dt);
        }

        void SyncBagTabsToCutCount(int cutCount)
        {
            for (int i = 0; i < _bagTabs.Count; i++)
            {
                Transform tab = _bagTabs[i];
                if (tab != null && i < cutCount && tab.gameObject.activeSelf)
                {
                    SpawnBurstParticle(tab.position, new Color(0.85f, 0.65f, 0.30f));
                    tab.gameObject.SetActive(false);
                }
            }
        }

        void TickSeedSowAndCover(Ray ray, bool leftDown, bool leftHeld, Keyboard kb, float dt)
        {
            float soilTopY = ComputeSoilSurfaceLocalY(_pourBagState.ContainerFill01);

            if (!_seedState.SeedDroppedInHole)
            {
                // 1º: Tirar a tampa/rolha do potinho clássico clicando ou arrastando sobre ela!
                if (!_seedState.CapPopped)
                {
                    if ((leftDown || leftHeld) && Physics.Raycast(ray, out RaycastHit capHit, 8f))
                    {
                        if (_vialCap != null && (capHit.transform == _vialCap || capHit.transform.IsChildOf(_vialRoot)))
                        {
                            if (StationMiniGameContract.TryPopSeedVialCap(ref _seedState))
                            {
                                SpawnBurstParticle(_vialCap.position, new Color(0.82f, 0.62f, 0.36f));
                                _vialCap.gameObject.SetActive(false);
                                _onMicroActionPulse?.Invoke();
                            }
                        }
                    }
                    return;
                }

                // 2º: Com o potinho destampado, posiciona com o mouse sobre o vaso (sem girar pelo mouse!) e vira com A ou D!
                if (!_seedState.SeedReleased && _vialRoot != null)
                {
                    Plane vialPlane = new Plane(Vector3.back, _stageRoot.position + new Vector3(0f, 0.68f, 0f));
                    if (vialPlane.Raycast(ray, out float enter))
                    {
                        Vector3 localPt = _stageRoot.InverseTransformPoint(ray.GetPoint(enter));
                        localPt.x = Mathf.Clamp(localPt.x, -0.55f, 0.55f);
                        localPt.y = Mathf.Clamp(localPt.y, 0.64f, 0.90f);
                        _vialRoot.localPosition = Vector3.Lerp(_vialRoot.localPosition, new Vector3(localPt.x, localPt.y, 0f), dt * 15f);
                    }
                }

                float keyAxis = ReadKeyboardHorizontalTiltAxis(kb);
                Vector3 mouthStageLocal = _vialRoot != null
                    ? _stageRoot.InverseTransformPoint(_vialRoot.TransformPoint(new Vector3(0f, 0.17f, 0f)))
                    : Vector3.zero;
                float radialDist = Mathf.Sqrt(mouthStageLocal.x * mouthStageLocal.x + mouthStageLocal.z * mouthStageLocal.z);
                bool overPot = radialDist <= 0.225f;
                float landingRadial01 = Mathf.Clamp01(radialDist / 0.19f);

                if (!_seedState.SeedReleased && overPot && Mathf.Abs(mouthStageLocal.x) > 0.005f)
                    _seedLandingAngleRad = Mathf.Atan2(mouthStageLocal.z, mouthStageLocal.x);

                StationMiniGameContract.StepSeedVialTiltAndSlide(
                    ref _seedState,
                    keyAxis,
                    overPot,
                    landingRadial01,
                    dt);

                if (_vialRoot != null)
                {
                    if (!_seedState.SeedReleased)
                        _vialRoot.localRotation = Quaternion.Euler(0f, 0f, -_seedState.VialSignedTiltDegrees);
                    else
                        _vialRoot.localPosition = Vector3.Lerp(_vialRoot.localPosition, new Vector3(-0.72f, 0.75f, 0f), dt * 6f);
                }

                // Anima a semente caindo na superfície da terra e escorrendo suavemente até o centro da covinha!
                if (_seedState.SeedReleased && _seedSphere != null)
                {
                    if (!_seedDropVisualSpawned)
                    {
                        _seedDropVisualSpawned = true;
                        _seedSphere.SetParent(_propsRoot, true);
                        _seedDropHeightOffset = Mathf.Max(0.02f, mouthStageLocal.y - soilTopY);
                        _onMicroActionPulse?.Invoke();
                    }

                    _seedDropHeightOffset = Mathf.MoveTowards(_seedDropHeightOffset, 0f, dt * 1.9f);
                    float r = _seedState.SeedRadialOffset01 * 0.165f;
                    float slopeY = soilTopY - 0.022f * (1f - _seedState.SeedRadialOffset01) + _seedDropHeightOffset;
                    _seedSphere.localPosition = new Vector3(
                        Mathf.Cos(_seedLandingAngleRad) * r,
                        slopeY + 0.018f,
                        Mathf.Sin(_seedLandingAngleRad) * r);
                }

                if (_seedState.SeedDroppedInHole)
                {
                    if (_seedSphere != null)
                        _seedSphere.localPosition = new Vector3(0f, soilTopY - 0.012f, 0f);
                    if (_vialRoot != null)
                        _vialRoot.gameObject.SetActive(false);
                    for (int i = 0; i < _soilChunks.Count; i++)
                        _soilChunks[i].gameObject.SetActive(true);
                    CurrentHintKey = "modal.pot.hint_cover_soil";
                }
                return;
            }

            // Semente já escorreu para o centro: arrastar ou clicar nas 3 terrinhas desliza elas p/ fechar a cova!
            if ((leftDown || leftHeld) && Physics.Raycast(ray, out RaycastHit chunkHit, 8f))
            {
                for (int i = 0; i < _soilChunks.Count; i++)
                {
                    Transform chunk = _soilChunks[i];
                    if (chunk != null && hitMatches(chunkHit.transform, chunk))
                    {
                        if (StationMiniGameContract.TryCoverSoilChunk(ref _seedState, i))
                        {
                            SpawnBurstParticle(chunk.position, new Color(0.28f, 0.19f, 0.13f));
                            _onMicroActionPulse?.Invoke();
                        }
                        break;
                    }
                }
            }

            // Anima o deslize físico das terrinhas fechando sobre a semente no centro!
            bool allVisuallyClosed = true;
            for (int i = 0; i < _soilChunks.Count; i++)
            {
                bool covered = (_seedState.CoveredChunksMask & (1 << i)) != 0;
                if (!covered)
                {
                    allVisuallyClosed = false;
                    continue;
                }
                Transform chunk = _soilChunks[i];
                chunk.localPosition = Vector3.Lerp(chunk.localPosition, _soilChunkClosedTargets[i], dt * 14f);
                chunk.localScale = Vector3.Lerp(chunk.localScale, new Vector3(0.15f, 0.045f, 0.15f), dt * 14f);
                if (Vector3.Distance(chunk.localPosition, _soilChunkClosedTargets[i]) > 0.025f)
                    allVisuallyClosed = false;
            }

            if (_seedState.IsComplete && allVisuallyClosed)
            {
                float seedScore = StationMiniGameContract.EvaluateSeedSowScore01(in _seedState);
                CompleteCurrentMiniGame((_pourSavedScore01 * 0.65f) + (seedScore * 0.35f));
            }
        }

        void SetupSeedSubPhase()
        {
            _plantSubPhase = PlantSubPhase.SowAndCover;
            CurrentHintKey = "modal.pot.hint_seed";
            float soilTopY = ComputeSoilSurfaceLocalY(_pourBagState.ContainerFill01);

            // Marca a covinha escura no centro da terra para a semente escorrer até lá
            Material dimpleMat = LoFiMaterialPalette.GetLit("CenterDimple", new Color(0.14f, 0.09f, 0.06f), 0.08f);
            _seedDimpleMarker = LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cylinder, "SeedDimple", _propsRoot,
                new Vector3(0f, soilTopY - 0.016f, 0f), new Vector3(0.085f, 0.006f, 0.085f), dimpleMat).transform;

            _vialRoot = new GameObject("SeedVialWithCork").transform;
            _vialRoot.SetParent(_propsRoot, false);
            _vialRoot.localPosition = new Vector3(-0.30f, 0.74f, 0f);

            Material glassMat = LoFiMaterialPalette.GetLit("VialGlass", new Color(0.72f, 0.88f, 0.94f), 0.86f);
            Material corkMat = LoFiMaterialPalette.GetLit("VialCork", new Color(0.78f, 0.56f, 0.32f), 0.22f, 0.02f, new Color(0.26f, 0.16f, 0.05f));
            Material seedMat = LoFiMaterialPalette.GetLit("SeedGold", new Color(0.66f, 0.86f, 0.34f), 0.48f, 0.05f, new Color(0.18f, 0.26f, 0.06f));
            Material soilChunkMat = LoFiMaterialPalette.GetLit("SoilChunkMat", new Color(0.32f, 0.22f, 0.15f), 0.16f, 0.02f, new Color(0.12f, 0.08f, 0.04f));

            // Tubinho/potinho clássico com corpo translúcido e tampa/rolha no topo!
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cylinder, "VialBody", _vialRoot,
                Vector3.zero, new Vector3(0.115f, 0.155f, 0.115f), glassMat, keepCollider: true);

            _vialCap = LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cylinder, "CorkCap", _vialRoot,
                new Vector3(0f, 0.185f, 0f), new Vector3(0.132f, 0.052f, 0.132f), corkMat, keepCollider: true).transform;

            _seedSphere = LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Sphere, "Seed", _vialRoot,
                new Vector3(0f, -0.03f, 0f), Vector3.one * 0.066f, seedMat).transform;

            _soilChunks.Clear();
            for (int i = 0; i < 3; i++)
            {
                float ang = (30f + i * 120f) * Mathf.Deg2Rad;
                Vector3 openPos = new Vector3(Mathf.Cos(ang) * 0.145f, soilTopY + 0.018f, Mathf.Sin(ang) * 0.145f);
                _soilChunkClosedTargets[i] = new Vector3(Mathf.Cos(ang) * 0.032f, soilTopY + 0.006f, Mathf.Sin(ang) * 0.032f);
                GameObject chunk = LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Sphere, "SoilChunk_" + i, _propsRoot,
                    openPos, new Vector3(0.115f, 0.068f, 0.115f), soilChunkMat, keepCollider: true);
                chunk.SetActive(false); // Aparecem assim que a semente assenta no meio!
                _soilChunks.Add(chunk.transform);
            }
        }

        // =====================================================================
        // 2. REGAR NOS 3 ANÉIS VISÍVEIS DE CIMA (CÂMERA ALTA + ANÉIS OCOS 3D!)
        // =====================================================================
        void SetupPotWaterScene()
        {
            _waterState = new WaterBullseyeStepState { TotalTargets = 3 };
            CurrentTitleKey = "modal.pot.title_water";
            CurrentHintKey = "modal.pot.hint_water";

            const float waterSoilFill01 = 0.80f;
            BuildClayPotOnWorkbench(initialSoilFill01: waterSoilFill01, showTargetBand: false);
            float soilTopY = ComputeSoilSurfaceLocalY(waterSoilFill01);

            // Na 1ª rega logo após plantar ainda não há caule; na 2ª rega (50%) o broto jovem já nasceu no centro!
            if (!_isInitialSeedWatering)
            {
                Material sproutMat = LoFiMaterialPalette.GetLit("SproutGreen", new Color(0.32f, 0.76f, 0.38f), 0.35f);
                LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cylinder, "YoungStem", _propsRoot,
                    new Vector3(0f, soilTopY + 0.055f, 0f), new Vector3(0.034f, 0.065f, 0.034f), sproutMat);
            }

            // Cria os 3 ANÉIS OCOS 3D bem visíveis por cima da terra dentro do vaso oco!
            _waterRings.Clear();
            _waterRingRenderers.Clear();
            Mesh ringMesh = GetOrCreateHollowAnnulusMesh();
            for (int i = 0; i < 3; i++)
            {
                Material ringMat = LoFiMaterialPalette.CreateUniqueLit("WaterRing_" + i, new Color(0.26f, 0.86f, 1.0f), 0.65f);
                Vector3 ringPos = new Vector3(BullseyeOffsets[i].x, soilTopY + BullseyeOffsets[i].y, BullseyeOffsets[i].z);
                GameObject ringGo = CreateMeshChild("WaterRing3D_" + i, _propsRoot, ringMesh, ringMat, ringPos, new Vector3(0.056f, 0.012f, 0.056f));
                _waterRings.Add(ringGo.transform);
                _waterRingRenderers.Add(ringGo.GetComponent<Renderer>());
            }

            Material fillDiscMat = LoFiMaterialPalette.GetLit("WaterFillDisc", new Color(0.22f, 0.72f, 0.98f), 0.75f, 0.05f, new Color(0.08f, 0.34f, 0.52f));
            _waterProgressDisc = LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cylinder, "WaterProgressDisc", _propsRoot,
                new Vector3(BullseyeOffsets[0].x, soilTopY + 0.012f, BullseyeOffsets[0].z),
                new Vector3(0.01f, 0.005f, 0.01f), fillDiscMat).transform;

            Material aimMat = LoFiMaterialPalette.GetLit("WaterAimDot", new Color(0.55f, 0.90f, 1.0f), 0.5f, 0.05f, new Color(0.18f, 0.45f, 0.65f));
            _waterAimDot = LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cylinder, "WaterSpoutAim", _propsRoot,
                new Vector3(0f, soilTopY + 0.018f, 0f), new Vector3(0.038f, 0.004f, 0.038f), aimMat).transform;

            _wateringCanRoot = new GameObject("CopperWateringCan").transform;
            _wateringCanRoot.SetParent(_propsRoot, false);
            _wateringCanRoot.localPosition = new Vector3(0.52f, 0.68f, -0.06f);
            Material copperMat = LoFiMaterialPalette.GetLit("CopperCan", new Color(0.78f, 0.48f, 0.30f), 0.62f, 0.55f);
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cylinder, "CanBody", _wateringCanRoot,
                Vector3.zero, new Vector3(0.18f, 0.13f, 0.18f), copperMat);
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cylinder, "CanSpout", _wateringCanRoot,
                new Vector3(-0.17f, 0.02f, 0f), new Vector3(0.030f, 0.16f, 0.030f), copperMat)
                .transform.localRotation = Quaternion.Euler(0f, 0f, 56f);

            RefreshWaterRingsVisual(soilTopY);
        }

        void TickPotWater(Ray ray, bool leftHeld, Keyboard kb, float dt)
        {
            const float waterSoilFill01 = 0.80f;
            float soilTopY = ComputeSoilSurfaceLocalY(waterSoilFill01);

            Plane waterPlane = new Plane(Vector3.up, _stageRoot.position + new Vector3(0f, soilTopY + 0.016f, 0f));
            Vector3 spoutLandingLocal = new Vector3(0.18f, 0f, -0.06f);
            if (waterPlane.Raycast(ray, out float enter))
            {
                Vector3 hitWorld = ray.GetPoint(enter);
                spoutLandingLocal = _stageRoot.InverseTransformPoint(hitWorld);
                spoutLandingLocal.x = Mathf.Clamp(spoutLandingLocal.x, -0.32f, 0.32f);
                spoutLandingLocal.z = Mathf.Clamp(spoutLandingLocal.z, -0.28f, 0.28f);
                _wateringCanRoot.localPosition = Vector3.Lerp(
                    _wateringCanRoot.localPosition,
                    new Vector3(spoutLandingLocal.x + 0.31f, 0.68f, spoutLandingLocal.z - 0.04f),
                    dt * 15f);
                if (_waterAimDot != null)
                    _waterAimDot.localPosition = new Vector3(spoutLandingLocal.x, soilTopY + 0.019f, spoutLandingLocal.z);
            }

            bool pouringByKey = Mathf.Abs(ReadKeyboardHorizontalTiltAxis(kb)) > 0.01f;
            bool isPouring = leftHeld || pouringByKey;
            _wateringCanRoot.localRotation = Quaternion.Euler(0f, 0f, isPouring ? 34f : 0f);
            _waterState.IsPouring = isPouring;

            int idx = Mathf.Clamp(_waterState.CompletedTargets, 0, BullseyeOffsets.Length - 1);
            Vector3 targetPos = new Vector3(BullseyeOffsets[idx].x, soilTopY + BullseyeOffsets[idx].y, BullseyeOffsets[idx].z);

            float planarDist = Vector2.Distance(
                new Vector2(spoutLandingLocal.x, spoutLandingLocal.z),
                new Vector2(targetPos.x, targetPos.z));
            _waterState.IsHittingActiveBullseye = planarDist <= 0.115f;

            if (isPouring)
            {
                _dropletSpawnTimer += dt;
                if (_dropletSpawnTimer >= 0.042f)
                {
                    _dropletSpawnTimer = 0f;
                    SpawnBurstParticle(_stageRoot.TransformPoint(new Vector3(spoutLandingLocal.x, 0.62f, spoutLandingLocal.z)), new Color(0.38f, 0.82f, 1.0f));
                }
            }

            if (StationMiniGameContract.StepWaterBullseye(ref _waterState, dt))
            {
                _onMicroActionPulse?.Invoke();
                if (_soilDynamicMat != null)
                {
                    float moisture01 = (float)_waterState.CompletedTargets / _waterState.TotalTargets;
                    Color dry = new Color(0.28f, 0.20f, 0.14f);
                    Color wet = new Color(0.13f, 0.09f, 0.07f);
                    _soilDynamicMat.color = Color.Lerp(dry, wet, moisture01);
                }
            }

            RefreshWaterRingsVisual(soilTopY);
            CurrentLiveAccuracy01 = StationMiniGameContract.EvaluateWaterStepScore01(in _waterState);
            if (_waterState.IsComplete)
                CompleteCurrentMiniGame(CurrentLiveAccuracy01);
        }

        void RefreshWaterRingsVisual(float soilTopY)
        {
            int activeIdx = _waterState.CompletedTargets;
            float pulse = 1.0f + Mathf.Sin(Time.unscaledTime * 7f) * 0.08f;
            for (int i = 0; i < _waterRings.Count; i++)
            {
                Transform ring = _waterRings[i];
                Renderer rend = _waterRingRenderers[i];
                if (ring == null || rend == null)
                    continue;

                if (i < activeIdx)
                {
                    rend.material.color = new Color(0.24f, 0.90f, 0.62f);
                    ring.localScale = new Vector3(0.054f, 0.010f, 0.054f);
                }
                else if (i == activeIdx)
                {
                    rend.material.color = _waterState.IsHittingActiveBullseye
                        ? new Color(0.45f, 1.0f, 0.88f)
                        : new Color(0.24f, 0.85f, 1.0f);
                    ring.localScale = new Vector3(0.060f * pulse, 0.014f, 0.060f * pulse);
                }
                else
                {
                    rend.material.color = new Color(0.38f, 0.62f, 0.82f);
                    ring.localScale = new Vector3(0.053f, 0.010f, 0.053f);
                }
            }

            if (_waterProgressDisc != null && activeIdx < BullseyeOffsets.Length)
            {
                float hold01 = Mathf.Clamp01(_waterState.CurrentTargetHoldSeconds / StationMiniGameContract.BullseyeHoldSecondsRequired);
                float d = Mathf.Lerp(0.008f, 0.092f, hold01);
                _waterProgressDisc.localPosition = new Vector3(BullseyeOffsets[activeIdx].x, soilTopY + 0.013f, BullseyeOffsets[activeIdx].z);
                _waterProgressDisc.localScale = new Vector3(d, 0.005f, d);
            }
        }

        // =====================================================================
        // 3. COLHEITA & PODA GIRATÓRIA 360° (TURNTABLE TRIM)
        // =====================================================================
        void SetupPotHarvestScene()
        {
            _harvestState = new TurntableHarvestStepState { TotalBranches = 4 };
            CurrentTitleKey = "modal.pot.title_harvest";
            CurrentHintKey = "modal.pot.hint_harvest";

            BuildClayPotOnWorkbench(initialSoilFill01: 0.84f, showTargetBand: false);

            _turntablePlantRoot = new GameObject("MaturePlantTurntable").transform;
            _turntablePlantRoot.SetParent(_propsRoot, false);
            _turntablePlantRoot.localPosition = new Vector3(0f, 0.42f, 0f);

            Material stemMat = LoFiMaterialPalette.GetLit("MatureStem", new Color(0.24f, 0.50f, 0.24f), 0.28f);
            Material fanLeafMat = LoFiMaterialPalette.GetLit("MatureFanLeaf", new Color(0.22f, 0.54f, 0.24f), 0.28f);

            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cylinder, "MainTrunk", _turntablePlantRoot,
                new Vector3(0f, 0.26f, 0f), new Vector3(0.055f, 0.28f, 0.055f), stemMat);

            // Folhas palmeadas de cannabis na base da planta madura
            for (int f = 0; f < 4; f++)
            {
                float fYaw = f * 90f + 45f;
                CannabisBudVisualBuilder.CreateCannabisFanLeaf(
                    "HarvestFanLeaf_" + f,
                    _turntablePlantRoot,
                    new Vector3(0f, 0.14f + (f % 2) * 0.04f, 0f),
                    new Vector3(18f, fYaw, 0f),
                    0.34f,
                    fanLeafMat);
            }

            _harvestBranches.Clear();
            for (int i = 0; i < 4; i++)
            {
                float angDeg = i * 90f;
                var pivot = new GameObject("BranchPivot_" + i).transform;
                pivot.SetParent(_turntablePlantRoot, false);
                pivot.localRotation = Quaternion.Euler(0f, angDeg, 0f);

                // Pequeno galho ligando o tronco à cola
                GameObject twig = LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cylinder, "Twig_" + i, pivot,
                    new Vector3(0f, 0.23f + (i % 2) * 0.06f, -0.09f), new Vector3(0.025f, 0.10f, 0.025f), stemMat);
                twig.transform.localRotation = Quaternion.Euler(-52f, 0f, 0f);

                Transform bud = CannabisBudVisualBuilder.CreateDetailedBud(
                    "HarvestCola_" + i,
                    pivot,
                    new Vector3(0f, 0.30f + (i % 2) * 0.06f, -0.17f),
                    uniformScale: 0.175f,
                    variantSeed: i,
                    addCollider: true,
                    colliderRadius: 0.85f);
                bud.localRotation = Quaternion.Euler(-26f, 0f, 0f);
                _harvestBranches.Add(bud);
            }
        }

        void TickPotHarvest(Ray ray, bool leftDown, bool rightHeld, float horizDelta, float scrollY, Keyboard kb, float dt)
        {
            float turnSpeed = 0f;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) turnSpeed -= 125f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) turnSpeed += 125f;
            }
            if (rightHeld)
                turnSpeed += horizDelta * 4200f;
            if (Mathf.Abs(scrollY) > 0.01f)
                turnSpeed += Mathf.Sign(scrollY) * 550f;

            _harvestState.PotYawDegrees += turnSpeed * dt;
            _turntablePlantRoot.localRotation = Quaternion.Euler(0f, _harvestState.PotYawDegrees, 0f);

            if (leftDown && Physics.Raycast(ray, out RaycastHit hit, 8f))
            {
                for (int i = 0; i < _harvestBranches.Count; i++)
                {
                    Transform br = _harvestBranches[i];
                    if (br != null && br.gameObject.activeSelf && hitMatches(hit.transform, br))
                    {
                        if (StationMiniGameContract.TrySnipBranch(ref _harvestState, i))
                        {
                            br.gameObject.SetActive(false);
                            _onMicroActionPulse?.Invoke();
                            SpawnBurstParticle(br.position, new Color(0.42f, 0.82f, 0.44f));
                        }
                        break;
                    }
                }
            }

            CurrentLiveAccuracy01 = StationMiniGameContract.EvaluateHarvestTrimScore01(in _harvestState);
            if (_harvestState.IsComplete)
                CompleteCurrentMiniGame(CurrentLiveAccuracy01);
        }

        // =====================================================================
        // 4. VARAL DE CURA LO-FI (ELEVA TETO B -> A!)
        // =====================================================================
        void SetupCuringRackScene()
        {
            _cureState = new CuringRackStepState { TotalHooks = 3, AirflowDial01 = 0.15f };
            CurrentTitleKey = "modal.cure.title";
            CurrentHintKey = "modal.cure.hint";

            Material brassMat = LoFiMaterialPalette.GetLit("CureBrass", new Color(0.78f, 0.62f, 0.28f), 0.65f, 0.6f);
            Material zoneMat = LoFiMaterialPalette.GetLit("CureSweetZone", new Color(0.28f, 0.82f, 0.52f), 0.4f, 0.05f, new Color(0.08f, 0.28f, 0.14f));

            // Barra superior do varal
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cylinder, "RackBar", _propsRoot,
                new Vector3(0f, 0.82f, 0f), new Vector3(0.03f, 0.55f, 0.03f), brassMat)
                .transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

            _cureBranches.Clear();
            for (int i = 0; i < 3; i++)
            {
                float x = -0.32f + i * 0.32f;
                Transform b = CannabisBudVisualBuilder.CreateDetailedBud(
                    "RawBranch_" + i,
                    _propsRoot,
                    new Vector3(x, 0.14f, -0.18f),
                    uniformScale: 0.175f,
                    variantSeed: i + 1,
                    addCollider: true,
                    colliderRadius: 0.85f);
                b.localRotation = Quaternion.Euler(78f, -15f + i * 18f, 0f);
                _cureBranches.Add(b);
            }

            // Medidor linear de fluxo de ar + faixa verde [0.42..0.62]
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "AirflowBarBg", _propsRoot,
                new Vector3(0f, 0.22f, 0.25f), new Vector3(0.90f, 0.06f, 0.06f),
                LoFiMaterialPalette.GetLit("BarDark", new Color(0.16f, 0.16f, 0.20f)));

            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "AirflowSweetBand", _propsRoot,
                new Vector3(0.02f, 0.23f, 0.24f), new Vector3(0.20f, 0.075f, 0.07f), zoneMat);

            _airflowNeedle = LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Sphere, "AirflowKnob", _propsRoot,
                new Vector3(-0.32f, 0.23f, 0.22f), Vector3.one * 0.12f, brassMat, keepCollider: true).transform;
        }

        void TickCuringRack(Ray ray, bool leftDown, bool leftHeld, float scrollY, float horizDelta, float dt)
        {
            if (!_cureState.AllHung && leftDown && Physics.Raycast(ray, out RaycastHit hit, 8f))
            {
                for (int i = 0; i < _cureBranches.Count; i++)
                {
                    Transform br = _cureBranches[i];
                    if (br != null && br.localPosition.y < 0.4f && hitMatches(hit.transform, br))
                    {
                        float x = -0.32f + i * 0.32f;
                        br.localPosition = new Vector3(x, 0.65f, 0f);
                        br.localRotation = Quaternion.Euler(180f, i * 25f, 0f);
                        _cureState.HungHooksCount++;
                        _onMicroActionPulse?.Invoke();
                        break;
                    }
                }
                return;
            }

            if (_cureState.AllHung)
            {
                if (leftHeld)
                    _cureState.AirflowDial01 = Mathf.Clamp01(_cureState.AirflowDial01 + horizDelta * 1.35f);
                if (Mathf.Abs(scrollY) > 0.01f)
                    _cureState.AirflowDial01 = Mathf.Clamp01(_cureState.AirflowDial01 + Mathf.Sign(scrollY) * 0.06f);

                _airflowNeedle.localPosition = new Vector3(Mathf.Lerp(-0.42f, 0.42f, _cureState.AirflowDial01), 0.23f, 0.22f);
                CurrentLiveAccuracy01 = StationMiniGameContract.EvaluateCuringStepScore01(in _cureState);

                if (StationMiniGameContract.StepCuringAirflow(ref _cureState, dt))
                {
                    _onMicroActionPulse?.Invoke();
                    CompleteCurrentMiniGame(CurrentLiveAccuracy01);
                }
            }
        }

        // =====================================================================
        // 5. INFUSOR DE TERPENOS (CLARO E RITMADO: ANEL DOURADO ALINHA NO VERDE x3!)
        // =====================================================================
        void SetupTerpeneInfuserScene()
        {
            _infuserHits = 0;
            _infuserMisses = 0;
            _infuserPulsePhase = 0f;
            _pipetteSqueeze01 = 0f;
            CurrentTitleKey = "modal.infuse.title";
            CurrentHintKey = "modal.infuse.hint_step";

            Material dishMat = LoFiMaterialPalette.GetLit("InfuserDish", new Color(0.14f, 0.17f, 0.22f), 0.78f, 0.35f);
            Material rimMat = LoFiMaterialPalette.GetLit("InfuserDishRim", new Color(0.68f, 0.50f, 0.24f), 0.65f, 0.55f);
            Material targetGreenMat = LoFiMaterialPalette.GetLit("InfuserTargetEmerald", new Color(0.22f, 0.94f, 0.56f), 0.6f, 0.1f, new Color(0.08f, 0.44f, 0.22f));
            Material pulseGoldMat = LoFiMaterialPalette.CreateUniqueLit("InfuserPulseGold", new Color(0.98f, 0.78f, 0.22f), 0.72f);
            Material glassMat = LoFiMaterialPalette.GetLit("InfuserPipetteGlass", new Color(0.86f, 0.66f, 0.26f), 0.85f);
            Material rubberMat = LoFiMaterialPalette.GetLit("InfuserBulbRubber", new Color(0.22f, 0.22f, 0.28f), 0.25f);

            // Prato de vidro escuro + aro de latão + broto orgânico detalhado no centro
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cylinder, "CrystalDish", _propsRoot,
                new Vector3(0f, 0.10f, 0f), new Vector3(0.76f, 0.05f, 0.76f), dishMat);
            CreateMeshChild("DishBrassRim", _propsRoot, GetOrCreateHollowAnnulusMesh(), rimMat,
                new Vector3(0f, 0.155f, 0f), new Vector3(0.39f, 0.024f, 0.39f));

            _infuserBudRenderers.Clear();
            Transform infuserBud = CannabisBudVisualBuilder.CreateDetailedBud(
                "InfuserCenterBud",
                _propsRoot,
                new Vector3(0f, 0.21f, 0f),
                uniformScale: 0.18f,
                variantSeed: 2,
                addCollider: false,
                useUniqueCalyxMaterial: true,
                tintableCalyxRenderers: _infuserBudRenderers);
            infuserBud.localRotation = Quaternion.Euler(12f, 22f, -8f);

            // 2 ANÉIS OCOS 3D nítidos: Alvo Fixo Verde (r=0.22) + Pulso Dourado (r=0.09..0.34)
            CreateMeshChild("TargetEmeraldRing", _propsRoot, GetOrCreateHollowAnnulusMesh(), targetGreenMat,
                new Vector3(0f, 0.168f, 0f), new Vector3(0.225f, 0.014f, 0.225f));

            GameObject pulseGo = CreateMeshChild("PulsingGoldenRing", _propsRoot, GetOrCreateHollowAnnulusMesh(), pulseGoldMat,
                new Vector3(0f, 0.184f, 0f), new Vector3(0.32f, 0.018f, 0.32f));
            _harmonicRing = pulseGo.transform;
            _harmonicRingRenderer = pulseGo.GetComponent<Renderer>();

            // Pipeta conta-gotas acima do broto (com bulbo de borracha que aperta ao clicar!)
            _pipetteRoot = new GameObject("AmberDropperPipette").transform;
            _pipetteRoot.SetParent(_propsRoot, false);
            _pipetteRoot.localPosition = new Vector3(0f, 0.66f, 0f);
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cylinder, "PipetteTube", _pipetteRoot,
                new Vector3(0f, -0.06f, 0f), new Vector3(0.052f, 0.15f, 0.052f), glassMat);
            _pipetteBulb = LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Sphere, "PipetteRubberBulb", _pipetteRoot,
                new Vector3(0f, 0.13f, 0f), new Vector3(0.105f, 0.13f, 0.105f), rubberMat).transform;

            // Barra traseira com 3 lâmpadas indicadoras das 3 gotas (0/3 -> 3/3)!
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "DropCounterBar", _propsRoot,
                new Vector3(0f, 0.20f, 0.46f), new Vector3(0.56f, 0.07f, 0.10f), dishMat);
            _infuserDropLamps.Clear();
            for (int i = 0; i < 3; i++)
            {
                Material lampMat = LoFiMaterialPalette.CreateUniqueLit("DropLamp_" + i, new Color(0.22f, 0.24f, 0.30f), 0.55f);
                GameObject lamp = LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Sphere, "DropLampOrb_" + i, _propsRoot,
                    new Vector3(-0.18f + i * 0.18f, 0.26f, 0.46f), Vector3.one * 0.095f, lampMat);
                _infuserDropLamps.Add(lamp.GetComponent<Renderer>());
            }
        }

        void TickTerpeneInfuser(bool leftDown, Keyboard kb, float dt)
        {
            _infuserPulsePhase += dt * 2.15f;
            float wave01 = (Mathf.Sin(_infuserPulsePhase) + 1f) * 0.5f; // 0..1
            float radius = Mathf.Lerp(0.10f, 0.34f, wave01);
            _harmonicRing.localScale = new Vector3(radius, 0.018f, radius);

            // Alvo verde tem raio 0.225; acende brilhante quando alinhado dentro da janela (±0.062)!
            float err = Mathf.Abs(radius - 0.225f);
            bool isAligned = err <= 0.062f;
            if (_harmonicRingRenderer != null)
            {
                _harmonicRingRenderer.material.color = isAligned
                    ? new Color(1.0f, 0.94f, 0.38f)
                    : new Color(0.86f, 0.58f, 0.18f);
            }

            _pipetteSqueeze01 = Mathf.MoveTowards(_pipetteSqueeze01, 0f, dt * 4.5f);
            if (_pipetteBulb != null)
            {
                float sq = 1f - _pipetteSqueeze01 * 0.28f;
                _pipetteBulb.localScale = new Vector3(0.105f * sq, 0.13f, 0.105f * sq);
            }

            bool dropPressed = leftDown || (kb != null && kb.spaceKey.wasPressedThisFrame);
            if (dropPressed)
            {
                _pipetteSqueeze01 = 1f;
                SpawnBurstParticle(_pipetteRoot.position + Vector3.down * 0.20f, isAligned ? new Color(1.0f, 0.85f, 0.22f) : new Color(0.65f, 0.42f, 0.32f));
                _onMicroActionPulse?.Invoke();

                if (isAligned)
                {
                    if (_infuserHits < _infuserDropLamps.Count && _infuserDropLamps[_infuserHits] != null)
                        _infuserDropLamps[_infuserHits].material.color = new Color(1.0f, 0.86f, 0.24f);
                    _infuserHits++;
                    if (_infuserBudRenderers.Count > 0)
                    {
                        float goldT = Mathf.Clamp01(_infuserHits / 3f);
                        Color targetCol = Color.Lerp(new Color(0.36f, 0.72f, 0.32f), new Color(0.88f, 0.80f, 0.28f), goldT);
                        for (int r = 0; r < _infuserBudRenderers.Count; r++)
                        {
                            if (_infuserBudRenderers[r] != null)
                                _infuserBudRenderers[r].material.color = targetCol;
                        }
                    }
                }
                else
                {
                    _infuserMisses++;
                }

                CurrentLiveAccuracy01 = Mathf.Clamp(1.0f - _infuserMisses * 0.14f, 0.40f, 1.0f);
                if (_infuserHits >= 3)
                    CompleteCurrentMiniGame(CurrentLiveAccuracy01);
            }
        }

        // =====================================================================
        // 6. MESA DE EMBALAGEM ESTILO SCHEDULE I (SAQUINHO TRANSLÚCIDO EM PÉ + BROTOS DETALHADOS!)
        // =====================================================================
        void SetupPackingBenchScene()
        {
            int budsCount = Mathf.Clamp(_requestedBudsOnTableCount, 1, 5);
            _zipState = new ZipPackStepState { TotalBudsOnTable = budsCount, RequiredBuds = 1 };
            _draggedBudIdx = -1;
            _fallingBudIdx = -1;
            _isDraggingSealedPouch = false;
            _packAccumulatedScore = 0f;
            CurrentTitleKey = "modal.pack.title";
            CurrentHintKey = "modal.pack.hint";

            Material trayWoodMat = LoFiMaterialPalette.GetLit("PackTrayWood", new Color(0.18f, 0.14f, 0.11f), 0.35f);
            Material trayRimMat = LoFiMaterialPalette.GetLit("PackTrayBrass", new Color(0.76f, 0.56f, 0.28f), 0.58f, 0.45f);
            Material prepMat = LoFiMaterialPalette.GetLit("PackPrepMat", new Color(0.15f, 0.17f, 0.20f), 0.22f);
            Material holderSteelMat = LoFiMaterialPalette.GetLit("PackHolderSteel", new Color(0.24f, 0.26f, 0.31f), 0.55f, 0.62f);

            // Tapete de preparo à esquerda onde os brotos curados descansam prontos para pegar
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "BudPrepMat", _propsRoot,
                new Vector3(-0.56f, 0.006f, -0.02f), new Vector3(0.48f, 0.014f, 0.54f), prepMat);
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "BudPrepTrim", _propsRoot,
                new Vector3(-0.56f, 0.004f, -0.02f), new Vector3(0.51f, 0.010f, 0.57f), trayRimMat);

            // Berço/suporte metálico baixo no centro da mesa que mantém o saquinho em pé!
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "PouchCradleBase", _propsRoot,
                new Vector3(-0.02f, 0.016f, -0.02f), new Vector3(0.42f, 0.032f, 0.22f), holderSteelMat);
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "PouchCradleClipBack", _propsRoot,
                new Vector3(-0.02f, 0.065f, 0.055f), new Vector3(0.38f, 0.095f, 0.024f), holderSteelMat);
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "PouchCradleClipFront", _propsRoot,
                new Vector3(-0.02f, 0.052f, -0.088f), new Vector3(0.38f, 0.068f, 0.020f), holderSteelMat);

            // Bandeja lateral direita na mesa onde os pacotes fechados vão ficando guardados!
            _packOutputTray = new GameObject("CompletedPacksOutputTray").transform;
            _packOutputTray.SetParent(_propsRoot, false);
            _packOutputTray.localPosition = new Vector3(0.58f, 0.015f, -0.01f);

            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "TrayBase", _packOutputTray,
                Vector3.zero, new Vector3(0.48f, 0.026f, 0.56f), trayWoodMat);
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "TrayRimL", _packOutputTray,
                new Vector3(-0.23f, 0.032f, 0f), new Vector3(0.024f, 0.052f, 0.56f), trayRimMat);
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "TrayRimR", _packOutputTray,
                new Vector3(0.23f, 0.032f, 0f), new Vector3(0.024f, 0.052f, 0.56f), trayRimMat);
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "TrayRimBack", _packOutputTray,
                new Vector3(0f, 0.032f, 0.27f), new Vector3(0.48f, 0.052f, 0.024f), trayRimMat);
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "TrayRimFront", _packOutputTray,
                new Vector3(0f, 0.032f, -0.27f), new Vector3(0.48f, 0.052f, 0.024f), trayRimMat);

            // Brotos 3D orgânicos detalhados (cálices + folhinhas + pistilos laranja!) na esquerda da mesa
            _packBuds.Clear();
            _packBudHomePositions.Clear();
            _packBudHomeRotations.Clear();
            _packBudUsed.Clear();
            Vector3[] budSlots =
            {
                new Vector3(-0.66f, 0.088f, -0.13f),
                new Vector3(-0.46f, 0.088f, -0.10f),
                new Vector3(-0.57f, 0.088f, 0.09f),
                new Vector3(-0.70f, 0.088f, 0.14f),
                new Vector3(-0.42f, 0.088f, 0.15f),
            };
            for (int i = 0; i < budsCount; i++)
            {
                Vector3 homePos = budSlots[i % budSlots.Length];
                Quaternion homeRot = Quaternion.Euler(76f - (i % 2) * 14f, -24f + i * 38f, 18f - i * 16f);
                Transform bud = CannabisBudVisualBuilder.CreateDetailedBud(
                    "LooseBud_" + i,
                    _propsRoot,
                    homePos,
                    uniformScale: 0.145f,
                    variantSeed: i,
                    addCollider: true,
                    colliderRadius: 0.82f,
                    strain: _activeModalStrain);
                bud.localRotation = homeRot;
                _packBuds.Add(bud);
                _packBudHomePositions.Add(homePos);
                _packBudHomeRotations.Add(homeRot);
                _packBudUsed.Add(false);
            }

            SpawnFreshEmptyPouchInCenter();
        }

        void SpawnFreshEmptyPouchInCenter()
        {
            // Plástico cristalino URP: parede traseira translúcida e janela frontal quase invisível para VER o broto lá dentro!
            Material backFilmMat = LoFiMaterialPalette.GetTransparentLit("PouchBackFilmV2", new Color(0.76f, 0.89f, 0.98f, 0.24f), 0.85f);
            Material frontFilmMat = LoFiMaterialPalette.GetTransparentLit("PouchFrontWindowV2", new Color(0.90f, 0.97f, 1.00f, 0.13f), 0.96f);
            Material seamMat = LoFiMaterialPalette.GetTransparentLit("PouchCrimpedSeamV2", new Color(0.88f, 0.95f, 1.00f, 0.52f), 0.72f);
            Material sheenMat = LoFiMaterialPalette.GetTransparentLit("PouchPlasticSheen", new Color(1.00f, 1.00f, 1.00f, 0.22f), 0.98f);
            Material labelMat = LoFiMaterialPalette.GetLit("PouchCraftLabel", new Color(0.92f, 0.84f, 0.68f), 0.24f);
            Material labelInkMat = LoFiMaterialPalette.GetLit("PouchLabelInk", new Color(0.24f, 0.56f, 0.30f), 0.25f);
            Material trackRedLineMat = LoFiMaterialPalette.GetLit("ZipTrackRedStripe", new Color(0.88f, 0.30f, 0.28f), 0.55f);
            Material trackMat = LoFiMaterialPalette.GetLit("ZipTrackGuideV2", new Color(0.18f, 0.66f, 0.86f), 0.65f, 0.08f, new Color(0.04f, 0.20f, 0.28f));
            Material sealedBarMat = LoFiMaterialPalette.GetLit("ZipTrackSealed", new Color(0.24f, 0.88f, 0.58f), 0.62f, 0.05f, new Color(0.06f, 0.26f, 0.14f));
            Material sliderMat = LoFiMaterialPalette.GetLit("ZipCyan", new Color(0.22f, 0.88f, 1.00f), 0.65f, 0.12f, new Color(0.08f, 0.36f, 0.48f));
            Material mouthCavityMat = LoFiMaterialPalette.GetTransparentLit("PouchMouthShadow", new Color(0.06f, 0.08f, 0.11f, 0.62f), 0.15f);

            var pouchRoot = new GameObject("ZiplockPouch_" + (_zipState.CompletedPacksInTrayCount + 1)).transform;
            pouchRoot.SetParent(_propsRoot, false);
            pouchRoot.localPosition = new Vector3(-0.02f, 0.27f, -0.02f);
            pouchRoot.localRotation = Quaternion.Euler(0f, -8f, 0f);
            _pouchBody = pouchRoot;

            // Collider invisível no corpo do saquinho para agarrar e levar à bandeja depois de fechado
            var grabCol = pouchRoot.gameObject.AddComponent<BoxCollider>();
            grabCol.center = new Vector3(0f, 0.02f, 0f);
            grabCol.size = new Vector3(0.36f, 0.46f, 0.14f);

            // Parede traseira translúcida + aba superior aberta para trás (+18°) + listra vermelha clássica de ziplock
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "PouchBackWall", _pouchBody,
                new Vector3(0f, -0.01f, 0.042f), new Vector3(0.34f, 0.41f, 0.004f), backFilmMat);
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "PouchTopFlapBack", _pouchBody,
                new Vector3(0f, 0.232f, 0.060f), new Vector3(0.34f, 0.068f, 0.004f), backFilmMat)
                .transform.localRotation = Quaternion.Euler(18f, 0f, 0f);
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "ZipBackRedStripe", _pouchBody,
                new Vector3(0f, 0.198f, 0.042f), new Vector3(0.336f, 0.012f, 0.006f), trackRedLineMat);

            // Fundo reforçado + costuras laterais finas (moldura selada térmica)
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "PouchBottomGusset", _pouchBody,
                new Vector3(0f, -0.215f, 0.002f), new Vector3(0.342f, 0.014f, 0.088f), seamMat);
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "PouchSeamLeft", _pouchBody,
                new Vector3(-0.168f, -0.01f, 0.008f), new Vector3(0.010f, 0.42f, 0.056f), seamMat);
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "PouchSeamRight", _pouchBody,
                new Vector3(0.168f, -0.01f, 0.008f), new Vector3(0.010f, 0.42f, 0.056f), seamMat);

            // Sombra sutil interna no fundo da boca aberta (faz o olho ler imediatamente que o topo está ABERTO!)
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "PouchOpenMouthCue", _pouchBody,
                new Vector3(0f, 0.180f, 0.002f), new Vector3(0.312f, 0.012f, 0.082f), mouthCavityMat);

            // Parede frontal cristalina articulada pela base: inclinada aberta em V (-15°) para mostrar a boca bem aberta!
            _pouchFrontWallPivot = new GameObject("PouchFrontWallPivot").transform;
            _pouchFrontWallPivot.SetParent(_pouchBody, false);
            _pouchFrontWallPivot.localPosition = new Vector3(0f, -0.21f, -0.036f);
            _pouchFrontWallPivot.localRotation = Quaternion.Euler(-15f, 0f, 0f);

            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "PouchFrontWindow", _pouchFrontWallPivot,
                new Vector3(0f, 0.205f, 0f), new Vector3(0.336f, 0.41f, 0.004f), frontFilmMat);
            // Reflexo diagonal sutil de celofane/plástico na frente
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "PouchFrontSheen", _pouchFrontWallPivot,
                new Vector3(-0.07f, 0.22f, -0.003f), new Vector3(0.028f, 0.30f, 0.002f), sheenMat)
                .transform.localRotation = Quaternion.Euler(0f, 0f, -18f);
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "PouchTopFlapFront", _pouchFrontWallPivot,
                new Vector3(0f, 0.440f, -0.012f), new Vector3(0.336f, 0.062f, 0.004f), frontFilmMat)
                .transform.localRotation = Quaternion.Euler(-20f, 0f, 0f);

            // Pequena etiqueta artesanal Lo-Fi no canto inferior direito do plástico (deixa o centro 100% livre pro broto!)
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "PouchFrontLabel", _pouchFrontWallPivot,
                new Vector3(0.095f, 0.066f, -0.005f), new Vector3(0.106f, 0.062f, 0.004f), labelMat);
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "PouchLabelStripe", _pouchFrontWallPivot,
                new Vector3(0.095f, 0.066f, -0.008f), new Vector3(0.078f, 0.014f, 0.003f), labelInkMat);

            // Trilho ciano do Ziplock na borda frontal + barra de selagem verde + puxador ergonômico
            _zipTopSealBar = LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "ZipSealTrack", _pouchFrontWallPivot,
                new Vector3(0f, 0.408f, -0.004f), new Vector3(0.340f, 0.015f, 0.012f), trackMat).transform;

            _zipSealedProgressBar = LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "ZipSealedProgress", _pouchBody,
                new Vector3(-0.168f, 0.198f, -0.044f), new Vector3(0.002f, 0.018f, 0.010f), sealedBarMat).transform;

            _zipSliderKnob = new GameObject("ZipSliderKnob").transform;
            _zipSliderKnob.SetParent(_pouchBody, false);
            _zipSliderKnob.localPosition = new Vector3(-0.158f, 0.198f, -0.056f);
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "ZipSliderTab", _zipSliderKnob,
                Vector3.zero, new Vector3(0.062f, 0.052f, 0.044f), sliderMat, keepCollider: true);
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "ZipSliderGrip", _zipSliderKnob,
                new Vector3(0f, 0f, -0.022f), new Vector3(0.022f, 0.036f, 0.012f), seamMat);
        }

        void TickPackingBench(Ray ray, Vector2 pointerUv, bool leftDown, bool leftHeld, bool leftUp, float dt)
        {
            Plane tableDragPlane = new Plane(Vector3.up, _stageRoot.position + new Vector3(0f, 0.26f, 0f));
            Plane verticalBudPlane = new Plane(Vector3.back, _stageRoot.position + new Vector3(0f, 0.28f, -0.02f));

            // Bounce elástico sutil quando o broto cai dentro do saquinho!
            if (_pouchBounce01 > 0f && _pouchBody != null)
            {
                _pouchBounce01 = Mathf.MoveTowards(_pouchBounce01, 0f, dt * 5.2f);
                float squash = Mathf.Sin(_pouchBounce01 * Mathf.PI) * 0.10f;
                _pouchBody.localScale = new Vector3(1f + squash, 1f - squash, 1f + squash * 0.5f);
            }

            // Física de queda natural do broto após o jogador soltar lá de cima!
            if (_fallingBudIdx >= 0 && _fallingBudIdx < _packBuds.Count)
            {
                Transform fallingBud = _packBuds[_fallingBudIdx];
                _fallingBudVelY -= 6.8f * dt;
                Vector3 pos = fallingBud.localPosition;
                pos.y += _fallingBudVelY * dt;

                if (_fallingBudIntoPouch && _pouchBody != null)
                {
                    Vector3 pouchPos = _pouchBody.localPosition;
                    pos.x = Mathf.Lerp(pos.x, pouchPos.x, dt * 10f);
                    pos.z = Mathf.Lerp(pos.z, pouchPos.z, dt * 10f);
                    fallingBud.localPosition = pos;
                    fallingBud.localRotation = Quaternion.Slerp(fallingBud.localRotation, Quaternion.Euler(6f, 18f, -8f), dt * 8f);

                    if (pos.y <= pouchPos.y - 0.05f)
                    {
                        if (StationMiniGameContract.TryDropSingleBudIntoPouch(ref _zipState))
                        {
                            _packBudUsed[_fallingBudIdx] = true;
                            if (fallingBud.TryGetComponent(out Collider bc))
                                bc.enabled = false;
                            fallingBud.SetParent(_pouchBody, worldPositionStays: false);
                            // Fica bem no meio entre a parede traseira e a janela frontal translúcida!
                            fallingBud.localPosition = new Vector3(0f, -0.055f, 0.0f);
                            fallingBud.localRotation = Quaternion.Euler(4f, 16f, -6f);
                            fallingBud.localScale = Vector3.one * 0.145f;
                            _pouchBounce01 = 1f;
                            SpawnBurstParticle(_pouchBody.position + Vector3.up * 0.10f, new Color(0.42f, 0.88f, 0.48f));
                            _onMicroActionPulse?.Invoke();
                            CurrentHintKey = "modal.pack.hint_zip";
                        }
                        _fallingBudIdx = -1;
                    }
                }
                else
                {
                    Vector3 home = _packBudHomePositions[_fallingBudIdx];
                    pos.x = Mathf.Lerp(pos.x, home.x, dt * 6f);
                    pos.z = Mathf.Lerp(pos.z, home.z, dt * 6f);
                    fallingBud.localPosition = pos;
                    fallingBud.localRotation = Quaternion.Slerp(fallingBud.localRotation, _packBudHomeRotations[_fallingBudIdx], dt * 8f);
                    if (pos.y <= home.y)
                    {
                        fallingBud.localPosition = home;
                        fallingBud.localRotation = _packBudHomeRotations[_fallingBudIdx];
                        _fallingBudIdx = -1;
                    }
                }
                return;
            }

            // 1º PASSO: Segurar 1 broto da mesa, levantar/arrastar acima da boca aberta do saquinho e SOLTAR para cair!
            if (!_zipState.AllBudsLoaded)
            {
                CurrentHintKey = "modal.pack.hint";

                if (leftDown && _draggedBudIdx < 0 && Physics.Raycast(ray, out RaycastHit hit, 8f))
                {
                    for (int i = 0; i < _packBuds.Count; i++)
                    {
                        if (_packBudUsed[i])
                            continue;
                        Transform bud = _packBuds[i];
                        if (bud != null && hitMatches(hit.transform, bud))
                        {
                            _draggedBudIdx = i;
                            _onMicroActionPulse?.Invoke();
                            break;
                        }
                    }
                }

                if (_draggedBudIdx >= 0 && _draggedBudIdx < _packBuds.Count)
                {
                    Transform draggedBud = _packBuds[_draggedBudIdx];
                    if (leftHeld && verticalBudPlane.Raycast(ray, out float enter))
                    {
                        Vector3 pt = _stageRoot.InverseTransformPoint(ray.GetPoint(enter));
                        pt.x = Mathf.Clamp(pt.x, -0.82f, 0.45f);
                        pt.y = Mathf.Clamp(pt.y, 0.12f, 0.88f);
                        draggedBud.localPosition = Vector3.Lerp(draggedBud.localPosition, new Vector3(pt.x, pt.y, -0.02f), dt * 20f);
                        draggedBud.localRotation = Quaternion.Slerp(draggedBud.localRotation, Quaternion.Euler(8f, 18f, -6f), dt * 12f);
                    }

                    if (leftUp || !leftHeld)
                    {
                        // Se soltou em qualquer altura acima da coluna da boca do saquinho, CAI NATURALMENTE lá dentro!
                        bool alignedWithPouch = _pouchBody != null
                                                && Mathf.Abs(draggedBud.localPosition.x - _pouchBody.localPosition.x) <= 0.30f
                                                && draggedBud.localPosition.y >= _pouchBody.localPosition.y - 0.04f;

                        _fallingBudIdx = _draggedBudIdx;
                        _fallingBudVelY = -0.25f;
                        _fallingBudIntoPouch = alignedWithPouch;
                        _draggedBudIdx = -1;
                    }
                }
                return;
            }

            // 2º PASSO: Fechar o Ziplock da embalagem atual (fecha a boca em V e preenche a selagem verde!)
            if (!_zipState.IsSealed)
            {
                CurrentHintKey = "modal.pack.hint_zip";
                if (leftHeld)
                {
                    float mapped01 = Mathf.InverseLerp(0.36f, 0.60f, pointerUv.x);
                    StationMiniGameContract.StepZipSlider(ref _zipState, mapped01);
                    float z01 = _zipState.ZipProgress01;
                    if (_zipSliderKnob != null)
                        _zipSliderKnob.localPosition = new Vector3(Mathf.Lerp(-0.158f, 0.158f, z01), 0.200f, -0.042f);
                    if (_zipSealedProgressBar != null)
                    {
                        float barW = Mathf.Max(0.004f, 0.336f * z01);
                        _zipSealedProgressBar.localScale = new Vector3(barW, 0.022f, 0.012f);
                        _zipSealedProgressBar.localPosition = new Vector3(-0.168f + barW * 0.5f, 0.198f, -0.032f);
                    }
                    if (_pouchFrontWallPivot != null)
                        _pouchFrontWallPivot.localRotation = Quaternion.Euler(Mathf.Lerp(-15f, -1.2f, z01), 0f, 0f);
                }

                CurrentLiveAccuracy01 = StationMiniGameContract.EvaluateZipPackScore01(in _zipState);
                if (_zipState.IsSealed)
                {
                    if (_pouchFrontWallPivot != null)
                        _pouchFrontWallPivot.localRotation = Quaternion.Euler(-1.2f, 0f, 0f);
                    if (_zipTopSealBar != null && _zipTopSealBar.TryGetComponent(out Renderer tr))
                        tr.material = LoFiMaterialPalette.GetLit("ZipTrackSealed", new Color(0.24f, 0.88f, 0.58f), 0.62f);
                    _onMicroActionPulse?.Invoke();
                    CurrentHintKey = "modal.pack.hint_toss";
                }
                return;
            }

            // 3º PASSO: Segurar a embalagem fechada (levando o broto junto!) e arrastar para a bandeja da direita!
            CurrentHintKey = "modal.pack.hint_toss";
            if (leftDown && !_isDraggingSealedPouch)
            {
                if (Physics.Raycast(ray, out RaycastHit pHit, 8f) && _pouchBody != null && hitMatches(pHit.transform, _pouchBody))
                    _isDraggingSealedPouch = true;
                else if (pointerUv.x >= 0.30f && pointerUv.x <= 0.64f)
                    _isDraggingSealedPouch = true;
            }

            if (_isDraggingSealedPouch && _pouchBody != null)
            {
                if (leftHeld && tableDragPlane.Raycast(ray, out float enter))
                {
                    Vector3 pt = _stageRoot.InverseTransformPoint(ray.GetPoint(enter));
                    pt.x = Mathf.Clamp(pt.x, -0.35f, 0.78f);
                    pt.z = Mathf.Clamp(pt.z, -0.24f, 0.24f);
                    _pouchBody.localPosition = Vector3.Lerp(_pouchBody.localPosition, new Vector3(pt.x, 0.28f, pt.z), dt * 20f);
                }

                if (leftUp || !leftHeld)
                {
                    _isDraggingSealedPouch = false;
                    if (_pouchBody.localPosition.x >= 0.30f
                        && StationMiniGameContract.TryTossSealedPouchToSideTray(ref _zipState, out float packScore01))
                    {
                        _packAccumulatedScore += packScore01;
                        _onSinglePackCompleted?.Invoke(packScore01);
                        _onMicroActionPulse?.Invoke();

                        // Estaciona o pacote fechado (com seu broto detalhado visível dentro!) empilhado na bandeja da direita!
                        Collider[] cols = _pouchBody.GetComponentsInChildren<Collider>();
                        for (int c = 0; c < cols.Length; c++)
                            cols[c].enabled = false;

                        int stackIdx = _zipState.CompletedPacksInTrayCount - 1;
                        float stackX = 0.56f + (stackIdx % 2) * 0.07f;
                        float stackY = 0.085f + stackIdx * 0.068f;
                        float stackZ = -0.08f + (stackIdx % 3) * 0.08f;
                        _pouchBody.localPosition = new Vector3(stackX, stackY, stackZ);
                        _pouchBody.localRotation = Quaternion.Euler(82f, -10f + (stackIdx % 3) * 9f, 0f);
                        SpawnBurstParticle(_pouchBody.position, new Color(0.32f, 0.92f, 0.72f));

                        if (_zipState.IsComplete)
                        {
                            float avg = _packAccumulatedScore / Mathf.Max(1, _zipState.CompletedPacksInTrayCount);
                            CompleteCurrentMiniGame(avg);
                        }
                        else
                        {
                            // Aparece imediatamente uma NOVA embalagem vazia no suporte central para o próximo broto!
                            SpawnFreshEmptyPouchInCenter();
                            CurrentHintKey = "modal.pack.hint";
                        }
                    }
                    else
                    {
                        _pouchBody.localPosition = new Vector3(-0.02f, 0.27f, -0.02f);
                    }
                }
            }
        }

        // =====================================================================
        // 7. ENTREGA DISCRETA NO BECO CHUVOSO (CONFERIR 3 NOTAS + PASSAR PACOTE!)
        // =====================================================================
        void SetupAlleyHandoffScene()
        {
            _alleyState = new AlleyHandoffStepState { TotalBillsToVerify = 3 };
            CurrentTitleKey = "modal.alley.title";
            CurrentHintKey = "modal.alley.hint";

            Material sillBrick = LoFiMaterialPalette.GetLit("AlleySill", new Color(0.18f, 0.19f, 0.24f), 0.55f);
            Material billMat = LoFiMaterialPalette.GetLit("CashBill", new Color(0.32f, 0.72f, 0.44f), 0.35f, 0.05f, new Color(0.08f, 0.24f, 0.12f));
            Material pouchMat = LoFiMaterialPalette.GetLit("HandoffPouch", new Color(0.28f, 0.80f, 0.92f), 0.7f);

            // Peitoril da janelinha/fresta do beco
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "BrickWindowSill", _propsRoot,
                new Vector3(0f, 0.06f, 0.35f), new Vector3(1.8f, 0.14f, 0.36f), sillBrick);

            _alleyBills.Clear();
            for (int i = 0; i < 3; i++)
            {
                GameObject bill = LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cube, "CashBill_" + i, _propsRoot,
                    new Vector3(-0.48f + i * 0.16f, 0.14f + i * 0.02f, -0.05f),
                    new Vector3(0.18f, 0.02f, 0.32f), billMat, keepCollider: true);
                bill.transform.localRotation = Quaternion.Euler(0f, -14f + i * 14f, 0f);
                _alleyBills.Add(bill.transform);
            }

            _alleyPouch = LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "SealedHandoffPouch", _propsRoot,
                new Vector3(0.36f, 0.18f, -0.18f), new Vector3(0.28f, 0.10f, 0.32f), pouchMat, keepCollider: true).transform;
        }

        void TickAlleyHandoff(Ray ray, Vector2 pointerUv, bool leftDown, bool leftHeld)
        {
            if (!_alleyState.CashVerified)
            {
                if ((leftDown || leftHeld) && Physics.Raycast(ray, out RaycastHit hit, 8f))
                {
                    for (int i = 0; i < _alleyBills.Count; i++)
                    {
                        Transform b = _alleyBills[i];
                        if (b != null && b.gameObject.activeSelf && hitMatches(hit.transform, b))
                        {
                            b.gameObject.SetActive(false);
                            _alleyState.VerifiedBillsCount++;
                            _onMicroActionPulse?.Invoke();
                            SpawnBurstParticle(b.position, new Color(0.38f, 0.92f, 0.52f));
                            break;
                        }
                    }
                }
                return;
            }

            if (leftHeld && _alleyPouch != null)
            {
                float slide01 = Mathf.InverseLerp(0.28f, 0.72f, pointerUv.y);
                if (slide01 > _alleyState.PouchSlideProgress01)
                    _alleyState.PouchSlideProgress01 = slide01;
                _alleyPouch.localPosition = new Vector3(0.36f, 0.18f, Mathf.Lerp(-0.18f, 0.42f, _alleyState.PouchSlideProgress01));
            }

            if (_alleyState.IsComplete)
            {
                _onMicroActionPulse?.Invoke();
                CompleteCurrentMiniGame(1.0f);
            }
        }

        // =====================================================================
        // 8. COZINHA DE COMESTÍVEIS ARTESANAIS (MANTEIGA -> 2 BROTOS -> FORNO DOURADO!)
        // =====================================================================
        void SetupEdiblesKitchenScene()
        {
            _kitchenSubPhase = KitchenSubPhase.StirButter;
            _kitchenButterStir01 = 0f;
            _kitchenBudsAdded = 0;
            _kitchenOvenTemp01 = 0.15f;
            _kitchenOvenDir = 1f;
            _kitchenAccuracyAcc = 0f;
            CurrentTitleKey = "modal.kitchen.title";
            CurrentHintKey = "modal.kitchen.hint_butter";

            Material copperMat = LoFiMaterialPalette.GetLit("ModalCopperPan", new Color(0.82f, 0.48f, 0.25f), 0.70f, 0.65f);
            Material woodSpoonMat = LoFiMaterialPalette.GetLit("ModalWoodSpoon", new Color(0.68f, 0.48f, 0.26f), 0.32f);
            Material butterMat = LoFiMaterialPalette.CreateUniqueLit("ModalInfuseButter", new Color(0.96f, 0.86f, 0.42f), 0.65f);
            Material trayMat = LoFiMaterialPalette.GetLit("ModalBakingTray", new Color(0.24f, 0.26f, 0.30f), 0.58f, 0.60f);
            Material batterMat = LoFiMaterialPalette.CreateUniqueLit("ModalBrownieBatter", new Color(0.26f, 0.15f, 0.09f), 0.45f);
            Material barBgMat = LoFiMaterialPalette.GetLit("OvenBarBg", new Color(0.16f, 0.16f, 0.20f), 0.25f);
            Material sweetMat = LoFiMaterialPalette.GetLit("OvenSweetGold", new Color(0.98f, 0.78f, 0.22f), 0.55f, 0.05f, new Color(0.40f, 0.25f, 0.04f));

            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cylinder, "CopperSaucepan", _propsRoot,
                new Vector3(-0.34f, 0.14f, -0.02f), new Vector3(0.50f, 0.12f, 0.50f), copperMat);
            GameObject butterDisc = LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cylinder, "ButterSurface", _propsRoot,
                new Vector3(-0.34f, 0.24f, -0.02f), new Vector3(0.42f, 0.025f, 0.42f), butterMat);
            _kitchenButterRenderer = butterDisc.GetComponent<Renderer>();

            _kitchenSpoonPivot = new GameObject("WoodenSpoonPivot").transform;
            _kitchenSpoonPivot.SetParent(_propsRoot, false);
            _kitchenSpoonPivot.localPosition = new Vector3(-0.34f, 0.26f, -0.02f);
            GameObject spoon = LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cylinder, "WoodenSpoonHandle", _kitchenSpoonPivot,
                new Vector3(0.10f, 0.18f, 0f), new Vector3(0.036f, 0.22f, 0.036f), woodSpoonMat);
            spoon.transform.localRotation = Quaternion.Euler(0f, 0f, -22f);

            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "BrowniePanFrame", _propsRoot,
                new Vector3(0.38f, 0.08f, -0.02f), new Vector3(0.56f, 0.08f, 0.46f), trayMat);
            GameObject batter = LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "BrownieBatter", _propsRoot,
                new Vector3(0.38f, 0.125f, -0.02f), new Vector3(0.50f, 0.04f, 0.40f), batterMat);
            _kitchenBrownieTrayRenderer = batter.GetComponent<Renderer>();

            _kitchenBuds.Clear();
            for (int i = 0; i < 2; i++)
            {
                Transform b = CannabisBudVisualBuilder.CreateDetailedBud(
                    "KitchenBud_" + i,
                    _propsRoot,
                    new Vector3(-0.12f + i * 0.24f, 0.10f, -0.34f),
                    uniformScale: 0.14f,
                    variantSeed: i + 1,
                    addCollider: true,
                    colliderRadius: 0.85f,
                    strain: _activeModalStrain);
                b.localRotation = Quaternion.Euler(68f, -20f + i * 38f, 0f);
                _kitchenBuds.Add(b);
            }

            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "OvenTempBarBg", _propsRoot,
                new Vector3(0f, 0.34f, 0.44f), new Vector3(0.92f, 0.07f, 0.06f), barBgMat);
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "OvenSweetZone", _propsRoot,
                new Vector3(0.15f, 0.345f, 0.42f), new Vector3(0.22f, 0.085f, 0.07f), sweetMat);
            _kitchenOvenNeedle = LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Sphere, "OvenNeedleOrb", _propsRoot,
                new Vector3(-0.34f, 0.35f, 0.39f), Vector3.one * 0.11f, copperMat).transform;
        }

        void TickEdiblesKitchen(Ray ray, Vector2 pointerUv, bool leftDown, bool leftHeld, Keyboard kb, float dt)
        {
            if (_kitchenSubPhase == KitchenSubPhase.StirButter)
            {
                CurrentHintKey = "modal.kitchen.hint_butter";
                bool stirring = leftHeld || (kb != null && (kb.aKey.isPressed || kb.dKey.isPressed || kb.spaceKey.isPressed));
                if (stirring)
                {
                    _kitchenButterStir01 = Mathf.Clamp01(_kitchenButterStir01 + dt * 0.62f);
                    if (_kitchenSpoonPivot != null)
                        _kitchenSpoonPivot.Rotate(0f, 280f * dt, 0f, Space.Self);
                    if (_kitchenButterRenderer != null)
                        _kitchenButterRenderer.material.color = Color.Lerp(
                            new Color(0.96f, 0.86f, 0.42f),
                            new Color(0.46f, 0.74f, 0.30f),
                            _kitchenButterStir01);
                    _onMicroActionPulse?.Invoke();
                }

                if (_kitchenButterStir01 >= 1f)
                {
                    _kitchenAccuracyAcc += 0.35f;
                    _kitchenSubPhase = KitchenSubPhase.AddBuds;
                    CurrentHintKey = "modal.kitchen.hint_mix";
                }
                return;
            }

            if (_kitchenSubPhase == KitchenSubPhase.AddBuds)
            {
                CurrentHintKey = "modal.kitchen.hint_mix";
                if (leftDown || (kb != null && kb.spaceKey.wasPressedThisFrame))
                {
                    int hitIdx = -1;
                    if (leftDown && Physics.Raycast(ray, out RaycastHit hit, 8f))
                    {
                        for (int i = 0; i < _kitchenBuds.Count; i++)
                        {
                            if (_kitchenBuds[i] != null && _kitchenBuds[i].gameObject.activeSelf && hitMatches(hit.transform, _kitchenBuds[i]))
                            {
                                hitIdx = i;
                                break;
                            }
                        }
                    }

                    if (hitIdx < 0)
                    {
                        for (int i = 0; i < _kitchenBuds.Count; i++)
                        {
                            if (_kitchenBuds[i] != null && _kitchenBuds[i].gameObject.activeSelf)
                            {
                                hitIdx = i;
                                break;
                            }
                        }
                    }

                    if (hitIdx >= 0)
                    {
                        SpawnBurstParticle(_kitchenBuds[hitIdx].position, new Color(0.42f, 0.82f, 0.38f));
                        _kitchenBuds[hitIdx].gameObject.SetActive(false);
                        _kitchenBudsAdded++;
                        _onMicroActionPulse?.Invoke();
                        if (_kitchenBrownieTrayRenderer != null)
                            _kitchenBrownieTrayRenderer.material.color = Color.Lerp(
                                new Color(0.26f, 0.15f, 0.09f),
                                new Color(0.38f, 0.24f, 0.12f),
                                _kitchenBudsAdded * 0.5f);
                    }
                }

                if (_kitchenBudsAdded >= 2)
                {
                    _kitchenAccuracyAcc += 0.30f;
                    _kitchenSubPhase = KitchenSubPhase.BakeOven;
                    CurrentHintKey = "modal.kitchen.hint_bake";
                }
                return;
            }

            CurrentHintKey = "modal.kitchen.hint_bake";
            _kitchenOvenTemp01 += _kitchenOvenDir * dt * 0.82f;
            if (_kitchenOvenTemp01 >= 1f) { _kitchenOvenTemp01 = 1f; _kitchenOvenDir = -1f; }
            else if (_kitchenOvenTemp01 <= 0f) { _kitchenOvenTemp01 = 0f; _kitchenOvenDir = 1f; }

            if (_kitchenOvenNeedle != null)
                _kitchenOvenNeedle.localPosition = new Vector3(Mathf.Lerp(-0.42f, 0.42f, _kitchenOvenTemp01), 0.35f, 0.39f);

            float distFromIdeal = Mathf.Abs(_kitchenOvenTemp01 - 0.66f);
            float bakeScore01 = Mathf.Clamp01(1f - Mathf.Max(0f, distFromIdeal - 0.09f) * 2.2f);
            CurrentLiveAccuracy01 = Mathf.Clamp01(_kitchenAccuracyAcc + bakeScore01 * 0.35f);

            if (leftDown || (kb != null && kb.spaceKey.wasPressedThisFrame))
            {
                SpawnBurstParticle(_stageRoot.TransformPoint(new Vector3(0.38f, 0.24f, 0f)), new Color(0.98f, 0.78f, 0.24f));
                _onMicroActionPulse?.Invoke();
                CompleteCurrentMiniGame(CurrentLiveAccuracy01);
            }
        }

        // =====================================================================
        // UTILITÁRIOS DO PALCO 3D & MALHAS PROCEDURAIS (VASO OCO REAL + ANÉIS 3D)
        // =====================================================================
        void BuildClayPotOnWorkbench(float initialSoilFill01, bool showTargetBand)
        {
            Material clayOuterMat = LoFiMaterialPalette.GetLit("TerracottaPotOuter", new Color(0.74f, 0.40f, 0.26f), 0.26f);
            Material clayInnerMat = LoFiMaterialPalette.GetLit("TerracottaPotCavity", new Color(0.36f, 0.19f, 0.13f), 0.16f);
            _soilDynamicMat = LoFiMaterialPalette.CreateUniqueLit("ModalSoil", new Color(0.26f, 0.18f, 0.13f), 0.12f);

            _potVisual = new GameObject("WorkbenchHollowPot").transform;
            _potVisual.SetParent(_propsRoot, false);
            _potVisual.localPosition = Vector3.zero;

            // Malha oca real: parede externa + borda de terracota clara, cavidade interna e fundo baixo sombreados!
            CreateMeshChild("PotOuterAndRim", _potVisual, GetOrCreateHollowPotOuterMesh(), clayOuterMat, Vector3.zero, Vector3.one);
            CreateMeshChild("PotInnerCavity", _potVisual, GetOrCreateHollowPotInnerMesh(), clayInnerMat, Vector3.zero, Vector3.one);

            GameObject soilGo = CreateMeshChild(
                "SoilConcaveSurface",
                _potVisual,
                GetOrCreateConcaveSoilMesh(),
                _soilDynamicMat,
                Vector3.zero,
                Vector3.one);
            _soilSurfaceDisk = soilGo.transform;
            UpdateSoilHeightVisual(initialSoilFill01);

            if (showTargetBand)
            {
                Material bandMat = LoFiMaterialPalette.GetLit("GreenBand", new Color(0.28f, 0.92f, 0.52f), 0.55f, 0.05f, new Color(0.10f, 0.40f, 0.18f));
                GameObject bandGo = CreateMeshChild(
                    "TargetInnerFillRing",
                    _potVisual,
                    GetOrCreateHollowAnnulusMesh(),
                    bandMat,
                    new Vector3(0f, ComputeSoilSurfaceLocalY(0.82f), 0f),
                    new Vector3(0.222f, 0.008f, 0.222f));
                _targetBandRing = bandGo.transform;
            }
        }

        static float ComputeSoilSurfaceLocalY(float fill01) =>
            Mathf.Lerp(0.062f, 0.405f, Mathf.Clamp01(fill01));

        static float ComputeSoilSurfaceRadius(float fill01) =>
            Mathf.Lerp(0.164f, 0.231f, Mathf.Clamp01(fill01));

        void UpdateSoilHeightVisual(float fill01)
        {
            if (_soilSurfaceDisk == null)
                return;
            float clamped = Mathf.Clamp01(fill01);
            float y = ComputeSoilSurfaceLocalY(clamped);
            float r = ComputeSoilSurfaceRadius(clamped);
            _soilSurfaceDisk.localPosition = new Vector3(0f, y, 0f);
            _soilSurfaceDisk.localScale = new Vector3(r, 1f, r);
        }

        static GameObject CreateMeshChild(string name, Transform parent, Mesh mesh, Material mat, Vector3 localPos, Vector3 localScale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return go;
        }

        static Mesh GetOrCreateHollowPotOuterMesh()
        {
            if (s_hollowPotOuterMesh != null)
                return s_hollowPotOuterMesh;

            const int segs = 28;
            var verts = new List<Vector3>();
            var tris = new List<int>();

            // Anéis externos: base (0.19, y=0) -> corpo (0.268, y=0.38) -> colarinho (0.292, y=0.39..0.44) -> borda interna topo (0.234, y=0.44)
            AddLatheStrip(verts, tris, segs, 0.190f, 0.00f, 0.268f, 0.385f, outwardNormals: true);
            AddLatheStrip(verts, tris, segs, 0.268f, 0.385f, 0.292f, 0.395f, outwardNormals: true);
            AddLatheStrip(verts, tris, segs, 0.292f, 0.395f, 0.292f, 0.440f, outwardNormals: true);
            // Topo plano do aro (de r=0.292 até a boca oca r=0.234 em y=0.440)
            AddFlatAnnulusCap(verts, tris, segs, innerR: 0.234f, outerR: 0.292f, y: 0.440f, faceUp: true);

            var mesh = new Mesh { name = "ProceduralHollowPotOuter" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            s_hollowPotOuterMesh = mesh;
            return mesh;
        }

        static Mesh GetOrCreateHollowPotInnerMesh()
        {
            if (s_hollowPotInnerMesh != null)
                return s_hollowPotInnerMesh;

            const int segs = 28;
            var verts = new List<Vector3>();
            var tris = new List<int>();

            // Parede interna oca descendo da boca (r=0.234, y=0.440) até o fundo (r=0.164, y=0.055)
            AddLatheStrip(verts, tris, segs, 0.164f, 0.055f, 0.234f, 0.440f, outwardNormals: false);
            // Fundo interno do vaso oco em y=0.055
            int centerIdx = verts.Count;
            verts.Add(new Vector3(0f, 0.055f, 0f));
            for (int i = 0; i <= segs; i++)
            {
                float a = (float)i / segs * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * 0.164f, 0.055f, Mathf.Sin(a) * 0.164f));
            }
            for (int i = 0; i < segs; i++)
            {
                tris.Add(centerIdx);
                tris.Add(centerIdx + 1 + i + 1);
                tris.Add(centerIdx + 1 + i);
            }

            var mesh = new Mesh { name = "ProceduralHollowPotInner" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            s_hollowPotInnerMesh = mesh;
            return mesh;
        }

        static Mesh GetOrCreateConcaveSoilMesh()
        {
            if (s_concaveSoilMesh != null)
                return s_concaveSoilMesh;

            const int segs = 28;
            var verts = new List<Vector3>();
            var tris = new List<int>();

            // Disco unitário (r=0 -> r=0.45 -> r=1.0) com covinha central suave (-0.024) para a semente escorrer pro meio!
            verts.Add(new Vector3(0f, -0.024f, 0f));
            for (int i = 0; i <= segs; i++)
            {
                float a = (float)i / segs * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * 0.45f, -0.008f, Mathf.Sin(a) * 0.45f));
            }
            for (int i = 0; i <= segs; i++)
            {
                float a = (float)i / segs * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * 1.0f, 0.0f, Mathf.Sin(a) * 1.0f));
            }

            int ring1 = 1;
            int ring2 = 1 + segs + 1;
            for (int i = 0; i < segs; i++)
            {
                tris.Add(0);
                tris.Add(ring1 + i + 1);
                tris.Add(ring1 + i);

                int a0 = ring1 + i;
                int a1 = ring1 + i + 1;
                int b0 = ring2 + i;
                int b1 = ring2 + i + 1;
                tris.Add(a0); tris.Add(b1); tris.Add(b0);
                tris.Add(a0); tris.Add(a1); tris.Add(b1);
            }

            var mesh = new Mesh { name = "ProceduralConcaveSoil" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            s_concaveSoilMesh = mesh;
            return mesh;
        }

        static Mesh GetOrCreateHollowAnnulusMesh()
        {
            if (s_hollowRingMesh != null)
                return s_hollowRingMesh;

            const int segs = 28;
            const float inR = 0.72f;
            const float outR = 1.00f;
            var verts = new List<Vector3>();
            var tris = new List<int>();

            AddFlatAnnulusCap(verts, tris, segs, inR, outR, y: 0.5f, faceUp: true);
            AddLatheStrip(verts, tris, segs, outR, -0.5f, outR, 0.5f, outwardNormals: true);
            AddLatheStrip(verts, tris, segs, inR, -0.5f, inR, 0.5f, outwardNormals: false);

            var mesh = new Mesh { name = "ProceduralHollowAnnulus" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            s_hollowRingMesh = mesh;
            return mesh;
        }

        static void AddLatheStrip(List<Vector3> verts, List<int> tris, int segs, float r0, float y0, float r1, float y1, bool outwardNormals)
        {
            int start = verts.Count;
            for (int i = 0; i <= segs; i++)
            {
                float a = (float)i / segs * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                verts.Add(new Vector3(c * r0, y0, s * r0));
                verts.Add(new Vector3(c * r1, y1, s * r1));
            }

            for (int i = 0; i < segs; i++)
            {
                int i0 = start + i * 2;
                int i1 = i0 + 1;
                int i2 = i0 + 2;
                int i3 = i0 + 3;
                if (outwardNormals)
                {
                    tris.Add(i0); tris.Add(i1); tris.Add(i2);
                    tris.Add(i2); tris.Add(i1); tris.Add(i3);
                }
                else
                {
                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i2); tris.Add(i3); tris.Add(i1);
                }
            }
        }

        static void AddFlatAnnulusCap(List<Vector3> verts, List<int> tris, int segs, float innerR, float outerR, float y, bool faceUp)
        {
            int start = verts.Count;
            for (int i = 0; i <= segs; i++)
            {
                float a = (float)i / segs * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                verts.Add(new Vector3(c * innerR, y, s * innerR));
                verts.Add(new Vector3(c * outerR, y, s * outerR));
            }

            for (int i = 0; i < segs; i++)
            {
                int i0 = start + i * 2;
                int i1 = i0 + 1;
                int i2 = i0 + 2;
                int i3 = i0 + 3;
                if (faceUp)
                {
                    tris.Add(i0); tris.Add(i3); tris.Add(i1);
                    tris.Add(i0); tris.Add(i2); tris.Add(i3);
                }
                else
                {
                    tris.Add(i0); tris.Add(i1); tris.Add(i3);
                    tris.Add(i0); tris.Add(i3); tris.Add(i2);
                }
            }
        }

        void SpawnBurstParticle(Vector3 worldPos, Color color)
        {
            if (_dropletPool.Count == 0)
                return;
            Transform p = _dropletPool[_nextDropletIdx];
            _nextDropletIdx = (_nextDropletIdx + 1) % _dropletPool.Count;
            p.position = worldPos + UnityEngine.Random.insideUnitSphere * 0.03f;
            if (p.TryGetComponent(out Renderer r))
                r.material.color = color;
            p.gameObject.SetActive(true);
        }

        void UpdateFallingParticles(float dt)
        {
            float floorY = StageOrigin.y + 0.02f;
            for (int i = 0; i < _dropletPool.Count; i++)
            {
                Transform p = _dropletPool[i];
                if (!p.gameObject.activeSelf)
                    continue;
                p.position += Vector3.down * (2.4f * dt);
                if (p.position.y <= floorY)
                    p.gameObject.SetActive(false);
            }
        }

        void CompleteCurrentMiniGame(float finalAccuracy01)
        {
            Action<float> cb = _onCompletedWithAccuracy01;
            CloseModal();
            cb?.Invoke(Mathf.Clamp01(finalAccuracy01));
        }

        void ClearProps()
        {
            _bagTabs.Clear();
            _soilChunks.Clear();
            _waterRings.Clear();
            _waterRingRenderers.Clear();
            _harvestBranches.Clear();
            _cureBranches.Clear();
            _packBuds.Clear();
            _packBudHomePositions.Clear();
            _packBudHomeRotations.Clear();
            _packBudUsed.Clear();
            _infuserBudRenderers.Clear();
            _infuserDropLamps.Clear();
            _pouchFrontWallPivot = null;
            _zipSealedProgressBar = null;
            _alleyBills.Clear();
            _kitchenBuds.Clear();

            if (_propsRoot == null)
                return;
            for (int i = _propsRoot.childCount - 1; i >= 0; i--)
            {
                if (Application.isPlaying)
                    Destroy(_propsRoot.GetChild(i).gameObject);
                else
                    DestroyImmediate(_propsRoot.GetChild(i).gameObject);
            }
        }

        static bool hitMatches(Transform hit, Transform target) =>
            hit == target || (hit != null && hit.IsChildOf(target));
    }
}
