using System;
using System.Collections.Generic;

namespace JogoIncremental.Core
{
    public enum CannabisStrainId : byte
    {
        BrisaVerde = 0,
        NevoaRoxa = 1,
        AmbarLoFi = 2,
    }

    public enum ProductKind : byte
    {
        FlowerPack = 0,
        ArtisanBrownie = 1,
    }

    public readonly struct StrainSpec
    {
        public readonly CannabisStrainId Id;
        public readonly string Key;
        public readonly string NameKey;
        public readonly int SeedCostDollars;
        public readonly float GrowthSpeedMultiplier;
        public readonly float PriceMultiplier;
        public readonly float SmellMultiplier;

        public StrainSpec(
            CannabisStrainId id,
            string key,
            int seedCostDollars,
            float growthSpeedMultiplier,
            float priceMultiplier,
            float smellMultiplier)
        {
            Id = id;
            Key = key;
            NameKey = "strain." + key + ".name";
            SeedCostDollars = seedCostDollars;
            GrowthSpeedMultiplier = growthSpeedMultiplier;
            PriceMultiplier = priceMultiplier;
            SmellMultiplier = smellMultiplier;
        }
    }

    /// <summary>
    /// Regras das 3 Cepas de Semente (Brisa Verde, Névoa Roxa, Âmbar Lo-Fi), Reforma do Porão (8x6 -> 10x8)
    /// e Cadeia Integrada de Comestíveis Artesanais (2 brotos + base de cozinha -> Brownie/Gummies Zero Aroma ~2.65x).
    /// </summary>
    public static class EdiblesAndStrainsRules
    {
        public const int BasementExpansionCostDollars = 850;
        public const int BaseRoomWidth = 8;
        public const int BaseRoomDepth = 6;
        public const int ExpandedRoomWidth = 10;
        public const int ExpandedRoomDepth = 8;
        public const int BaseMaxOperators = 1;
        public const int ExpandedMaxOperators = 2;

        public const int BudsRequiredPerEdible = 2;
        public const float EdiblePriceMultiplier = 2.65f;
        public const float PreferredStrainTipMultiplier = 1.35f;

        private static readonly StrainSpec[] Strains =
        {
            new StrainSpec(CannabisStrainId.BrisaVerde, "brisa_verde", seedCostDollars: 8, growthSpeedMultiplier: 1.12f, priceMultiplier: 1.00f, smellMultiplier: 0.85f),
            new StrainSpec(CannabisStrainId.NevoaRoxa, "nevoa_roxa", seedCostDollars: 18, growthSpeedMultiplier: 0.94f, priceMultiplier: 1.38f, smellMultiplier: 1.05f),
            new StrainSpec(CannabisStrainId.AmbarLoFi, "ambar_lofi", seedCostDollars: 32, growthSpeedMultiplier: 0.82f, priceMultiplier: 1.85f, smellMultiplier: 1.35f),
        };

        public static IReadOnlyList<StrainSpec> AllStrains => Strains;

        public static StrainSpec GetStrain(CannabisStrainId id)
        {
            int idx = (int)id;
            return idx >= 0 && idx < Strains.Length ? Strains[idx] : Strains[0];
        }

        public static int GetMaxOperatorsForBasement(bool isExpanded10x8) =>
            isExpanded10x8 ? ExpandedMaxOperators : BaseMaxOperators;

        public static void GetRoomDimensions(bool isExpanded10x8, out int width, out int depth)
        {
            width = isExpanded10x8 ? ExpandedRoomWidth : BaseRoomWidth;
            depth = isExpanded10x8 ? ExpandedRoomDepth : BaseRoomDepth;
        }

        public static bool TryPurchaseBasementExpansion(ref int moneyDollars, ref bool isExpanded10x8)
        {
            if (isExpanded10x8 || moneyDollars < BasementExpansionCostDollars)
                return false;

            moneyDollars -= BasementExpansionCostDollars;
            isExpanded10x8 = true;
            return true;
        }

        /// <summary>
        /// Converte 2 brotos (Raw/Cured/Infused) + 1 Base de Cozinha em 1 lote de Comestível Artesanal (Brownie Lo-Fi)
        /// já pronto para venda, com Zero Aroma na entrega e valor ~2.65x!
        /// </summary>
        public static ProductBatch CraftArtisanBrownie(
            ProductBatch budA,
            ProductBatch budB,
            int newBatchId,
            float kitchenMiniGameAccuracy01)
        {
            float acc = Math.Clamp(kitchenMiniGameAccuracy01, 0f, 1f);
            float avgBase = (budA.QualityScore + budB.QualityScore) * 0.5f;
            CraftGrade ceiling = budA.AllowedCeiling >= CraftGrade.S || budB.AllowedCeiling >= CraftGrade.S
                ? CraftGrade.SPlus
                : CraftGrade.S;

            float finalScore = Math.Clamp(avgBase + 14f + acc * 18f, 0f, 100f);
            CannabisStrainId dominantStrain = (int)budA.Strain >= (int)budB.Strain ? budA.Strain : budB.Strain;

            return new ProductBatch
            {
                BatchId = newBatchId,
                QualityScore = finalScore,
                AllowedCeiling = ceiling,
                Grade = GrimoirePrestigeRules.ScoreToGrade(finalScore, ceiling),
                Stage = BatchStage.Packaged,
                Strain = dominantStrain,
                Kind = ProductKind.ArtisanBrownie,
            };
        }

        /// <summary>
        /// Calcula o preço de venda unitário de um pacote considerando nota, cepa, comestível e preferência do cliente.
        /// </summary>
        public static int ComputePackPayoutDollars(
            int basePricePerPack,
            ProductBatch pack,
            CraftGrade orderMinGrade,
            CannabisStrainId preferredStrain,
            bool orderWantsEdible)
        {
            StrainSpec strainSpec = GetStrain(pack.Strain);
            double price = basePricePerPack
                           * (double)GrimoirePrestigeRules.PriceMultiplierForGrade(pack.Grade)
                           * (double)strainSpec.PriceMultiplier;

            if (pack.Kind == ProductKind.ArtisanBrownie)
                price *= orderWantsEdible ? EdiblePriceMultiplier : (EdiblePriceMultiplier * 0.85);

            if (pack.Grade > orderMinGrade)
                price *= BasementSliceRules.LoyaltyTipMultiplier;

            if (pack.Strain == preferredStrain)
                price *= PreferredStrainTipMultiplier;

            return Math.Max(1, (int)Math.Round(price));
        }
    }
}
