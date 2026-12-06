using System;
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
        public Light UvHaloLight;
        public Renderer ShelfCategoryBadgeRenderer;
        public GameObject PortIndicatorRoot;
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
                        result.UvHaloLight = l;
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

                case BasementItemKind.ConveyorStraight:
                {
                    if (!loadedBlenderModel)
                    {
                        Material rail = LoFiMaterialPalette.GetLit("ConvRailSteel", new Color(0.24f, 0.27f, 0.32f), 0.55f, 0.65f);
                        Material roller = LoFiMaterialPalette.GetLit("ConvRollerBrass", new Color(0.70f, 0.58f, 0.34f), 0.65f, 0.55f);

                        AddPrim(PrimitiveType.Cube, "RailL", new Vector3(-0.36f, 0.08f, 0f), new Vector3(0.08f, 0.14f, 0.96f), rail);
                        AddPrim(PrimitiveType.Cube, "RailR", new Vector3(0.36f, 0.08f, 0f), new Vector3(0.08f, 0.14f, 0.96f), rail);
                        for (int r = -2; r <= 2; r++)
                        {
                            AddPrim(PrimitiveType.Cylinder, "Roller_" + (r + 2), new Vector3(0f, 0.11f, r * 0.18f), new Vector3(0.07f, 0.34f, 0.07f), roller, euler: new Vector3(0f, 0f, 90f));
                        }
                        if (coll)
                        {
                            var clickBox = parent.gameObject.AddComponent<BoxCollider>();
                            clickBox.isTrigger = true;
                            clickBox.center = new Vector3(0f, 0.08f, 0f);
                            clickBox.size = new Vector3(0.92f, 0.16f, 0.92f);
                        }
                    }
                    break;
                }

                case BasementItemKind.ConveyorCorner:
                {
                    if (!loadedBlenderModel)
                    {
                        Material rail = LoFiMaterialPalette.GetLit("ConvRailSteel", new Color(0.24f, 0.27f, 0.32f), 0.55f, 0.65f);
                        Material roller = LoFiMaterialPalette.GetLit("ConvRollerBrass", new Color(0.70f, 0.58f, 0.34f), 0.65f, 0.55f);

                        AddPrim(PrimitiveType.Cube, "CornerBase", new Vector3(0f, 0.06f, 0f), new Vector3(0.84f, 0.10f, 0.84f), rail);
                        AddPrim(PrimitiveType.Cylinder, "CornerRollA", new Vector3(0f, 0.12f, -0.20f), new Vector3(0.07f, 0.30f, 0.07f), roller, euler: new Vector3(0f, 0f, 90f));
                        AddPrim(PrimitiveType.Cylinder, "CornerRollB", new Vector3(0.08f, 0.12f, 0.02f), new Vector3(0.07f, 0.30f, 0.07f), roller, euler: new Vector3(0f, -45f, 90f));
                        AddPrim(PrimitiveType.Cylinder, "CornerRollC", new Vector3(0.22f, 0.12f, 0.08f), new Vector3(0.07f, 0.30f, 0.07f), roller, euler: new Vector3(90f, 0f, 0f));
                        if (coll)
                        {
                            var clickBox = parent.gameObject.AddComponent<BoxCollider>();
                            clickBox.isTrigger = true;
                            clickBox.center = new Vector3(0f, 0.08f, 0f);
                            clickBox.size = new Vector3(0.92f, 0.16f, 0.92f);
                        }
                    }
                    break;
                }

                case BasementItemKind.HopperPuller:
                {
                    if (!loadedBlenderModel)
                    {
                        Material steel = LoFiMaterialPalette.GetLit("HopperSteel", new Color(0.30f, 0.34f, 0.40f), 0.58f, 0.60f);
                        Material copper = LoFiMaterialPalette.GetLit("HopperCopper", new Color(0.82f, 0.48f, 0.26f), 0.66f, 0.65f);

                        AddPrim(PrimitiveType.Cube, "HopperBase", new Vector3(0f, 0.16f, 0f), new Vector3(0.68f, 0.32f, 0.68f), steel, keepCollider: true);
                        AddPrim(PrimitiveType.Cube, "HopperChute", new Vector3(0f, 0.56f, 0f), new Vector3(0.76f, 0.46f, 0.72f), copper, keepCollider: true);
                        AddPrim(PrimitiveType.Cube, "HopperSpoutOut", new Vector3(0f, 0.28f, 0.38f), new Vector3(0.36f, 0.18f, 0.24f), steel);
                    }
                    break;
                }

                case BasementItemKind.CopperDripper:
                {
                    if (!loadedBlenderModel)
                    {
                        Material copper = LoFiMaterialPalette.GetLit("DripperCopper", new Color(0.84f, 0.48f, 0.25f), 0.70f, 0.68f);
                        Material glass = LoFiMaterialPalette.GetTransparentLit("DripperGlass", new Color(0.72f, 0.90f, 0.96f, 0.38f), 0.90f);

                        AddPrim(PrimitiveType.Cylinder, "DripperStand", new Vector3(0f, 0.26f, 0f), new Vector3(0.18f, 0.26f, 0.18f), copper, keepCollider: true);
                        AddPrim(PrimitiveType.Cylinder, "DripperTank_Glass", new Vector3(0f, 0.56f, 0f), new Vector3(0.24f, 0.18f, 0.24f), glass);
                        AddPrim(PrimitiveType.Cylinder, "DripperNozzle", new Vector3(-0.14f, 0.48f, 0f), new Vector3(0.04f, 0.16f, 0.04f), copper, euler: new Vector3(0f, 0f, 65f));
                    }
                    break;
                }

                case BasementItemKind.BasicFan:
                {
                    if (!loadedBlenderModel)
                    {
                        Material body = LoFiMaterialPalette.GetLit("FanBodyMint", new Color(0.42f, 0.56f, 0.54f), 0.48f, 0.30f);
                        Material grill = LoFiMaterialPalette.GetLit("FanGrillSteel", new Color(0.24f, 0.27f, 0.32f), 0.60f, 0.65f);

                        AddPrim(PrimitiveType.Cylinder, "FanBase", new Vector3(0f, 0.05f, 0f), new Vector3(0.46f, 0.05f, 0.46f), grill, keepCollider: true);
                        AddPrim(PrimitiveType.Cylinder, "FanStem", new Vector3(0f, 0.42f, 0f), new Vector3(0.08f, 0.36f, 0.08f), grill);
                        AddPrim(PrimitiveType.Cylinder, "FanCage", new Vector3(0f, 0.86f, 0f), new Vector3(0.56f, 0.10f, 0.56f), body, keepCollider: true, euler: new Vector3(90f, 0f, 0f));
                    }
                    break;
                }

                case BasementItemKind.IndustrialExhaust:
                {
                    if (!loadedBlenderModel)
                    {
                        Material steel = LoFiMaterialPalette.GetLit("ExhaustSteel", new Color(0.32f, 0.36f, 0.42f), 0.58f, 0.72f);
                        Material dark = LoFiMaterialPalette.GetLit("ExhaustBlades", new Color(0.14f, 0.16f, 0.20f), 0.40f, 0.50f);

                        AddPrim(PrimitiveType.Cube, "ExhaustHousing", new Vector3(0f, 0.56f, 0f), new Vector3(0.84f, 1.12f, 0.74f), steel, keepCollider: true);
                        AddPrim(PrimitiveType.Cylinder, "ExhaustIntake", new Vector3(0f, 0.64f, 0.38f), new Vector3(0.62f, 0.06f, 0.62f), dark, euler: new Vector3(90f, 0f, 0f));
                        AddPrim(PrimitiveType.Cylinder, "ExhaustTopDuct", new Vector3(0f, 1.24f, 0f), new Vector3(0.44f, 0.14f, 0.44f), steel);
                    }
                    break;
                }

                case BasementItemKind.BreakerBox:
                {
                    if (!loadedBlenderModel)
                    {
                        Material steel = LoFiMaterialPalette.GetLit("BreakerSteel", new Color(0.38f, 0.42f, 0.46f), 0.5f, 0.5f);
                        AddPrim(PrimitiveType.Cube, "BreakerBoxBody", new Vector3(0f, 0.30f, 0f), new Vector3(0.36f, 0.48f, 0.14f), steel, keepCollider: true);
                    }
                    break;
                }
            }

            // Indicadores sutis de portas IN (azul) e OUT (âmbar) para estações/esteiras/funis/estantes/filtro
            BuildPortIndicators(parent, kind, isGhostPreview, result);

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

        /// <summary>
        /// Instancia o modelo 3D Blender 4.5 de um Colecionável ★5 (ou fallback estilizado dourado)
        /// aplicando transparência URP limpa em sub-malhas *_Glass e *_Liquid.
        /// </summary>
        public static GameObject BuildCollectibleVisual(Transform parent, CollectibleId id)
        {
            string resourceName = id switch
            {
                CollectibleId.VinylGolden => "Art/Models/Col_VinilDourado_LoFi",
                CollectibleId.VintageLantern => "Art/Models/Col_LampiaoVintage_LoFi",
                CollectibleId.MasterKey => "Art/Models/Col_ChaveMestra_LoFi",
                CollectibleId.CopperSpatula => "Art/Models/Col_EspatulaCobre_LoFi",
                CollectibleId.GeneticVial => "Art/Models/Col_AmpolaGenetica_LoFi",
                CollectibleId.NeighborhoodLegendPlaque => "Art/Models/Col_PlacaLenda_LoFi",
                _ => null,
            };

            GameObject prefab = !string.IsNullOrEmpty(resourceName) ? Resources.Load<GameObject>(resourceName) : null;
            if (prefab != null)
            {
                GameObject instance = UnityEngine.Object.Instantiate(prefab, parent, false);
                instance.name = "Collectible_" + id;
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
                ApplyUrpGlassAndLiquidTransparency(instance);
                return instance;
            }

            // Fallback limpo caso o .fbx não exista em testes headless
            var fallbackRoot = new GameObject("CollectibleFallback_" + id);
            fallbackRoot.transform.SetParent(parent, false);
            Material gold = LoFiMaterialPalette.GetLit("CollectibleGold_" + id, new Color(0.95f, 0.76f, 0.28f), 0.72f, 0.55f, new Color(0.28f, 0.18f, 0.03f));
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cylinder, "TrophyPlinth", fallbackRoot.transform,
                new Vector3(0f, 0.14f, 0f), new Vector3(0.22f, 0.14f, 0.22f), gold);
            return fallbackRoot;
        }

        /// <summary>
        /// Instancia o Gotejador de Cobre 3D acoplado à borda de um Vaso de Barro (0W, rega automática).
        /// </summary>
        public static GameObject AttachCopperDripperVisual(Transform potRoot)
        {
            if (potRoot == null)
                return null;

            Transform existing = potRoot.Find("CopperDripperAttachment");
            if (existing != null)
                return existing.gameObject;

            var holder = new GameObject("CopperDripperAttachment");
            holder.transform.SetParent(potRoot, false);
            holder.transform.localPosition = new Vector3(0.32f, 0.0f, 0.0f);
            holder.transform.localRotation = Quaternion.identity;

            GameObject prefab = Resources.Load<GameObject>("Art/Models/GotejadorCobre_LoFi");
            if (prefab != null)
            {
                GameObject inst = UnityEngine.Object.Instantiate(prefab, holder.transform, false);
                inst.name = "GotejadorCobre_LoFi";
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                ApplyUrpGlassAndLiquidTransparency(inst);
            }
            else
            {
                Material copper = LoFiMaterialPalette.GetLit("DripperCopper", new Color(0.84f, 0.48f, 0.25f), 0.70f, 0.68f);
                Material glass = LoFiMaterialPalette.GetTransparentLit("DripperGlass", new Color(0.72f, 0.90f, 0.96f, 0.38f), 0.90f);
                LoFiMaterialPalette.CreateStyledPrimitive(PrimitiveType.Cylinder, "DripperPost", holder.transform,
                    new Vector3(0f, 0.24f, 0f), new Vector3(0.08f, 0.24f, 0.08f), copper);
                LoFiMaterialPalette.CreateStyledPrimitive(PrimitiveType.Cylinder, "DripperTank_Glass", holder.transform,
                    new Vector3(0f, 0.50f, 0f), new Vector3(0.16f, 0.12f, 0.16f), glass);
            }

            return holder;
        }

        /// <summary>
        /// Aplica material URP transparente limpo (Ref_UrpLitTransparent via LoFiMaterialPalette)
        /// em qualquer sub-malha cujo nome termine com "_Glass" ou "_Liquid".
        /// </summary>
        public static void ApplyUrpGlassAndLiquidTransparency(GameObject root)
        {
            if (root == null)
                return;

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null)
                    continue;

                bool isGlass = r.name.EndsWith("_Glass", StringComparison.OrdinalIgnoreCase);
                bool isLiquid = !isGlass && r.name.EndsWith("_Liquid", StringComparison.OrdinalIgnoreCase);
                if (!isGlass && !isLiquid)
                    continue;

                Color baseCol = isGlass
                    ? new Color(0.76f, 0.90f, 0.96f, 0.34f)
                    : new Color(0.36f, 0.84f, 0.56f, 0.68f);

                Material currentMat = r.sharedMaterial;
                if (currentMat != null)
                {
                    if (currentMat.HasProperty("_BaseColor"))
                        baseCol = currentMat.GetColor("_BaseColor");
                    else if (currentMat.HasProperty("_Color"))
                        baseCol = currentMat.GetColor("_Color");
                    baseCol.a = isGlass ? 0.34f : 0.68f;
                }

                string cacheKey = (isGlass ? "FbxGlass_" : "FbxLiquid_") + r.name;
                Material transMat = LoFiMaterialPalette.GetTransparentLit(
                    cacheKey,
                    baseCol,
                    smoothness: isGlass ? 0.92f : 0.86f,
                    metallic: isGlass ? 0.05f : 0.02f);

                Material[] mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int m = 0; m < mats.Length; m++)
                    mats[m] = transMat;
                r.sharedMaterials = mats;
            }
        }

        static void BuildPortIndicators(
            Transform parent,
            BasementItemKind kind,
            bool isGhostPreview,
            DetailedFurnitureBuildResult result)
        {
            bool hasIn = false;
            bool hasOut = false;
            bool isCorner = kind == BasementItemKind.ConveyorCorner;

            switch (kind)
            {
                case BasementItemKind.ClayPot:
                case BasementItemKind.CuringRack:
                case BasementItemKind.TerpeneInfuser:
                case BasementItemKind.PackingBench:
                case BasementItemKind.EdiblesKitchen:
                case BasementItemKind.StorageShelf:
                case BasementItemKind.ConveyorStraight:
                case BasementItemKind.ConveyorCorner:
                case BasementItemKind.HopperPuller:
                    hasIn = true;
                    hasOut = true;
                    break;
                case BasementItemKind.CarbonFilter:
                    hasIn = true;
                    hasOut = false;
                    break;
            }

            if (!hasIn && !hasOut)
                return;

            BasementItemSpec spec = BasementCatalog.GetSpec(kind);
            float halfW = spec.BaseWidth * 0.5f;
            float halfD = spec.BaseDepth * 0.5f;

            var portRoot = new GameObject("PortIndicatorRoot");
            portRoot.transform.SetParent(parent, false);
            portRoot.transform.localPosition = Vector3.zero;
            portRoot.transform.localRotation = Quaternion.identity;

            if (hasIn)
            {
                // Porta IN (azul ciano) na traseira local (-Z), apontando para dentro (+Z)
                Material inMat = LoFiMaterialPalette.GetLit(
                    "PortIndicatorInBlue",
                    new Color(0.20f, 0.72f, 1.0f),
                    smoothness: 0.7f,
                    metallic: 0.1f,
                    emission: new Color(0.10f, 0.44f, 0.72f));

                float zIn = -halfD - 0.05f;
                LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cube, "PortInBar", portRoot.transform,
                    new Vector3(0f, 0.07f, zIn - 0.05f), new Vector3(0.24f, 0.04f, 0.07f), inMat);
                GameObject tipIn = LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Cube, "PortInTip", portRoot.transform,
                    new Vector3(0f, 0.07f, zIn + 0.03f), new Vector3(0.14f, 0.04f, 0.14f), inMat);
                tipIn.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            }

            if (hasOut)
            {
                // Porta OUT (âmbar dourado) na frente (+Z) ou à direita (+X) na curva!
                Material outMat = LoFiMaterialPalette.GetLit(
                    "PortIndicatorOutAmber",
                    new Color(1.0f, 0.72f, 0.18f),
                    smoothness: 0.7f,
                    metallic: 0.1f,
                    emission: new Color(0.68f, 0.42f, 0.06f));

                if (isCorner)
                {
                    float xOut = halfW + 0.05f;
                    LoFiMaterialPalette.CreateStyledPrimitive(
                        PrimitiveType.Cube, "PortOutBar", portRoot.transform,
                        new Vector3(xOut - 0.04f, 0.07f, 0f), new Vector3(0.07f, 0.04f, 0.24f), outMat);
                    GameObject tipOut = LoFiMaterialPalette.CreateStyledPrimitive(
                        PrimitiveType.Cube, "PortOutTip", portRoot.transform,
                        new Vector3(xOut + 0.04f, 0.07f, 0f), new Vector3(0.14f, 0.04f, 0.14f), outMat);
                    tipOut.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
                }
                else
                {
                    float zOut = halfD + 0.05f;
                    LoFiMaterialPalette.CreateStyledPrimitive(
                        PrimitiveType.Cube, "PortOutBar", portRoot.transform,
                        new Vector3(0f, 0.07f, zOut - 0.04f), new Vector3(0.24f, 0.04f, 0.07f), outMat);
                    GameObject tipOut = LoFiMaterialPalette.CreateStyledPrimitive(
                        PrimitiveType.Cube, "PortOutTip", portRoot.transform,
                        new Vector3(0f, 0.07f, zOut + 0.04f), new Vector3(0.14f, 0.04f, 0.14f), outMat);
                    tipOut.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
                }
            }

            // Visível imediatamente no ghost; nos móveis colocados começa oculto e acende somente quando IsBuildMode == true!
            portRoot.SetActive(isGhostPreview);
            result.PortIndicatorRoot = portRoot;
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
                BasementItemKind.ConveyorStraight => "Art/Models/EsteiraRoletes_LoFi",
                BasementItemKind.ConveyorCorner => "Art/Models/EsteiraCurva_LoFi",
                BasementItemKind.HopperPuller => "Art/Models/FunilPuxador_LoFi",
                BasementItemKind.CopperDripper => "Art/Models/GotejadorCobre_LoFi",
                BasementItemKind.BasicFan => "Art/Models/VentiladorSimples_LoFi",
                BasementItemKind.IndustrialExhaust => "Art/Models/ExaustorIndustrial_LoFi",
                BasementItemKind.BreakerBox => "Art/Models/QuadroDisjuntor_LoFi",
                _ => null,
            };

            if (string.IsNullOrEmpty(resourceName))
                return false;

            GameObject prefab = Resources.Load<GameObject>(resourceName);
            if (prefab == null)
                return false;

            GameObject instance = UnityEngine.Object.Instantiate(prefab, parent, false);
            instance.name = "BlenderModel_" + kind;
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;

            if (!isGhostPreview)
                ApplyUrpGlassAndLiquidTransparency(instance);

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

            // Esteiras baixas NÃO recebem colisor bloqueante (avatar caminha por cima), apenas trigger fino para clique no Modo Construção!
            bool isWalkOverConveyor = kind == BasementItemKind.ConveyorStraight || kind == BasementItemKind.ConveyorCorner;
            if (isWalkOverConveyor)
            {
                Collider[] existingCols = instance.GetComponentsInChildren<Collider>(true);
                for (int c = 0; c < existingCols.Length; c++)
                {
                    if (Application.isPlaying)
                        UnityEngine.Object.Destroy(existingCols[c]);
                    else
                        UnityEngine.Object.DestroyImmediate(existingCols[c]);
                }

                if (addClickCollider)
                {
                    var triggerBox = instance.AddComponent<BoxCollider>();
                    triggerBox.isTrigger = true;
                    triggerBox.center = new Vector3(0f, 0.08f, 0f);
                    triggerBox.size = new Vector3(0.92f, 0.16f, 0.92f);
                }
            }
            else if (addClickCollider && kind != BasementItemKind.UvGrowLamp)
            {
                // Luminária UV não recebe collider para o clique passar direto para o Vaso embaixo!
                var box = instance.AddComponent<BoxCollider>();
                BasementItemSpec spec = BasementCatalog.GetSpec(kind);
                float h = kind switch
                {
                    BasementItemKind.ClayPot => 0.48f,
                    BasementItemKind.StorageShelf => 1.48f,
                    BasementItemKind.IndustrialExhaust => 1.18f,
                    BasementItemKind.BasicFan => 1.05f,
                    BasementItemKind.HopperPuller => 0.85f,
                    BasementItemKind.CopperDripper => 0.65f,
                    BasementItemKind.BreakerBox => 0.56f,
                    _ => 0.96f,
                };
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
