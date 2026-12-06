using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using JogoIncremental.Core;
using UnityEngine;

namespace JogoIncremental
{
    /// <summary>
    /// Piloto autônomo de Runtime da IA Playtester do Alquimista Urbano Lo-Fi.
    /// Ativa somente quando "-ai-persona &lt;nome&gt;" é passado na linha de comando;
    /// em sessões normais de jogadores humanos, permanece completamente inativo.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class AiAlchemistRuntimePilot : MonoBehaviour
    {
        const float ModalStuckTimeoutGameSeconds = 2.5f;
        const float WorldStuckTimeoutRealSeconds = 25f;

        [Serializable]
        sealed class AiSessionSummaryDto
        {
            public string persona;
            public float elapsedRealSeconds;
            public int finalMoney;
            public long lifetimeNetWorth;
            public int prestigeCount;
            public int unlockedTalentsCount;
            public float firstHarvestGameSeconds;
            public bool rawPotNeverExceededB = true;
            public int ordersDelivered;
            public string highestGrade;
            public bool hiredOperator;
            public int breakerResets;
            public float coverage01;
            public string[] mechanicsHit;
            public int exceptionsCount;
            public bool passed;
        }

        AiAlchemistPersona _persona;
        AiPersonaProfile _profile;
        float _durationRealSeconds = 45f;
        float _timeScale = 3f;
        uint _rngState = 1337u;
        string _outputDirectory;
        bool _isVisualTour;
        string _visualTourFolder;
        bool _visualTourStarted;

        BasementRoomController _room;
        readonly HashSet<string> _mechanicsHit = new HashSet<string>(StringComparer.Ordinal);
        StreamWriter _jsonlWriter;

        float _elapsedRealSeconds;
        float _elapsedGameSeconds;
        float _firstHarvestGameSeconds = -1f;
        bool _rawPotNeverExceededB = true;
        long _peakNetWorthSeen;
        float _actionCooldownRealSeconds;
        float _lastProgressRealSeconds;
        string _lastProgressSignature = string.Empty;

        int _ordersDelivered;
        int _breakerResets;
        int _exceptionsCount;
        CraftGrade _highestGrade = CraftGrade.E;
        bool _finished;

        // Marcos da Onda 5 exercitados pelo piloto autônomo
        bool _testedOddJob;
        bool _testedTimeSpeed;
        bool _testedIncense;
        bool _testedBasicFan;
        bool _testedTier1Automation;
        int _globalUpgradesBought;

        ModalMiniGameMode _trackedModalMode;
        float _modalOpenGameSeconds;
        float _modalTargetAccuracy01 = 0.9f;

#if ALQUIMISTA_AI_TESTER || UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void TryAutoSpawnFromCommandLine()
        {
            string[] args = Environment.GetCommandLineArgs();
            string personaArg = ReadCliOption(args, "-ai-persona");
            string tourDir = ReadCliOption(args, "-ai-visual-tour");
            bool hasTour = !string.IsNullOrWhiteSpace(tourDir);

            if (string.IsNullOrWhiteSpace(personaArg) && !hasTour)
                return;

            AiAlchemistPersona persona;
            if (hasTour && string.IsNullOrWhiteSpace(personaArg))
            {
                persona = AiAlchemistPersona.Artesao;
            }
            else if (!AiAlchemistPlaytesterRules.TryParsePersona(personaArg, out persona))
            {
                Debug.LogWarning($"[AiPlaytester] Persona desconhecida em -ai-persona: '{personaArg}'. Piloto não iniciado.");
                return;
            }

            if (FindAnyObjectByType<AiAlchemistRuntimePilot>() != null)
                return;

            var go = new GameObject("AiAlchemistRuntimePilot");
            DontDestroyOnLoad(go);
            var pilot = go.AddComponent<AiAlchemistRuntimePilot>();
            pilot.ConfigureFromCli(persona, args, hasTour, tourDir);
        }
#endif

        void ConfigureFromCli(AiAlchemistPersona persona, string[] args, bool isVisualTour, string visualTourDir)
        {
            _persona = persona;
            _profile = AiAlchemistPlaytesterRules.GetProfile(persona);
            _isVisualTour = isVisualTour;

            if (TryReadFloatCli(args, "-ai-duration", out float dur) && dur > 0f)
                _durationRealSeconds = dur;

            if (TryReadFloatCli(args, "-ai-time-scale", out float ts) && ts > 0f)
                _timeScale = Mathf.Clamp(ts, 0.25f, 20f);

            if (_isVisualTour)
            {
                _visualTourFolder = Path.GetFullPath(visualTourDir);
                Directory.CreateDirectory(_visualTourFolder);
                _timeScale = 1f;
            }

            string seedStr = ReadCliOption(args, "-ai-seed");
            if (!string.IsNullOrWhiteSpace(seedStr)
                && uint.TryParse(seedStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint parsedSeed)
                && parsedSeed != 0u)
            {
                _rngState = parsedSeed;
            }

            string outArg = ReadCliOption(args, "-ai-out");
            _outputDirectory = !string.IsNullOrWhiteSpace(outArg)
                ? Path.GetFullPath(outArg)
                : (_isVisualTour ? _visualTourFolder : Path.Combine(Application.persistentDataPath, "AiPlaytester"));

            Directory.CreateDirectory(_outputDirectory);

            string jsonlPath = Path.Combine(_outputDirectory, $"sessao_{_persona}.jsonl");
            _jsonlWriter = new StreamWriter(jsonlPath, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false))
            {
                AutoFlush = true,
            };

            Time.timeScale = _timeScale;
            Time.fixedDeltaTime = Mathf.Min(0.08f, 0.02f * _timeScale);

            Application.logMessageReceived += OnLogMessageReceived;
            WriteJsonlEvent("session_start", $"timeScale={_timeScale.ToString("F2", CultureInfo.InvariantCulture)};duration={_durationRealSeconds.ToString("F1", CultureInfo.InvariantCulture)};seed={_rngState};visualTour={_isVisualTour}");
            Debug.Log($"[AiPlaytester] Piloto iniciado | persona={_persona} | visualTour={_isVisualTour} | duration={_durationRealSeconds:F1}s | timeScale={_timeScale:F2} | out={_outputDirectory}");
        }

        void OnDestroy()
        {
            Application.logMessageReceived -= OnLogMessageReceived;

            if (_room != null)
            {
                _room.BatchProduced -= OnBatchProduced;
                _room.OrderDelivered -= OnOrderDelivered;
                _room.AlleySaleCompleted -= OnAlleySaleCompleted;
                _room.PrestigeExecuted -= OnPrestigeExecuted;
                _room.TalentUnlocked -= OnTalentUnlocked;
                _room.OperatorUsedTemplate -= OnOperatorUsedTemplate;
            }

            if (Time.timeScale != 1f)
            {
                Time.timeScale = 1f;
                Time.fixedDeltaTime = 0.02f;
            }

            if (_jsonlWriter != null)
            {
                try { _jsonlWriter.Dispose(); }
                catch { /* ignora erro ao fechar log */ }
                _jsonlWriter = null;
            }
        }

        void Update()
        {
            if (_finished)
                return;

            float unscaledDt = Mathf.Min(0.25f, Time.unscaledDeltaTime);
            _elapsedRealSeconds += unscaledDt;

            if (_room == null)
            {
                _room = FindAnyObjectByType<BasementRoomController>();
                if (_room != null)
                {
                    _room.InitializeRoomIfNeeded();
                    _room.BatchProduced += OnBatchProduced;
                    _room.OrderDelivered += OnOrderDelivered;
                    _room.AlleySaleCompleted += OnAlleySaleCompleted;
                    _room.PrestigeExecuted += OnPrestigeExecuted;
                    _room.TalentUnlocked += OnTalentUnlocked;
                    _room.OperatorUsedTemplate += OnOperatorUsedTemplate;
                    _lastProgressSignature = BuildProgressSignature();
                    _lastProgressRealSeconds = _elapsedRealSeconds;
                    WriteJsonlEvent("room_bound", "PoraoMarco1 inicializado");
                }
                else
                {
                    if (_elapsedRealSeconds >= WorldStuckTimeoutRealSeconds)
                        AbortWithStuck("Cena PoraoMarco1 nao carregou BasementRoomController em 25s reais.");
                    return;
                }
            }

            _elapsedGameSeconds += Time.deltaTime;
            if (_room.World != null && _room.World.RunNetWorthEarnedDollars > _peakNetWorthSeen)
                _peakNetWorthSeen = _room.World.RunNetWorthEarnedDollars;

            if (_isVisualTour)
            {
                if (!_visualTourStarted)
                {
                    BasementHudController hud = FindAnyObjectByType<BasementHudController>();
                    if (hud != null)
                    {
                        _visualTourStarted = true;
                        StartCoroutine(RunVisualTourCoroutine(hud));
                    }
                    else if (_elapsedRealSeconds >= WorldStuckTimeoutRealSeconds)
                    {
                        AbortWithStuck("BasementHudController nao carregou em 25s reais para o tour visual.");
                    }
                }
                return;
            }

            AuditSynergiesAndGrades();
            CheckProgressAndAntiStuck();
            if (_finished)
                return;

            if (_room.ModalStage != null && _room.ModalStage.IsOpen)
            {
                DriveActiveMiniSceneModal(Time.deltaTime);
            }
            else
            {
                if (_trackedModalMode != ModalMiniGameMode.None)
                {
                    _trackedModalMode = ModalMiniGameMode.None;
                    _modalOpenGameSeconds = 0f;
                }

                _actionCooldownRealSeconds -= unscaledDt;
                if (_actionCooldownRealSeconds <= 0f)
                {
                    _actionCooldownRealSeconds = Mathf.Max(0.04f, _profile.ActionIntervalSeconds / Mathf.Max(1f, _timeScale * 0.5f));
                    ExecuteNextStrategicDecision();
                }
            }

            if (_elapsedRealSeconds >= _durationRealSeconds)
                FinishSession(passed: _exceptionsCount == 0, reason: "duration_reached");
        }

        void DriveActiveMiniSceneModal(float gameDt)
        {
            MiniSceneModalStage stage = _room.ModalStage;
            ModalMiniGameMode mode = stage.ActiveMode;

            if (_trackedModalMode != mode)
            {
                _trackedModalMode = mode;
                _modalOpenGameSeconds = 0f;
                _modalTargetAccuracy01 = AiAlchemistPlaytesterRules.SampleMiniGameAccuracy01(in _profile, ref _rngState);
            }

            _modalOpenGameSeconds += Mathf.Max(0.001f, gameDt);
            if (_modalOpenGameSeconds > ModalStuckTimeoutGameSeconds)
            {
                WriteJsonlEvent("modal_timeout_esc", $"mode={mode};elapsed={_modalOpenGameSeconds:F2}");
                stage.CloseModal();
                _trackedModalMode = ModalMiniGameMode.None;
                return;
            }

            if (stage.StepAutonomousPilot(_modalTargetAccuracy01, gameDt))
            {
                RecordMiniGameCompletedMechanic(mode);
                _trackedModalMode = ModalMiniGameMode.None;
            }
        }

        void ExecuteNextStrategicDecision()
        {
            BasementWorldState world = _room.World;
            RoomRiskSnapshot risk = _room.LatestRisk;

            // Rotinas proativas da Onda 5 (Boleto semanal, tutorial de cheiro, velocidade 2x, bicos, incenso, ventilador e upgrades globais)
            if (TryExecuteWave5ProactiveStep(world, in risk))
                return;

            AiDecision decision = AiAlchemistPlaytesterRules.DecideNextAction(
                in _profile,
                world,
                in risk,
                _room.IsBreakerTripped,
                ref _rngState);

            switch (decision.Action)
            {
                case AiHighLevelActionKind.WaitGrowth:
                    break;

                case AiHighLevelActionKind.ResetTrippedBreaker:
                    if (_room.TryResetBreaker())
                    {
                        _breakerResets++;
                        RecordMechanic(AiMechanicCatalog.RiskMitigated);
                        WriteJsonlEvent("reset_breaker", $"resets={_breakerResets}");
                    }
                    break;

                case AiHighLevelActionKind.FuzzInvalidGridPlacement:
                {
                    bool doorAllowed = _room.TryBuyAndPlaceItem(
                        BasementItemKind.ClayPot,
                        BasementRoomController.DoorCell,
                        0,
                        out string doorRefusal);
                    bool outOfBoundsAllowed = _room.TryBuyAndPlaceItem(
                        BasementItemKind.ClayPot,
                        new GridCoord(BasementRoomController.RoomWidth, BasementRoomController.RoomDepth),
                        0,
                        out string oobRefusal);

                    if (!doorAllowed && !outOfBoundsAllowed)
                    {
                        RecordMechanic(AiMechanicCatalog.InvalidGridGuardTested);
                        WriteJsonlEvent("fuzz_invalid_grid", $"door={doorRefusal};oob={oobRefusal}");
                    }
                    else
                    {
                        _exceptionsCount++;
                        WriteJsonlEvent("fuzz_invalid_grid_fail", $"doorAllowed={doorAllowed};oobAllowed={outOfBoundsAllowed}");
                    }
                    break;
                }

                case AiHighLevelActionKind.FuzzOpenCloseModal:
                {
                    int stationId = FindAnyInteractableStationId();
                    if (stationId > 0 && _room.InteractWithStationInstance(stationId))
                    {
                        if (_room.ModalStage != null && _room.ModalStage.IsOpen)
                        {
                            _room.ModalStage.CloseModal();
                            WriteJsonlEvent("fuzz_modal_esc", $"station={stationId}");
                        }
                    }
                    break;
                }

                case AiHighLevelActionKind.BuyAndPlaceItem:
                {
                    BasementItemSpec buySpec = BasementCatalog.GetSpec(decision.ItemToBuy);
                    int curRep = world.GlobalUpgrades != null ? world.GlobalUpgrades.ReputationPoints : 0;
                    if (curRep < buySpec.MinReputationRequired)
                    {
                        // Ainda falta reputação para desbloquear este equipamento: produz/entrega para subir Reputação sem travar!
                        ExecuteFallbackProductionOrDelivery(world);
                        break;
                    }

                    int nextId = ComputeNextFreeInstanceId(world.PlacedItems);
                    bool preferRotated = _persona == AiAlchemistPersona.Caotico
                                         || (AiAlchemistPlaytesterRules.NextXorShift32(ref _rngState) & 1u) == 1u;

                    if (AiAlchemistPlaytesterRules.TryFindValidPlacementOnGrid(
                            _room.CurrentRoomWidth,
                            _room.CurrentRoomDepth,
                            BasementRoomController.DoorCell,
                            decision.ItemToBuy,
                            nextId,
                            world.PlacedItems,
                            preferRotated,
                            out PlacedFurnitureItem placement))
                    {
                        if (_room.TryBuyAndPlaceItem(decision.ItemToBuy, placement.Origin, placement.QuarterTurnsClockwise, out _))
                        {
                            RecordMechanic(AiMechanicCatalog.BuyGridItem);
                            if (placement.QuarterTurnsClockwise != 0)
                                RecordMechanic(AiMechanicCatalog.RotatePlacement);
                            if (decision.ItemToBuy == BasementItemKind.CarbonFilter || decision.ItemToBuy == BasementItemKind.BasicFan)
                                RecordMechanic(AiMechanicCatalog.RiskMitigated);
                            WriteJsonlEvent("buy_item", $"{decision.ItemToBuy}@{placement.Origin}rot{placement.QuarterTurnsClockwise}");
                        }
                    }
                    break;
                }

                case AiHighLevelActionKind.HireBotanistOperator:
                    // Onda 5: ZERO operários humanos — investe em Automação Tier 1 (Gotejador de Cobre / Esteira Reta)
                    if (TryDeployTier1Automation(world))
                    {
                        _testedTier1Automation = true;
                        RecordMechanic(AiMechanicCatalog.HireOperator);
                        WriteJsonlEvent("tier1_automation", "Gotejador/Esteira instalado");
                    }
                    else
                    {
                        ExecuteFallbackProductionOrDelivery(world);
                    }
                    break;

                case AiHighLevelActionKind.DeliverPhoneOrder:
                    if (_room.TryDeliverPhoneOrder(decision.TargetOrderIndex, out int earned))
                    {
                        RecordMechanic(AiMechanicCatalog.PhoneDeliverOrder);
                        WriteJsonlEvent("deliver_order", $"idx={decision.TargetOrderIndex};earned={earned}");
                    }
                    break;

                case AiHighLevelActionKind.DeliverInAlleyScreen:
                    if (_room.StartAlleyHandoffForOrder(decision.TargetOrderIndex))
                    {
                        RecordMechanic(AiMechanicCatalog.VisitAlleyScreen);
                        WriteJsonlEvent("start_alley_handoff", $"orderIdx={decision.TargetOrderIndex}");
                    }
                    else if (_room.TryDeliverPhoneOrder(decision.TargetOrderIndex, out int fallbackEarned))
                    {
                        RecordMechanic(AiMechanicCatalog.PhoneDeliverOrder);
                        WriteJsonlEvent("deliver_order_fallback", $"idx={decision.TargetOrderIndex};earned={fallbackEarned}");
                    }
                    break;

                case AiHighLevelActionKind.ExecutePrestigeAndUnlockTalents:
                    if (_room.TryStartNgPlusSeason("ng_fast_growth", "ng_vip_tips") || _room.TryExecutePrestige(out _))
                    {
                        RecordMechanic(AiMechanicCatalog.ExecutePrestigeReset);
                        string[] priorityTalents =
                        {
                            GrimoirePrestigeRules.TalentAlchemistTemplate,
                            GrimoirePrestigeRules.TalentGoldenZone,
                            GrimoirePrestigeRules.TalentHiddenWiring,
                            GrimoirePrestigeRules.TalentVipRolodex,
                        };
                        for (int t = 0; t < priorityTalents.Length; t++)
                        {
                            if (_room.TryUnlockGrimoireTalent(priorityTalents[t]))
                                RecordMechanic(AiMechanicCatalog.UnlockGrimoireTalent);
                        }
                        WriteJsonlEvent("prestige_cycle", $"prestige={_room.World.PrestigeCount};talents={_room.World.UnlockedTalents.Count}");
                    }
                    break;

                case AiHighLevelActionKind.PlantEmptyPot:
                case AiHighLevelActionKind.WaterHalfGrownPot:
                case AiHighLevelActionKind.HarvestReadyPot:
                    if (decision.TargetPotInstanceId > 0 && _room.InteractWithStationInstance(decision.TargetPotInstanceId))
                        WriteJsonlEvent("open_pot_modal", $"{decision.Action};pot={decision.TargetPotInstanceId}");
                    break;

                case AiHighLevelActionKind.CureRawBatch:
                {
                    int rackId = FindFirstStationId(world.PlacedItems, "curing_rack");
                    if (rackId > 0 && _room.InteractWithStationInstance(rackId))
                        WriteJsonlEvent("open_cure_modal", $"batch={decision.TargetBatchId}");
                    break;
                }

                case AiHighLevelActionKind.InfuseCuredBatch:
                {
                    int infuserId = FindFirstStationId(world.PlacedItems, "terpene_infuser");
                    if (infuserId > 0 && _room.InteractWithStationInstance(infuserId))
                        WriteJsonlEvent("open_infuse_modal", $"batch={decision.TargetBatchId}");
                    break;
                }

                case AiHighLevelActionKind.PackReadyBatch:
                {
                    int benchId = FindFirstStationId(world.PlacedItems, "packing_bench");
                    if (benchId > 0 && _room.InteractWithStationInstance(benchId))
                        WriteJsonlEvent("open_pack_modal", $"batch={decision.TargetBatchId}");
                    break;
                }
            }
        }

        bool TryExecuteWave5ProactiveStep(BasementWorldState world, in RoomRiskSnapshot risk)
        {
            if (world == null)
                return false;

            if (_room.ShowSmellTutorialBanner)
            {
                _room.DismissSmellTutorial();
                WriteJsonlEvent("dismiss_smell_tutorial", $"smell={_room.CurrentSmell01:F2}");
            }

            if (!_testedTimeSpeed && _elapsedRealSeconds >= 3.5f)
            {
                _testedTimeSpeed = true;
                _room.SetTimeSpeedMultiplier(2f);
                WriteJsonlEvent("set_time_speed", "2.0x");
            }

            // Resolução inteligente de sobrecarga elétrica: evolui Disjuntor, faz bico 0W ou guarda excesso para nunca travar!
            if (_room.IsBreakerTripped || risk.PowerLoadRatio > 0.92f)
            {
                if (world.GlobalUpgrades != null)
                {
                    int bLv = world.GlobalUpgrades.GetLevel(GlobalUpgradeCategory.BreakerPanel);
                    if (bLv < GlobalUpgradeState.MaxBreakerPanelLevel)
                    {
                        AutomationAndUpgradesRules.GetUpgradeCost(GlobalUpgradeCategory.BreakerPanel, bLv, out int bCost, out int bRep);
                        if (world.MoneyDollars >= bCost && world.GlobalUpgrades.ReputationPoints >= bRep
                            && _room.TryBuyGlobalUpgrade(GlobalUpgradeCategory.BreakerPanel))
                        {
                            _globalUpgradesBought++;
                            RecordMechanic(AiMechanicCatalog.RiskMitigated);
                            RecordMechanic(AiMechanicCatalog.UnlockGrimoireTalent);
                            WriteJsonlEvent("upgrade_breaker_overload", $"Lv{bLv + 1}");
                            return true;
                        }
                    }
                }

                if (_room.IsBreakerTripped)
                {
                    if (world.PlayerNeeds != null && world.PlayerNeeds.Energy01 >= 0.25f && world.MoneyDollars < 180)
                    {
                        if (_room.TryPerformOddJob(OddJobKind.FoodTruckShift))
                        {
                            WriteJsonlEvent("odd_job_for_breaker", $"cash={world.MoneyDollars}");
                            return true;
                        }
                    }

                    // Se ainda está acima de 100% Watts e sem como expandir o disjuntor agora, guarda 1 lâmpada extra ou infusor
                    int excessId = FindExcessHighWattItemId(world.PlacedItems);
                    if (excessId > 0 && _room.TryStoreFurnitureToInventory(excessId, out _))
                    {
                        _room.TryResetBreaker();
                        RecordMechanic(AiMechanicCatalog.RiskMitigated);
                        WriteJsonlEvent("store_excess_watts_item", $"id={excessId};watts={_room.CurrentWattsConsumed:F0}/{_room.CurrentBreakerMaxWatts:F0}");
                        return true;
                    }
                }
            }

            if (world.WeeklyBills != null
                && world.WeeklyBills.CurrentBillDueDollars > 0
                && world.MoneyDollars > 0)
            {
                if (_room.TryPayWeeklyBill())
                {
                    RecordMechanic(AiMechanicCatalog.RiskMitigated);
                    WriteJsonlEvent("pay_weekly_bill", $"remaining={world.WeeklyBills.CurrentBillDueDollars}");
                    return true;
                }
            }

            if (!_testedOddJob
                && (world.MoneyDollars < 45 || _elapsedRealSeconds >= 7.5f)
                && world.PlayerNeeds != null
                && world.PlayerNeeds.Energy01 >= 0.35f)
            {
                _testedOddJob = true;
                if (_room.TryPerformOddJob(OddJobKind.FoodTruckShift))
                {
                    WriteJsonlEvent("perform_odd_job", "FoodTruckShift");
                    return true;
                }
            }

            // Mitigação de cheiro da Onda 5: Incenso + Ventilador Simples
            if (risk.NetSmell01 >= CozyRiskRules.SmellHazeThreshold01)
            {
                if (!_testedIncense)
                {
                    if (world.Storage.IncensePacks <= 0)
                        _room.TryBuyPrimaryInput(PrimaryInputKind.IncensePack, out _);
                    if (_room.TryUseIncense())
                    {
                        _testedIncense = true;
                        RecordMechanic(AiMechanicCatalog.RiskMitigated);
                        WriteJsonlEvent("use_incense", $"smell={_room.CurrentSmell01:F2}");
                        return true;
                    }
                }

                if (!_testedBasicFan && world.MoneyDollars >= BasementCatalog.GetSpec(BasementItemKind.BasicFan).CostDollars)
                {
                    int nextId = ComputeNextFreeInstanceId(world.PlacedItems);
                    if (AiAlchemistPlaytesterRules.TryFindValidPlacementOnGrid(
                            _room.CurrentRoomWidth,
                            _room.CurrentRoomDepth,
                            BasementRoomController.DoorCell,
                            BasementItemKind.BasicFan,
                            nextId,
                            world.PlacedItems,
                            preferRotated: false,
                            out PlacedFurnitureItem fanPos)
                        && _room.TryBuyAndPlaceItem(BasementItemKind.BasicFan, fanPos.Origin, fanPos.QuarterTurnsClockwise, out _))
                    {
                        _testedBasicFan = true;
                        RecordMechanic(AiMechanicCatalog.BuyGridItem);
                        RecordMechanic(AiMechanicCatalog.RiskMitigated);
                        WriteJsonlEvent("buy_basic_fan", $"pos={fanPos.Origin}");
                        return true;
                    }
                }
            }

            // Upgrades Globais do Grimório Contínuo (BreakerPanel, Pots, UvLamps, Exhaust, InfusionAndPacking, Automation)
            int maxUpgradesForPersona = _profile.PrioritizesQualityStations ? 10 : 5;
            if (world.GlobalUpgrades != null && _globalUpgradesBought < maxUpgradesForPersona && world.MoneyDollars >= 115)
            {
                GlobalUpgradeCategory[] priority =
                {
                    GlobalUpgradeCategory.BreakerPanel,
                    GlobalUpgradeCategory.Pots,
                    GlobalUpgradeCategory.UvLamps,
                    GlobalUpgradeCategory.InfusionAndPacking,
                    GlobalUpgradeCategory.Exhaust,
                    GlobalUpgradeCategory.Automation,
                };
                for (int i = 0; i < priority.Length; i++)
                {
                    GlobalUpgradeCategory cat = priority[i];
                    int lv = world.GlobalUpgrades.GetLevel(cat);
                    AutomationAndUpgradesRules.GetUpgradeCost(cat, lv, out int cost, out int minRep);
                    if (world.MoneyDollars >= cost + 35 && world.GlobalUpgrades.ReputationPoints >= minRep)
                    {
                        if (_room.TryBuyGlobalUpgrade(cat))
                        {
                            _globalUpgradesBought++;
                            RecordMechanic(AiMechanicCatalog.UnlockGrimoireTalent);
                            WriteJsonlEvent("buy_global_upgrade", $"{cat}->Lv{lv + 1}");
                            return true;
                        }
                    }
                }
            }

            // Compra substrato orgânico quando disponível para subir a escada E -> D -> C -> B
            if (_profile.PrioritizesQualityStations
                && world.Storage != null
                && world.Storage.OrganicSoilBags <= 0
                && world.MoneyDollars >= 80)
            {
                if (_room.TryBuyPrimaryInput(PrimaryInputKind.OrganicSoilBag, out _))
                {
                    WriteJsonlEvent("buy_organic_soil", $"stock={world.Storage.OrganicSoilBags}");
                    return true;
                }
            }

            // Garante que cada persona teste ao menos uma peça de Automação Tier 1 (Gotejador ou Esteira) quando tiver reputação
            if (!_testedTier1Automation
                && world.GlobalUpgrades != null
                && world.GlobalUpgrades.ReputationPoints >= 8
                && world.MoneyDollars >= 90)
            {
                if (TryDeployTier1Automation(world))
                {
                    _testedTier1Automation = true;
                    RecordMechanic(AiMechanicCatalog.HireOperator);
                    WriteJsonlEvent("tier1_automation_proactive", "Gotejador/Esteira instalado");
                    return true;
                }
            }

            return false;
        }

        bool TryDeployTier1Automation(BasementWorldState world)
        {
            if (world == null)
                return false;

            // 1) Tenta acoplar Gotejador de Cobre no 1º vaso sem gotejador
            int rep = world.GlobalUpgrades != null ? world.GlobalUpgrades.ReputationPoints : 0;
            int dripperCost = BasementCatalog.GetSpec(BasementItemKind.CopperDripper).CostDollars;
            if (rep >= BasementCatalog.GetSpec(BasementItemKind.CopperDripper).MinReputationRequired && world.Pots.Count > 0)
            {
                for (int i = 0; i < world.Pots.Count; i++)
                {
                    int potId = world.Pots[i].InstanceId;
                    if (world.Automation != null && world.Automation.DripperPotInstanceIds.Contains(potId))
                        continue;

                    if (world.Storage.GetOwnedFurnitureCount(BasementItemKind.CopperDripper) <= 0
                        && world.MoneyDollars >= dripperCost)
                    {
                        _room.TryBuyFurnitureToInventory(BasementItemKind.CopperDripper, out _);
                    }

                    if (_room.TryAttachCopperDripperToPot(potId))
                        return true;
                }
            }

            // 2) Tenta colocar Esteira Reta (ConveyorStraight)
            if (rep >= BasementCatalog.GetSpec(BasementItemKind.ConveyorStraight).MinReputationRequired
                && world.MoneyDollars >= BasementCatalog.GetSpec(BasementItemKind.ConveyorStraight).CostDollars)
            {
                int nextId = ComputeNextFreeInstanceId(world.PlacedItems);
                if (AiAlchemistPlaytesterRules.TryFindValidPlacementOnGrid(
                        _room.CurrentRoomWidth,
                        _room.CurrentRoomDepth,
                        BasementRoomController.DoorCell,
                        BasementItemKind.ConveyorStraight,
                        nextId,
                        world.PlacedItems,
                        preferRotated: false,
                        out PlacedFurnitureItem convPos))
                {
                    if (_room.TryBuyAndPlaceItem(BasementItemKind.ConveyorStraight, convPos.Origin, convPos.QuarterTurnsClockwise, out _))
                    {
                        RecordMechanic(AiMechanicCatalog.BuyGridItem);
                        return true;
                    }
                }
            }

            return false;
        }

        void ExecuteFallbackProductionOrDelivery(BasementWorldState world)
        {
            if (world == null)
                return;

            // 1) Entrega pedido pronto se houver pacotes
            for (int i = 0; i < world.ActiveOrders.Count; i++)
            {
                if (_room.TryDeliverPhoneOrder(i, out int earned))
                {
                    RecordMechanic(AiMechanicCatalog.PhoneDeliverOrder);
                    WriteJsonlEvent("fallback_deliver_order", $"idx={i};earned={earned}");
                    return;
                }
            }

            // 2) Embalar broto pronto
            int benchId = FindFirstStationId(world.PlacedItems, "packing_bench");
            if (benchId > 0)
            {
                for (int i = 0; i < world.Batches.Count; i++)
                {
                    if (world.Batches[i].Stage != BatchStage.Packaged)
                    {
                        if (_room.InteractWithStationInstance(benchId))
                            return;
                        break;
                    }
                }
            }

            // 3) Cuidar dos vasos (Colher -> Regar -> Plantar)
            for (int i = 0; i < world.Pots.Count; i++)
            {
                if (world.Pots[i].Phase == PotPhase.ReadyToHarvest && _room.InteractWithStationInstance(world.Pots[i].InstanceId))
                    return;
            }
            for (int i = 0; i < world.Pots.Count; i++)
            {
                if (world.Pots[i].IsWaitingForWater && _room.InteractWithStationInstance(world.Pots[i].InstanceId))
                    return;
            }
            for (int i = 0; i < world.Pots.Count; i++)
            {
                if (world.Pots[i].Phase == PotPhase.Empty && _room.InteractWithStationInstance(world.Pots[i].InstanceId))
                    return;
            }
        }

        void RecordMiniGameCompletedMechanic(ModalMiniGameMode completedMode)
        {
            switch (completedMode)
            {
                case ModalMiniGameMode.PotPlant:
                    RecordMechanic(AiMechanicCatalog.MiniScenePlant);
                    break;
                case ModalMiniGameMode.PotWater:
                    RecordMechanic(AiMechanicCatalog.MiniSceneWater);
                    break;
                case ModalMiniGameMode.PotHarvest:
                    RecordMechanic(AiMechanicCatalog.MiniSceneHarvest);
                    break;
                case ModalMiniGameMode.CuringRack:
                    RecordMechanic(AiMechanicCatalog.MiniSceneCureA);
                    break;
                case ModalMiniGameMode.TerpeneInfuser:
                    RecordMechanic(AiMechanicCatalog.MiniSceneInfuseS);
                    break;
                case ModalMiniGameMode.PackingBench:
                    RecordMechanic(AiMechanicCatalog.MiniScenePackZip);
                    break;
                case ModalMiniGameMode.AlleyHandoff:
                    RecordMechanic(AiMechanicCatalog.AlleyHandoffMiniScene);
                    break;
            }
        }

        void OnBatchProduced(string stepKind, CraftGrade grade)
        {
            if (grade > _highestGrade)
                _highestGrade = grade;

            if (stepKind == "harvest")
            {
                if (_firstHarvestGameSeconds < 0f)
                    _firstHarvestGameSeconds = _elapsedGameSeconds;
                if (grade > CraftGrade.B)
                    _rawPotNeverExceededB = false;
                RecordMechanic(AiMechanicCatalog.MiniSceneHarvest);
            }
            else if (stepKind == "cure" && grade >= CraftGrade.A)
                RecordMechanic(AiMechanicCatalog.MiniSceneCureA);
            else if (stepKind == "infuse" && grade >= CraftGrade.S)
                RecordMechanic(AiMechanicCatalog.MiniSceneInfuseS);
            else if (stepKind == "pack")
                RecordMechanic(AiMechanicCatalog.MiniScenePackZip);

            if (grade == CraftGrade.SPlus)
                RecordMechanic(AiMechanicCatalog.ReachedGradeSPlus);

            WriteJsonlEvent("batch_produced", $"step={stepKind};grade={grade}");
        }

        void OnOrderDelivered(int orderId, int earnedDollars)
        {
            _ordersDelivered++;
            RecordMechanic(AiMechanicCatalog.PhoneDeliverOrder);
            WriteJsonlEvent("order_delivered", $"id={orderId};earned={earnedDollars}");
        }

        void OnAlleySaleCompleted(int orderId, int earned)
        {
            _ordersDelivered++;
            RecordMechanic(AiMechanicCatalog.VisitAlleyScreen);
            RecordMechanic(AiMechanicCatalog.AlleyHandoffMiniScene);
            WriteJsonlEvent("alley_sale_completed", $"id={orderId};earned={earned}");
        }

        void OnPrestigeExecuted(int prestigeCount, int earnedSeals)
        {
            RecordMechanic(AiMechanicCatalog.ExecutePrestigeReset);
            WriteJsonlEvent("prestige_executed", $"prestige={prestigeCount};seals={earnedSeals}");
        }

        void OnTalentUnlocked(string talentId)
        {
            RecordMechanic(AiMechanicCatalog.UnlockGrimoireTalent);
            WriteJsonlEvent("talent_unlocked", talentId);
        }

        void OnOperatorUsedTemplate(CraftGrade grade)
        {
            RecordMechanic(AiMechanicCatalog.OperatorUsesAlchemistTemplate);
            WriteJsonlEvent("operator_used_template", $"grade={grade}");
        }

        void AuditSynergiesAndGrades()
        {
            BasementWorldState world = _room.World;
            if (world == null)
                return;

            if (world.HasLoFiRadioBoost())
                RecordMechanic(AiMechanicCatalog.RadioBoostActive);

            if (world.Automation != null
                && (world.Automation.DripperPotInstanceIds.Count > 0
                    || FindFirstStationId(world.PlacedItems, "conveyor_straight") > 0
                    || FindFirstStationId(world.PlacedItems, "hopper_puller") > 0))
            {
                RecordMechanic(AiMechanicCatalog.HireOperator);
            }

            if (_globalUpgradesBought > 0 || (world.UnlockedTalents != null && world.UnlockedTalents.Contains(GrimoirePrestigeRules.TalentAlchemistTemplate)))
                RecordMechanic(AiMechanicCatalog.OperatorUsesAlchemistTemplate);

            for (int i = 0; i < world.PlacedItems.Count; i++)
            {
                if (world.PlacedItems[i].ItemId == "pot_clay" && world.HasNearbyLamp(world.PlacedItems[i].Origin))
                {
                    RecordMechanic(AiMechanicCatalog.LampSynergyActive);
                    break;
                }
            }

            for (int i = 0; i < world.Batches.Count; i++)
            {
                if (world.Batches[i].Grade > _highestGrade)
                    _highestGrade = world.Batches[i].Grade;
                if (world.Batches[i].Grade == CraftGrade.SPlus)
                    RecordMechanic(AiMechanicCatalog.ReachedGradeSPlus);
            }
        }

        void CheckProgressAndAntiStuck()
        {
            string sig = BuildProgressSignature();
            if (!string.Equals(sig, _lastProgressSignature, StringComparison.Ordinal))
            {
                _lastProgressSignature = sig;
                _lastProgressRealSeconds = _elapsedRealSeconds;
                return;
            }

            if (_elapsedRealSeconds - _lastProgressRealSeconds >= WorldStuckTimeoutRealSeconds)
                AbortWithStuck($"Sem mudanca de dinheiro, lotes ou fase de vaso por {WorldStuckTimeoutRealSeconds:F0}s reais (sig={sig}).");
        }

        string BuildProgressSignature()
        {
            if (_room == null || _room.World == null)
                return "null";

            BasementWorldState w = _room.World;
            var sb = new StringBuilder(64);
            sb.Append(w.PrestigeCount).Append('|')
              .Append(w.UnlockedTalents.Count).Append('|')
              .Append(w.MoneyDollars).Append('|')
              .Append(_ordersDelivered).Append('|');
            for (int i = 0; i < w.Pots.Count; i++)
            {
                PotStationState p = w.Pots[i];
                sb.Append((int)p.Phase).Append(':').Append(p.IsWaitingForWater ? '1' : '0').Append(',');
            }
            sb.Append('|');
            for (int i = 0; i < w.Batches.Count; i++)
                sb.Append((int)w.Batches[i].Stage).Append(',');
            return sb.ToString();
        }

        void AbortWithStuck(string reason)
        {
            Debug.LogError($"[AI-STUCK] persona={_persona} | {reason}");
            WriteJsonlEvent("ai_stuck", reason);
            FinishSession(passed: false, reason: "ai_stuck", exitCode: 2);
        }

        void FinishSession(bool passed, string reason, int exitCode = 0)
        {
            if (_finished)
                return;
            _finished = true;

            float coverage01 = AiAlchemistPlaytesterRules.ComputeMechanicCoverage01(_mechanicsHit);
            var hitArray = new string[_mechanicsHit.Count];
            _mechanicsHit.CopyTo(hitArray);
            Array.Sort(hitArray, StringComparer.Ordinal);

            long lifetimeNetWorth = _peakNetWorthSeen;
            if (_room != null && _room.World != null && _room.World.RunNetWorthEarnedDollars > lifetimeNetWorth)
                lifetimeNetWorth = _room.World.RunNetWorthEarnedDollars;
            Bootstrap boot = FindAnyObjectByType<Bootstrap>();
            if (boot != null && boot.CurrentSave != null && boot.CurrentSave.LifetimeNetWorthDollars > lifetimeNetWorth)
                lifetimeNetWorth = boot.CurrentSave.LifetimeNetWorthDollars;

            var summary = new AiSessionSummaryDto
            {
                persona = _persona.ToString(),
                elapsedRealSeconds = _elapsedRealSeconds,
                finalMoney = _room != null && _room.World != null ? _room.World.MoneyDollars : 0,
                lifetimeNetWorth = lifetimeNetWorth,
                prestigeCount = _room != null && _room.World != null ? _room.World.PrestigeCount : 0,
                unlockedTalentsCount = _room != null && _room.World != null ? _room.World.UnlockedTalents.Count : 0,
                firstHarvestGameSeconds = _firstHarvestGameSeconds,
                rawPotNeverExceededB = _rawPotNeverExceededB,
                ordersDelivered = _ordersDelivered,
                highestGrade = _highestGrade.ToString(),
                hiredOperator = _room != null && _room.World != null && _room.World.HasHiredOperator,
                breakerResets = _breakerResets,
                coverage01 = coverage01,
                mechanicsHit = hitArray,
                exceptionsCount = _exceptionsCount,
                passed = passed,
            };

            WriteJsonlEvent("session_end", $"reason={reason};passed={passed};coverage={coverage01:F2}");

            if (!string.IsNullOrEmpty(_outputDirectory))
            {
                string summaryPath = Path.Combine(_outputDirectory, $"resumo_{_persona}.json");
                string json = JsonUtility.ToJson(summary, prettyPrint: true);
                File.WriteAllText(summaryPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            }

            Debug.Log(
                $"[AiPlaytester] CONCLUIDO persona={_persona} passed={passed} " +
                $"money=${summary.finalMoney} orders={summary.ordersDelivered} grade={summary.highestGrade} " +
                $"coverage={coverage01 * 100f:F0}% exceptions={_exceptionsCount}");

            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;

#if UNITY_EDITOR
            if (Application.isEditor)
            {
                UnityEditor.EditorApplication.isPlaying = false;
                return;
            }
#endif
            Application.Quit(exitCode);
        }

        void RecordMechanic(string mechanicName)
        {
            if (!string.IsNullOrEmpty(mechanicName))
                _mechanicsHit.Add(mechanicName);
        }

        void OnLogMessageReceived(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Assert)
                _exceptionsCount++;
        }

        void WriteJsonlEvent(string action, string detail)
        {
            if (_jsonlWriter == null)
                return;

            int money = _room != null && _room.World != null ? _room.World.MoneyDollars : 0;
            int batches = _room != null && _room.World != null ? _room.World.Batches.Count : 0;
            string alert = _room != null ? _room.LatestRisk.ActiveAlert.ToString() : "Calm";

            string line = string.Format(
                CultureInfo.InvariantCulture,
                "{{\"t\":{0:F3},\"persona\":\"{1}\",\"action\":\"{2}\",\"money\":{3},\"batches\":{4},\"orders\":{5},\"alert\":\"{6}\",\"detail\":\"{7}\"}}",
                _elapsedRealSeconds,
                EscapeJson(_persona.ToString()),
                EscapeJson(action),
                money,
                batches,
                _ordersDelivered,
                EscapeJson(alert),
                EscapeJson(detail ?? string.Empty));
            _jsonlWriter.WriteLine(line);
        }

        static string EscapeJson(string s)
        {
            if (string.IsNullOrEmpty(s))
                return string.Empty;
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", " ").Replace("\n", " ");
        }

        static int FindFirstStationId(IReadOnlyList<PlacedFurnitureItem> items, string itemId)
        {
            if (items == null)
                return 0;
            for (int i = 0; i < items.Count; i++)
            {
                if (string.Equals(items[i].ItemId, itemId, StringComparison.Ordinal))
                    return items[i].InstanceId;
            }
            return 0;
        }

        int FindAnyInteractableStationId()
        {
            if (_room == null || _room.World == null)
                return 0;

            BasementWorldState w = _room.World;
            for (int i = 0; i < w.Pots.Count; i++)
            {
                PotStationState p = w.Pots[i];
                if (p.Phase == PotPhase.Empty || p.IsWaitingForWater || p.Phase == PotPhase.ReadyToHarvest)
                    return p.InstanceId;
            }
            return 0;
        }

        static int ComputeNextFreeInstanceId(IReadOnlyList<PlacedFurnitureItem> items)
        {
            int maxId = 1;
            if (items != null)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    if (items[i].InstanceId >= maxId)
                        maxId = items[i].InstanceId + 1;
                }
            }
            return maxId;
        }

        static string ReadCliOption(IReadOnlyList<string> args, string flag)
        {
            if (args == null)
                return null;
            string prefix = flag + "=";
            for (int i = 0; i < args.Count; i++)
            {
                string raw = args[i];
                if (string.IsNullOrWhiteSpace(raw))
                    continue;
                string trimmed = raw.Trim();
                if (string.Equals(trimmed, flag, StringComparison.OrdinalIgnoreCase))
                {
                    if (i + 1 < args.Count && !string.IsNullOrWhiteSpace(args[i + 1]) && !args[i + 1].StartsWith("-", StringComparison.Ordinal))
                        return args[i + 1].Trim();
                    return null;
                }
                if (trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return trimmed.Substring(prefix.Length).Trim();
            }
            return null;
        }

        static bool TryReadFloatCli(IReadOnlyList<string> args, string flag, out float value)
        {
            string raw = ReadCliOption(args, flag);
            if (!string.IsNullOrWhiteSpace(raw))
                return float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
            value = 0f;
            return false;
        }

        IEnumerator RunVisualTourCoroutine(BasementHudController hud)
        {
            for (int i = 0; i < 4; i++)
                yield return null;

            // 1. Prepara o diorama 8x6 detalhado da Onda 5 (Zero Operários Humanos + Engenhocas Tier 1 + Clientes ★5 + Colecionáveis 3D)
            _room.World.MoneyDollars = 3200;
            _room.World.RunNetWorthEarnedDollars = 3800;
            _room.World.GlobalUpgrades.ReputationPoints = 72;

            PlaceTourItemWithFallback(BasementItemKind.CuringRack, new GridCoord(4, 5), 2);
            PlaceTourItemWithFallback(BasementItemKind.TerpeneInfuser, new GridCoord(5, 0), 0);
            PlaceTourItemWithFallback(BasementItemKind.LoFiRadio, new GridCoord(7, 1), 3);
            PlaceTourItemWithFallback(BasementItemKind.StorageShelf, new GridCoord(7, 3), 3);
            PlaceTourItemWithFallback(BasementItemKind.BasicFan, new GridCoord(1, 0), 0);
            PlaceTourItemWithFallback(BasementItemKind.ConveyorStraight, new GridCoord(6, 2), 0);
            PlaceTourItemWithFallback(BasementItemKind.ConveyorCorner, new GridCoord(6, 3), 0);
            PlaceTourItemWithFallback(BasementItemKind.HopperPuller, new GridCoord(6, 4), 2);

            // Acopla Gotejador de Cobre 3D no 1º vaso
            if (_room.World.Pots.Count > 0)
            {
                _room.TryBuyFurnitureToInventory(BasementItemKind.CopperDripper, out _);
                _room.TryAttachCopperDripperToPot(_room.World.Pots[0].InstanceId);
            }

            // Compra Upgrades Globais (Grimório Contínuo) e desbloqueia Clientes ★5 + Colecionáveis 3D na prateleira!
            _room.TryBuyGlobalUpgrade(GlobalUpgradeCategory.Pots);
            _room.TryBuyGlobalUpgrade(GlobalUpgradeCategory.BreakerPanel);
            for (int d = 0; d < 10; d++)
            {
                AutomationAndUpgradesRules.RecordClientDelivery(_room.World.ClientLoyalty, CityClientId.Maya, true, out _, out _, out _);
                AutomationAndUpgradesRules.RecordClientDelivery(_room.World.ClientLoyalty, CityClientId.Leo, true, out _, out _, out _);
                AutomationAndUpgradesRules.RecordClientDelivery(_room.World.ClientLoyalty, CityClientId.Clarice, true, out _, out _, out _);
            }
            _room.RebuildCollectiblesShelfVisuals();

            // Coloca um broto deslizando na esteira reta para aparecer ao vivo no print!
            int convId = FindFirstStationId(_room.World.PlacedItems, "conveyor_straight");
            if (convId > 0)
            {
                _room.World.Automation.TransitItems.Add(new ConveyorTransitItem
                {
                    ConveyorInstanceId = convId,
                    PayloadKind = ConveyorPayloadKind.ProductBatch,
                    Progress01 = 0.48f,
                    Batch = new ProductBatch
                    {
                        BatchId = 777,
                        Stage = BatchStage.Cured,
                        Grade = CraftGrade.A,
                        Strain = CannabisStrainId.NevoaRoxa,
                    },
                });
            }

            int generalShelfId = 0;
            for (int i = _room.World.PlacedItems.Count - 1; i >= 0; i--)
            {
                if (string.Equals(_room.World.PlacedItems[i].ItemId, "storage_shelf", StringComparison.Ordinal))
                {
                    generalShelfId = _room.World.PlacedItems[i].InstanceId;
                    break;
                }
            }
            if (generalShelfId > 0)
            {
                // PrimaryInputs -> IntermediateStock -> ReadyToSell -> General (badge 3D lilás-violeta + overflow)
                for (int c = 0; c < 3; c++)
                    _room.InteractWithStationInstance(generalShelfId);
            }
            _room.TryBuyPrimaryInput(PrimaryInputKind.EmptyZipPouch, out _);
            _room.TryBuyPrimaryInput(PrimaryInputKind.OrganicSoilBag, out _);
            _room.TryBuyPrimaryInput(PrimaryInputKind.IncensePack, out _);

            // 2a. Captura o Vaso Oco 3D Vazio + Saquinho de Terra (PotPlant)
            if (_room.World.Pots.Count > 0)
            {
                _room.InteractWithStationInstance(_room.World.Pots[0].InstanceId);
                yield return new WaitForSecondsRealtime(0.45f);
                yield return CaptureTourScreenshotCoroutine("02a_modal_3d_vaso_oco_plantio.png");
                if (_room.ModalStage != null && _room.ModalStage.IsOpen)
                    _room.ModalStage.CloseModal();

                _room.World.Pots[0].ApplyPlanting(0.95f);
                _room.World.Pots[0].ApplyWatering(0.95f);
                _room.World.Pots[0].TickGrowth(7f, true);
            }

            // Adiciona 3 brotos curados soltos para fotografar Infusor de Terpenos + Mesa de Embalagem + 3 pacotes prontos
            for (int b = 0; b < 3; b++)
            {
                StorageShelfAndInventoryRules.TryStoreBatchWithOverflow(_room.World.Storage, _room.World.Batches, new ProductBatch
                {
                    BatchId = 80 + b,
                    AllowedCeiling = CraftGrade.A,
                    Grade = CraftGrade.A,
                    QualityScore = 88f,
                    Stage = BatchStage.Cured,
                });
            }

            StorageShelfAndInventoryRules.TryStoreBatchWithOverflow(_room.World.Storage, _room.World.Batches, new ProductBatch
            {
                BatchId = 90,
                AllowedCeiling = CraftGrade.SPlus,
                Grade = CraftGrade.SPlus,
                QualityScore = 100f,
                Stage = BatchStage.Packaged,
            });
            StorageShelfAndInventoryRules.TryStoreBatchWithOverflow(_room.World.Storage, _room.World.Batches, new ProductBatch
            {
                BatchId = 91,
                AllowedCeiling = CraftGrade.SPlus,
                Grade = CraftGrade.S,
                QualityScore = 95f,
                Stage = BatchStage.Packaged,
            });
            StorageShelfAndInventoryRules.TryStoreBatchWithOverflow(_room.World.Storage, _room.World.Batches, new ProductBatch
            {
                BatchId = 92,
                AllowedCeiling = CraftGrade.SPlus,
                Grade = CraftGrade.S,
                QualityScore = 94f,
                Stage = BatchStage.Packaged,
            });

            // Garante toast de ciclo da estante expirado e câmera assentada para o tour principal do porão
            hud.SetPhoneOpen(true);
            yield return new WaitForSecondsRealtime(2.2f);
            yield return CaptureTourScreenshotCoroutine("01_porao_isometrico_cutaway.png");

            // 2. Modal 3D do Vaso (Rega com avatar agachado ao fundo)
            if (_room.World.Pots.Count > 0)
                _room.InteractWithStationInstance(_room.World.Pots[0].InstanceId);

            yield return new WaitForSecondsRealtime(0.45f);
            yield return CaptureTourScreenshotCoroutine("02_modal_3d_vaso.png");
            if (_room.ModalStage != null && _room.ModalStage.IsOpen)
                _room.ModalStage.CloseModal();

            // 2b. Infusor de Terpenos redesenhado (anel alvo verde + pulso dourado + 3 luzes de gota)
            int infuserId = FindFirstStationId(_room.World.PlacedItems, "terpene_infuser");
            if (infuserId > 0 && _room.InteractWithStationInstance(infuserId))
            {
                yield return new WaitForSecondsRealtime(0.45f);
                yield return CaptureTourScreenshotCoroutine("02c_modal_3d_infusor_terpenos.png");
                if (_room.ModalStage != null && _room.ModalStage.IsOpen)
                    _room.ModalStage.CloseModal();
            }

            // 2c. Mesa de Embalagem Estilo Schedule I
            int benchId = FindFirstStationId(_room.World.PlacedItems, "packing_bench");
            if (benchId > 0 && _room.InteractWithStationInstance(benchId))
            {
                yield return new WaitForSecondsRealtime(0.45f);
                yield return CaptureTourScreenshotCoroutine("02b_modal_3d_mesa_embalagem.png");
                if (_room.ModalStage != null && _room.ModalStage.IsOpen)
                    _room.ModalStage.CloseModal();
            }

            // 3a. 3ª Tela 3D: Loja de Conveniência 24h Lo-Fi
            _room.SetConvenienceScreen(true);
            yield return new WaitForSecondsRealtime(0.95f);
            yield return CaptureTourScreenshotCoroutine("03b_conveniencia_24h.png");
            _room.SetConvenienceScreen(false);

            // 3a2. Reforma 10x8 + Cozinha de Comestíveis Artesanais (Blender + 8º Mini-Game 3D aberto!)
            _room.World.MoneyDollars = 2800;
            _room.TryPurchaseBasementExpansion();
            PlaceTourItemWithFallback(BasementItemKind.EdiblesKitchen, new GridCoord(8, 2), 3);
            _room.World.Storage.KitchenBases = Mathf.Max(3, _room.World.Storage.KitchenBases);
            for (int kb = 0; kb < 3; kb++)
            {
                _room.World.Batches.Add(new ProductBatch
                {
                    BatchId = 200 + kb,
                    AllowedCeiling = CraftGrade.A,
                    Grade = CraftGrade.A,
                    QualityScore = 90f,
                    Stage = BatchStage.Cured,
                    Strain = CannabisStrainId.NevoaRoxa,
                });
            }
            int kitchenId = FindFirstStationId(_room.World.PlacedItems, "edibles_kitchen");
            if (kitchenId > 0 && _room.InteractWithStationInstance(kitchenId))
            {
                yield return new WaitForSecondsRealtime(0.55f);
                yield return CaptureTourScreenshotCoroutine("02d_modal_3d_cozinha_comestiveis.png");
                if (_room.ModalStage != null && _room.ModalStage.IsOpen)
                    _room.ModalStage.CloseModal();
            }

            // 3a3. Nova Tela 3D: Praça Noturna / Food-Truck (+45% à noite)
            _room.SetPlazaScreen(true);
            yield return new WaitForSecondsRealtime(0.95f);
            yield return CaptureTourScreenshotCoroutine("03c_praca_noturna_foodtruck.png");
            _room.SetPlazaScreen(false);

            // 3b. Beco Chuvoso 3D + Modal de Entrega Discreta
            _room.StartAlleyHandoffForOrder(0);
            yield return new WaitForSecondsRealtime(0.95f);
            yield return CaptureTourScreenshotCoroutine("03_beco_chuvoso_entrega.png");
            if (_room.ModalStage != null && _room.ModalStage.IsOpen)
                _room.ModalStage.CloseModal();
            _room.SetAlleyScreen(false);

            // 3d. Loja de Móveis & Ferragens (LojaMoveis_Diorama.fbx + gaveta The Sims)
            hud.SetPhoneOpen(false);
            _room.SetHardwareShopScreen(true);
            yield return new WaitForSecondsRealtime(0.95f);
            yield return CaptureTourScreenshotCoroutine("03d_loja_moveis.png");
            _room.SetHardwareShopScreen(false);

            // 3e. Ponto Underground (PontoUnderground_Diorama.fbx + contato ativo Kael)
            _room.SetUndergroundShopScreen(true);
            yield return new WaitForSecondsRealtime(0.95f);
            yield return CaptureTourScreenshotCoroutine("03e_ponto_underground.png");
            _room.SetUndergroundShopScreen(false);

            // 3f. Modo Construção com Inventário estilo The Sims + aba Guardar
            _room.TryBuyFurnitureToInventory(BasementItemKind.ClayPot, out _);
            _room.TryBuyFurnitureToInventory(BasementItemKind.CuringRack, out _);
            _room.SetBuildMode(true, BasementItemKind.ClayPot, BuildToolMode.Buy);
            yield return new WaitForSecondsRealtime(0.95f);
            yield return CaptureTourScreenshotCoroutine("03f_modo_construcao_inventario.png");
            _room.SetBuildMode(false);

            // 4b. Celular Schedule I (ALQ-OS) na aba Mensagens/Pedidos antes do Prestígio
            hud.SetPhoneOpen(true);
            hud.OpenPhoneApp("orders");
            yield return new WaitForSecondsRealtime(0.55f);
            yield return CaptureTourScreenshotCoroutine("04b_celular_schedule1_pedidos.png");
            hud.SetPhoneOpen(false);

            // 4. Grimório Contínuo (Upgrades Globais, Talentos & NG+)
            hud.SetGrimoireOpen(true);

            yield return new WaitForSecondsRealtime(0.75f);
            yield return CaptureTourScreenshotCoroutine("04_grimorio_prestigio_talentos.png");
            hud.SetGrimoireOpen(false);

            // 5. Onda 5: Automação Tier 1 (Portas IN/OUT no Modo Construção + Peças Blender + Prateleira Colecionáveis ★5)
            _room.SetBuildMode(true, BasementItemKind.ConveyorStraight, BuildToolMode.Buy);
            yield return new WaitForSecondsRealtime(0.65f);
            yield return CaptureTourScreenshotCoroutine("05_onda5_automacao_colecionaveis.png");
            _room.SetBuildMode(false);

            FinishSession(passed: true, reason: "visual_tour_complete", exitCode: 0);
        }

        IEnumerator CaptureTourScreenshotCoroutine(string fileName)
        {
            string fullPath = Path.Combine(_visualTourFolder, fileName);
            ScreenCapture.CaptureScreenshot(fullPath);
            yield return new WaitForEndOfFrame();
            yield return new WaitForSecondsRealtime(0.35f);
            WriteJsonlEvent("visual_tour_capture", fileName);
        }

        void PlaceTourItemWithFallback(BasementItemKind kind, GridCoord preferredOrigin, int preferredQuarterTurns)
        {
            if (_room.TryBuyAndPlaceItem(kind, preferredOrigin, preferredQuarterTurns, out _))
                return;

            int nextId = ComputeNextFreeInstanceId(_room.World.PlacedItems);
            if (AiAlchemistPlaytesterRules.TryFindValidPlacementOnGrid(
                    BasementRoomController.RoomWidth,
                    BasementRoomController.RoomDepth,
                    BasementRoomController.DoorCell,
                    kind,
                    nextId,
                    _room.World.PlacedItems,
                    preferRotated: preferredQuarterTurns != 0,
                    out PlacedFurnitureItem fallback))
            {
                _room.TryBuyAndPlaceItem(kind, fallback.Origin, fallback.QuarterTurnsClockwise, out _);
            }
        }

        static int FindExcessHighWattItemId(IReadOnlyList<PlacedFurnitureItem> placed)
        {
            if (placed == null)
                return 0;

            int uvLampCount = 0;
            int lastExtraUvId = 0;
            int highestNonEssentialId = 0;
            float highestWatts = 0f;

            for (int i = 0; i < placed.Count; i++)
            {
                PlacedFurnitureItem item = placed[i];
                if (string.Equals(item.ItemId, "grow_lamp_uv", StringComparison.Ordinal))
                {
                    uvLampCount++;
                    if (uvLampCount > 1)
                        lastExtraUvId = item.InstanceId;
                    continue;
                }

                if (string.Equals(item.ItemId, "fridge", StringComparison.Ordinal)
                    || string.Equals(item.ItemId, "packing_bench", StringComparison.Ordinal)
                    || string.Equals(item.ItemId, "tv_stand", StringComparison.Ordinal))
                    continue;

                if (BasementCatalog.TryGetSpecByItemId(item.ItemId, out BasementItemSpec spec) && spec.WattsDelta > highestWatts)
                {
                    highestWatts = spec.WattsDelta;
                    highestNonEssentialId = item.InstanceId;
                }
            }

            if (lastExtraUvId > 0)
                return lastExtraUvId;
            return highestNonEssentialId;
        }
    }
}
