using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace JogoIncremental.Editor
{
    /// <summary>
    /// Gerador determinístico e idempotente das cenas Boot e PoraoMarco1 ("O Brinquedo de 30 Segundos").
    /// Garante PanelSettings válido para o UI Toolkit e registra as cenas na Build Settings.
    /// </summary>
    public static class BasementSliceSetup
    {
        public const string ScenesFolder = "Assets/_Game/Scenes";
        public const string UiAssetsFolder = "Assets/_Game/UI";
        public const string UiResourcesFolder = "Assets/_Game/Resources/UI";
        public const string ShaderRefsFolder = "Assets/_Game/Resources/Shaders";
        public const string BootScenePath = ScenesFolder + "/Boot.unity";
        public const string BasementScenePath = ScenesFolder + "/PoraoMarco1.unity";
        public const string PanelSettingsPath = UiAssetsFolder + "/LoFiPanelSettings.asset";
        public const string ResourcesPanelSettingsPath = UiResourcesFolder + "/LoFiPanelSettings.asset";
        public const string UrpLitRefMatPath = ShaderRefsFolder + "/Ref_UrpLit.mat";
        public const string CutawayRefMatPath = ShaderRefsFolder + "/Ref_CutawayLit.mat";

        [MenuItem("Tools/Jogo/Setup/Montar Porao Marco 1")]
        public static void RunMenu()
        {
            EnsureScenesBuilt();
        }

        public static void EnsureScenesBuilt()
        {
            bool prevAuto = SceneSaveGuard.Automatic;
            SceneSaveGuard.Automatic = true;
            try
            {
                SceneSaveGuard.SaveModifiedScenes();
                EnsureFolder("Assets/_Game");
                EnsureFolder(ScenesFolder);
                EnsureFolder(UiAssetsFolder);
                EnsureFolder("Assets/_Game/Resources");
                EnsureFolder(UiResourcesFolder);
                EnsureFolder(ShaderRefsFolder);

                EnsureShaderReferenceMaterials();
                EnsurePanelSettingsAsset();
                BuildBootScene();
                BuildBasementScene();
                ConfigureEditorBuildSettings();

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("[Setup] Cenas Boot.unity e PoraoMarco1.unity montadas e registradas com sucesso.");
            }
            finally
            {
                SceneSaveGuard.Automatic = prevAuto;
            }
        }

        static void EnsureShaderReferenceMaterials()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit != null && AssetDatabase.LoadAssetAtPath<Material>(UrpLitRefMatPath) == null)
                AssetDatabase.CreateAsset(new Material(lit), UrpLitRefMatPath);

            Shader cut = Shader.Find("JogoIncremental/URP/IsometricCutawayLit");
            if (cut != null && AssetDatabase.LoadAssetAtPath<Material>(CutawayRefMatPath) == null)
                AssetDatabase.CreateAsset(new Material(cut), CutawayRefMatPath);
        }

        static PanelSettings EnsurePanelSettingsAsset()
        {
            PanelSettings ps = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (ps == null)
            {
                ps = ScriptableObject.CreateInstance<PanelSettings>();
                ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                ps.referenceResolution = new Vector2Int(1600, 900);
                AssetDatabase.CreateAsset(ps, PanelSettingsPath);
                AssetDatabase.SaveAssets();
            }

            if (AssetDatabase.LoadAssetAtPath<PanelSettings>(ResourcesPanelSettingsPath) == null)
                AssetDatabase.CopyAsset(PanelSettingsPath, ResourcesPanelSettingsPath);

            return ps;
        }

        static void BuildBootScene()
        {
            Scene boot = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var bootGo = new GameObject("Bootstrap");
            bootGo.AddComponent<Bootstrap>();

            var camGo = new GameObject("BootCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.07f, 0.10f);
            camGo.AddComponent<AudioListener>();

            EditorSceneManager.SaveScene(boot, BootScenePath);
        }

        static void BuildBasementScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // IMPORTANTE (Regra de Ouro): NewScene(Single) descarrega assets sem referência; recarregar pelo caminho DEPOIS do NewScene!
            PanelSettings panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);

            // Ambiente noturno chuvoso Lo-Fi
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.20f, 0.21f, 0.28f);

            var dirLightGo = new GameObject("MoonDirectionalLight");
            dirLightGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            var dirLight = dirLightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = new Color(0.58f, 0.68f, 0.88f);
            dirLight.intensity = 0.65f;

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.07f, 0.10f);
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 80f;
            camGo.AddComponent<AudioListener>();

            // Caso o desenvolvedor dê Play direto na cena PoraoMarco1 no Editor, garante Bootstrap presente!
            var fallbackBootGo = new GameObject("SceneBootstrap");
            fallbackBootGo.AddComponent<Bootstrap>();

            var roomGo = new GameObject("BasementRoom");
            var roomCtrl = roomGo.AddComponent<BasementRoomController>();

            var stageGo = new GameObject("MiniSceneModalStage");
            stageGo.transform.SetParent(roomGo.transform, false);
            var stage = stageGo.AddComponent<MiniSceneModalStage>();

            var soRoom = new SerializedObject(roomCtrl);
            soRoom.FindProperty("roomCamera").objectReferenceValue = cam;
            soRoom.FindProperty("modalStage").objectReferenceValue = stage;
            soRoom.ApplyModifiedPropertiesWithoutUndo();

            var hudGo = new GameObject("BasementHUD");
            var uiDoc = hudGo.AddComponent<UIDocument>();
            uiDoc.panelSettings = panelSettings;
            var soDoc = new SerializedObject(uiDoc);
            soDoc.FindProperty("m_PanelSettings").objectReferenceValue = panelSettings;
            soDoc.ApplyModifiedPropertiesWithoutUndo();

            var hudCtrl = hudGo.AddComponent<BasementHudController>();

            var soHud = new SerializedObject(hudCtrl);
            soHud.FindProperty("roomController").objectReferenceValue = roomCtrl;
            soHud.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, BasementScenePath);
        }

        static void ConfigureEditorBuildSettings()
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(BootScenePath, true),
                new EditorBuildSettingsScene(BasementScenePath, true),
            };
        }

        static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath))
                return;
            string parent = Path.GetDirectoryName(assetPath)?.Replace('\\', '/') ?? "Assets";
            string name = Path.GetFileName(assetPath);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
