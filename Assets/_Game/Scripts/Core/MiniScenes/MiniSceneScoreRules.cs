using System;

namespace JogoIncremental.Core
{
    /// <summary>
    /// Matemática pura de pontuação das mini-cenas táteis do Marco 1 (despejar substrato no vaso, regar na faixa ideal,
    /// podar folhas), incluindo suporte à Zona Dourada central do Grimório.
    /// </summary>
    public static class MiniSceneScoreRules
    {
        public const float BaseTargetMin01 = 0.75f;
        public const float BaseTargetMax01 = 0.90f;

        public static float EvaluateBandAccuracy01(
            float fillRatio01,
            float targetMin01 = BaseTargetMin01,
            float targetMax01 = BaseTargetMax01,
            float talentBandExpansion01 = 0f)
        {
            float clampedFill = Math.Clamp(fillRatio01, 0f, 1.25f);
            float expand = Math.Clamp(talentBandExpansion01, 0f, 0.15f);
            float min = Math.Max(0.05f, targetMin01 - expand * 0.5f);
            float max = Math.Min(0.99f, targetMax01 + expand * 0.5f);

            if (clampedFill >= min && clampedFill <= max)
            {
                float center = (min + max) * 0.5f;
                float halfWidth = Math.Max(0.001f, (max - min) * 0.5f);
                float distFromCenter01 = Math.Abs(clampedFill - center) / halfWidth;
                return Math.Clamp(1.0f - distFromCenter01 * 0.08f, 0.92f, 1.0f);
            }

            float distOutside = clampedFill < min ? (min - clampedFill) : (clampedFill - max);
            return Math.Clamp(0.90f - distOutside * 2.2f, 0f, 0.90f);
        }
    }
}
