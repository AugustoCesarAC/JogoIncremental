using System.Collections.Generic;
using JogoIncremental.Core;
using UnityEngine;

namespace JogoIncremental
{
    /// <summary>
    /// Construtor 3D estilizado de Brotos/Colas de Cannabis Lo-Fi (Domínio Carbon):
    /// gera flores orgânicas compostas por malha de cálice facetada (sem aspecto de "bolinha lisa"),
    /// cluster de lóbulos em dois tons de verde resinoso, folhinhas de açúcar pontudas na base,
    /// pistilos alaranjados característicos, tricomas cristalinos sutis e talo lenhoso.
    /// Usado de forma consistente na Bancada de Embalagem, Infusor de Terpenos, Colheita 360°,
    /// Varal de Cura e Planta Madura do Vaso!
    /// </summary>
    public static class CannabisBudVisualBuilder
    {
        static readonly Dictionary<int, Mesh> BudCoreMeshCache = new Dictionary<int, Mesh>();
        static Mesh s_sugarLeafMesh;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache()
        {
            BudCoreMeshCache.Clear();
            s_sugarLeafMesh = null;
        }

        /// <summary>
        /// Constrói um broto 3D detalhado sob <paramref name="parent"/>.
        /// Retorna a raiz do broto; opcionalmente preenche <paramref name="tintableCalyxRenderers"/>
        /// para efeitos dinâmicos (ex.: banho dourado no Infusor de Terpenos).
        /// </summary>
        public static Transform CreateDetailedBud(
            string name,
            Transform parent,
            Vector3 localPos,
            float uniformScale,
            int variantSeed = 0,
            bool addCollider = false,
            float colliderRadius = 0.72f,
            bool useUniqueCalyxMaterial = false,
            List<Renderer> tintableCalyxRenderers = null,
            Material overrideAllMaterial = null,
            CannabisStrainId strain = CannabisStrainId.BrisaVerde)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = localPos;
            root.localScale = Vector3.one * uniformScale;

            Material Pick(Material realMat) => overrideAllMaterial != null ? overrideAllMaterial : realMat;

            GetStrainBudColors(strain, out Color primaryCol, out Color hiCol, out Color pistilCol);

            string strainKey = strain.ToString();
            Material calyxPrimary = overrideAllMaterial != null
                ? overrideAllMaterial
                : (useUniqueCalyxMaterial
                    ? LoFiMaterialPalette.CreateUniqueLit("BudCalyxDyn_" + name, primaryCol, 0.30f)
                    : LoFiMaterialPalette.GetLit("BudCalyxPrimary_" + strainKey + "_" + (variantSeed & 3),
                        Color.Lerp(primaryCol, hiCol, (variantSeed & 3) * 0.18f),
                        0.30f, 0.04f, primaryCol * 0.16f));

            Material calyxHighlight = overrideAllMaterial != null
                ? overrideAllMaterial
                : (useUniqueCalyxMaterial
                    ? LoFiMaterialPalette.CreateUniqueLit("BudCalyxHiDyn_" + name, hiCol, 0.38f)
                    : LoFiMaterialPalette.GetLit("BudCalyxHighlight_" + strainKey, hiCol, 0.38f, 0.04f, hiCol * 0.20f));

            Material sugarLeafMat = Pick(LoFiMaterialPalette.GetLit("BudSugarLeaf", new Color(0.18f, 0.43f, 0.19f), 0.26f));
            Material pistilMat = Pick(LoFiMaterialPalette.GetLit("BudPistil_" + strainKey, pistilCol, 0.22f, 0.02f, pistilCol * 0.26f));
            Material stemMat = Pick(LoFiMaterialPalette.GetLit("BudWoodyStem", new Color(0.34f, 0.40f, 0.20f), 0.20f));
            Material trichomeMat = Pick(LoFiMaterialPalette.GetLit("BudTrichomeFrost", new Color(0.84f, 0.94f, 0.78f), 0.78f, 0.05f, new Color(0.18f, 0.24f, 0.14f)));

            Mesh budMesh = GetOrCreateNuggetMesh(variantSeed & 3);
            Mesh leafMesh = GetOrCreateSugarLeafMesh();

            // 1. Núcleo principal cônico-ovóide facetado (base cheia, ponta afunilada de cola real!)
            Renderer coreRend = CreateMeshPart("BudCore", root, budMesh, calyxPrimary,
                new Vector3(0f, 0.04f, 0f), new Vector3(0.56f, 0.78f, 0.54f), Vector3.zero);
            tintableCalyxRenderers?.Add(coreRend);

            // 2. Cluster orgânico de 6 cálices/lóbulos laterais + topo em espiral áurea (quebra silhueta geométrica!)
            float baseYaw = variantSeed * 47f;
            for (int i = 0; i < 6; i++)
            {
                float t = i / 5f; // 0 na base -> 1 no topo
                float ang = (baseYaw + i * 137.5f) * Mathf.Deg2Rad;
                float ringRadius = Mathf.Lerp(0.30f, 0.12f, t);
                float y = Mathf.Lerp(-0.24f, 0.44f, t);
                float lobeScale = Mathf.Lerp(0.37f, 0.24f, t);
                Vector3 pos = new Vector3(Mathf.Cos(ang) * ringRadius, y, Mathf.Sin(ang) * ringRadius);
                Vector3 rot = new Vector3(18f - t * 12f, -(baseYaw + i * 137.5f), (i % 2 == 0 ? 14f : -14f));
                Material mat = (i % 2 == 0) ? calyxHighlight : calyxPrimary;

                Renderer lobeRend = CreateMeshPart("CalyxLobe_" + i, root, budMesh, mat,
                    pos, new Vector3(lobeScale, lobeScale * 1.22f, lobeScale * 0.95f), rot);
                tintableCalyxRenderers?.Add(lobeRend);
            }

            // Coroa/ponta apical do broto
            Renderer tipRend = CreateMeshPart("BudApexTip", root, budMesh, calyxHighlight,
                new Vector3(0f, 0.58f, 0f), new Vector3(0.24f, 0.34f, 0.24f), new Vector3(4f, baseYaw, -5f));
            tintableCalyxRenderers?.Add(tipRend);

            // 3. Folhinhas de açúcar (sugar leaves) pontudas saindo da base e do meio
            for (int i = 0; i < 5; i++)
            {
                float yaw = baseYaw + i * 72f + 18f;
                float rad = yaw * Mathf.Deg2Rad;
                float y = (i < 3) ? -0.30f : -0.02f;
                float dist = (i < 3) ? 0.30f : 0.28f;
                float pitch = (i < 3) ? 44f : 32f;
                float s = (i < 3) ? 0.46f : 0.34f;
                CreateMeshPart("SugarLeaf_" + i, root, leafMesh, sugarLeafMat,
                    new Vector3(Mathf.Sin(rad) * dist, y, Mathf.Cos(rad) * dist),
                    new Vector3(s, s, s * 1.15f),
                    new Vector3(pitch, yaw, 0f));
            }

            // 4. Pistilos alaranjados característicos (7 filamentos finos curvados saindo dos cálices)
            for (int i = 0; i < 7; i++)
            {
                float t = i / 6f;
                float yaw = baseYaw + i * 112f + 25f;
                float rad = yaw * Mathf.Deg2Rad;
                float r = Mathf.Lerp(0.38f, 0.16f, t);
                float y = Mathf.Lerp(-0.18f, 0.50f, t);
                GameObject hair = LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Capsule, "OrangePistil_" + i, root,
                    new Vector3(Mathf.Cos(rad) * r, y, Mathf.Sin(rad) * r),
                    new Vector3(0.036f, 0.145f, 0.036f),
                    pistilMat);
                hair.transform.localRotation = Quaternion.Euler(42f + (i % 3) * 14f, -yaw + 90f, (i % 2 == 0 ? 22f : -22f));
            }

            // 5. Micro-tricomas brilhantes (cristais de resina) nos pontos altos
            for (int i = 0; i < 4; i++)
            {
                float yaw = (baseYaw + i * 95f + 12f) * Mathf.Deg2Rad;
                float r = 0.22f + (i % 2) * 0.12f;
                float y = 0.08f + i * 0.13f;
                LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Sphere, "TrichomeFrost_" + i, root,
                    new Vector3(Mathf.Cos(yaw) * r, y, Mathf.Sin(yaw) * r),
                    Vector3.one * 0.055f,
                    trichomeMat);
            }

            // 6. Pequeno cabinho lenhoso na base
            GameObject stem = LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cylinder, "BudBaseStem", root,
                new Vector3(0f, -0.52f, 0f),
                new Vector3(0.11f, 0.18f, 0.11f),
                stemMat);
            stem.transform.localRotation = Quaternion.Euler(8f, baseYaw, -6f);

            if (addCollider)
            {
                var col = root.gameObject.AddComponent<SphereCollider>();
                col.radius = colliderRadius;
                col.center = new Vector3(0f, 0.06f, 0f);
            }

            return root;
        }

        /// <summary>
        /// Constrói uma folha de cannabis estilizada de 5 pontas serrilhadas (para a planta no vaso no cômodo e colheita).
        /// </summary>
        public static Transform CreateCannabisFanLeaf(
            string name,
            Transform parent,
            Vector3 localPos,
            Vector3 localEuler,
            float scale,
            Material leafMat)
        {
            var leafRoot = new GameObject(name).transform;
            leafRoot.SetParent(parent, false);
            leafRoot.localPosition = localPos;
            leafRoot.localRotation = Quaternion.Euler(localEuler);
            leafRoot.localScale = Vector3.one * scale;

            Mesh bladeMesh = GetOrCreateSugarLeafMesh();
            float[] bladeAngles = { -62f, -31f, 0f, 31f, 62f };
            float[] bladeLengths = { 0.56f, 0.82f, 1.00f, 0.82f, 0.56f };
            float[] bladeWidths = { 0.20f, 0.24f, 0.26f, 0.24f, 0.20f };

            for (int i = 0; i < bladeAngles.Length; i++)
            {
                CreateMeshPart("Blade_" + i, leafRoot, bladeMesh, leafMat,
                    Vector3.zero,
                    new Vector3(bladeWidths[i], 0.20f, bladeLengths[i]),
                    new Vector3(8f, bladeAngles[i], 0f));
            }

            return leafRoot;
        }

        static void GetStrainBudColors(CannabisStrainId strain, out Color primary, out Color highlight, out Color pistil)
        {
            switch (strain)
            {
                case CannabisStrainId.NevoaRoxa:
                    primary = new Color(0.40f, 0.28f, 0.56f);
                    highlight = new Color(0.56f, 0.38f, 0.74f);
                    pistil = new Color(0.95f, 0.52f, 0.20f);
                    break;
                case CannabisStrainId.AmbarLoFi:
                    primary = new Color(0.48f, 0.62f, 0.22f);
                    highlight = new Color(0.76f, 0.72f, 0.26f);
                    pistil = new Color(0.98f, 0.66f, 0.14f);
                    break;
                default: // BrisaVerde
                    primary = new Color(0.30f, 0.62f, 0.25f);
                    highlight = new Color(0.46f, 0.78f, 0.35f);
                    pistil = new Color(0.88f, 0.43f, 0.13f);
                    break;
            }
        }

        static Renderer CreateMeshPart(
            string name,
            Transform parent,
            Mesh mesh,
            Material mat,
            Vector3 localPos,
            Vector3 localScale,
            Vector3 localEuler)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = localScale;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return mr;
        }

        /// <summary>
        /// Malha procedural facetada de flor/cálice (formato de pinha orgânica irregular — nunca esfera lisa!).
        /// </summary>
        static Mesh GetOrCreateNuggetMesh(int variant)
        {
            if (BudCoreMeshCache.TryGetValue(variant, out Mesh cached) && cached != null)
                return cached;

            const int rings = 6;
            const int segs = 9;
            float seedOffset = variant * 1.73f;

            var verts = new List<Vector3>();
            var tris = new List<int>();

            // Polos base e ápice
            verts.Add(new Vector3(0f, -0.62f, 0f));
            for (int r = 1; r < rings; r++)
            {
                float v = (float)r / rings; // 0..1
                float y = Mathf.Lerp(-0.56f, 0.68f, v);
                // Perfil de pinha/gota orgânica: bojudo no terço inferior (v ~ 0.34), afunilando para a ponta
                float profile = Mathf.Sin(Mathf.Pow(v, 0.78f) * Mathf.PI);
                for (int s = 0; s < segs; s++)
                {
                    float a = (float)s / segs * Mathf.PI * 2f;
                    // Perturbação determinística em lóbulos (aspecto denso e irregular de flor curada)
                    float bump = 1.0f
                                 + 0.22f * Mathf.Sin(a * 3f + v * 7.5f + seedOffset)
                                 + 0.14f * Mathf.Cos(a * 5f - v * 9.2f + seedOffset * 1.9f);
                    float rad = profile * 0.56f * bump;
                    verts.Add(new Vector3(Mathf.Cos(a) * rad, y, Mathf.Sin(a) * rad));
                }
            }
            int topIdx = verts.Count;
            verts.Add(new Vector3(0f, 0.76f, 0f));

            // Base cap
            for (int s = 0; s < segs; s++)
            {
                int next = (s + 1) % segs;
                tris.Add(0);
                tris.Add(1 + s);
                tris.Add(1 + next);
            }

            // Middle rings
            for (int r = 0; r < rings - 2; r++)
            {
                int rowA = 1 + r * segs;
                int rowB = 1 + (r + 1) * segs;
                for (int s = 0; s < segs; s++)
                {
                    int next = (s + 1) % segs;
                    int a0 = rowA + s;
                    int a1 = rowA + next;
                    int b0 = rowB + s;
                    int b1 = rowB + next;
                    tris.Add(a0); tris.Add(b0); tris.Add(a1);
                    tris.Add(a1); tris.Add(b0); tris.Add(b1);
                }
            }

            // Top cap
            int lastRow = 1 + (rings - 2) * segs;
            for (int s = 0; s < segs; s++)
            {
                int next = (s + 1) % segs;
                tris.Add(lastRow + s);
                tris.Add(topIdx);
                tris.Add(lastRow + next);
            }

            // Duplica vértices por triângulo para flat-shading estilizado Lo-Fi (destaca cada cálice sob a luz!)
            var flatVerts = new Vector3[tris.Count];
            var flatTris = new int[tris.Count];
            for (int i = 0; i < tris.Count; i++)
            {
                flatVerts[i] = verts[tris[i]];
                flatTris[i] = i;
            }

            var mesh = new Mesh { name = "ProceduralCannabisBud_" + variant };
            mesh.SetVertices(flatVerts);
            mesh.SetTriangles(flatTris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            BudCoreMeshCache[variant] = mesh;
            return mesh;
        }

        /// <summary>
        /// Lâmina fina e pontuda de folha (dupla face para aparecer de qualquer ângulo da câmera!).
        /// </summary>
        static Mesh GetOrCreateSugarLeafMesh()
        {
            if (s_sugarLeafMesh != null)
                return s_sugarLeafMesh;

            Vector3[] topVerts =
            {
                new Vector3(0f, 0.00f, 0.00f),      // 0: base
                new Vector3(-0.24f, 0.03f, 0.32f),  // 1: esq baixo
                new Vector3(0.24f, 0.03f, 0.32f),   // 2: dir baixo
                new Vector3(-0.20f, 0.02f, 0.66f),  // 3: esq alto
                new Vector3(0.20f, 0.02f, 0.66f),   // 4: dir alto
                new Vector3(0f, -0.05f, 1.00f),     // 5: ponta curvada
            };

            int[] topTris =
            {
                0, 1, 2,
                1, 3, 2,
                2, 3, 4,
                3, 5, 4,
            };

            // Dupla face (topo + fundo)
            var verts = new Vector3[topTris.Length * 2];
            var tris = new int[topTris.Length * 2];
            for (int i = 0; i < topTris.Length; i++)
            {
                verts[i] = topVerts[topTris[i]];
                tris[i] = i;
            }
            int offset = topTris.Length;
            for (int i = 0; i < topTris.Length; i += 3)
            {
                verts[offset + i] = topVerts[topTris[i]];
                verts[offset + i + 1] = topVerts[topTris[i + 2]];
                verts[offset + i + 2] = topVerts[topTris[i + 1]];
                tris[offset + i] = offset + i;
                tris[offset + i + 1] = offset + i + 1;
                tris[offset + i + 2] = offset + i + 2;
            }

            var mesh = new Mesh { name = "ProceduralSugarLeaf" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            s_sugarLeafMesh = mesh;
            return mesh;
        }
    }
}
