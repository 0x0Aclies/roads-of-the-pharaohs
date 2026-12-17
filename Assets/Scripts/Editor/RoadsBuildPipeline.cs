using System;
using System.IO;
using System.Linq;
using Game.Presentation.UnityRuntime;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.U2D;
using Object = UnityEngine.Object;

namespace RoadsOfThePharaohs.Editor
{
    /// <summary>
    /// Standalone build pipeline for Roads of the Pharaohs (CSC-317).
    /// Creates Assets/Scenes/RoadsOfThePharaohs.unity and builds Windows x64 + Android ARM64 into builds/.
    /// </summary>
    public static class RoadsBuildPipeline
    {
        public const string ScenePath = "Assets/Scenes/RoadsOfThePharaohs.unity";
        public const string WindowsOutput = "builds/Windows/RoadsOfThePharaohs.exe";
        public const string AndroidOutput = "builds/Android/RoadsOfThePharaohs.apk";

        [MenuItem("Build/Roads of the Pharaohs/Create or Update Scene")]
        public static void CreateOrUpdateScene()
        {
            ConfigureAudioImports();
            RenderMilitaryCardArtIfMissing();
            ConfigureCardArtAndCatalog();
            EnsureSeatedPlayerAnimator();

            string sceneDir = Path.GetDirectoryName(ScenePath);
            if (!string.IsNullOrEmpty(sceneDir) && !Directory.Exists(sceneDir))
            {
                Directory.CreateDirectory(sceneDir);
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("RoadsOfThePharaohsRoot");
            root.AddComponent<RoadsOfThePharaohsGame>();

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.66f, 0.82f, 0.94f, 1f);
            cam.nearClipPlane = 0.25f;
            cam.farClipPlane = 800f;
            cam.fieldOfView = 58f;
            camGo.transform.position = new Vector3(-24f, 8f, -12f);
            camGo.transform.LookAt(new Vector3(-16f, 2f, 10f));
            camGo.AddComponent<AudioListener>();

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.62f, 0.56f, 0.48f);

            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[RoadsBuildPipeline] Scene saved={saved} at {ScenePath}");
            if (!saved) throw new InvalidOperationException($"Failed to save {ScenePath}");
        }

        [MenuItem("Build/Roads of the Pharaohs/Build All Platforms")]
        public static void BuildAllPlatforms()
        {
            CreateOrUpdateScene();
            bool winOk = ExecuteWindowsBuild();
            bool andOk = ExecuteAndroidBuild();
            if (Application.isBatchMode)
            {
                EditorApplication.Exit((winOk && andOk) ? 0 : 1);
            }
        }

        private static bool ExecuteWindowsBuild()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(WindowsOutput));
            EditorUserBuildSettings.selectedBuildTargetGroup = BuildTargetGroup.Standalone;
            EditorUserBuildSettings.selectedStandaloneTarget = BuildTarget.StandaloneWindows64;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = WindowsOutput,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None
            });
            Debug.Log($"[RoadsBuildPipeline] Windows result={report.summary.result}, time={report.summary.totalTime.TotalSeconds:F1}s, size={report.summary.totalSize}, errors={report.summary.totalErrors}");
            return report.summary.result == BuildResult.Succeeded;
        }

        private static bool ExecuteAndroidBuild()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(AndroidOutput));

            string sdkRoot = Environment.GetEnvironmentVariable("ANDROID_SDK_ROOT");
            if (!string.IsNullOrEmpty(sdkRoot))
            {
                EditorPrefs.SetString("AndroidSdkRoot", sdkRoot);
                EditorPrefs.SetBool("SdkUseEmbedded", false);
            }

            string ndkRoot = Environment.GetEnvironmentVariable("ANDROID_NDK_ROOT");
            if (!string.IsNullOrEmpty(ndkRoot))
            {
                EditorPrefs.SetString("AndroidNdkRootR23B", ndkRoot);
                EditorPrefs.SetString("AndroidNdkRoot", ndkRoot);
                EditorPrefs.SetBool("NdkUseEmbedded", false);
            }

            string jdkRoot = Environment.GetEnvironmentVariable("UNITY_JDK_PATH");
            if (!string.IsNullOrEmpty(jdkRoot))
            {
                EditorPrefs.SetString("Jdk11Path", jdkRoot);
                EditorPrefs.SetString("JdkPath", jdkRoot);
                EditorPrefs.SetBool("JdkUseEmbedded", true);
            }

            EditorUserBuildSettings.selectedBuildTargetGroup = BuildTargetGroup.Android;
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
            PlayerSettings.Android.useCustomKeystore = false;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.Android, ManagedStrippingLevel.Medium);

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = AndroidOutput,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None
            });
            Debug.Log($"[RoadsBuildPipeline] Android result={report.summary.result}, time={report.summary.totalTime.TotalSeconds:F1}s, size={report.summary.totalSize}, errors={report.summary.totalErrors}");
            return report.summary.result == BuildResult.Succeeded;
        }

        private static void ConfigureAudioImports()
        {
            const string audioRoot = "Assets/Resources/Audio";
            if (!Directory.Exists(audioRoot)) return;
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { audioRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = AssetImporter.GetAtPath(path) as AudioImporter;
                if (imp == null) continue;
                string norm = path.Replace('\\', '/');
                bool loop = norm.Contains("/Music/") || norm.Contains("/Ambience/") || norm.Contains("/Water/") || norm.Contains("/Settlement/");
                var s = imp.defaultSampleSettings;
                var targetLoad = loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                float q = loop ? 0.50f : 0.60f;
                if (s.loadType != targetLoad || s.compressionFormat != AudioCompressionFormat.Vorbis || Mathf.Abs(s.quality - q) > 0.02f)
                {
                    s.loadType = targetLoad;
                    s.compressionFormat = AudioCompressionFormat.Vorbis;
                    s.quality = q;
                    imp.defaultSampleSettings = s;
                    imp.SaveAndReimport();
                }
            }
        }

        [MenuItem("Build/Roads of the Pharaohs/Render Missing Card Art")]
        public static void RenderMilitaryCardArtMenu()
        {
            RenderMilitaryCardArtIfMissing();
            ConfigureCardArtAndCatalog();
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static void RenderMilitaryCardArtIfMissing()
        {
            const string missionPath = "Assets/Resources/CardArt/Missions/mission_military_reinforcement.png";
            const string cargoPath = "Assets/Resources/CardArt/Cargo/cargo_military.png";
            if (File.Exists(missionPath) && new FileInfo(missionPath).Length > 4096 &&
                File.Exists(cargoPath) && new FileInfo(cargoPath).Length > 4096)
            {
                return;
            }

            var catalog = VisualAssetCatalog.Instance;
            if (catalog == null)
            {
                Debug.LogWarning("[RoadsBuildPipeline] VisualAssetCatalog missing; skipping 3D card diorama render.");
                return;
            }

            Scene tempScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("TempStudioRoot");
            RenderSettings.fog = false;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.84f, 0.78f, 0.68f);

            var sunGo = new GameObject("StudioSun");
            sunGo.transform.SetParent(root.transform, false);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.93f, 0.80f);
            sun.intensity = 1.15f;
            sun.transform.rotation = Quaternion.Euler(40f, 30f, 0f);

            var fillGo = new GameObject("StudioFillLight");
            fillGo.transform.SetParent(root.transform, false);
            var fillLight = fillGo.AddComponent<Light>();
            fillLight.type = LightType.Directional;
            fillLight.color = new Color(0.95f, 0.88f, 0.74f);
            fillLight.intensity = 0.45f;
            fillLight.transform.rotation = Quaternion.Euler(28f, -140f, 0f);

            var camGo = new GameObject("StudioCam");
            camGo.transform.SetParent(root.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 400f;

            // Warmup render so URP initializes scene lights cleanly before capturing textures
            RenderCameraToPng(cam, cargoPath + ".warmup", 64, 64);
            if (File.Exists(cargoPath + ".warmup")) File.Delete(cargoPath + ".warmup");

            // 1. Cargo: Military Supplies (Shield, bronze sword, staff, and supply crate on warm sandstone)
            if (!File.Exists(cargoPath) || new FileInfo(cargoPath).Length <= 4096)
            {
                var stage = new GameObject("CargoMilitaryStage");
                stage.transform.SetParent(root.transform, false);

                var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.transform.SetParent(stage.transform, false);
                floor.transform.position = new Vector3(0f, -0.25f, 0f);
                floor.transform.localScale = new Vector3(30f, 0.5f, 30f);
                floor.GetComponent<Renderer>().sharedMaterial = CreateStudioMaterial(new Color(0.84f, 0.72f, 0.52f), catalog.sandDiffuse, 0.12f);

                var props = new GameObject("MilitaryProps");
                props.transform.SetParent(stage.transform, false);
                SpawnStudioPrefab(catalog.crateWood, props.transform, new Vector3(-0.35f, 0f, 0.18f), Quaternion.Euler(0f, 24f, 0f), 0.65f, null);
                SpawnStudioPrefab(catalog.shield, props.transform, new Vector3(0.32f, 0.38f, -0.18f), Quaternion.Euler(-14f, 152f, 0f), 0.72f, new Color(0.72f, 0.52f, 0.22f), forceTint: true);
                SpawnStudioPrefab(catalog.sword, props.transform, new Vector3(0.02f, 0.42f, -0.32f), Quaternion.Euler(14f, 14f, -38f), 0.85f, new Color(0.88f, 0.72f, 0.32f), forceTint: true);
                SpawnStudioPrefab(catalog.staff, props.transform, new Vector3(0.45f, 0.46f, 0.22f), Quaternion.Euler(6f, 0f, 14f), 0.75f, new Color(0.48f, 0.30f, 0.15f), forceTint: true);

                Bounds pb = ComputeStudioBounds(props);
                float dist = Mathf.Max(2.2f, pb.size.magnitude * 1.25f);
                cam.backgroundColor = new Color(0.89f, 0.80f, 0.63f, 1f);
                cam.fieldOfView = 34f;
                camGo.transform.position = pb.center + new Vector3(dist * 0.22f, dist * 0.26f, -dist);
                camGo.transform.LookAt(pb.center);
                RenderCameraToPng(cam, cargoPath, 256, 256);
                Object.DestroyImmediate(stage);
            }

            // 2. Mission: Military Reinforcement (Egyptian Felucca carrying armed soldiers toward Nile fortress)
            if (!File.Exists(missionPath) || new FileInfo(missionPath).Length <= 4096)
            {
                var stage = new GameObject("MissionMilitaryStage");
                stage.transform.SetParent(root.transform, false);

                var water = GameObject.CreatePrimitive(PrimitiveType.Cube);
                water.transform.SetParent(stage.transform, false);
                water.transform.position = new Vector3(0f, -0.25f, 12f);
                water.transform.localScale = new Vector3(160f, 0.5f, 160f);
                water.GetComponent<Renderer>().sharedMaterial = CreateStudioMaterial(new Color(0.16f, 0.46f, 0.58f), null, 0.45f);

                var bank = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bank.transform.SetParent(stage.transform, false);
                bank.transform.position = new Vector3(-2f, 0.55f, 28f);
                bank.transform.localScale = new Vector3(260f, 1.8f, 26f);
                bank.GetComponent<Renderer>().sharedMaterial = CreateStudioMaterial(new Color(0.86f, 0.74f, 0.52f), catalog.sandDiffuse, 0.12f);

                SpawnStudioPrefab(catalog.egyptianTemple ?? catalog.buildingCastle, stage.transform, new Vector3(-8f, 1.45f, 22f), Quaternion.Euler(0f, 155f, 0f), 1.35f, new Color(0.86f, 0.74f, 0.50f));
                SpawnStudioPrefab(catalog.palmStraight, stage.transform, new Vector3(5.5f, 1.45f, 21f), Quaternion.Euler(0f, 25f, 0f), 1.5f, new Color(0.30f, 0.56f, 0.24f));

                var boatGo = SpawnStudioPrefab(catalog.riverBoat ?? catalog.nileFelucca, stage.transform, new Vector3(0.2f, 0.08f, 0.0f), Quaternion.Euler(0f, -35f, 0f), 1.0f, new Color(0.56f, 0.36f, 0.18f));
                Bounds boatBounds = ComputeStudioBounds(boatGo);
                float deckY = boatBounds.min.y + boatBounds.size.y * 0.24f;
                for (int i = 0; i < 4; i++)
                {
                    float sx = (i % 2 == 0) ? -0.52f : 0.52f;
                    float sz = -0.35f + (i / 2) * 0.90f;
                    SpawnStudioSoldier(catalog, boatGo.transform, new Vector3(sx, Mathf.Max(0.30f, deckY * 0.70f), sz), 1.18f);
                }

                Bounds focusBounds = ComputeStudioBounds(boatGo);
                Vector3 center = focusBounds.center + new Vector3(-0.3f, 0.85f, 1.2f);
                float dist = Mathf.Max(6.4f, focusBounds.size.magnitude * 0.78f);

                cam.backgroundColor = new Color(0.90f, 0.82f, 0.65f, 1f);
                cam.fieldOfView = 40f;
                camGo.transform.position = center + new Vector3(dist * 0.72f, dist * 0.34f, -dist * 0.68f);
                camGo.transform.LookAt(center);
                RenderCameraToPng(cam, missionPath, 512, 320);
                Object.DestroyImmediate(stage);
            }

            Object.DestroyImmediate(root);
            Debug.Log("[RoadsBuildPipeline] Rendered offline 3D military card illustrations cleanly.");
        }

        private static GameObject SpawnStudioPrefab(GameObject prefab, Transform parent, Vector3 pos, Quaternion rot, float scale, Color? fallbackTint, bool forceTint = false)
        {
            GameObject go = prefab != null ? Object.Instantiate(prefab, parent) : GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = Vector3.one * scale;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    bool needsReplace = forceTint || m == null || m.shader == null ||
                        m.shader.name == "Standard" ||
                        m.shader.name.Contains("MobileCivilizationLit") ||
                        m.shader.name.Contains("Error");
                    if (needsReplace)
                    {
                        Texture2D tex = m != null ? ((m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null) ?? m.mainTexture) as Texture2D : null;
                        Color c = forceTint && fallbackTint.HasValue
                            ? fallbackTint.Value
                            : (m != null && m.HasProperty("_Color") && m.color != Color.white
                                ? m.color
                                : (fallbackTint ?? new Color(0.84f, 0.72f, 0.50f)));
                        mats[i] = CreateStudioMaterial(c, tex, forceTint ? 0.45f : 0.20f);
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = mats;
            }
            return go;
        }

        private static void SpawnStudioSoldier(VisualAssetCatalog catalog, Transform parent, Vector3 pos, float scale)
        {
            var soldier = SpawnStudioPrefab(catalog.citizenMaleWorker, parent, pos, Quaternion.identity, scale, new Color(0.85f, 0.76f, 0.60f));
            if (catalog.shield != null)
            {
                SpawnStudioPrefab(catalog.shield, soldier.transform, new Vector3(-0.34f, 0.92f, 0.20f), Quaternion.Euler(0f, 90f, 0f), 0.55f, new Color(0.68f, 0.48f, 0.20f), forceTint: true);
            }
            if (catalog.sword != null)
            {
                SpawnStudioPrefab(catalog.sword, soldier.transform, new Vector3(0.32f, 0.96f, 0.18f), Quaternion.Euler(20f, 0f, -15f), 0.55f, new Color(0.84f, 0.68f, 0.30f), forceTint: true);
            }
        }

        private static Bounds ComputeStudioBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            Bounds b = new Bounds(go.transform.position, Vector3.one);
            bool any = false;
            foreach (var r in renderers)
            {
                if (r == null) continue;
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }

        private static Material CreateStudioMaterial(Color color, Texture2D tex, float smoothness)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                            ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                            ?? Shader.Find("Standard");
            var mat = shader != null ? new Material(shader) : new Material(VisualAssetCatalog.Instance.sandstoneMaterial);
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (tex != null)
            {
                mat.mainTexture = tex;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            }
            return mat;
        }

        private static void RenderCameraToPng(Camera cam, string filePath, int width, int height)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(filePath));
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            cam.targetTexture = rt;
            RenderTexture.active = rt;
            cam.Render();
            cam.Render();
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            cam.targetTexture = null;
            RenderTexture.active = null;
            File.WriteAllBytes(filePath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(rt);
        }

        private static void ConfigureCardArtAndCatalog()
        {
            const string cardArtRoot = "Assets/Resources/CardArt";
            if (!Directory.Exists(cardArtRoot)) return;

            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            string[] pngFiles = Directory.GetFiles(cardArtRoot, "*.png", SearchOption.AllDirectories);
            for (int i = 0; i < pngFiles.Length; i++)
            {
                string assetPath = pngFiles[i].Replace('\\', '/');
                var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (imp == null) continue;

                int maxSize = assetPath.Contains("/Cargo/") ? 256 : 512;
                bool dirty = false;

                if (imp.textureType != TextureImporterType.Sprite) { imp.textureType = TextureImporterType.Sprite; dirty = true; }
                if (imp.spriteImportMode != SpriteImportMode.Single) { imp.spriteImportMode = SpriteImportMode.Single; dirty = true; }
                if (imp.mipmapEnabled) { imp.mipmapEnabled = false; dirty = true; }
                if (!imp.alphaIsTransparency) { imp.alphaIsTransparency = true; dirty = true; }
                if (imp.filterMode != FilterMode.Bilinear) { imp.filterMode = FilterMode.Bilinear; dirty = true; }
                if (imp.wrapMode != TextureWrapMode.Clamp) { imp.wrapMode = TextureWrapMode.Clamp; dirty = true; }
                if (imp.maxTextureSize != maxSize) { imp.maxTextureSize = maxSize; dirty = true; }

                var androidSettings = imp.GetPlatformTextureSettings("Android");
                if (!androidSettings.overridden || androidSettings.maxTextureSize != maxSize || androidSettings.format != TextureImporterFormat.ASTC_6x6)
                {
                    androidSettings.name = "Android";
                    androidSettings.overridden = true;
                    androidSettings.maxTextureSize = maxSize;
                    androidSettings.format = TextureImporterFormat.ASTC_6x6;
                    androidSettings.compressionQuality = 50;
                    imp.SetPlatformTextureSettings(androidSettings);
                    dirty = true;
                }

                var standaloneSettings = imp.GetPlatformTextureSettings("Standalone");
                if (!standaloneSettings.overridden || standaloneSettings.maxTextureSize != maxSize || standaloneSettings.format != TextureImporterFormat.DXT5)
                {
                    standaloneSettings.name = "Standalone";
                    standaloneSettings.overridden = true;
                    standaloneSettings.maxTextureSize = maxSize;
                    standaloneSettings.format = TextureImporterFormat.DXT5;
                    standaloneSettings.compressionQuality = 50;
                    imp.SetPlatformTextureSettings(standaloneSettings);
                    dirty = true;
                }

                if (dirty) imp.SaveAndReimport();
            }

            const string catalogPath = "Assets/Resources/CardVisualCatalog.asset";
            var catalog = AssetDatabase.LoadAssetAtPath<CardVisualCatalog>(catalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<CardVisualCatalog>();
                AssetDatabase.CreateAsset(catalog, catalogPath);
            }

            catalog.merchantGrain = LoadCardSprite("Merchants/merchant_grain.png");
            catalog.merchantLivestock = LoadCardSprite("Merchants/merchant_livestock.png");
            catalog.merchantTimberCopper = LoadCardSprite("Merchants/merchant_timber_copper.png");
            catalog.merchantGeneral = LoadCardSprite("Merchants/merchant_general.png");

            catalog.missionGrainDelivery = LoadCardSprite("Missions/mission_grain_delivery.png");
            catalog.missionLivestockTransport = LoadCardSprite("Missions/mission_livestock_transport.png");
            catalog.missionTimberCopper = LoadCardSprite("Missions/mission_timber_copper.png");
            catalog.missionMilitaryReinforcement = LoadCardSprite("Missions/mission_military_reinforcement.png");
            catalog.missionUrgentDelivery = LoadCardSprite("Missions/mission_urgent_delivery.png");
            catalog.missionMarketProcurement = LoadCardSprite("Missions/mission_market_procurement.png");

            catalog.cargoGrain = LoadCardSprite("Cargo/cargo_grain.png");
            catalog.cargoTimber = LoadCardSprite("Cargo/cargo_timber.png");
            catalog.cargoCopper = LoadCardSprite("Cargo/cargo_copper.png");
            catalog.cargoGoats = LoadCardSprite("Cargo/cargo_goats.png");
            catalog.cargoCattle = LoadCardSprite("Cargo/cargo_cattle.png");
            catalog.cargoMilitary = LoadCardSprite("Cargo/cargo_military.png");

            catalog.cityEdfu = LoadCardSprite("Cities/city_edfu.png");
            catalog.cityThebes = LoadCardSprite("Cities/city_thebes.png");
            catalog.cityAbydos = LoadCardSprite("Cities/city_abydos.png");
            catalog.cityMemphis = LoadCardSprite("Cities/city_memphis.png");

            EditorUtility.SetDirty(catalog);

            // Configure mobile-optimized SpriteAtlas packing all CardArt sprites cleanly
            const string atlasPath = "Assets/Resources/CardArt/CardArtAtlas.spriteatlas";
            var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(atlasPath);
            if (atlas == null)
            {
                atlas = new SpriteAtlas();
                AssetDatabase.CreateAsset(atlas, atlasPath);
            }
            atlas.SetIncludeInBuild(true);
            atlas.SetPackingSettings(new SpriteAtlasPackingSettings
            {
                blockOffset = 1,
                padding = 4,
                enableRotation = false,
                enableTightPacking = false
            });
            atlas.SetTextureSettings(new SpriteAtlasTextureSettings
            {
                readable = false,
                generateMipMaps = false,
                sRGB = true,
                filterMode = FilterMode.Bilinear
            });
            atlas.SetPlatformSettings(new TextureImporterPlatformSettings
            {
                name = "Android",
                overridden = true,
                maxTextureSize = 2048,
                format = TextureImporterFormat.ASTC_6x6,
                compressionQuality = 50
            });
            var existingPackables = atlas.GetPackables();
            if (existingPackables != null && existingPackables.Length > 0)
            {
                atlas.Remove(existingPackables);
            }
            var cardArtFolder = AssetDatabase.LoadAssetAtPath<Object>(cardArtRoot);
            if (cardArtFolder != null)
            {
                atlas.Add(new[] { cardArtFolder });
            }
            EditorUtility.SetDirty(atlas);
            AssetDatabase.SaveAssets();
            SpriteAtlasUtility.PackAllAtlases(BuildTarget.Android);

            Debug.Log($"[RoadsBuildPipeline] CardVisualCatalog updated with {catalog.CountLoadedSprites()}/20 sprites");
        }

        private static Sprite LoadCardSprite(string relativePng)
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Resources/CardArt/{relativePng}");
        }

        private static void EnsureSeatedPlayerAnimator()
        {
            const string targetCtrl = "Assets/Resources/MerchantPlayerAnimator.controller";
            const string charFbx = "Assets/Characters/Quaternius/CitizenMale_Linen.fbx";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(targetCtrl);
            if (controller == null || controller.layers.Length == 0) return;

            if (!controller.parameters.Any(p => p.name == "IsSeated"))
            {
                controller.AddParameter("IsSeated", AnimatorControllerParameterType.Bool);
            }
            AnimationClip sitClip = AssetDatabase.LoadAllAssetsAtPath(charFbx)
                .OfType<AnimationClip>()
                .FirstOrDefault(c => c.name.IndexOf("Man_Sitting", StringComparison.OrdinalIgnoreCase) >= 0);
            if (sitClip == null) return;

            var sm = controller.layers[0].stateMachine;
            var sitState = sm.states.Cast<ChildAnimatorState?>().FirstOrDefault(s => s.HasValue && s.Value.state.name == "Sit")?.state ?? sm.AddState("Sit");
            sitState.motion = sitClip;
            if (!sm.anyStateTransitions.Any(t => t.destinationState == sitState))
            {
                var tEnter = sm.AddAnyStateTransition(sitState);
                tEnter.hasExitTime = false; tEnter.duration = 0.12f; tEnter.canTransitionToSelf = false;
                tEnter.AddCondition(AnimatorConditionMode.If, 0f, "IsSeated");
            }
            var idle = sm.defaultState ?? sm.states.Select(s => s.state).FirstOrDefault(s => s.name == "Idle");
            if (idle != null && !sitState.transitions.Any(t => t.destinationState == idle))
            {
                var tExit = sitState.AddTransition(idle);
                tExit.hasExitTime = false; tExit.duration = 0.12f;
                tExit.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsSeated");
            }
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
        }
    }
}
