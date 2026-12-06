using System.Collections.Generic;
using UnityEngine;

namespace JogoIncremental
{
    /// <summary>
    /// Fábrica central de materiais URP da direção artística "Alquimista Urbano Lo-Fi" (Carbon).
    /// Garante zero materiais Built-in rosa na build e reaproveita instâncias compartilhadas por cor/acabamento.
    /// </summary>
    public static class LoFiMaterialPalette
    {
        static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ClearCacheOnReload()
        {
            Cache.Clear();
        }

        public static Shader ResolveUrpLitShader()
        {
            Material refMat = Resources.Load<Material>("Shaders/Ref_UrpLit");
            if (refMat != null && refMat.shader != null)
                return refMat.shader;
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            if (s == null)
                s = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (s == null)
                s = Shader.Find("Sprites/Default");
            return s;
        }

        public static Shader ResolveCutawayShader()
        {
            Material refMat = Resources.Load<Material>("Shaders/Ref_CutawayLit");
            if (refMat != null && refMat.shader != null)
                return refMat.shader;
            Shader s = Shader.Find("JogoIncremental/URP/IsometricCutawayLit");
            return s != null ? s : ResolveUrpLitShader();
        }

        public static Material GetLit(string key, Color albedo, float smoothness = 0.28f, float metallic = 0.05f, Color? emission = null)
        {
            if (Cache.TryGetValue(key, out Material existing) && existing != null)
                return existing;

            var mat = new Material(ResolveUrpLitShader())
            {
                name = "LoFi_" + key,
            };
            ApplyLitProperties(mat, albedo, smoothness, metallic, emission);
            Cache[key] = mat;
            return mat;
        }

        public static Material CreateUniqueLit(string name, Color albedo, float smoothness = 0.28f, float metallic = 0.05f, Color? emission = null)
        {
            var mat = new Material(ResolveUrpLitShader())
            {
                name = "LoFiDyn_" + name,
            };
            ApplyLitProperties(mat, albedo, smoothness, metallic, emission);
            return mat;
        }

        public static Material GetTransparentLit(string key, Color albedoWithAlpha, float smoothness = 0.88f, float metallic = 0.02f)
        {
            string fullKey = "Trans_" + key;
            if (Cache.TryGetValue(fullKey, out Material existing) && existing != null)
                return existing;

            Material refMat = Resources.Load<Material>("Shaders/Ref_UrpLitTransparent");
            Material mat = refMat != null
                ? new Material(refMat) { name = "LoFi_" + fullKey }
                : new Material(ResolveUrpLitShader()) { name = "LoFi_" + fullKey };

            ApplyLitProperties(mat, albedoWithAlpha, smoothness, metallic, null);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

            Cache[fullKey] = mat;
            return mat;
        }

        public static Material CreateCutawayWallMaterial(string name, Color wallColor)
        {
            var mat = new Material(ResolveCutawayShader())
            {
                name = "LoFiWall_" + name,
            };
            if (mat.HasProperty("_BaseColor"))
                mat.SetColor("_BaseColor", wallColor);
            if (mat.HasProperty("_Smoothness"))
                mat.SetFloat("_Smoothness", 0.22f);
            if (mat.HasProperty("_CutawayHeight"))
                mat.SetFloat("_CutawayHeight", 3.2f);
            if (mat.HasProperty("_CutCapColor"))
                mat.SetColor("_CutCapColor", new Color(0.13f, 0.13f, 0.16f, 1f));
            if (mat.HasProperty("_CutRimColor"))
                mat.SetColor("_CutRimColor", new Color(0.48f, 0.38f, 0.28f, 1f));
            return mat;
        }

        public static GameObject CreateStyledPrimitive(
            PrimitiveType type,
            string name,
            Transform parent,
            Vector3 localPos,
            Vector3 localScale,
            Material material,
            bool keepCollider = false)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (parent != null)
                go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;

            if (!keepCollider && go.TryGetComponent(out Collider col))
            {
                if (Application.isPlaying)
                    Object.Destroy(col);
                else
                    Object.DestroyImmediate(col);
            }

            if (material != null && go.TryGetComponent(out Renderer rend))
                rend.sharedMaterial = material;

            return go;
        }

        static void ApplyLitProperties(Material mat, Color albedo, float smoothness, float metallic, Color? emission)
        {
            if (mat.HasProperty("_BaseColor"))
                mat.SetColor("_BaseColor", albedo);
            if (mat.HasProperty("_Color"))
                mat.SetColor("_Color", albedo);
            if (mat.HasProperty("_Smoothness"))
                mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic"))
                mat.SetFloat("_Metallic", metallic);

            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor"))
                    mat.SetColor("_EmissionColor", emission.Value);
            }
        }
    }
}
