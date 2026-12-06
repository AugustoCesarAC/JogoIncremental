using System;

namespace JogoIncremental.Core
{
    /// <summary>
    /// Regras puras (zero UnityEngine) de negociação e contra-proposta estilo Schedule I nos pedidos do celular.
    /// </summary>
    public static class PhoneDealRules
    {
        public const int MaxPriceBoostPct = 50;
        public const int MaxExtraPacks = 3;

        public static float ComputeCounterOfferAcceptChance01(
            ClientPhoneOrder order,
            int priceBoostPct,
            int extraPacks)
        {
            int clampedBoost = Math.Clamp(priceBoostPct, 0, MaxPriceBoostPct);
            int clampedExtra = Math.Clamp(extraPacks, 0, MaxExtraPacks);

            // +10% sem pacotes extras -> 0.85; +20% sem pacotes extras -> 0.60.
            float chance = 1.10f - clampedBoost * 0.025f - clampedExtra * 0.12f;
            if (order != null && order.IsVipSubscription)
                chance += 0.05f;

            return Math.Clamp(chance, 0.10f, 0.95f);
        }

        public static bool TryEvaluateCounterOffer(
            ClientPhoneOrder order,
            int priceBoostPct,
            int extraPacks,
            ref uint rngState,
            out bool accepted)
        {
            accepted = false;
            if (order == null || order.CounterOfferAttempted)
                return false;

            int clampedBoost = Math.Clamp(priceBoostPct, 0, MaxPriceBoostPct);
            int clampedExtra = Math.Clamp(extraPacks, 0, MaxExtraPacks);
            if (clampedBoost <= 0 && clampedExtra <= 0)
                return false;

            order.CounterOfferAttempted = true;

            float acceptChance = ComputeCounterOfferAcceptChance01(order, clampedBoost, clampedExtra);
            float roll = NextFloat01(ref rngState);
            accepted = roll <= acceptChance;
            order.CounterOfferAccepted = accepted;

            if (accepted)
            {
                order.CounterOfferBonusPct = clampedBoost;
                if (clampedBoost > 0)
                {
                    int boosted = (int)Math.Round(order.BasePricePerPack * (1f + clampedBoost / 100f));
                    order.BasePricePerPack = Math.Max(order.BasePricePerPack + 1, boosted);
                }

                if (clampedExtra > 0)
                {
                    order.RequiredCount = Math.Clamp(order.RequiredCount + clampedExtra, 1, 6);
                }
            }
            else
            {
                order.CounterOfferBonusPct = 0;
            }

            return true;
        }

        static uint NextXorShift32(ref uint rngState)
        {
            uint x = rngState == 0u ? 0x9E3779B9u : rngState;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            rngState = x;
            return x;
        }

        static float NextFloat01(ref uint rngState) =>
            (NextXorShift32(ref rngState) & 0x00FFFFFFu) / 16777215f;
    }
}
