using System;

namespace JogoIncremental.Core
{
    public enum DayPhase : byte
    {
        Evening = 0,    // 18:00 - 21:00 (Entardecer âmbar)
        RainyNight = 1, // 21:00 - 02:00 (Noite chuvosa — pico de pedidos)
        LateNight = 2,  // 02:00 - 05:00 (Madrugada calma — VIPs e Praça)
        Dawn = 3,       // 05:00 - 08:00 (Amanhecer suave — fechamento de contas)
    }

    public readonly struct DailyBillsSummary
    {
        public readonly int DayClosed;
        public readonly int WagesDollars;
        public readonly int PowerBillDollars;
        public readonly int TotalPaidDollars;
        public readonly bool HadShortfall;

        public DailyBillsSummary(int dayClosed, int wagesDollars, int powerBillDollars, int totalPaidDollars, bool hadShortfall)
        {
            DayClosed = dayClosed;
            WagesDollars = wagesDollars;
            PowerBillDollars = powerBillDollars;
            TotalPaidDollars = totalPaidDollars;
            HadShortfall = hadShortfall;
        }
    }

    public enum OddJobKind : byte
    {
        FoodTruckShift = 0,
        AlleyCourier = 1,
        ConvenienceRestock = 2,
    }

    /// <summary>
    /// Estado do Boleto Semanal Unificado (Condomínio + Energia + Multas por Cheiro) e avisos contextuais do Porão.
    /// </summary>
    public sealed class WeeklyBillState
    {
        public const int WeeklyCondoBaseDollars = 85;
        public const int Smell3DayCondoFineDollars = 45;
        public const int DaysPerBillingCycle = 7;
        public const int DueWarningDay = 6;
        public const int OverdueDaysBeforePowerCut = 2;

        public int AccruedPowerDollars { get; set; }
        public int AccruedCondoFinesDollars { get; set; }
        public int CurrentBillDueDollars { get; set; }
        public int DaysSinceLastBill { get; set; }
        public int OverdueDays { get; set; }
        public bool IsDueWarningActive { get; set; }
        public bool IsPowerCutByUnpaidBill { get; set; }
        public int SmellOver50ConsecutiveDays { get; set; }
        public bool SmellTutorialShown { get; set; }
        public bool LowWattsWarningShown { get; set; }
    }

    public sealed class DayCycleState
    {
        public const float DefaultDayDurationSeconds = 420f; // 7 minutos reais por ciclo completo (com botão 2x opcional)
        public const int BaseWagePerOperatorPerDay = 45;

        public int DayNumber { get; set; } = 1;
        public float TimeOfDay01 { get; set; } = 0.22f; // Começa no início da Noite Chuvosa
        public int UnpaidWagesDays { get; set; }
        public int UnpaidWageDebtDollars { get; set; }
        public int LastBillsDayClosed { get; set; }
        public int LastBillsPaidDollars { get; set; }
        public bool LastBillsHadShortfall { get; set; }

        public int CurrentDay { get => DayNumber; set => DayNumber = Math.Max(1, value); }
        public float DayProgress01 { get => TimeOfDay01; set => TimeOfDay01 = Math.Clamp(value, 0f, 0.9999f); }
        public DayPhase CurrentPhase => DayCycleAndBillsRules.ResolvePhase(TimeOfDay01);
        public bool IsNightPeak => CurrentPhase == DayPhase.RainyNight || CurrentPhase == DayPhase.LateNight;
        public bool IsOperatorSlowedByUnpaidWages => UnpaidWagesDays > 0 || UnpaidWageDebtDollars > 0;
        public bool AreOperatorsSlowedByDebt => IsOperatorSlowedByUnpaidWages;
    }

    /// <summary>
    /// Regras puras do Relógio Contínuo Cozy (~6 min/dia) e pagamento suave de contas diárias (sem Game Over).
    /// </summary>
    public static class DayCycleAndBillsRules
    {
        public static DayPhase ResolvePhase(float timeOfDay01)
        {
            float t = timeOfDay01 - (float)Math.Floor(timeOfDay01);
            if (t < 0.20f)
                return DayPhase.Evening;
            if (t < 0.62f)
                return DayPhase.RainyNight;
            if (t < 0.86f)
                return DayPhase.LateNight;
            return DayPhase.Dawn;
        }

        public static string GetPhaseLabelKey(DayPhase phase)
        {
            return phase switch
            {
                DayPhase.Evening => "time.phase.evening",
                DayPhase.RainyNight => "time.phase.rainy_night",
                DayPhase.LateNight => "time.phase.late_night",
                _ => "time.phase.dawn",
            };
        }

        /// <summary>
        /// Converte TimeOfDay01 [0..1] para relógio noturno legível (18:00 -> 08:00).
        /// </summary>
        public static string FormatClock(float timeOfDay01)
        {
            float t = Math.Clamp(timeOfDay01, 0f, 0.9999f);
            float totalHours = 18f + t * 14f;
            int hour = ((int)totalHours) % 24;
            int minute = (int)((totalHours - (float)Math.Floor(totalHours)) * 60f);
            minute = (minute / 5) * 5; // Passos suaves de 5 em 5 min
            return $"{hour:00}:{minute:00}";
        }

        public static int ComputePowerBillDollars(float totalRoomWatts)
        {
            float watts = Math.Max(0f, totalRoomWatts);
            return Math.Max(8, (int)Math.Round(watts * 0.035f));
        }

        public static int ComputeOperatorWagesDollars(int hiredOperatorsCount)
        {
            return Math.Max(0, hiredOperatorsCount) * DayCycleState.BaseWagePerOperatorPerDay;
        }

        /// <summary>
        /// Avança o ciclo contínuo. Ao virar o dia (TimeOfDay01 >= 1), cobra suavemente salários e conta de luz
        /// sem jamais causar Game Over: se o caixa não cobrir, cobra até zerar e desacelera operadores até pagar.
        /// </summary>
        public static bool TickDayCycle(
            DayCycleState state,
            float dtSeconds,
            int hiredOperatorsCount,
            float totalRoomWatts,
            ref int moneyDollars,
            out DailyBillsSummary summary,
            float dayDurationSeconds = DayCycleState.DefaultDayDurationSeconds)
        {
            summary = default;
            if (state == null || dtSeconds <= 0f)
                return false;

            float duration = Math.Max(30f, dayDurationSeconds);
            state.TimeOfDay01 += dtSeconds / duration;

            if (state.TimeOfDay01 < 1f)
            {
                // Se o jogador juntou dinheiro durante o dia e estava em atraso, quita automaticamente
                if (state.UnpaidWagesDays > 0 && moneyDollars >= DayCycleState.BaseWagePerOperatorPerDay)
                    state.UnpaidWagesDays = 0;
                return false;
            }

            state.TimeOfDay01 -= 1f;
            int closedDay = state.DayNumber;
            state.DayNumber++;

            int wages = ComputeOperatorWagesDollars(hiredOperatorsCount);
            int power = ComputePowerBillDollars(totalRoomWatts);
            int totalDue = wages + power;

            int paid;
            bool shortfall;
            if (moneyDollars >= totalDue)
            {
                moneyDollars -= totalDue;
                paid = totalDue;
                shortfall = false;
                state.UnpaidWagesDays = 0;
            }
            else
            {
                paid = Math.Max(0, moneyDollars);
                moneyDollars = 0;
                shortfall = totalDue > paid;
                if (wages > 0 && shortfall)
                    state.UnpaidWagesDays++;
            }

            state.LastBillsDayClosed = closedDay;
            state.LastBillsPaidDollars = paid;
            state.LastBillsHadShortfall = shortfall;
            summary = new DailyBillsSummary(closedDay, wages, power, paid, shortfall);
            return true;
        }

        /// <summary>
        /// Ação opcional na Cama ("Dormir até a Noite"): restaura Energia e avança suavemente para o início da próxima Noite Chuvosa.
        /// </summary>
        public static bool AdvanceSleepToNextNight(
            DayCycleState state,
            PlayerNeedsState needs,
            int hiredOperatorsCount,
            float totalRoomWatts,
            ref int moneyDollars,
            out DailyBillsSummary summary)
        {
            summary = default;
            if (state == null)
                return false;

            if (needs != null)
                needs.Energy01 = 1f;

            // Avança para o fim do dia atual + 0.22 (Noite Chuvosa) para disparar cobrança justa do dia
            float deltaToNextNight = (1f - state.TimeOfDay01) + 0.22f;
            return TickDayCycle(
                state,
                deltaToNextNight * DayCycleState.DefaultDayDurationSeconds,
                hiredOperatorsCount,
                totalRoomWatts,
                ref moneyDollars,
                out summary);
        }

        public const float OddJobEnergyCost01 = 0.12f;

        public static int GetOddJobPayoutDollars(OddJobKind kind) => kind switch
        {
            OddJobKind.FoodTruckShift => 80,
            OddJobKind.AlleyCourier => 60,
            _ => 45, // ConvenienceRestock
        };

        /// <summary>
        /// Bicos Rápidos sem Energia (0W, garantia anti-softlock): pagam $45–$80 limpos consumindo apenas 12% de Energia.
        /// </summary>
        public static bool TryPerformOddJob(
            BasementWorldState world,
            OddJobKind kind,
            out int earnedDollars)
        {
            earnedDollars = 0;
            if (world == null)
                return false;

            if (world.PlayerNeeds != null)
            {
                if (world.PlayerNeeds.Energy01 < 0.05f)
                    return false;

                world.PlayerNeeds.Energy01 = Math.Clamp(world.PlayerNeeds.Energy01 - OddJobEnergyCost01, 0f, 1f);
            }

            earnedDollars = GetOddJobPayoutDollars(kind);
            world.MoneyDollars += earnedDollars;
            world.RunNetWorthEarnedDollars += earnedDollars;
            return true;
        }

        /// <summary>
        /// Avança o relógio cozy (7 min/dia) com Boleto Semanal Unificado (aviso Dia 6, boleto Dia 7, corte suave Dia 9)
        /// e regra dos 3 dias consecutivos de Cheiro &gt;= 50% (-10% Rep + multa de $45 no boleto).
        /// </summary>
        public static bool TickCozyDayAndWeeklyBill(
            BasementWorldState world,
            float dtSeconds,
            float currentRoomWatts,
            float currentSmell01,
            out DailyBillsSummary summary,
            out bool triggeredSmell3DayPenalty,
            out bool generatedWeeklyBill,
            float dayDurationSeconds = DayCycleState.DefaultDayDurationSeconds)
        {
            summary = default;
            triggeredSmell3DayPenalty = false;
            generatedWeeklyBill = false;

            if (world == null || world.DayCycle == null || dtSeconds <= 0f)
                return false;

            world.WeeklyBills ??= new WeeklyBillState();
            world.GlobalUpgrades ??= new GlobalUpgradeState();

            DayCycleState state = world.DayCycle;
            float duration = Math.Max(30f, dayDurationSeconds);
            state.TimeOfDay01 += dtSeconds / duration;

            if (state.TimeOfDay01 < 1f)
                return false;

            state.TimeOfDay01 -= 1f;
            int closedDay = state.DayNumber;
            state.DayNumber++;

            // Consome 1 carga diária dos Filtros de Carvão instalados
            AutomationAndUpgradesRules.ConsumeDailyCarbonFilterCharges(world);

            WeeklyBillState bill = world.WeeklyBills;
            int dailyPower = ComputePowerBillDollars(currentRoomWatts);
            bill.AccruedPowerDollars += dailyPower;

            // Regra dos 3 dias consecutivos com Cheiro >= 50%: -10% Rep + multa de $45 no boleto
            if (currentSmell01 >= CozyRiskRules.SmellHazeThreshold01)
            {
                bill.SmellOver50ConsecutiveDays++;
                if (bill.SmellOver50ConsecutiveDays > 0 && bill.SmellOver50ConsecutiveDays % 3 == 0)
                {
                    triggeredSmell3DayPenalty = true;
                    int repLoss = (int)Math.Ceiling(world.GlobalUpgrades.ReputationPoints * 0.10f);
                    if (repLoss > 0)
                        AutomationAndUpgradesRules.AddReputation(world, -repLoss, 1f);
                    bill.AccruedCondoFinesDollars += WeeklyBillState.Smell3DayCondoFineDollars;
                }
            }
            else
            {
                bill.SmellOver50ConsecutiveDays = 0;
            }

            // Se já existia boleto em aberto na virada de dia, conta atraso (corte suave no 2º dia de atraso = Dia 9)
            if (bill.CurrentBillDueDollars > 0)
            {
                bill.OverdueDays++;
                if (bill.OverdueDays >= WeeklyBillState.OverdueDaysBeforePowerCut)
                    bill.IsPowerCutByUnpaidBill = true;
            }

            // Ciclo semanal de 7 dias: aviso no Dia 6, fechamento unificado no Dia 7
            bill.DaysSinceLastBill++;
            if (bill.DaysSinceLastBill == WeeklyBillState.DueWarningDay)
                bill.IsDueWarningActive = true;

            if (bill.DaysSinceLastBill >= WeeklyBillState.DaysPerBillingCycle)
            {
                int newBill = WeeklyBillState.WeeklyCondoBaseDollars
                              + bill.AccruedPowerDollars
                              + bill.AccruedCondoFinesDollars;
                bill.CurrentBillDueDollars += newBill;
                bill.AccruedPowerDollars = 0;
                bill.AccruedCondoFinesDollars = 0;
                bill.DaysSinceLastBill = 0;
                bill.IsDueWarningActive = true;
                generatedWeeklyBill = true;
            }

            state.LastBillsDayClosed = closedDay;
            state.LastBillsPaidDollars = 0;
            state.LastBillsHadShortfall = bill.CurrentBillDueDollars > 0;
            summary = new DailyBillsSummary(
                closedDay,
                wagesDollars: 0,
                powerBillDollars: dailyPower,
                totalPaidDollars: 0,
                hadShortfall: bill.CurrentBillDueDollars > 0);
            return true;
        }

        /// <summary>
        /// Paga o Boleto Semanal de forma total ou parcial. Ao zerar CurrentBillDueDollars,
        /// limpa OverdueDays, religa a energia (IsPowerCutByUnpaidBill = false) e apaga o aviso.
        /// </summary>
        public static bool TryPayWeeklyBill(
            BasementWorldState world,
            int maxAmountToPay,
            out int actualPaid)
        {
            actualPaid = 0;
            if (world == null || world.WeeklyBills == null)
                return false;

            WeeklyBillState bill = world.WeeklyBills;
            if (bill.CurrentBillDueDollars <= 0 || world.MoneyDollars <= 0)
                return false;

            int cap = maxAmountToPay <= 0 ? bill.CurrentBillDueDollars : maxAmountToPay;
            actualPaid = Math.Min(Math.Min(world.MoneyDollars, bill.CurrentBillDueDollars), cap);
            if (actualPaid <= 0)
                return false;

            world.MoneyDollars -= actualPaid;
            bill.CurrentBillDueDollars -= actualPaid;

            if (bill.CurrentBillDueDollars <= 0)
            {
                bill.CurrentBillDueDollars = 0;
                bill.OverdueDays = 0;
                bill.IsPowerCutByUnpaidBill = false;
                bill.IsDueWarningActive = false;
            }

            return true;
        }
    }
}
