#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DesktopWindowPrototype.Editor
{
    // Scene generation only recreates prototype assets. The separate Add Drag Handle menu
    // changes the current scene with Undo and leaves saving that scene to the user.
    public static class TransparentWindowPrototype
    {
        public const string Folder = "Assets/TransparentWindowTest";
        public const string ScenePath = Folder + "/TransparentWindowTest.unity";
        private const string ShaderPath = Folder + "/PremultipliedTransparent.shader";

        [MenuItem("Tools/Transparent Window/Create or Reset Test Scene")]
        private static void CreateAndOpenScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            GenerateScene();
            EditorSceneManager.OpenScene(ScenePath);
        }

        // Also usable with -executeMethod DesktopWindowPrototype.Editor.TransparentWindowPrototype.GenerateScene.
        // Additive creation avoids replacing, saving or modifying the currently open game scene.
        public static void GenerateScene()
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            Sprite sprite = CreateSoftCircle();
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (shader == null) throw new InvalidOperationException("Missing prototype shader: " + ShaderPath);
            Material objectMaterial = CreateMaterial("SoftCircle", shader, sprite.texture);
            Material uiMaterial = CreateMaterial("PremultipliedUI", shader, Texture2D.whiteTexture);
            uiMaterial.SetInt("_ZTest", (int)CompareFunction.Always);

            Scene original = SceneManager.GetActiveScene();
            // Batchmode starts with an untitled scene; Unity refuses an additive
            // scene in that case. The isolated batch build may replace that scene.
            NewSceneMode mode = Application.isBatchMode ? NewSceneMode.Single : NewSceneMode.Additive;
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, mode);
            SceneManager.SetActiveScene(scene);
            try
            {
                var cameraObject = new GameObject("Main Camera", typeof(Camera));
                cameraObject.tag = "MainCamera";
                cameraObject.transform.position = new Vector3(0, 0, -10);
                Camera camera = cameraObject.GetComponent<Camera>();
                camera.orthographic = true;
                camera.orthographicSize = 3;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.clear; // Transparent BLACK: RGB = 0, alpha = 0.
                camera.allowHDR = false;
                camera.allowMSAA = false;
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 30;
                UniversalAdditionalCameraData additional = cameraObject.AddComponent<UniversalAdditionalCameraData>();
                additional.renderPostProcessing = false;
                additional.antialiasing = AntialiasingMode.None;
                additional.renderShadows = false;
                additional.requiresColorOption = CameraOverrideOption.Off;
                additional.requiresDepthOption = CameraOverrideOption.Off;

                var window = new GameObject("Transparent Window Controller").AddComponent<TransparentWindowController>();
                window.targetCamera = camera;
                window.alwaysOnTop = true;
                window.transparentBackground = true;
                window.transparencyMode = TransparentWindowController.TransparencyMode.DwmAlpha;

                var colorGrid = window.gameObject.AddComponent<DesktopColorGrid>();
                colorGrid.windowController = window;
                colorGrid.targetCamera = camera;
                colorGrid.debugMaterial = objectMaterial;
                var colorControls = window.gameObject.AddComponent<DesktopColorGridControls>();
                colorControls.colorGrid = colorGrid;
                colorControls.uiMaterial = uiMaterial;

                var spriteObject = new GameObject("Sprite - opaque BLACK core, 50 percent WHITE ring, soft alpha edge");
                spriteObject.transform.position = new Vector3(-0.65f, 0.1f, 0);
                spriteObject.transform.localScale = Vector3.one * 1.45f;
                var renderer = spriteObject.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                renderer.sharedMaterial = objectMaterial;
                renderer.color = Color.white;

                CreateParticles(objectMaterial);
                CreateUI(uiMaterial);
                if (!EditorSceneManager.SaveScene(scene, ScenePath))
                    throw new IOException("Could not save " + ScenePath);
                AssetDatabase.SaveAssets();
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                if (original.IsValid() && original.isLoaded) SceneManager.SetActiveScene(original);
            }
            UnityEngine.Debug.Log("Transparent-window test scene saved: " + ScenePath);
        }

        [MenuItem("Tools/Transparent Window/Configure Minimal Windows Player Settings")]
        public static void ConfigurePlayerSettings()
        {
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 800;
            PlayerSettings.defaultScreenHeight = 600;
            PlayerSettings.defaultIsNativeResolution = false;
            PlayerSettings.resizableWindow = false;
            PlayerSettings.allowFullscreenSwitch = false;
            PlayerSettings.runInBackground = true;
            // Start with SDR Gamma: encoding already-premultiplied RGB from
            // Linear to sRGB can cause bright edges in Windows alpha composition.
            PlayerSettings.colorSpace = ColorSpace.Gamma;
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.allowHDRDisplaySupport = false;
            PlayerSettings.useHDRDisplay = false;
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
            // DWM glass is a first experiment with Unity's legacy DX11 blit path.
            // A flip-model swapchain can ignore the framebuffer alpha; this switch is NOT proof of transparency.
            PlayerSettings.useFlipModelSwapchain = false;

            // GraphicsSettings alone is insufficient: this project has URP overrides at every Quality level.
            int currentQuality = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.antiAliasing = 0;
                ConfigurePipeline(QualitySettings.renderPipeline);
            }
            QualitySettings.SetQualityLevel(currentQuality, false);
            ConfigurePipeline(GraphicsSettings.defaultRenderPipeline);
            AssetDatabase.SaveAssets();
            UnityEngine.Debug.Log("Prototype settings: Windowed 800x600; DX11; flip model OFF; background ON; Gamma; HDR/MSAA OFF; URP alpha output ON. These settings remain saved in the project.");
        }

        private static void ConfigurePipeline(RenderPipelineAsset pipeline)
        {
            if (!(pipeline is UniversalRenderPipelineAsset urp)) return;
            urp.supportsHDR = false;
            urp.msaaSampleCount = 1;
            // In URP 17 this public property is read-only; set its serialized Inspector field.
            // Alpha output protects alpha through post/final-blit passes; the test camera still has post OFF.
            var serialized = new SerializedObject(urp);
            SerializedProperty alpha = serialized.FindProperty("m_AllowPostProcessAlphaOutput");
            if (alpha != null) alpha.boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urp);
        }

        [MenuItem("Tools/Transparent Window/Build Windows x86_64 Test")]
        public static void BuildWindows()
        {
            if (!File.Exists(ScenePath)) GenerateScene();
            ConfigurePlayerSettings();
            string output = Path.GetFullPath("Builds/TransparentWindowPrototype/TransparentWindowPrototype.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            // Explicit scene list excludes SampleScene without changing EditorBuildSettings.
            // Unity still compiles every project script; this only excludes that scene and its objects.
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Transparent-window Windows build failed: " + report.summary.result);
            UnityEngine.Debug.Log("Transparent-window Windows build: " + output);
        }

        private static Sprite CreateSoftCircle()
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float radius = new Vector2((x + 0.5f) / size * 2 - 1, (y + 0.5f) / size * 2 - 1).magnitude;
                    // A black alpha=1 center must COVER the desktop. The white alpha=0.5 ring
                    // must MIX with it. These probes expose black-key cutouts masquerading as alpha.
                    float alpha = radius < 0.55f ? 1 : 0.5f * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.8f, 0.98f, radius)));
                    float rgb = radius < 0.25f ? 0 : 1;
                    pixels[y * size + x] = new Color(rgb, rgb, rgb, alpha);
                }
            texture.SetPixels(pixels);
            texture.Apply();
            string path = Folder + "/SoftCircle.png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Material CreateMaterial(string name, Shader shader, Texture texture)
        {
            string path = Folder + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.mainTexture = texture;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void CreateParticles(Material material)
        {
            var particleObject = new GameObject("Particles - semitransparent fading soft edges");
            particleObject.transform.position = new Vector3(0.85f, -0.1f, 0);
            var particles = particleObject.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.loop = true;
            main.playOnAwake = true;
            main.prewarm = true;
            main.startLifetime = 2.5f;
            main.startSpeed = 0.4f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.38f);
            main.startColor = new Color(1, 0.55f, 0.1f, 0.7f);
            main.gravityModifier = 0;
            main.maxParticles = 60;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            var emission = particles.emission;
            emission.rateOverTime = 12;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.3f;
            var color = particles.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.15f), new GradientAlphaKey(0, 1) });
            color.color = gradient;
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sortingOrder = 1;
        }

        private static void CreateUI(Material material)
        {
            var canvasObject = new GameObject("UI - small label, rest of window remains empty", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(800, 600);
            var panelObject = new GameObject("Image - 35 percent alpha", typeof(RectTransform), typeof(Image));
            panelObject.transform.SetParent(canvasObject.transform, false);
            var panelRect = panelObject.GetComponent<RectTransform>();
            panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0.2f);
            panelRect.sizeDelta = new Vector2(300, 44);
            var image = panelObject.GetComponent<Image>();
            image.material = material;
            image.color = new Color(0.12f, 0.18f, 0.24f, 0.35f);
            image.raycastTarget = false;
            var textObject = new GameObject("Text", typeof(RectTransform), typeof(Text));
            textObject.transform.SetParent(panelObject.transform, false);
            var rect = textObject.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var text = textObject.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 16;
            text.alignment = TextAnchor.MiddleCenter;
            text.text = "Black core / 50% white ring / UI";
            text.color = Color.white;
            text.material = material;
            text.raycastTarget = false;
            EnsureUIInput(SceneManager.GetActiveScene(), false);
            CreateDragHandle(canvasObject.GetComponent<Canvas>(), material, false);
        }

        [MenuItem("Tools/Transparent Window/Add Drag Handle To Current Scene")]
        private static void AddDragHandleToCurrentScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded) return;
            // Additive edit: never reset, save or reopen the scene containing the user's buttons.
            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Add window drag handle");
            Canvas canvas = SceneComponents<Canvas>(scene).FirstOrDefault(c =>
                c.isActiveAndEnabled && c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay);
            if (canvas == null)
            {
                var canvasObject = new GameObject("Window Drag UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                SceneManager.MoveGameObjectToScene(canvasObject, scene);
                canvas = canvasObject.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                var scaler = canvasObject.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(800, 600);
                Undo.RegisterCreatedObjectUndo(canvasObject, "Create drag Canvas");
            }
            if (canvas.GetComponent<GraphicRaycaster>() == null)
                Undo.AddComponent<GraphicRaycaster>(canvas.gameObject);
            EnsureUIInput(scene, true);
            var existing = SceneComponents<WindowDragHandle>(scene).FirstOrDefault(h => h.gameObject.activeInHierarchy);
            WindowDragHandle handle = existing != null ? existing : CreateDragHandle(canvas,
                AssetDatabase.LoadAssetAtPath<Material>(Folder + "/PremultipliedUI.mat"), true);
            Selection.activeGameObject = handle.gameObject;
            EditorSceneManager.MarkSceneDirty(scene);
            Undo.CollapseUndoOperations(undoGroup);
        }

        private static System.Collections.Generic.IEnumerable<T> SceneComponents<T>(Scene scene) where T : Component
            => scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true));

        private static void EnsureUIInput(Scene scene, bool undo)
        {
            EventSystem eventSystem = SceneComponents<EventSystem>(scene).FirstOrDefault(e => e.isActiveAndEnabled);
            if (eventSystem == null)
            {
                var eventObject = new GameObject("EventSystem", typeof(EventSystem));
                SceneManager.MoveGameObjectToScene(eventObject, scene);
                eventSystem = eventObject.GetComponent<EventSystem>();
                if (undo) Undo.RegisterCreatedObjectUndo(eventObject, "Create EventSystem");
            }
            // Preserve an existing module and its custom action bindings.
            if (eventSystem.GetComponent<InputSystemUIInputModule>() != null) return;
            if (eventSystem.GetComponent<BaseInputModule>() != null)
            {
                UnityEngine.Debug.LogWarning("Existing UI input module preserved. This project uses the new Input System; check that the module supports it.", eventSystem);
                return;
            }
            InputSystemUIInputModule module = undo
                ? Undo.AddComponent<InputSystemUIInputModule>(eventSystem.gameObject)
                : eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
            // Use the package's persistent asset/subassets, not transient references made by
            // AssignDefaultActions(): the generated scene must retain its bindings after reload/build.
            const string path = "Packages/com.unity.inputsystem/InputSystem/Runtime/Plugins/PlayerInput/DefaultInputActions.inputactions";
            module.actionsAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(path);
            InputActionReference[] references = AssetDatabase.LoadAllAssetsAtPath(path).OfType<InputActionReference>().ToArray();
            InputActionReference UIAction(string name) => references.FirstOrDefault(r =>
                r.action != null && r.action.actionMap.name == "UI" && r.action.name == name);
            module.point = UIAction("Point");
            module.leftClick = UIAction("Click");
            module.rightClick = UIAction("RightClick");
            module.middleClick = UIAction("MiddleClick");
            module.scrollWheel = UIAction("ScrollWheel");
            module.move = UIAction("Navigate");
            module.submit = UIAction("Submit");
            module.cancel = UIAction("Cancel");
        }

        private static WindowDragHandle CreateDragHandle(Canvas canvas, Material material, bool undo)
        {
            // A separate small grip leaves Button pointer-down/click events untouched.
            var handleObject = new GameObject("Drag Handle", typeof(RectTransform), typeof(Image), typeof(WindowDragHandle));
            handleObject.transform.SetParent(canvas.transform, false);
            var rect = handleObject.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 98f);
            rect.sizeDelta = new Vector2(180, 28);
            var image = handleObject.GetComponent<Image>();
            image.color = new Color(0.2f, 0.28f, 0.34f, 0.85f);
            image.raycastTarget = true;
            if (material != null) image.material = material;
            var handle = handleObject.GetComponent<WindowDragHandle>();
            handle.windowController = SceneComponents<TransparentWindowController>(canvas.gameObject.scene).FirstOrDefault();
            var labelObject = new GameObject("Drag Label", typeof(RectTransform), typeof(Text));
            labelObject.transform.SetParent(handleObject.transform, false);
            var labelRect = labelObject.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
            var label = labelObject.GetComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 15;
            label.alignment = TextAnchor.MiddleCenter;
            label.text = "Drag window";
            label.color = Color.white;
            label.raycastTarget = false;
            if (material != null) label.material = material;
            if (undo) Undo.RegisterCreatedObjectUndo(handleObject, "Create window drag handle");
            return handle;
        }
    }
}
#endif
