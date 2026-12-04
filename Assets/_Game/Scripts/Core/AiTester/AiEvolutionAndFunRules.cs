using System;
using System.Collections.Generic;

namespace JogoIncremental.Core
{
    public readonly struct AiFunAndEvolutionReport
    {
        public readonly float OverallFunAndHealthScore0To100;
        public readonly float FirstHarvestToyScore0To100;
        public readonly float QualityLadderScore0To100;
        public readonly float MechanicCoverage01;
        public readonly bool HasEvolutionRegression;
        public readonly IReadOnlyList<string> RegressedMechanics;

        public AiFunAndEvolutionReport(
            float overallFunAndHealthScore0To100,
            float firstHarvestToyScore0To100,
            float qualityLadderScore0To100,
            float mechanicCoverage01,
            bool hasEvolutionRegression,
            IReadOnlyList<string> regressedMechanics)
        {
            OverallFunAndHealthScore0To100 = overallFunAndHealthScore0To100;
            FirstHarvestToyScore0To100 = firstHarvestToyScore0To100;
            QualityLadderScore0To100 = qualityLadderScore0To100;
            MechanicCoverage01 = mechanicCoverage01;
            HasEvolutionRegression = hasEvolutionRegression;
            RegressedMechanics = regressedMechanics ?? Array.Empty<string>();
        }
    }

    /// <summary>
    /// Auditor evolutivo de Ritmo ("Regra dos 30 Segundos"), Escada de Qualidade e Anti-Regressão entre rodadas da IA Playtester.
    /// </summary>
    public static class AiEvolutionAndFunRules
    {
        public const float IdealFirstHarvestGameSeconds = 28f;
        public const float SlowFirstHarvestGameSeconds = 65f;

        /// <summary>
        /// Avalia se o "Brinquedo de 30 Segundos" continua ágil (1ª colheita perto de ~15-28s de jogo)
        /// ou se alguma mudança adicionou lentidão/atrito inicial.
        /// </summary>
        public static float EvaluateThirtySecondToyScore(float firstHarvestGameSeconds)
        {
            if (firstHarvestGameSeconds <= 0f || float.IsNaN(firstHarvestGameSeconds))
                return 0f;
            if (firstHarvestGameSeconds <= IdealFirstHarvestGameSeconds)
                return 100f;
            if (firstHarvestGameSeconds >= SlowFirstHarvestGameSeconds)
                return 25f;

            float t = (firstHarvestGameSeconds - IdealFirstHarvestGameSeconds)
                      / (SlowFirstHarvestGameSeconds - IdealFirstHarvestGameSeconds);
            return Math.Clamp(100f - t * 75f, 25f, 100f);
        }

        /// <summary>
        /// Detecta regressão evolutiva: se uma mecânica já exercitada em rodadas anteriores do projeto sumir na rodada atual,
        /// retorna a lista exata para bloquear commits quebrados.
        /// </summary>
        public static bool DetectEvolutionRegression(
            IEnumerable<string> previouslyValidatedMechanics,
            ISet<string> currentRoundMechanics,
            out List<string> regressedMechanics)
        {
            regressedMechanics = new List<string>();
            if (previouslyValidatedMechanics == null)
                return false;

            foreach (string prev in previouslyValidatedMechanics)
            {
                if (string.IsNullOrWhiteSpace(prev))
                    continue;
                if (currentRoundMechanics == null || !currentRoundMechanics.Contains(prev))
                    regressedMechanics.Add(prev);
            }

            regressedMechanics.Sort(StringComparer.Ordinal);
            return regressedMechanics.Count > 0;
        }

        public static AiFunAndEvolutionReport EvaluateBatteryHealth(
            float fastestFirstHarvestGameSeconds,
            bool rawPotNeverExceededB,
            bool artisanReachedSPlus,
            bool prestigeExecutedSuccessfully,
            ISet<string> combinedMechanicsHit,
            IReadOnlyList<string> requiredMechanicsCatalog,
            IEnumerable<string> previousRoundMechanics = null)
        {
            float toyScore = EvaluateThirtySecondToyScore(fastestFirstHarvestGameSeconds);

            float ladderScore = 0f;
            if (rawPotNeverExceededB) ladderScore += 40f;
            if (artisanReachedSPlus) ladderScore += 35f;
            if (prestigeExecutedSuccessfully) ladderScore += 25f;

            float coverage01 = 0f;
            if (requiredMechanicsCatalog != null && requiredMechanicsCatalog.Count > 0 && combinedMechanicsHit != null)
            {
                int hit = 0;
                for (int i = 0; i < requiredMechanicsCatalog.Count; i++)
                {
                    if (combinedMechanicsHit.Contains(requiredMechanicsCatalog[i]))
                        hit++;
                }
                coverage01 = (float)hit / requiredMechanicsCatalog.Count;
            }

            bool hasRegression = DetectEvolutionRegression(previousRoundMechanics, combinedMechanicsHit, out List<string> regressed);
            float regressionPenalty = hasRegression ? 35f : 0f;

            float overall = Math.Clamp(
                toyScore * 0.30f + ladderScore * 0.35f + (coverage01 * 100f) * 0.35f - regressionPenalty,
                0f,
                100f);

            return new AiFunAndEvolutionReport(
                overall,
                toyScore,
                ladderScore,
                coverage01,
                hasRegression,
                regressed);
        }
    }
}
