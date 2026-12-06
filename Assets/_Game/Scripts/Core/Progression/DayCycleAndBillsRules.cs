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

    public sealed class DayCycleState
    {
        public const float DefaultDayDurationSeconds = 360f; // ~6 minutos reais por ciclo completo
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
    }
}
