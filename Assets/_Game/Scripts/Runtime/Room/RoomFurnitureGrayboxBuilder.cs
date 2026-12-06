using System.Collections.Generic;
using JogoIncremental.Core;
using UnityEngine;

namespace JogoIncremental
{
    public sealed class DetailedFurnitureBuildResult
    {
        public Transform PlantDynamicVisual;
        public Renderer StatusBadgeRenderer;
        public Renderer TvScreenRenderer;
        public Light TvGlowLight;
        public Renderer ShelfCategoryBadgeRenderer;
        public readonly List<GameObject> ShelfStockVisuals = new List<GameObject>();
        public readonly List<Renderer> AllRenderers = new List<Renderer>();
    }

    /// <summary>
    /// Construtor de Graybox Detalhado Lo-Fi para todos os 11 móveis do Porão + Fantasma fiel do Modo Construção.
    /// Cada móvel possui silhueta composta reconhecível (Luminária UV com 4 pés nos cantos para ficar EM CIMA do vaso,
    /// vaso oco com terra e planta em estágios, varal em A com barra de latão, infusor com cúpula e 3 frascos,
    /// bancada com balança/bandeja, geladeira retrô, cama com travesseiro/manta, sofá 2 lugares e TV com tela ativa).
    /// </summary>
    public static class RoomFurnitureGrayboxBuilder
    {
        public static DetailedFurnitureBuildResult BuildDetailedGraybox(
            Transform parent,
            BasementItemKind kind,
            int instanceId,
            bool isGhostPreview,
            Material ghostOverrideMaterial = null)
        {
            var result = new DetailedFurnitureBuildResult();
            bool coll = !isGhostPreview;

            Material Pick(Material realMat) => isGhostPreview && ghostOverrideMaterial != null ? ghostOverrideMaterial : realMat;

            GameObject AddPrim(PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material realMat, bool keepCollider = false, Vector3? euler = null)
            {
                GameObject go = LoFiMaterialPalette.CreateStyledPrimitive(
                    type,
                    name,
                    parent,
                    pos,
                    scale,
                    Pick(realMat),
                    keepCollider: coll && keepCollider);
                if (euler.HasValue)
                    go.transform.localRotation = Quaternion.Euler(euler.Value);
                if (go.TryGetComponent(out Renderer rend))
                    result.AllRenderers.Add(rend);
                return go;
            }

            // Se o modelo Blender 4.5 (.fbx em Resources/Art/Models/) já estiver presente, instancia o asset 3D herói!
            bool loadedBlenderModel = TryInstantiateBlenderModel(parent, kind, isGhostPreview, ghostOverrideMaterial, coll, result);

            switch (kind)
            {
                case BasementItemKind.ClayPot:
                {
                    Material clay = LoFiMaterialPalette.GetLit("RoomClayPot", new Color(0.74f, 0.40f, 0.26f), 0.26f);
                    Material clayDark = LoFiMaterialPalette.GetLit("RoomClayRim", new Color(0.56f, 0.29f, 0.19f), 0.22f);
                    Material soil = LoFiMaterialPalette.GetLit("RoomPotSoil", new Color(0.22f, 0.15f, 0.10f), 0.10f);
                    Material green = LoFiMaterialPalette.GetLit("RoomPlantFoliage", new Color(0.34f, 0.74f, 0.38f), 0.32f);

                    if (!loadedBlenderModel)
                    {
                        // Base de pratinho + corpo do vaso + borda saliente + terra recuada
                        AddPrim(PrimitiveType.Cylinder, "PotSaucer", new Vector3(0f, 0.03f, 0f), new Vector3(0.64f, 0.03f, 0.64f), clayDark);
                        AddPrim(PrimitiveType.Cylinder, "PotColliderBody", new Vector3(0f, 0.24f, 0f), new Vector3(0.56f, 0.21f, 0.56f), clay, keepCollider: true);
                        AddPrim(PrimitiveType.Cylinder, "PotRimCollar", new Vector3(0f, 0.44f, 0f), new Vector3(0.64f, 0.045f, 0.64f), clay);
                        AddPrim(PrimitiveType.Cylinder, "SoilTop", new Vector3(0f, 0.455f, 0f), new Vector3(0.52f, 0.025f, 0.52f), soil);
                    }

                    if (!isGhostPreview)
                    {
                        // Planta composta (caule + 4 folhas palmeadas de cannabis + cola floral detalhada) escalável pelo crescimento!
                        var plantRoot = new GameObject("PlantFoliageRoot").transform;
                        plantRoot.SetParent(parent, false);
                        plantRoot.localPosition = new Vector3(0f, 0.46f, 0f);
                        plantRoot.localScale = Vector3.one * 0.01f;

                        LoFiMaterialPalette.CreateStyledPrimitive(PrimitiveType.Cylinder, "Stem", plantRoot,
                            new Vector3(0f, 0.26f, 0f), new Vector3(0.065f, 0.26f, 0.065f), green);
                        for (int i = 0; i < 4; i++)
                        {
                            float yaw = i * 90f + 45f;
                            CannabisBudVisualBuilder.CreateCannabisFanLeaf(
                                "FanLeaf_" + i,
                                plantRoot,
                                new Vector3(0f, 0.28f + (i % 2) * 0.07f, 0f),
                                new Vector3(16f, yaw, 0f),
                                0.34f,
                                green);
                        }
                        CannabisBudVisualBuilder.CreateDetailedBud(
                            "TopCola",
                            plantRoot,
                            new Vector3(0f, 0.56f, 0f),
                            uniformScale: 0.28f,
                            variantSeed: instanceId);

                        plantRoot.gameObject.SetActive(false);
                        result.PlantDynamicVisual = plantRoot;

                        GameObject badge = LoFiMaterialPalette.CreateStyledPrimitive(
                            PrimitiveType.Sphere, "StatusOrb", parent, new Vector3(0f, 1.12f, 0f), Vector3.one * 0.15f,
                            LoFiMaterialPalette.CreateUniqueLit("PotBadge_" + instanceId, new Color(0.95f, 0.75f, 0.25f), 0.5f));
                        result.StatusBadgeRenderer = badge.GetComponent<Renderer>();
                    }
                    break;
                }

                case BasementItemKind.UvGrowLamp:
                {
                    if (!loadedBlenderModel)
                    {
                        // ESTRUTURA EM GAIOLA COM 4 SUPORTES UM EM CADA PONTA DO QUADRADO (para ficar exatamente EM CIMA do vaso!)
                        Material steel = LoFiMaterialPalette.GetLit("LampSteelFrame", new Color(0.20f, 0.21f, 0.26f), 0.52f, 0.65f);
                        Material hood = LoFiMaterialPalette.GetLit("LampHoodOuter", new Color(0.28f, 0.26f, 0.36f), 0.45f, 0.45f);
                        Material uvTube = LoFiMaterialPalette.GetLit("UvLedTube", new Color(0.82f, 0.46f, 1.0f), 0.75f, 0.1f, new Color(0.62f, 0.24f, 0.94f));

                        float c = 0.42f;
                        Vector2[] corners = { new Vector2(-c, -c), new Vector2(c, -c), new Vector2(-c, c), new Vector2(c, c) };
                        for (int i = 0; i < 4; i++)
                        {
                            AddPrim(PrimitiveType.Cylinder, "CornerPost_" + i, new Vector3(corners[i].x, 0.74f, corners[i].y), new Vector3(0.048f, 0.74f, 0.048f), steel);
                            AddPrim(PrimitiveType.Cube, "CornerFoot_" + i, new Vector3(corners[i].x, 0.025f, corners[i].y), new Vector3(0.11f, 0.05f, 0.11f), steel);
                        }

                        AddPrim(PrimitiveType.Cube, "TopBarN", new Vector3(0f, 1.48f, c), new Vector3(0.88f, 0.045f, 0.045f), steel);
                        AddPrim(PrimitiveType.Cube, "TopBarS", new Vector3(0f, 1.48f, -c), new Vector3(0.88f, 0.045f, 0.045f), steel);
                        AddPrim(PrimitiveType.Cube, "TopBarW", new Vector3(-c, 1.48f, 0f), new Vector3(0.045f, 0.045f, 0.88f), steel);
                        AddPrim(PrimitiveType.Cube, "TopBarE", new Vector3(c, 1.48f, 0f), new Vector3(0.045f, 0.045f, 0.88f), steel);

                        AddPrim(PrimitiveType.Cube, "UvHoodBody", new Vector3(0f, 1.50f, 0f), new Vector3(0.58f, 0.07f, 0.58f), hood, keepCollider: false);
                        AddPrim(PrimitiveType.Cube, "UvTubeA", new Vector3(0f, 1.455f, -0.14f), new Vector3(0.50f, 0.03f, 0.07f), uvTube);
                        AddPrim(PrimitiveType.Cube, "UvTubeB", new Vector3(0f, 1.455f, 0.14f), new Vector3(0.50f, 0.03f, 0.07f), uvTube);
                    }

                    if (!isGhostPreview)
                    {
                        var uvLightGo = new GameObject("UvSpotHalo");
                        uvLightGo.transform.SetParent(parent, false);
                        uvLightGo.transform.localPosition = new Vector3(0f, 1.32f, 0f);
                        var l = uvLightGo.AddComponent<Light>();
                        l.type = LightType.Point;
                        l.color = new Color(0.80f, 0.42f, 1.0f);
                        l.intensity = 1.75f;
                        l.range = 3.0f;
                    }
                    break;
                }

                case BasementItemKind.CuringRack:
                {
                    if (!loadedBlenderModel)
                    {
                        Material wood = LoFiMaterialPalette.GetLit("CureFrameWood", new Color(0.48f, 0.33f, 0.21f), 0.28f);
                        Material brass = LoFiMaterialPalette.GetLit("CureRodBrass", new Color(0.82f, 0.66f, 0.30f), 0.65f, 0.6f);
                        Material fanMat = LoFiMaterialPalette.GetLit("CureFanSteel", new Color(0.28f, 0.32f, 0.38f), 0.5f, 0.5f);

                        AddPrim(PrimitiveType.Cube, "RackBase", new Vector3(0f, 0.06f, 0f), new Vector3(1.76f, 0.12f, 0.68f), wood, keepCollider: true);
                        AddPrim(PrimitiveType.Cube, "PostL", new Vector3(-0.78f, 0.68f, 0f), new Vector3(0.10f, 1.24f, 0.12f), wood, keepCollider: true);
                        AddPrim(PrimitiveType.Cube, "PostR", new Vector3(0.78f, 0.68f, 0f), new Vector3(0.10f, 1.24f, 0.12f), wood, keepCollider: true);
                        AddPrim(PrimitiveType.Cube, "TopBeam", new Vector3(0f, 1.32f, 0f), new Vector3(1.76f, 0.08f, 0.16f), wood);
                        AddPrim(PrimitiveType.Cylinder, "BrassRod", new Vector3(0f, 1.18f, 0f), new Vector3(0.045f, 0.76f, 0.045f), brass, euler: new Vector3(0f, 0f, 90f));
                        AddPrim(PrimitiveType.Cylinder, "SideAirFan", new Vector3(0.60f, 0.30f, 0f), new Vector3(0.32f, 0.14f, 0.32f), fanMat, euler: new Vector3(0f, 0f, 90f));
                    }
                    for (int i = -1; i <= 1; i++)
                    {
                        Transform sprig = CannabisBudVisualBuilder.CreateDetailedBud(
                            "DrySprig_" + (i + 1),
                            parent,
                            new Vector3(i * 0.42f, 0.94f, 0f),
                            uniformScale: 0.22f,
                            variantSeed: i + 2,
                            overrideAllMaterial: isGhostPreview ? ghostOverrideMaterial : null);
                        sprig.localRotation = Quaternion.Euler(180f, i * 28f, 0f);
                        result.AllRenderers.AddRange(sprig.GetComponentsInChildren<Renderer>());
                    }
                    break;
                }

                case BasementItemKind.TerpeneInfuser:
                {
                    if (!loadedBlenderModel)
                    {
                        Material labMetal = LoFiMaterialPalette.GetLit("InfuserMetal", new Color(0.22f, 0.27f, 0.33f), 0.62f, 0.45f);
                        Material benchTop = LoFiMaterialPalette.GetLit("InfuserSlate", new Color(0.15f, 0.18f, 0.23f), 0.70f, 0.25f);
                        Material amber = LoFiMaterialPalette.GetLit("InfuserAmberDome", new Color(0.98f, 0.74f, 0.22f), 0.85f, 0.1f, new Color(0.42f, 0.26f, 0.04f));
                        Material copper = LoFiMaterialPalette.GetLit("InfuserCopper", new Color(0.80f, 0.48f, 0.28f), 0.68f, 0.65f);
                        Material vialCyan = LoFiMaterialPalette.GetLit("TerpVialCyan", new Color(0.28f, 0.86f, 0.82f), 0.75f);
                        Material vialViolet = LoFiMaterialPalette.GetLit("TerpVialViolet", new Color(0.76f, 0.42f, 0.96f), 0.75f);
                        Material vialGreen = LoFiMaterialPalette.GetLit("TerpVialGreen", new Color(0.36f, 0.88f, 0.48f), 0.75f);

                        AddPrim(PrimitiveType.Cube, "InfuserTop", new Vector3(0f, 0.82f, 0f), new Vector3(1.76f, 0.09f, 0.78f), benchTop, keepCollider: true);
                        AddPrim(PrimitiveType.Cube, "InfuserShelf", new Vector3(0f, 0.28f, 0f), new Vector3(1.60f, 0.06f, 0.64f), labMetal);
                        AddFourLegs(AddPrim, 0.78f, 0.30f, 0.80f, 0.07f, labMetal, keepCollider: true);
                        AddPrim(PrimitiveType.Cylinder, "DishPad", new Vector3(-0.18f, 0.90f, 0f), new Vector3(0.48f, 0.05f, 0.48f), copper);
                        AddPrim(PrimitiveType.Sphere, "AlembicDome", new Vector3(-0.18f, 1.12f, 0f), new Vector3(0.38f, 0.40f, 0.38f), amber);
                        AddPrim(PrimitiveType.Cylinder, "CopperNeck", new Vector3(0.14f, 1.16f, 0f), new Vector3(0.05f, 0.22f, 0.05f), copper, euler: new Vector3(0f, 0f, -45f));
                        AddPrim(PrimitiveType.Cylinder, "Vial1", new Vector3(0.38f, 0.98f, -0.14f), new Vector3(0.11f, 0.13f, 0.11f), vialCyan);
                        AddPrim(PrimitiveType.Cylinder, "Vial2", new Vector3(0.54f, 0.98f, 0.02f), new Vector3(0.11f, 0.13f, 0.11f), vialViolet);
                        AddPrim(PrimitiveType.Cylinder, "Vial3", new Vector3(0.38f, 0.98f, 0.16f), new Vector3(0.11f, 0.13f, 0.11f), vialGreen);
                    }
                    break;
                }

                case BasementItemKind.PackingBench:
                {
                    if (!loadedBlenderModel)
                    {
                        Material wood = LoFiMaterialPalette.GetLit("PackTableWood", new Color(0.44f, 0.31f, 0.20f), 0.32f);
                        Material legWood = LoFiMaterialPalette.GetLit("PackTableLegs", new Color(0.28f, 0.20f, 0.14f), 0.24f);
                        Material scale = LoFiMaterialPalette.GetLit("PackScale", new Color(0.24f, 0.80f, 0.90f), 0.62f);
                        Material tray = LoFiMaterialPalette.GetLit("PackBrassTray", new Color(0.76f, 0.58f, 0.28f), 0.58f, 0.45f);
                        Material pouch = LoFiMaterialPalette.GetLit("PackPouchRoll", new Color(0.62f, 0.78f, 0.88f), 0.72f);

                        AddPrim(PrimitiveType.Cube, "BenchTop", new Vector3(0f, 0.80f, 0f), new Vector3(1.80f, 0.09f, 0.82f), wood, keepCollider: true);
                        AddPrim(PrimitiveType.Cube, "BenchLowerShelf", new Vector3(0f, 0.24f, 0f), new Vector3(1.62f, 0.05f, 0.66f), legWood);
                        AddFourLegs(AddPrim, 0.80f, 0.32f, 0.78f, 0.08f, legWood, keepCollider: true);
                        AddPrim(PrimitiveType.Cube, "DigitalScale", new Vector3(-0.48f, 0.88f, -0.06f), new Vector3(0.32f, 0.06f, 0.28f), scale);
                        AddPrim(PrimitiveType.Cube, "PouchStack", new Vector3(0.02f, 0.87f, 0.08f), new Vector3(0.28f, 0.05f, 0.32f), pouch);
                        AddPrim(PrimitiveType.Cube, "OutputTray", new Vector3(0.54f, 0.88f, 0f), new Vector3(0.46f, 0.06f, 0.52f), tray);
                    }
                    break;
                }

                case BasementItemKind.CarbonFilter:
                {
                    if (!loadedBlenderModel)
                    {
                        Material steel = LoFiMaterialPalette.GetLit("FilterSteel", new Color(0.52f, 0.57f, 0.62f), 0.62f, 0.68f);
                        Material darkGrille = LoFiMaterialPalette.GetLit("FilterGrille", new Color(0.16f, 0.18f, 0.22f), 0.35f, 0.5f);
                        Material band = LoFiMaterialPalette.GetLit("FilterBand", new Color(0.28f, 0.32f, 0.38f), 0.55f, 0.6f);

                        AddPrim(PrimitiveType.Cube, "FilterPedestal", new Vector3(0f, 0.08f, 0f), new Vector3(0.66f, 0.16f, 0.66f), band, keepCollider: true);
                        AddPrim(PrimitiveType.Cylinder, "CarbonCylinder", new Vector3(0f, 0.62f, 0f), new Vector3(0.52f, 0.48f, 0.52f), steel, keepCollider: true);
                        AddPrim(PrimitiveType.Cylinder, "BandLower", new Vector3(0f, 0.36f, 0f), new Vector3(0.56f, 0.04f, 0.56f), band);
                        AddPrim(PrimitiveType.Cylinder, "BandUpper", new Vector3(0f, 0.88f, 0f), new Vector3(0.56f, 0.04f, 0.56f), band);
                        AddPrim(PrimitiveType.Cylinder, "TopExhaustDuct", new Vector3(0f, 1.15f, 0f), new Vector3(0.32f, 0.10f, 0.32f), darkGrille);
                    }
                    break;
                }

                case BasementItemKind.LoFiRadio:
                {
                    if (!loadedBlenderModel)
                    {
                        Material walnut = LoFiMaterialPalette.GetLit("RadioWalnut", new Color(0.58f, 0.28f, 0.22f), 0.42f);
                        Material speaker = LoFiMaterialPalette.GetLit("RadioSpeaker", new Color(0.14f, 0.14f, 0.17f), 0.25f);
                        Material dial = LoFiMaterialPalette.GetLit("RadioAmberDial", new Color(0.98f, 0.72f, 0.26f), 0.65f, 0.1f, new Color(0.45f, 0.26f, 0.04f));
                        Material chrome = LoFiMaterialPalette.GetLit("RadioChrome", new Color(0.78f, 0.82f, 0.86f), 0.8f, 0.75f);

                        // Mesinha de apoio + Boombox retrô com 2 falantes, visor âmbar e antena
                        AddPrim(PrimitiveType.Cube, "RadioStandTable", new Vector3(0f, 0.28f, 0f), new Vector3(0.64f, 0.56f, 0.48f), LoFiMaterialPalette.GetLit("RadioTableWood", new Color(0.28f, 0.21f, 0.16f), 0.28f), keepCollider: true);
                        AddPrim(PrimitiveType.Cube, "BoomboxBody", new Vector3(0f, 0.72f, 0f), new Vector3(0.60f, 0.30f, 0.24f), walnut, keepCollider: true);
                        AddPrim(PrimitiveType.Cylinder, "SpeakerL", new Vector3(-0.18f, 0.72f, 0.125f), new Vector3(0.18f, 0.02f, 0.18f), speaker, euler: new Vector3(90f, 0f, 0f));
                        AddPrim(PrimitiveType.Cylinder, "SpeakerR", new Vector3(0.18f, 0.72f, 0.125f), new Vector3(0.18f, 0.02f, 0.18f), speaker, euler: new Vector3(90f, 0f, 0f));
                        AddPrim(PrimitiveType.Cube, "AmberDial", new Vector3(0f, 0.77f, 0.125f), new Vector3(0.18f, 0.07f, 0.02f), dial);
                        AddPrim(PrimitiveType.Cylinder, "Antenna", new Vector3(0.22f, 1.06f, -0.05f), new Vector3(0.018f, 0.24f, 0.018f), chrome, euler: new Vector3(0f, 0f, -18f));
                    }
                    break;
                }

                case BasementItemKind.Fridge:
                {
                    if (!loadedBlenderModel)
                    {
                        Material cream = LoFiMaterialPalette.GetLit("FridgeRetroMint", new Color(0.68f, 0.82f, 0.78f), 0.62f, 0.15f);
                        Material seam = LoFiMaterialPalette.GetLit("FridgeSeam", new Color(0.20f, 0.24f, 0.25f), 0.35f);
                        Material chrome = LoFiMaterialPalette.GetLit("FridgeChrome", new Color(0.84f, 0.86f, 0.88f), 0.85f, 0.80f);
                        Material noteYellow = LoFiMaterialPalette.GetLit("StickyYellow", new Color(0.96f, 0.84f, 0.34f), 0.25f);

                        AddPrim(PrimitiveType.Cube, "FridgeBody", new Vector3(0f, 0.74f, 0f), new Vector3(0.76f, 1.48f, 0.72f), cream, keepCollider: true);
                        AddPrim(PrimitiveType.Cube, "FreezerSeam", new Vector3(0f, 1.04f, 0.365f), new Vector3(0.74f, 0.025f, 0.02f), seam);
                        AddPrim(PrimitiveType.Cube, "HandleTop", new Vector3(0.26f, 1.24f, 0.39f), new Vector3(0.05f, 0.22f, 0.05f), chrome);
                        AddPrim(PrimitiveType.Cube, "HandleBot", new Vector3(0.26f, 0.78f, 0.39f), new Vector3(0.05f, 0.32f, 0.05f), chrome);
                        AddPrim(PrimitiveType.Cube, "StickyNote", new Vector3(-0.16f, 1.24f, 0.368f), new Vector3(0.14f, 0.14f, 0.01f), noteYellow);
                    }
                    break;
                }

                case BasementItemKind.Bed:
                {
                    if (!loadedBlenderModel)
                    {
                        Material wood = LoFiMaterialPalette.GetLit("BedFrameWood", new Color(0.36f, 0.24f, 0.16f), 0.30f);
                        Material mattress = LoFiMaterialPalette.GetLit("BedMattress", new Color(0.88f, 0.85f, 0.78f), 0.18f);
                        Material blanket = LoFiMaterialPalette.GetLit("BedBlanket", new Color(0.64f, 0.30f, 0.28f), 0.22f);
                        Material pillow = LoFiMaterialPalette.GetLit("BedPillow", new Color(0.95f, 0.92f, 0.86f), 0.20f);

                        // Cama 2x1: cabeceira à esquerda, colchão creme, manta aconchegante e travesseiro!
                        AddPrim(PrimitiveType.Cube, "BedBase", new Vector3(0f, 0.22f, 0f), new Vector3(1.86f, 0.24f, 0.88f), wood, keepCollider: true);
                        AddPrim(PrimitiveType.Cube, "BedHeadboard", new Vector3(-0.88f, 0.56f, 0f), new Vector3(0.10f, 0.86f, 0.90f), wood, keepCollider: true);
                        AddPrim(PrimitiveType.Cube, "BedMattress", new Vector3(0.04f, 0.42f, 0f), new Vector3(1.74f, 0.18f, 0.82f), mattress);
                        AddPrim(PrimitiveType.Cube, "BedBlanket", new Vector3(0.34f, 0.45f, 0f), new Vector3(1.16f, 0.16f, 0.85f), blanket);
                        AddPrim(PrimitiveType.Cube, "BedPillow", new Vector3(-0.62f, 0.56f, 0f), new Vector3(0.36f, 0.12f, 0.58f), pillow);
                    }
                    break;
                }

                case BasementItemKind.Sofa:
                {
                    if (!loadedBlenderModel)
                    {
                        Material fabric = LoFiMaterialPalette.GetLit("SofaFabric", new Color(0.30f, 0.36f, 0.44f), 0.20f);
                        Material cushion = LoFiMaterialPalette.GetLit("SofaCushion", new Color(0.36f, 0.43f, 0.52f), 0.22f);
                        Material wood = LoFiMaterialPalette.GetLit("SofaWoodTrim", new Color(0.34f, 0.22f, 0.14f), 0.32f);

                        // Sofá 2x1: base, encosto atrás (-Z), 2 almofadas de assento e 2 braços laterais!
                        AddPrim(PrimitiveType.Cube, "SofaBase", new Vector3(0f, 0.20f, 0f), new Vector3(1.78f, 0.26f, 0.78f), wood, keepCollider: true);
                        AddPrim(PrimitiveType.Cube, "SofaBackrest", new Vector3(0f, 0.62f, -0.30f), new Vector3(1.76f, 0.66f, 0.20f), fabric, keepCollider: true);
                        AddPrim(PrimitiveType.Cube, "CushionL", new Vector3(-0.41f, 0.39f, 0.06f), new Vector3(0.76f, 0.16f, 0.62f), cushion);
                        AddPrim(PrimitiveType.Cube, "CushionR", new Vector3(0.41f, 0.39f, 0.06f), new Vector3(0.76f, 0.16f, 0.62f), cushion);
                        AddPrim(PrimitiveType.Cube, "ArmL", new Vector3(-0.84f, 0.46f, 0f), new Vector3(0.14f, 0.40f, 0.78f), fabric);
                        AddPrim(PrimitiveType.Cube, "ArmR", new Vector3(0.84f, 0.46f, 0f), new Vector3(0.14f, 0.40f, 0.78f), fabric);
                    }
                    break;
                }

                case BasementItemKind.TvStand:
                {
                    Material tvScreenOff = LoFiMaterialPalette.CreateUniqueLit("TvScreen_" + instanceId, new Color(0.10f, 0.12f, 0.18f), 0.85f);
                    Renderer foundScreen = null;

                    if (!loadedBlenderModel)
                    {
                        Material cabinet = LoFiMaterialPalette.GetLit("TvCabinetWood", new Color(0.32f, 0.23f, 0.16f), 0.30f);
                        Material tvCasing = LoFiMaterialPalette.GetLit("TvCasing", new Color(0.14f, 0.15f, 0.18f), 0.48f);

                        AddPrim(PrimitiveType.Cube, "TvCabinet", new Vector3(0f, 0.26f, 0f), new Vector3(0.84f, 0.52f, 0.52f), cabinet, keepCollider: true);
                        AddPrim(PrimitiveType.Cube, "TvBody", new Vector3(0f, 0.80f, -0.02f), new Vector3(0.76f, 0.52f, 0.34f), tvCasing, keepCollider: true);
                        GameObject screen = AddPrim(PrimitiveType.Cube, "TvScreenFace", new Vector3(0f, 0.80f, 0.16f), new Vector3(0.64f, 0.40f, 0.02f), tvScreenOff);
                        foundScreen = screen.GetComponent<Renderer>();
                    }
                    else if (!isGhostPreview)
                    {
                        // Localiza o filho TvScreenFace dentro do TvRetro_LoFi.fbx para acender a tela ao assistir TV!
                        Renderer[] allR = parent.GetComponentsInChildren<Renderer>(true);
                        for (int r = 0; r < allR.Length; r++)
                        {
                            if (allR[r].name.IndexOf("TvScreenFace", System.StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                allR[r].sharedMaterial = tvScreenOff;
                                foundScreen = allR[r];
                                break;
                            }
                        }
                    }

                    if (!isGhostPreview)
                    {
                        result.TvScreenRenderer = foundScreen;
                        var glowGo = new GameObject("TvScreenGlow");
                        glowGo.transform.SetParent(parent, false);
                        glowGo.transform.localPosition = new Vector3(0f, 0.82f, 0.32f);
                        var tvLight = glowGo.AddComponent<Light>();
                        tvLight.type = LightType.Point;
                        tvLight.color = new Color(0.45f, 0.72f, 1.0f);
                        tvLight.intensity = 0f;
                        tvLight.range = 3.2f;
                        result.TvGlowLight = tvLight;
                    }
                    break;
                }

                case BasementItemKind.StorageShelf:
                {
                    if (!loadedBlenderModel)
                    {
                        Material steel = LoFiMaterialPalette.GetLit("ShelfSteel", new Color(0.18f, 0.20f, 0.25f), 0.55f, 0.65f);
                        Material plank = LoFiMaterialPalette.GetLit("ShelfPlankWood", new Color(0.48f, 0.34f, 0.22f), 0.30f);

                        // 4 postes finos + 3 prateleiras de madeira (Y=0.22, 0.78, 1.32)
                        AddFourLegs(AddPrim, 0.40f, 0.22f, 1.48f, 0.05f, steel, keepCollider: true);
                        AddPrim(PrimitiveType.Cube, "ShelfPlank0", new Vector3(0f, 0.22f, 0f), new Vector3(0.84f, 0.05f, 0.48f), plank, keepCollider: true);
                        AddPrim(PrimitiveType.Cube, "ShelfPlank1", new Vector3(0f, 0.78f, 0f), new Vector3(0.84f, 0.05f, 0.48f), plank, keepCollider: true);
                        AddPrim(PrimitiveType.Cube, "ShelfPlank2", new Vector3(0f, 1.32f, 0f), new Vector3(0.84f, 0.05f, 0.48f), plank);
                    }

                    if (!isGhostPreview)
                    {
                        // Placa luminosa no topo mostrando a cor da Categoria (Âmbar=Insumos, Verde=Em Processo, Ciano=Prontos)
                        Material badgeMat = LoFiMaterialPalette.CreateUniqueLit("ShelfCatBadge_" + instanceId, new Color(0.95f, 0.72f, 0.26f), 0.55f);
                        GameObject sign = LoFiMaterialPalette.CreateStyledPrimitive(
                            PrimitiveType.Cube, "ShelfCategorySign", parent,
                            new Vector3(0f, 1.56f, 0.20f), new Vector3(0.52f, 0.14f, 0.04f), badgeMat);
                        result.ShelfCategoryBadgeRenderer = sign.GetComponent<Renderer>();

                        // 6 caixinhas/potes 3D nas prateleiras que acendem conforme o estoque real!
                        Material stockBoxMat = LoFiMaterialPalette.GetLit("ShelfStockProp", new Color(0.76f, 0.62f, 0.38f), 0.32f);
                        float[] ys = { 0.36f, 0.92f, 1.44f };
                        for (int s = 0; s < 6; s++)
                        {
                            float y = ys[s / 2];
                            float x = (s % 2 == 0) ? -0.20f : 0.20f;
                            GameObject prop = LoFiMaterialPalette.CreateStyledPrimitive(
                                PrimitiveType.Cube, "ShelfStockProp_" + s, parent,
                                new Vector3(x, y, 0.02f), new Vector3(0.26f, 0.20f, 0.28f), stockBoxMat);
                            prop.SetActive(false);
                            result.ShelfStockVisuals.Add(prop);
                        }
                    }
                    break;
                }

                case BasementItemKind.EdiblesKitchen:
                {
                    if (!loadedBlenderModel)
                    {
                        Material counter = LoFiMaterialPalette.GetLit("KitchenCounter", new Color(0.24f, 0.25f, 0.30f), 0.55f, 0.35f);
                        Material granite = LoFiMaterialPalette.GetLit("KitchenTop", new Color(0.16f, 0.18f, 0.22f), 0.75f, 0.20f);
                        Material ovenGlow = LoFiMaterialPalette.GetLit("KitchenOvenGlow", new Color(1.0f, 0.58f, 0.18f), 0.75f, 0.05f, new Color(0.72f, 0.34f, 0.05f));
                        Material copper = LoFiMaterialPalette.GetLit("KitchenCopperPot", new Color(0.82f, 0.48f, 0.26f), 0.68f, 0.65f);
                        Material brownie = LoFiMaterialPalette.GetLit("KitchenBrowniePan", new Color(0.32f, 0.19f, 0.12f), 0.35f);

                        AddPrim(PrimitiveType.Cube, "KitchenCabinet", new Vector3(0f, 0.42f, 0f), new Vector3(1.78f, 0.84f, 0.78f), counter, keepCollider: true);
                        AddPrim(PrimitiveType.Cube, "KitchenCounterTop", new Vector3(0f, 0.86f, 0f), new Vector3(1.84f, 0.07f, 0.84f), granite, keepCollider: true);
                        AddPrim(PrimitiveType.Cube, "OvenGlassWindow", new Vector3(-0.32f, 0.46f, 0.40f), new Vector3(0.62f, 0.42f, 0.03f), ovenGlow);
                        AddPrim(PrimitiveType.Cylinder, "CopperButterPot", new Vector3(-0.36f, 0.99f, -0.06f), new Vector3(0.30f, 0.11f, 0.30f), copper);
                        AddPrim(PrimitiveType.Cube, "BrownieTray", new Vector3(0.46f, 0.92f, 0.02f), new Vector3(0.46f, 0.06f, 0.38f), brownie);
                    }
                    break;
                }
            }

            // No Modo Construção, desenha seta direcional discreta na frente (+Z) para o jogador enxergar para onde o móvel aponta!
            if (isGhostPreview)
            {
                BasementItemSpec spec = BasementCatalog.GetSpec(kind);
                if (spec.RequiresFrontInteractionCell)
                {
                    float frontZ = spec.BaseDepth * 0.5f + 0.28f;
                    AddPrim(PrimitiveType.Cube, "GhostFrontArrowShaft", new Vector3(0f, 0.06f, frontZ - 0.12f), new Vector3(0.10f, 0.04f, 0.24f), ghostOverrideMaterial);
                    AddPrim(PrimitiveType.Cube, "GhostFrontArrowTip", new Vector3(0f, 0.06f, frontZ + 0.04f), new Vector3(0.24f, 0.04f, 0.14f), ghostOverrideMaterial, euler: new Vector3(0f, 45f, 0f));
                }
            }

            return result;
        }

        static bool TryInstantiateBlenderModel(
            Transform parent,
            BasementItemKind kind,
            bool isGhostPreview,
            Material ghostOverrideMaterial,
            bool addClickCollider,
            DetailedFurnitureBuildResult result)
        {
            string resourceName = kind switch
            {
                BasementItemKind.ClayPot => "Art/Models/VasoBarro_LoFi",
                BasementItemKind.UvGrowLamp => "Art/Models/LuminariaUV_4Hastes",
                BasementItemKind.StorageShelf => "Art/Models/EstanteArmazenamento_LoFi",
                BasementItemKind.PackingBench => "Art/Models/BancadaEmbalagem_LoFi",
                BasementItemKind.EdiblesKitchen => "Art/Models/CozinhaComestiveis_LoFi",
                BasementItemKind.CuringRack => "Art/Models/VaralCura_LoFi",
                BasementItemKind.TerpeneInfuser => "Art/Models/InfusorTerpenos_LoFi",
                BasementItemKind.Bed => "Art/Models/Cama_LoFi",
                BasementItemKind.Fridge => "Art/Models/Geladeira_LoFi",
                BasementItemKind.Sofa => "Art/Models/Sofa_LoFi",
                BasementItemKind.TvStand => "Art/Models/TvRetro_LoFi",
                BasementItemKind.CarbonFilter => "Art/Models/FiltroCarvao_LoFi",
                BasementItemKind.LoFiRadio => "Art/Models/RadioLoFi_LoFi",
                _ => null,
            };

            if (string.IsNullOrEmpty(resourceName))
                return false;

            GameObject prefab = Resources.Load<GameObject>(resourceName);
            if (prefab == null)
                return false;

            GameObject instance = Object.Instantiate(prefab, parent, false);
            instance.name = "BlenderModel_" + kind;
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;

            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (isGhostPreview && ghostOverrideMaterial != null)
                {
                    Material[] mats = new Material[r.sharedMaterials.Length];
                    for (int m = 0; m < mats.Length; m++)
                        mats[m] = ghostOverrideMaterial;
                    r.sharedMaterials = mats;
                }
                result.AllRenderers.Add(r);
            }

            // Luminária UV não recebe collider para o clique passar direto para o Vaso embaixo!
            if (addClickCollider && kind != BasementItemKind.UvGrowLamp)
            {
                var box = instance.AddComponent<BoxCollider>();
                BasementItemSpec spec = BasementCatalog.GetSpec(kind);
                float h = kind == BasementItemKind.ClayPot ? 0.48f : (kind == BasementItemKind.StorageShelf ? 1.48f : 0.96f);
                box.center = new Vector3(0f, h * 0.5f, 0f);
                box.size = new Vector3(spec.BaseWidth * 0.88f, h, spec.BaseDepth * 0.82f);
            }

            return true;
        }

        static void AddFourLegs(
            System.Func<PrimitiveType, string, Vector3, Vector3, Material, bool, Vector3?, GameObject> addPrim,
            float halfX,
            float halfZ,
            float height,
            float thickness,
            Material mat,
            bool keepCollider)
        {
            float y = height * 0.5f;
            addPrim(PrimitiveType.Cube, "LegFL", new Vector3(-halfX, y, halfZ), new Vector3(thickness, height, thickness), mat, keepCollider, null);
            addPrim(PrimitiveType.Cube, "LegFR", new Vector3(halfX, y, halfZ), new Vector3(thickness, height, thickness), mat, keepCollider, null);
            addPrim(PrimitiveType.Cube, "LegBL", new Vector3(-halfX, y, -halfZ), new Vector3(thickness, height, thickness), mat, keepCollider, null);
            addPrim(PrimitiveType.Cube, "LegBR", new Vector3(halfX, y, -halfZ), new Vector3(thickness, height, thickness), mat, keepCollider, null);
        }
    }
}
