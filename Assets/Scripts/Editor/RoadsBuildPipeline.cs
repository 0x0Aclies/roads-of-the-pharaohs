using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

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
