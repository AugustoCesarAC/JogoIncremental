using System;
using System.Collections.Generic;

namespace JogoIncremental.Core
{
    public enum LandlordChoiceKind : byte
    {
        PayTip = 0,          // $65 -> resolve na hora e acalma o aroma por 90s
        OfferSample = 1,     // Entrega 1 pacote pronto -> Síndico vira parceiro e reduz aroma por 120s
        PauseCultivation = 2,// Grátis -> pausa o crescimento por 45s até ventilar o porão
    }

    public enum SaleVenueKind : byte
    {
        PhoneDelivery = 0,
        RainyAlley = 1,
        NightPlaza = 2,
    }

    public sealed class LandlordAndPlazaState
    {
        public bool IsIntercomRinging { get; set; }
        public float SmellOverThresholdSeconds { get; set; }
        public float LandlordCalmBuffSeconds { get; set; }
        public float PauseCultivationSecondsRemaining { get; set; }
        public int VisitsHandledCount { get; set; }

        public float AlleyCooldownSeconds { get; set; }
        public float PlazaCooldownSeconds { get; set; }
        public SaleVenueKind LastExternalVenue { get; set; } = SaleVenueKind.PhoneDelivery;
        public int ConsecutiveSameVenueCount { get; set; }
    }

    /// <summary>
    /// Regras puras do Interfone do Síndico (risco cozy de Aroma, sem Game Over) e da 2ª Tela 3D de Venda
    /// (Praça Noturna / Food-Truck +45% à noite, incentivando alternar rota com o Beco Chuvoso).
    /// </summary>
    public static class LandlordAndPlazaRules
    {
        public const float LandlordSmellTrigger01 = 0.80f;
        public const float SecondsOverSmellBeforeRing = 18f;
        public const int LandlordTipCostDollars = 65;
        public const float LandlordPauseDurationSeconds = 45f;
        public const float AlleyBonusMultiplier = 1.30f;
        public const float NightPlazaNightMultiplier = 1.45f;
        public const float NightPlazaDayMultiplier = 1.20f;

        public static void TickTimers(LandlordAndPlazaState state, float netSmell01, float dtSeconds)
        {
            if (state == null || dtSeconds <= 0f)
                return;

            if (state.LandlordCalmBuffSeconds > 0f)
                state.LandlordCalmBuffSeconds = Math.Max(0f, state.LandlordCalmBuffSeconds - dtSeconds);

            if (state.PauseCultivationSecondsRemaining > 0f)
                state.PauseCultivationSecondsRemaining = Math.Max(0f, state.PauseCultivationSecondsRemaining - dtSeconds);

            if (state.AlleyCooldownSeconds > 0f)
                state.AlleyCooldownSeconds = Math.Max(0f, state.AlleyCooldownSeconds - dtSeconds);

            if (state.PlazaCooldownSeconds > 0f)
                state.PlazaCooldownSeconds = Math.Max(0f, state.PlazaCooldownSeconds - dtSeconds);

            if (state.IsIntercomRinging || state.LandlordCalmBuffSeconds > 0f || state.PauseCultivationSecondsRemaining > 0f)
                return;

            if (netSmell01 >= LandlordSmellTrigger01)
            {
                state.SmellOverThresholdSeconds += dtSeconds;
                if (state.SmellOverThresholdSeconds >= SecondsOverSmellBeforeRing)
                {
                    state.IsIntercomRinging = true;
                    state.SmellOverThresholdSeconds = 0f;
                }
            }
            else
            {
                state.SmellOverThresholdSeconds = Math.Max(0f, state.SmellOverThresholdSeconds - dtSeconds * 0.7f);
            }
        }

        public static bool TryResolveLandlordIntercom(
            LandlordAndPlazaState state,
            LandlordChoiceKind choice,
            ref int moneyDollars,
            IList<ProductBatch> batches,
            out string resultMessageKey)
        {
            resultMessageKey = string.Empty;
            if (state == null || !state.IsIntercomRinging)
                return false;

            switch (choice)
            {
                case LandlordChoiceKind.PayTip:
                    if (moneyDollars < LandlordTipCostDollars)
                    {
                        resultMessageKey = "ui.err.no_money";
                        return false;
                    }
                    moneyDollars -= LandlordTipCostDollars;
                    state.LandlordCalmBuffSeconds = 90f;
                    state.IsIntercomRinging = false;
                    state.VisitsHandledCount++;
                    resultMessageKey = "landlord.res.tip";
                    return true;

                case LandlordChoiceKind.OfferSample:
                {
                    int packagedIdx = -1;
                    if (batches != null)
                    {
                        for (int i = 0; i < batches.Count; i++)
                        {
                            if (batches[i].Stage == BatchStage.Packaged)
                            {
                                packagedIdx = i;
                                break;
                            }
                        }
                    }

                    if (packagedIdx < 0)
                    {
                        resultMessageKey = "landlord.err.no_sample";
                        return false;
                    }

                    batches.RemoveAt(packagedIdx);
                    state.LandlordCalmBuffSeconds = 135f;
                    state.IsIntercomRinging = false;
                    state.VisitsHandledCount++;
                    resultMessageKey = "landlord.res.sample";
                    return true;
                }

                default: // PauseCultivation (sempre disponível, grátis!)
                    state.PauseCultivationSecondsRemaining = LandlordPauseDurationSeconds;
                    state.LandlordCalmBuffSeconds = 60f;
                    state.IsIntercomRinging = false;
                    state.VisitsHandledCount++;
                    resultMessageKey = "landlord.res.pause";
                    return true;
            }
        }

        public static float GetVenuePriceMultiplier(SaleVenueKind venue, DayPhase phase)
        {
            return venue switch
            {
                SaleVenueKind.RainyAlley => AlleyBonusMultiplier,
                SaleVenueKind.NightPlaza => (phase == DayPhase.RainyNight || phase == DayPhase.LateNight)
                    ? NightPlazaNightMultiplier
                    : NightPlazaDayMultiplier,
                _ => 1.0f,
            };
        }

        public static bool IsVenueAvailable(LandlordAndPlazaState state, SaleVenueKind venue)
        {
            if (state == null)
                return true;
            return venue switch
            {
                SaleVenueKind.RainyAlley => state.AlleyCooldownSeconds <= 0.1f,
                SaleVenueKind.NightPlaza => state.PlazaCooldownSeconds <= 0.1f,
                _ => true,
            };
        }

        /// <summary>
        /// Registra uma entrega externa no Beco ou Praça:
        /// alternar rotas limpa Suspeita; repetir 3x seguidas o mesmo ponto esfria aquele ponto por 45s (sem punição punitiva!).
        /// Comestíveis (Zero Aroma) adicionam metade da Suspeita.
        /// </summary>
        public static void RecordExternalDelivery(
            LandlordAndPlazaState state,
            SaleVenueKind venue,
            bool isSmellFreeEdible,
            ref float streetHeat01)
        {
            if (state == null || venue == SaleVenueKind.PhoneDelivery)
                return;

            if (state.LastExternalVenue == venue)
            {
                state.ConsecutiveSameVenueCount++;
                float heatAdd = isSmellFreeEdible ? 0.05f : 0.12f;
                streetHeat01 = Math.Clamp(streetHeat01 + heatAdd, 0f, 1f);
                if (state.ConsecutiveSameVenueCount >= 3)
                {
                    if (venue == SaleVenueKind.RainyAlley)
                        state.AlleyCooldownSeconds = 45f;
                    else if (venue == SaleVenueKind.NightPlaza)
                        state.PlazaCooldownSeconds = 45f;
                    state.ConsecutiveSameVenueCount = 0;
                }
            }
            else
            {
                // Alternar Beco <-> Praça alivia a suspeita na rua!
                state.LastExternalVenue = venue;
                state.ConsecutiveSameVenueCount = 1;
                streetHeat01 = Math.Clamp(streetHeat01 - 0.14f, 0f, 1f);
            }
        }
    }
}
