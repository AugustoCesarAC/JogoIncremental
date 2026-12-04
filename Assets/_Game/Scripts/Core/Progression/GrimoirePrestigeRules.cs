using System;
using System.Collections.Generic;

namespace JogoIncremental.Core
{
    public enum GrimoireBranch : byte
    {
        MasterHands = 0,
        SubterraneanFengShui = 1,
        ShadowAndNeighborhood = 2,
        HeirloomSeeds = 3,
    }

    /// <summary>
    /// Escada de qualidade artesanal do produto final:
    /// o cultivo cru no vaso básico tem teto B; estações adicionais (Cura -&gt; A, Infusor -&gt; S e S+)
    /// têm seus próprios mini-games pontuados e elevam o teto do produto final.
    /// </summary>
    public enum CraftGrade : byte
    {
        D = 0,
        C = 1,
        B = 2,
        A = 3,
        S = 4,
        SPlus = 5,
    }

    public readonly struct GrimoireTalentSpec
    {
        public readonly string TalentId;
        public readonly GrimoireBranch Branch;
        public readonly string NameKey;
        public readonly string DescKey;
        public readonly int SealCost;

        public GrimoireTalentSpec(string talentId, GrimoireBranch branch, string nameKey, string descKey, int sealCost)
        {
            TalentId = talentId;
            Branch = branch;
            NameKey = nameKey;
            DescKey = descKey;
            SealCost = sealCost;
        }
    }

    /// <summary>
    /// Regras puras da Escada de Qualidade (D..B -&gt; A -&gt; S -&gt; S+), do Prestígio ("Queimar o Chip &amp; Vender a Rede")
    /// e dos 4 Talentos Fundadores do Grimório do Alquimista.
    /// </summary>
    public static class GrimoirePrestigeRules
    {
        public const long BasePrestigeNetWorthThreshold = 2200L;
        public const float StreetDirectSaleMultiplier = 1.30f;

        public const string TalentGoldenZone = "master_hands.golden_zone";
        public const string TalentAlchemistTemplate = "master_hands.alchemist_template";
        public const string TalentHiddenWiring = "feng_shui.hidden_wiring";
        public const string TalentVipRolodex = "heirloom.vip_rolodex";

        static readonly GrimoireTalentSpec[] Talents =
        {
            new GrimoireTalentSpec(
                TalentGoldenZone,
                GrimoireBranch.MasterHands,
                "grimoire.talent.golden_zone.name",
                "grimoire.talent.golden_zone.desc",
                sealCost: 2),
            new GrimoireTalentSpec(
                TalentAlchemistTemplate,
                GrimoireBranch.MasterHands,
                "grimoire.talent.alchemist_template.name",
                "grimoire.talent.alchemist_template.desc",
                sealCost: 3),
            new GrimoireTalentSpec(
                TalentHiddenWiring,
                GrimoireBranch.SubterraneanFengShui,
                "grimoire.talent.hidden_wiring.name",
                "grimoire.talent.hidden_wiring.desc",
                sealCost: 2),
            new GrimoireTalentSpec(
                TalentVipRolodex,
                GrimoireBranch.HeirloomSeeds,
                "grimoire.talent.vip_rolodex.name",
                "grimoire.talent.vip_rolodex.desc",
                sealCost: 2),
        };

        public static IReadOnlyList<GrimoireTalentSpec> AllTalents => Talents;

        // Pontuações-limite (0..105) para cada degrau da escada
        public const float MinScoreGradeC = 40f;
        public const float MinScoreGradeB = 65f;
        public const float MaxRawPotScoreCapB = 79f;
        public const float MinScoreGradeA = 80f;
        public const float MaxCuredScoreCapA = 89f;
        public const float MinScoreGradeS = 90f;
        public const float MaxInfusedScoreCapS = 97f;
        public const float MinScoreGradeSPlus = 98f;
        public const float AbsoluteMaxScore = 105f;

        public static long GetPrestigeThresholdDollars(int currentPrestigeCount)
        {
            int p = Math.Clamp(currentPrestigeCount, 0, 20);
            return (long)Math.Round(BasePrestigeNetWorthThreshold * Math.Pow(1.75, p));
        }

        public static bool CanPrestige(long runLifetimeNetWorthDollars, int discoveredRecipesCount, int currentPrestigeCount = 0) =>
            runLifetimeNetWorthDollars >= GetPrestigeThresholdDollars(currentPrestigeCount)
            && discoveredRecipesCount >= 1;

        public static int CalculateEarnedSeals(
            long runLifetimeNetWorthDollars,
            int discoveredRecipesCount,
            int loyalVipClientsCount,
            int currentPrestigeCount = 0)
        {
            long threshold = GetPrestigeThresholdDollars(currentPrestigeCount);
            if (runLifetimeNetWorthDollars < threshold || discoveredRecipesCount < 1)
                return 0;

            double wealthFactor = Math.Sqrt((double)runLifetimeNetWorthDollars / threshold);
            int baseSeals = Math.Max(2, (int)Math.Floor(wealthFactor * 3.0));
            int diversityBonus = Math.Max(0, discoveredRecipesCount - 1) * 2;
            int vipBonus = Math.Max(0, loyalVipClientsCount);
            return baseSeals + diversityBonus + vipBonus;
        }

        public static bool TryGetTalentSpec(string talentId, out GrimoireTalentSpec spec)
        {
            if (!string.IsNullOrEmpty(talentId))
            {
                for (int i = 0; i < Talents.Length; i++)
                {
                    if (string.Equals(Talents[i].TalentId, talentId, StringComparison.Ordinal))
                    {
                        spec = Talents[i];
                        return true;
                    }
                }
            }
            spec = default;
            return false;
        }

        public static bool TryUnlockTalent(ICollection<string> unlockedIds, ref int availableSeals, string talentId)
        {
            if (unlockedIds == null || !TryGetTalentSpec(talentId, out GrimoireTalentSpec spec))
                return false;
            if (unlockedIds.Contains(spec.TalentId) || availableSeals < spec.SealCost)
                return false;

            availableSeals -= spec.SealCost;
            unlockedIds.Add(spec.TalentId);
            return true;
        }

        public static int StartingCashForRun(ICollection<string> unlockedTalents) =>
            unlockedTalents != null && unlockedTalents.Contains(TalentVipRolodex) ? 300 : 150;

        public static float ExtraBreakerWattsFromTalents(ICollection<string> unlockedTalents) =>
            unlockedTalents != null && unlockedTalents.Contains(TalentHiddenWiring) ? 320f : 0f;

        public static int LampManhattanRadiusFromTalents(ICollection<string> unlockedTalents) =>
            unlockedTalents != null && unlockedTalents.Contains(TalentHiddenWiring) ? 3 : 2;

        public static float VipPayoutBonusMultiplier(ICollection<string> unlockedTalents, int prestigeCount)
        {
            float vip = (unlockedTalents != null && unlockedTalents.Contains(TalentVipRolodex)) ? 1.25f : 1.0f;
            float tapeBonus = 1.0f + Math.Clamp(prestigeCount, 0, 10) * 0.08f; // +8% por Fita Cassete Lo-Fi na estante!
            return vip * tapeBonus;
        }

        public static float MaxScoreCeilingForGrade(CraftGrade ceilingGrade) => ceilingGrade switch
        {
            CraftGrade.D => MinScoreGradeC - 1f,
            CraftGrade.C => MinScoreGradeB - 1f,
            CraftGrade.B => MaxRawPotScoreCapB,
            CraftGrade.A => MaxCuredScoreCapA,
            CraftGrade.S => MaxInfusedScoreCapS,
            _ => AbsoluteMaxScore,
        };

        public static CraftGrade ScoreToGrade(float qualityScore, CraftGrade allowedCeiling = CraftGrade.SPlus)
        {
            float cappedScore = Math.Clamp(qualityScore, 0f, MaxScoreCeilingForGrade(allowedCeiling));
            CraftGrade rawGrade;
            if (cappedScore >= MinScoreGradeSPlus)
                rawGrade = CraftGrade.SPlus;
            else if (cappedScore >= MinScoreGradeS)
                rawGrade = CraftGrade.S;
            else if (cappedScore >= MinScoreGradeA)
                rawGrade = CraftGrade.A;
            else if (cappedScore >= MinScoreGradeB)
                rawGrade = CraftGrade.B;
            else if (cappedScore >= MinScoreGradeC)
                rawGrade = CraftGrade.C;
            else
                rawGrade = CraftGrade.D;

            return rawGrade > allowedCeiling ? allowedCeiling : rawGrade;
        }

        public static float EvaluateRawPotHarvestScore(
            float plantAccuracy01,
            float waterAccuracy01,
            float harvestTrimAccuracy01,
            bool hasGoldenZoneTalent = false)
        {
            float p = Math.Clamp(plantAccuracy01, 0f, 1f);
            float w = Math.Clamp(waterAccuracy01, 0f, 1f);
            float h = Math.Clamp(harvestTrimAccuracy01, 0f, 1f);

            float weighted01 = p * 0.35f + w * 0.35f + h * 0.30f;
            if (hasGoldenZoneTalent)
                weighted01 = Math.Clamp(weighted01 + 0.08f, 0f, 1f);

            float rawScore = 20f + weighted01 * (MaxRawPotScoreCapB - 20f);
            return Math.Clamp(rawScore, 0f, MaxRawPotScoreCapB);
        }

        public static float ApplyRefinementStationScore(
            float currentScore,
            CraftGrade stationCeiling,
            float stationMiniGameAccuracy01,
            float maxBonusPoints = 15f)
        {
            float acc = Math.Clamp(stationMiniGameAccuracy01, 0f, 1f);
            float cap = MaxScoreCeilingForGrade(stationCeiling);
            float delta = (acc - 0.15f) * maxBonusPoints;
            float updated = Math.Max(0f, currentScore + delta);
            return Math.Min(updated, cap);
        }

        public static float ApplyPackagingScore(
            float currentScore,
            CraftGrade currentCeiling,
            float packagingAccuracy01)
        {
            float acc = Math.Clamp(packagingAccuracy01, 0f, 1f);
            float delta = (acc - 0.50f) * 8f;
            return Math.Clamp(currentScore + delta, 0f, MaxScoreCeilingForGrade(currentCeiling));
        }

        public static float PriceMultiplierForGrade(CraftGrade grade) => grade switch
        {
            CraftGrade.D => 0.75f,
            CraftGrade.C => 1.00f,
            CraftGrade.B => 1.35f,
            CraftGrade.A => 1.85f,
            CraftGrade.S => 2.60f,
            CraftGrade.SPlus => 3.75f,
            _ => 1.00f,
        };

        public static string LocalizationKeyForGrade(CraftGrade grade) => grade switch
        {
            CraftGrade.D => "grade.d",
            CraftGrade.C => "grade.c",
            CraftGrade.B => "grade.b",
            CraftGrade.A => "grade.a",
            CraftGrade.S => "grade.s",
            CraftGrade.SPlus => "grade.s_plus",
            _ => "grade.c",
        };

        public static CraftGrade ResolveOperatorOutputGrade(
            CraftGrade bestManualGradeRecorded,
            CraftGrade installedStationsCeiling,
            bool hasAlchemistTemplateTalent,
            int operatorSkillLevel = 1)
        {
            CraftGrade result;
            if (hasAlchemistTemplateTalent)
            {
                result = bestManualGradeRecorded;
            }
            else
            {
                result = operatorSkillLevel switch
                {
                    >= 4 => CraftGrade.A,
                    3 => CraftGrade.B,
                    2 => CraftGrade.C,
                    _ => CraftGrade.C,
                };
            }

            return result > installedStationsCeiling ? installedStationsCeiling : result;
        }
    }
}
