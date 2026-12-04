using System;

namespace JogoIncremental.Core
{
    public enum GrimoireBranch : byte
    {
        MasterHands = 0,
        SubterraneanFengShui = 1,
        ShadowAndNeighborhood = 2,
        HeirloomSeeds = 3,
    }

    public enum CraftGrade : byte
    {
        Standard = 0,
        Silver = 1,
        Gold = 2,
        SignatureS = 3,
    }

    /// <summary>
    /// Regras puras do sistema de Prestígio ("Queimar o Chip &amp; Vender a Rede") e da Árvore de Talentos
    /// permanente ("O Grimório do Alquimista"), incluindo a ponte Gabarito Artesanal (Nota S manual -&gt; Operador).
    /// </summary>
    public static class GrimoirePrestigeRules
    {
        public const long MinLifetimeNetWorthForPrestige = 25000L;

        public static bool CanPrestige(long lifetimeNetWorthDollars, int discoveredRecipesCount) =>
            lifetimeNetWorthDollars >= MinLifetimeNetWorthForPrestige && discoveredRecipesCount >= 1;

        /// <summary>
        /// Calcula os Selos de Alquimia ganhos ao prestigiar, recompensando patrimônio + variedade de receitas + VIPs.
        /// </summary>
        public static int CalculateEarnedSeals(
            long lifetimeNetWorthDollars,
            int discoveredRecipesCount,
            int loyalVipClientsCount)
        {
            if (!CanPrestige(lifetimeNetWorthDollars, discoveredRecipesCount))
                return 0;

            double wealthFactor = Math.Sqrt((double)lifetimeNetWorthDollars / MinLifetimeNetWorthForPrestige);
            int baseSeals = Math.Max(1, (int)Math.Floor(wealthFactor * 3.0));
            int diversityBonus = Math.Max(0, discoveredRecipesCount - 1) * 2;
            int vipBonus = Math.Max(0, loyalVipClientsCount);
            return baseSeals + diversityBonus + vipBonus;
        }

        public static CraftGrade EvaluateManualMiniSceneGrade(float accuracy01, bool hasGoldenZoneTalent)
        {
            float clamped = Math.Clamp(accuracy01, 0f, 1f);
            float sThreshold = hasGoldenZoneTalent ? 0.90f : 0.95f;
            if (clamped >= sThreshold)
                return CraftGrade.SignatureS;
            if (clamped >= 0.80f)
                return CraftGrade.Gold;
            if (clamped >= 0.60f)
                return CraftGrade.Silver;
            return CraftGrade.Standard;
        }

        /// <summary>
        /// Ponte Manual -&gt; Automação ("Gabarito do Alquimista"): se o talento estiver ativo e o jogador já tirou
        /// Nota S manual na receita, o Operador herda a qualidade máxima da bancada.
        /// </summary>
        public static CraftGrade ResolveOperatorOutputGrade(
            CraftGrade bestManualGradeRecorded,
            bool hasAlchemistTemplateTalent,
            int operatorSkillLevel = 1)
        {
            if (hasAlchemistTemplateTalent && bestManualGradeRecorded == CraftGrade.SignatureS)
                return CraftGrade.SignatureS;

            if (operatorSkillLevel >= 3)
                return CraftGrade.Gold;
            if (operatorSkillLevel >= 2)
                return CraftGrade.Silver;
            return CraftGrade.Standard;
        }
    }
}
