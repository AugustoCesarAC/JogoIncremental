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

        Camera _stageCamera;
        RenderTexture _renderTexture;
        Transform _stageRoot;
        Transform _propsRoot;

        ModalMiniGameMode _activeMode;
        PlantSubPhase _plantSubPhase;
        CraftGrade _previewCeilingGrade = CraftGrade.B;
        Action<float> _onCompletedWithAccuracy01;
        Action _onMicroActionPulse;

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
        Transform _potVisual;
        Transform _soilSurfaceDisk;
        Material _soilDynamicMat;
        Transform _targetBandRing;
        Transform _soilBagRoot;
        readonly List<Transform> _bagTabs = new List<Transform>();
        Transform _vialRoot;
        Transform _vialCap;
        Transform _seedSphere;
        readonly List<Transform> _soilChunks = new List<Transform>();
        Transform _wateringCanRoot;
        Transform _bullseyeRing;
        Transform _turntablePlantRoot;
        readonly List<Transform> _harvestBranches = new List<Transform>();
        readonly List<Transform> _cureBranches = new List<Transform>();
        Transform _airflowNeedle;
        Transform _pipetteRoot;
        Transform _harmonicRing;
        readonly List<Transform> _packBuds = new List<Transform>();
        Transform _zipSliderKnob;
        Transform _pouchBody;
        readonly List<Transform> _alleyBills = new List<Transform>();
        Transform _alleyPouch;

        readonly List<Transform> _dropletPool = new List<Transform>();
        int _nextDropletIdx;
        float _dropletSpawnTimer;
        Vector2 _lastPointerUv;

        static readonly Vector3 StageOrigin = new Vector3(0f, -60f, 0f);
        static readonly Vector3[] BullseyeOffsets =
        {
            new Vector3(-0.14f, 0.01f, 0.08f),
            new Vector3(0.15f, 0.01f, -0.06f),
            new Vector3(0.0f, 0.01f, 0.14f),
        };

        public bool IsOpen => _activeMode != ModalMiniGameMode.None;
        public ModalMiniGameMode ActiveMode => _activeMode;
        public RenderTexture StageTexture => _renderTexture;
        public string CurrentTitleKey { get; private set; } = string.Empty;
        public string CurrentHintKey { get; private set; } = string.Empty;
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
            Action<float> onCompletedWithAccuracy01)
        {
            ClearProps();
            _activeMode = mode;
            _previewCeilingGrade = ceilingGrade;
            _onCompletedWithAccuracy01 = onCompletedWithAccuracy01;
            _pilotElapsedSeconds = 0f;
            if (_stageCamera != null && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                _stageCamera.enabled = true;
            CurrentLiveAccuracy01 = 1.0f;

            switch (mode)
            {
                case ModalMiniGameMode.PotPlant:
                    SetupPotPlantScene();
                    break;
                case ModalMiniGameMode.PotWater:
                    SetupPotWaterScene();
                    break;
                case ModalMiniGameMode.PotHarvest:
                    SetupPotHarvestScene();
                    break;
                case ModalMiniGameMode.CuringRack:
                    SetupCuringRackScene();
                    break;
                case ModalMiniGameMode.TerpeneInfuser:
                    SetupTerpeneInfuserScene();
                    break;
                case ModalMiniGameMode.PackingBench:
                    SetupPackingBenchScene();
                    break;
                case ModalMiniGameMode.AlleyHandoff:
                    SetupAlleyHandoffScene();
                    break;
            }
        }

        public void CloseModal()
        {
            _activeMode = ModalMiniGameMode.None;
            _onCompletedWithAccuracy01 = null;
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
                    TickPotPlant(ray, leftDown, leftHeld, leftUp, rightHeld, scrollY, verticalSpeed01, dt);
                    break;
                case ModalMiniGameMode.PotWater:
                    TickPotWater(ray, leftHeld, dt);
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
                    TickPackingBench(ray, pointerUv, leftDown, leftHeld, dt);
                    break;
                case ModalMiniGameMode.AlleyHandoff:
                    TickAlleyHandoff(ray, pointerUv, leftDown, leftHeld);
                    break;
            }
        }

        // =====================================================================
        // 1. VASO: CORTAR SACO -> DESPEJAR TERRA C/ SHAKE -> SEMEAR & COBRIR
        // =====================================================================
        void SetupPotPlantScene()
        {
            _plantSubPhase = PlantSubPhase.SnipBag;
            _pourBagState = new PourBagStepState { TotalTopSegments = 4 };
            _seedState = new SeedSowStepState();
            CurrentTitleKey = "modal.pot.title_plant";
            CurrentHintKey = "modal.pot.hint_snip";

            BuildClayPotOnWorkbench(initialSoilFill01: 0.05f, showTargetBand: true);

            // Saco de substrato com 4 abas articuladas no topo
            _soilBagRoot = new GameObject("SoilBag").transform;
            _soilBagRoot.SetParent(_propsRoot, false);
            _soilBagRoot.localPosition = new Vector3(-0.58f, 0.42f, -0.05f);

            Material bagMat = LoFiMaterialPalette.GetLit("KraftBag", new Color(0.58f, 0.44f, 0.28f), 0.25f);
            Material tabMat = LoFiMaterialPalette.GetLit("SnipTab", new Color(0.95f, 0.72f, 0.28f), 0.35f, 0.05f, new Color(0.32f, 0.20f, 0.04f));

            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "BagBody", _soilBagRoot,
                Vector3.zero, new Vector3(0.36f, 0.48f, 0.20f), bagMat);

            _bagTabs.Clear();
            for (int i = 0; i < 4; i++)
            {
                float x = -0.12f + i * 0.08f;
                GameObject tab = LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cube, "BagTab_" + i, _soilBagRoot,
                    new Vector3(x, 0.28f, 0f), new Vector3(0.072f, 0.08f, 0.21f), tabMat, keepCollider: true);
                _bagTabs.Add(tab.transform);
            }
        }

        void TickPotPlant(Ray ray, bool leftDown, bool leftHeld, bool leftUp, bool rightHeld, float scrollY, float verticalShake01, float dt)
        {
            if (_plantSubPhase == PlantSubPhase.SnipBag)
            {
                if ((leftDown || leftHeld) && Physics.Raycast(ray, out RaycastHit hit, 8f))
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
                            break;
                        }
                    }
                }

                if (_pourBagState.IsBagOpened)
                {
                    _plantSubPhase = PlantSubPhase.PourSoil;
                    CurrentHintKey = "modal.pot.hint_pour";
                }
                return;
            }

            if (_plantSubPhase == PlantSubPhase.PourSoil)
            {
                Plane dragPlane = new Plane(Vector3.back, _stageRoot.position + new Vector3(0f, 0.65f, -0.02f));
                if (dragPlane.Raycast(ray, out float enter))
                {
                    Vector3 worldPt = ray.GetPoint(enter);
                    Vector3 localPt = _stageRoot.InverseTransformPoint(worldPt);
                    localPt.x = Mathf.Clamp(localPt.x, -0.85f, 0.85f);
                    localPt.y = Mathf.Clamp(localPt.y, 0.48f, 1.05f);
                    _soilBagRoot.localPosition = Vector3.Lerp(_soilBagRoot.localPosition, new Vector3(localPt.x, localPt.y, 0f), dt * 14f);
                }

                bool overPot = Mathf.Abs(_soilBagRoot.localPosition.x) <= 0.34f;
                _pourBagState.IsCursorOverOpening = overPot;

                if (Mathf.Abs(scrollY) > 0.01f)
                    _pourBagState.TiltAngleDegrees = Mathf.Clamp(_pourBagState.TiltAngleDegrees + Mathf.Sign(scrollY) * 14f, 0f, 110f);
                else if (leftHeld || rightHeld)
                    _pourBagState.TiltAngleDegrees = Mathf.MoveTowards(_pourBagState.TiltAngleDegrees, rightHeld ? 105f : 82f, dt * 150f);
                else
                    _pourBagState.TiltAngleDegrees = Mathf.MoveTowards(_pourBagState.TiltAngleDegrees, 15f, dt * 130f);

                _pourBagState.ShakeVelocity01 = (leftHeld || rightHeld) ? verticalShake01 : 0f;
                _soilBagRoot.localRotation = Quaternion.Euler(0f, 0f, -_pourBagState.TiltAngleDegrees);

                float poured = StationMiniGameContract.StepTiltAndShakePour(ref _pourBagState, dt);
                if (poured > 0f || (_pourBagState.TiltAngleDegrees >= StationMiniGameContract.MinPourTiltDegrees && !overPot))
                {
                    _dropletSpawnTimer += dt;
                    if (_dropletSpawnTimer >= 0.045f)
                    {
                        _dropletSpawnTimer = 0f;
                        SpawnBurstParticle(_soilBagRoot.position + new Vector3(0.14f, -0.15f, 0f), new Color(0.24f, 0.16f, 0.11f));
                        _onMicroActionPulse?.Invoke();
                    }
                }

                UpdateSoilHeightVisual(_pourBagState.ContainerFill01);
                CurrentLiveAccuracy01 = StationMiniGameContract.EvaluatePourStepScore01(in _pourBagState);

                // Assim que encheu na faixa alvo (>= 0.76) e soltou o botão (ou chegou a 0.86), avança p/ Semear!
                if ((_pourBagState.ContainerFill01 >= 0.76f && leftUp) || _pourBagState.ContainerFill01 >= 0.88f)
                {
                    _pourSavedScore01 = CurrentLiveAccuracy01;
                    _soilBagRoot.gameObject.SetActive(false);
                    if (_targetBandRing != null)
                        _targetBandRing.gameObject.SetActive(false);
                    SetupSeedSubPhase();
                }
                return;
            }

            // Subfase 3: Rolha do Tubinho -> Semente na Cova -> 3 Montinhos de Terra
            if (leftDown && Physics.Raycast(ray, out RaycastHit seedHit, 8f))
            {
                if (!_seedState.CapPopped && _vialCap != null && seedHit.transform == _vialCap)
                {
                    _seedState.CapPopped = true;
                    _vialCap.gameObject.SetActive(false);
                    _onMicroActionPulse?.Invoke();
                    return;
                }

                if (_seedState.CapPopped && !_seedState.SeedDroppedInHole && _vialRoot != null && seedHit.transform.IsChildOf(_vialRoot))
                {
                    _seedState.SeedDroppedInHole = true;
                    _vialRoot.localRotation = Quaternion.Euler(0f, 0f, -125f);
                    if (_seedSphere != null)
                    {
                        _seedSphere.SetParent(_propsRoot, true);
                        _seedSphere.localPosition = new Vector3(0f, 0.42f, 0f);
                    }
                    _onMicroActionPulse?.Invoke();
                    return;
                }

                if (_seedState.SeedDroppedInHole)
                {
                    for (int i = 0; i < _soilChunks.Count; i++)
                    {
                        Transform chunk = _soilChunks[i];
                        if (chunk != null && hitMatches(seedHit.transform, chunk))
                        {
                            if (StationMiniGameContract.TryCoverSoilChunk(ref _seedState, i))
                            {
                                chunk.localPosition = new Vector3(0f, 0.43f, 0f) + UnityEngine.Random.insideUnitSphere * 0.02f;
                                chunk.localScale = new Vector3(0.16f, 0.05f, 0.16f);
                                _onMicroActionPulse?.Invoke();
                            }
                            break;
                        }
                    }
                }
            }

            if (_seedState.IsComplete)
            {
                float seedScore = StationMiniGameContract.EvaluateSeedSowScore01(in _seedState);
                CompleteCurrentMiniGame((_pourSavedScore01 * 0.65f) + (seedScore * 0.35f));
            }
        }

        void SetupSeedSubPhase()
        {
            _plantSubPhase = PlantSubPhase.SowAndCover;
            CurrentHintKey = "modal.pot.hint_seed";

            _vialRoot = new GameObject("SeedVial").transform;
            _vialRoot.SetParent(_propsRoot, false);
            _vialRoot.localPosition = new Vector3(-0.34f, 0.72f, 0f);

            Material glassMat = LoFiMaterialPalette.GetLit("VialGlass", new Color(0.75f, 0.88f, 0.92f), 0.85f);
            Material corkMat = LoFiMaterialPalette.GetLit("VialCork", new Color(0.76f, 0.54f, 0.32f), 0.20f, 0.02f, new Color(0.25f, 0.16f, 0.05f));
            Material seedMat = LoFiMaterialPalette.GetLit("SeedGold", new Color(0.55f, 0.72f, 0.32f), 0.45f);
            Material soilChunkMat = LoFiMaterialPalette.GetLit("SoilChunkMat", new Color(0.26f, 0.18f, 0.13f), 0.15f, 0.02f, new Color(0.14f, 0.10f, 0.04f));

            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cylinder, "VialBody", _vialRoot,
                Vector3.zero, new Vector3(0.11f, 0.16f, 0.11f), glassMat, keepCollider: true);

            _vialCap = LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cylinder, "CorkCap", _vialRoot,
                new Vector3(0f, 0.19f, 0f), new Vector3(0.125f, 0.055f, 0.125f), corkMat, keepCollider: true).transform;

            _seedSphere = LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Sphere, "Seed", _vialRoot,
                new Vector3(0f, -0.04f, 0f), Vector3.one * 0.075f, seedMat).transform;

            _soilChunks.Clear();
            for (int i = 0; i < 3; i++)
            {
                float ang = i * 120f * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Cos(ang) * 0.17f, 0.44f, Mathf.Sin(ang) * 0.17f);
                GameObject chunk = LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Sphere, "SoilChunk_" + i, _propsRoot,
                    pos, new Vector3(0.13f, 0.08f, 0.13f), soilChunkMat, keepCollider: true);
                _soilChunks.Add(chunk.transform);
            }
        }

        // =====================================================================
        // 2. REGAR NOS 3 ANÉIS MÓVEIS DA TERRA (MOVING BULLSEYE POUR)
        // =====================================================================
        void SetupPotWaterScene()
        {
            _waterState = new WaterBullseyeStepState { TotalTargets = 3 };
            CurrentTitleKey = "modal.pot.title_water";
            CurrentHintKey = "modal.pot.hint_water";

            BuildClayPotOnWorkbench(initialSoilFill01: 0.84f, showTargetBand: false);

            // Broto jovem já nascido no centro
            Material sproutMat = LoFiMaterialPalette.GetLit("SproutGreen", new Color(0.32f, 0.72f, 0.36f), 0.35f);
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cylinder, "YoungStem", _propsRoot,
                new Vector3(0f, 0.50f, 0f), new Vector3(0.04f, 0.10f, 0.04f), sproutMat);

            Material ringMat = LoFiMaterialPalette.GetLit("WaterRing", new Color(0.32f, 0.82f, 0.98f), 0.6f, 0.1f, new Color(0.12f, 0.42f, 0.58f));
            _bullseyeRing = LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cylinder, "BullseyeTarget", _propsRoot,
                new Vector3(0f, 0.42f, 0f) + BullseyeOffsets[0], new Vector3(0.17f, 0.008f, 0.17f), ringMat).transform;

            _wateringCanRoot = new GameObject("CopperWateringCan").transform;
            _wateringCanRoot.SetParent(_propsRoot, false);
            _wateringCanRoot.localPosition = new Vector3(0.45f, 0.78f, 0f);
            Material copperMat = LoFiMaterialPalette.GetLit("CopperCan", new Color(0.78f, 0.48f, 0.30f), 0.62f, 0.55f);
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cylinder, "CanBody", _wateringCanRoot,
                Vector3.zero, new Vector3(0.24f, 0.16f, 0.24f), copperMat);
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cylinder, "CanSpout", _wateringCanRoot,
                new Vector3(-0.18f, 0.04f, 0f), new Vector3(0.04f, 0.16f, 0.04f), copperMat)
                .transform.localRotation = Quaternion.Euler(0f, 0f, 52f);
        }

        void TickPotWater(Ray ray, bool leftHeld, float dt)
        {
            Plane waterPlane = new Plane(Vector3.up, _stageRoot.position + new Vector3(0f, 0.43f, 0f));
            Vector3 spoutLandingLocal = Vector3.zero;
            if (waterPlane.Raycast(ray, out float enter))
            {
                Vector3 hitWorld = ray.GetPoint(enter);
                spoutLandingLocal = _stageRoot.InverseTransformPoint(hitWorld);
                spoutLandingLocal.x = Mathf.Clamp(spoutLandingLocal.x, -0.45f, 0.45f);
                spoutLandingLocal.z = Mathf.Clamp(spoutLandingLocal.z, -0.35f, 0.35f);
                _wateringCanRoot.localPosition = Vector3.Lerp(
                    _wateringCanRoot.localPosition,
                    new Vector3(spoutLandingLocal.x + 0.24f, 0.76f, spoutLandingLocal.z),
                    dt * 14f);
            }

            _wateringCanRoot.localRotation = Quaternion.Euler(0f, 0f, leftHeld ? 32f : 0f);
            _waterState.IsPouring = leftHeld;

            int idx = Mathf.Clamp(_waterState.CompletedTargets, 0, BullseyeOffsets.Length - 1);
            Vector3 targetPos = new Vector3(0f, 0.42f, 0f) + BullseyeOffsets[idx];
            _bullseyeRing.localPosition = targetPos;

            float planarDist = Vector2.Distance(
                new Vector2(spoutLandingLocal.x, spoutLandingLocal.z),
                new Vector2(targetPos.x, targetPos.z));
            _waterState.IsHittingActiveBullseye = planarDist <= 0.16f;

            if (leftHeld)
            {
                _dropletSpawnTimer += dt;
                if (_dropletSpawnTimer >= 0.05f)
                {
                    _dropletSpawnTimer = 0f;
                    SpawnBurstParticle(_stageRoot.TransformPoint(new Vector3(spoutLandingLocal.x, 0.64f, spoutLandingLocal.z)), new Color(0.42f, 0.78f, 0.98f));
                }
            }

            if (StationMiniGameContract.StepWaterBullseye(ref _waterState, dt))
            {
                _onMicroActionPulse?.Invoke();
                // Escurece a terra conforme a umidade sobe!
                if (_soilDynamicMat != null)
                {
                    float moisture01 = (float)_waterState.CompletedTargets / _waterState.TotalTargets;
                    Color dry = new Color(0.28f, 0.20f, 0.14f);
                    Color wet = new Color(0.13f, 0.09f, 0.07f);
                    _soilDynamicMat.SetColor("_BaseColor", Color.Lerp(dry, wet, moisture01));
                }
            }

            CurrentLiveAccuracy01 = StationMiniGameContract.EvaluateWaterStepScore01(in _waterState);
            if (_waterState.IsComplete)
                CompleteCurrentMiniGame(CurrentLiveAccuracy01);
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

            Material stemMat = LoFiMaterialPalette.GetLit("MatureStem", new Color(0.24f, 0.52f, 0.26f), 0.28f);
            Material colaMat = LoFiMaterialPalette.GetLit("MatureCola", new Color(0.38f, 0.76f, 0.42f), 0.35f, 0.05f, new Color(0.10f, 0.24f, 0.10f));

            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cylinder, "MainTrunk", _turntablePlantRoot,
                new Vector3(0f, 0.24f, 0f), new Vector3(0.06f, 0.26f, 0.06f), stemMat);

            _harvestBranches.Clear();
            for (int i = 0; i < 4; i++)
            {
                float angDeg = i * 90f;
                var pivot = new GameObject("BranchPivot_" + i).transform;
                pivot.SetParent(_turntablePlantRoot, false);
                pivot.localRotation = Quaternion.Euler(0f, angDeg, 0f);

                GameObject bud = LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Capsule, "HarvestCola_" + i, pivot,
                    new Vector3(0f, 0.28f + (i % 2) * 0.06f, -0.18f), new Vector3(0.13f, 0.14f, 0.13f), colaMat, keepCollider: true);
                bud.transform.localRotation = Quaternion.Euler(-28f, 0f, 0f);
                _harvestBranches.Add(bud.transform);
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
            Material budMat = LoFiMaterialPalette.GetLit("CureBud", new Color(0.42f, 0.72f, 0.36f), 0.3f);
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
                GameObject b = LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Capsule, "RawBranch_" + i, _propsRoot,
                    new Vector3(x, 0.16f, -0.18f), new Vector3(0.13f, 0.16f, 0.13f), budMat, keepCollider: true);
                _cureBranches.Add(b.transform);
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
                        br.localPosition = new Vector3(x, 0.64f, 0f);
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
        // 5. INFUSOR DE TERPENOS (ELEVA TETO A -> S E S+!)
        // =====================================================================
        void SetupTerpeneInfuserScene()
        {
            _infuserHits = 0;
            _infuserMisses = 0;
            _infuserPulsePhase = 0f;
            CurrentTitleKey = "modal.infuse.title";
            CurrentHintKey = "modal.infuse.hint";

            Material dishMat = LoFiMaterialPalette.GetLit("InfuserDish", new Color(0.18f, 0.22f, 0.28f), 0.75f, 0.3f);
            Material goldMat = LoFiMaterialPalette.GetLit("HarmonicGold", new Color(0.98f, 0.78f, 0.26f), 0.6f, 0.2f, new Color(0.45f, 0.30f, 0.05f));

            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cylinder, "CrystalDish", _propsRoot,
                new Vector3(0f, 0.14f, 0f), new Vector3(0.68f, 0.06f, 0.68f), dishMat);

            // Anel alvo fixo + anel harmônico pulsante
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cylinder, "TargetGoldRing", _propsRoot,
                new Vector3(0f, 0.21f, 0f), new Vector3(0.36f, 0.01f, 0.36f),
                LoFiMaterialPalette.GetLit("TargetTeal", new Color(0.28f, 0.85f, 0.72f), 0.5f));

            _harmonicRing = LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cylinder, "PulsingHarmonicRing", _propsRoot,
                new Vector3(0f, 0.22f, 0f), new Vector3(0.60f, 0.012f, 0.60f), goldMat).transform;

            _pipetteRoot = LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cylinder, "AmberPipette", _propsRoot,
                new Vector3(0f, 0.74f, 0f), new Vector3(0.06f, 0.18f, 0.06f), goldMat).transform;
        }

        void TickTerpeneInfuser(bool leftDown, Keyboard kb, float dt)
        {
            _infuserPulsePhase += dt * 2.3f;
            float wave01 = (Mathf.Sin(_infuserPulsePhase) + 1f) * 0.5f; // 0..1
            float scale = Mathf.Lerp(0.16f, 0.62f, wave01);
            _harmonicRing.localScale = new Vector3(scale, 0.012f, scale);

            bool dropPressed = leftDown || (kb != null && kb.spaceKey.wasPressedThisFrame);
            if (dropPressed)
            {
                SpawnBurstParticle(_pipetteRoot.position + Vector3.down * 0.18f, new Color(0.98f, 0.75f, 0.20f));
                _onMicroActionPulse?.Invoke();

                // Alvo fixo tem diâmetro 0.36
                float err = Mathf.Abs(scale - 0.36f);
                if (err <= 0.11f)
                    _infuserHits++;
                else
                    _infuserMisses++;

                CurrentLiveAccuracy01 = Mathf.Clamp(1.0f - _infuserMisses * 0.16f, 0.40f, 1.0f);
                if (_infuserHits >= 3)
                    CompleteCurrentMiniGame(CurrentLiveAccuracy01);
            }
        }

        // =====================================================================
        // 6. BANCADA DE EMBALAGEM (FUNIL + ZIPLOCK DESLIZANTE!)
        // =====================================================================
        void SetupPackingBenchScene()
        {
            _zipState = new ZipPackStepState { RequiredBuds = 3 };
            CurrentTitleKey = "modal.pack.title";
            CurrentHintKey = "modal.pack.hint";

            Material pouchMat = LoFiMaterialPalette.GetLit("PouchClear", new Color(0.65f, 0.78f, 0.86f), 0.75f);
            Material sliderMat = LoFiMaterialPalette.GetLit("ZipCyan", new Color(0.24f, 0.86f, 0.96f), 0.5f, 0.1f, new Color(0.08f, 0.36f, 0.45f));
            Material budMat = LoFiMaterialPalette.GetLit("PackBud", new Color(0.36f, 0.76f, 0.40f), 0.32f);

            _pouchBody = LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "ZiplockPouch", _propsRoot,
                new Vector3(0.08f, 0.36f, 0f), new Vector3(0.52f, 0.56f, 0.10f), pouchMat, keepCollider: true).transform;

            _zipSliderKnob = LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cube, "ZipSliderKnob", _propsRoot,
                new Vector3(-0.16f, 0.66f, -0.05f), new Vector3(0.09f, 0.08f, 0.12f), sliderMat, keepCollider: true).transform;

            _packBuds.Clear();
            for (int i = 0; i < 3; i++)
            {
                GameObject b = LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Sphere, "LooseBud_" + i, _propsRoot,
                    new Vector3(-0.56f, 0.14f, -0.16f + i * 0.16f), Vector3.one * 0.15f, budMat, keepCollider: true);
                _packBuds.Add(b.transform);
            }
        }

        void TickPackingBench(Ray ray, Vector2 pointerUv, bool leftDown, bool leftHeld, float dt)
        {
            if (!_zipState.AllBudsLoaded)
            {
                if (leftDown && Physics.Raycast(ray, out RaycastHit hit, 8f))
                {
                    for (int i = 0; i < _packBuds.Count; i++)
                    {
                        Transform bud = _packBuds[i];
                        if (bud != null && bud.localPosition.x < -0.25f && hitMatches(hit.transform, bud))
                        {
                            bud.localPosition = new Vector3(0.02f + (i - 1) * 0.11f, 0.24f, -0.02f);
                            _zipState.LoadedBudsCount++;
                            _onMicroActionPulse?.Invoke();
                            break;
                        }
                    }
                }
                return;
            }

            if (!_zipState.IsSealed)
            {
                if (leftHeld)
                {
                    float mapped01 = Mathf.InverseLerp(0.36f, 0.68f, pointerUv.x);
                    StationMiniGameContract.StepZipSlider(ref _zipState, mapped01);
                    _zipSliderKnob.localPosition = new Vector3(Mathf.Lerp(-0.16f, 0.32f, _zipState.ZipProgress01), 0.66f, -0.05f);
                }

                CurrentLiveAccuracy01 = StationMiniGameContract.EvaluateZipPackScore01(in _zipState);
                return;
            }

            // Pacote já selado: um clique no pacote joga para a cesta de saída!
            _pouchBody.localPosition = Vector3.Lerp(_pouchBody.localPosition, new Vector3(0.18f, 0.42f, 0f), dt * 6f);
            if (leftDown)
            {
                _zipState.SentToOutputTray = true;
                _onMicroActionPulse?.Invoke();
                CompleteCurrentMiniGame(StationMiniGameContract.EvaluateZipPackScore01(in _zipState));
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
        // UTILITÁRIOS DO PALCO 3D
        // =====================================================================
        void BuildClayPotOnWorkbench(float initialSoilFill01, bool showTargetBand)
        {
            Material clayMat = LoFiMaterialPalette.GetLit("TerracottaPot", new Color(0.72f, 0.38f, 0.25f), 0.24f);
            _soilDynamicMat = LoFiMaterialPalette.CreateUniqueLit("ModalSoil", new Color(0.26f, 0.18f, 0.13f), 0.12f);

            _potVisual = new GameObject("WorkbenchPot").transform;
            _potVisual.SetParent(_propsRoot, false);
            _potVisual.localPosition = Vector3.zero;

            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cylinder, "PotBody", _potVisual,
                new Vector3(0f, 0.22f, 0f), new Vector3(0.48f, 0.22f, 0.48f), clayMat);
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cylinder, "PotRim", _potVisual,
                new Vector3(0f, 0.41f, 0f), new Vector3(0.54f, 0.035f, 0.54f), clayMat);

            _soilSurfaceDisk = LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cylinder, "SoilDisk", _potVisual,
                new Vector3(0f, 0.10f, 0f), new Vector3(0.45f, 0.02f, 0.45f), _soilDynamicMat).transform;
            UpdateSoilHeightVisual(initialSoilFill01);

            if (showTargetBand)
            {
                Material bandMat = LoFiMaterialPalette.GetLit("GreenBand", new Color(0.28f, 0.88f, 0.48f), 0.5f, 0.05f, new Color(0.10f, 0.36f, 0.16f));
                _targetBandRing = LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cylinder, "TargetFillRing", _potVisual,
                    new Vector3(0f, 0.36f, 0f), new Vector3(0.47f, 0.008f, 0.47f), bandMat).transform;
            }
        }

        void UpdateSoilHeightVisual(float fill01)
        {
            if (_soilSurfaceDisk == null)
                return;
            float y = Mathf.Lerp(0.08f, 0.42f, Mathf.Clamp01(fill01));
            _soilSurfaceDisk.localPosition = new Vector3(0f, y, 0f);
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
            _harvestBranches.Clear();
            _cureBranches.Clear();
            _packBuds.Clear();
            _alleyBills.Clear();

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
