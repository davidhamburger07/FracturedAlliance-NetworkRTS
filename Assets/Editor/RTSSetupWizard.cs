using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using FracturedAlliance.RTS;
#if FUSION2
using Fusion;
#endif
using Debug = UnityEngine.Debug;

namespace FracturedAlliance.RTS.Editor
{
    [InitializeOnLoad]
    public static class RTSAutoStartup
    {
        private const string ShownKey = "FracturedAlliance_RTS_WizardShown_v1";

        static RTSAutoStartup()
        {
            EditorApplication.delayCall += () =>
            {
                EnsureFusionDefineIfInstalled();

                if (!Application.isBatchMode && !SessionState.GetBool(ShownKey, false))
                {
                    SessionState.SetBool(ShownKey, true);
                    RTSSetupWizard.ShowWindow();
                }
            };
        }

        public static bool IsFusionAssemblyInstalled()
        {
            return AppDomain.CurrentDomain.GetAssemblies()
                .Any(a => a.GetName().Name.Equals("Fusion.Runtime", StringComparison.OrdinalIgnoreCase));
        }

        public static void EnsureFusionDefineIfInstalled()
        {
            if (!IsFusionAssemblyInstalled())
                return;

            var group = EditorUserBuildSettings.selectedBuildTargetGroup;
            if (group == BuildTargetGroup.Unknown)
                group = BuildTargetGroup.Standalone;

            string defines = PlayerSettings.GetScriptingDefineSymbolsForGroup(group);
            var list = defines.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).ToList();
            if (!list.Contains("FUSION2"))
            {
                list.Add("FUSION2");
                PlayerSettings.SetScriptingDefineSymbolsForGroup(group, string.Join(";", list));
                Debug.Log("[Fractured Alliance] Detected Fusion.Runtime and added FUSION2 scripting define symbol.");
            }
        }
    }

    public class RTSSetupWizard : EditorWindow
    {
        private const string ScenePath = "Assets/Scenes/RTSArena.unity";
        private const string PrefabPath = "Assets/Prefabs/RTSUnit.prefab";
        private const string BuildExeRelativePath = "Builds/FracturedAllianceRTS.exe";

        [MenuItem("Fractured Alliance/Setup Wizard")]
        public static void ShowWindow()
        {
            var win = GetWindow<RTSSetupWizard>("Fractured Alliance RTS Setup");
            win.minSize = new Vector2(460, 420);
            win.Show();
        }

        private void OnGUI()
        {
            GUILayout.Space(10);
            EditorGUILayout.LabelField("Fractured Alliance — Network RTS (Photon Fusion 2)", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Follow these quick steps to get the 2-window Photon Fusion 2 RTS running and ready to record.",
                MessageType.Info);

            GUILayout.Space(8);

            // Step 1: Photon Fusion 2 SDK
            bool fusionInstalled = RTSAutoStartup.IsFusionAssemblyInstalled();
#if FUSION2
            bool fusionDefineActive = true;
#else
            bool fusionDefineActive = false;
#endif
            DrawStepHeader("Step 1: Import Photon Fusion 2 SDK", fusionInstalled && fusionDefineActive);
            if (!fusionInstalled)
            {
                EditorGUILayout.LabelField(
                    "Download the free Photon Fusion 2 SDK (.unitypackage) from Photon Dashboard or Unity Asset Store, " +
                    "then import it via Assets > Import Package > Custom Package.",
                    EditorStyles.wordWrappedLabel);

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Open Photon Dashboard (Download & App ID)"))
                    Application.OpenURL("https://dashboard.photonengine.com/");
                if (GUILayout.Button("Open Fusion 2 Docs"))
                    Application.OpenURL("https://doc.photonengine.com/fusion/current/getting-started/sdk-download");
                EditorGUILayout.EndHorizontal();
            }
            else if (!fusionDefineActive)
            {
                EditorGUILayout.LabelField("Fusion 2 detected — enabling FUSION2 symbol...", EditorStyles.wordWrappedLabel);
                if (GUILayout.Button("Enable FUSION2 Define"))
                    RTSAutoStartup.EnsureFusionDefineIfInstalled();
            }
            else
            {
                EditorGUILayout.LabelField("Photon Fusion 2 SDK is installed and active.", EditorStyles.miniLabel);
            }

            GUILayout.Space(10);

            // Step 2: Photon App ID
            bool hasAppId = CheckFusionAppIdConfigured();
            DrawStepHeader("Step 2: Configure Photon Fusion 2 App ID", hasAppId);
            if (!hasAppId)
            {
                EditorGUILayout.LabelField(
                    "Create a free Fusion 2 App in Photon Dashboard, copy the App ID, and paste it into Tools > Fusion > Fusion Hub.",
                    EditorStyles.wordWrappedLabel);
            }
            else
            {
                EditorGUILayout.LabelField("Photon Fusion App ID is configured.", EditorStyles.miniLabel);
            }

            GUI.enabled = fusionInstalled;
            if (GUILayout.Button("Open Fusion Hub (Paste App ID)"))
            {
                if (!EditorApplication.ExecuteMenuItem("Tools/Fusion/Fusion Hub"))
                {
                    EditorUtility.DisplayDialog("Fusion Hub",
                        "Open Tools > Fusion > Fusion Hub from the top menu bar and paste your Fusion 2 App ID.", "OK");
                }
            }
            GUI.enabled = true;

            GUILayout.Space(10);

            // Step 3: Build Scene & Prefabs
            bool sceneExists = File.Exists(Path.Combine(Directory.GetCurrentDirectory(), ScenePath));
            DrawStepHeader("Step 3: Build RTS Scene, Prefabs & Settings", sceneExists && fusionDefineActive);

            GUI.enabled = fusionDefineActive;
            if (GUILayout.Button("1. Build RTS Scene & Prefabs", GUILayout.Height(34)))
            {
                BuildSceneAndPrefabs();
            }
            GUI.enabled = true;

            GUILayout.Space(10);

            // Step 4: Build & Launch 2 Windows
            string exeFullPath = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), BuildExeRelativePath));
            bool exeExists = File.Exists(exeFullPath);
            DrawStepHeader("Step 4: Build & Launch 2 Windows Side-by-Side", exeExists);

            GUI.enabled = fusionDefineActive && sceneExists;
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("2. Build Windows Player (.exe)", GUILayout.Height(32)))
            {
                BuildWindowsPlayer();
            }
            GUI.enabled = exeExists;
            if (GUILayout.Button("3. Launch 2 Game Windows", GUILayout.Height(32)))
            {
                LaunchTwoWindows(exeFullPath);
            }
            EditorGUILayout.EndHorizontal();
            GUI.enabled = true;

            GUILayout.Space(8);
            EditorGUILayout.HelpBox(
                "Tip for recording: Click 'Join Shared Room' in both windows. " +
                "Each window spawns 5 colored units. Drag a green selection box (LMB) and right-click (RMB) to move them — " +
                "both windows stay synced in real time!",
                MessageType.None);
        }

        private static void DrawStepHeader(string title, bool done)
        {
            var prev = GUI.color;
            GUI.color = done ? new Color(0.45f, 1f, 0.55f) : Color.white;
            EditorGUILayout.LabelField((done ? "[OK] " : "[  ] ") + title, EditorStyles.boldLabel);
            GUI.color = prev;
        }

        private static bool CheckFusionAppIdConfigured()
        {
            try
            {
                var settingsType = AppDomain.CurrentDomain.GetAssemblies()
                    .Select(a => a.GetType("Fusion.Photon.Realtime.PhotonAppSettings"))
                    .FirstOrDefault(t => t != null);

                if (settingsType == null)
                    return false;

                var globalProp = settingsType.GetProperty("Global", BindingFlags.Public | BindingFlags.Static);
                var globalInstance = globalProp?.GetValue(null);
                if (globalInstance == null)
                    return false;

                var appSettingsField = settingsType.GetField("AppSettings", BindingFlags.Public | BindingFlags.Instance);
                var appSettings = appSettingsField?.GetValue(globalInstance);
                if (appSettings == null)
                    return false;

                var appIdField = appSettings.GetType().GetField("AppIdFusion", BindingFlags.Public | BindingFlags.Instance);
                string appId = appIdField?.GetValue(appSettings) as string;
                return !string.IsNullOrWhiteSpace(appId) && appId.Length >= 10;
            }
            catch
            {
                return false;
            }
        }

        [MenuItem("Fractured Alliance/1. Build RTS Scene & Prefabs")]
        public static void BuildSceneAndPrefabs()
        {
#if !FUSION2
            EditorUtility.DisplayDialog(
                "Photon Fusion 2 Required",
                "Please import the Photon Fusion 2 SDK first (Step 1 in the Setup Wizard), then run this again.",
                "OK");
#else
            EnsureFolder("Assets/Materials");
            EnsureFolder("Assets/Prefabs");
            EnsureFolder("Assets/Scenes");

            // 1. Create Grid Ground Material
            Texture2D gridTex = CreateGridTextureAsset("Assets/Materials/ArenaGrid.png");
            Material groundMat = CreateOrUpdateMaterial("Assets/Materials/GroundMat.mat", mat =>
            {
                mat.color = Color.white;
                mat.mainTexture = gridTex;
                mat.mainTextureScale = new Vector2(30f, 30f);
                mat.SetFloat("_Glossiness", 0.15f);
            });

            Material unitMat = CreateOrUpdateMaterial("Assets/Materials/UnitBaseMat.mat", mat =>
            {
                mat.color = new Color(0.2f, 0.55f, 0.95f);
                mat.SetFloat("_Glossiness", 0.35f);
            });

            Material visorMat = CreateOrUpdateMaterial("Assets/Materials/UnitVisorMat.mat", mat =>
            {
                mat.color = new Color(0.12f, 0.14f, 0.18f);
                mat.SetFloat("_Glossiness", 0.7f);
            });

            Material ringMat = CreateOrUpdateMaterial("Assets/Materials/SelectionRingMat.mat", mat =>
            {
                mat.color = new Color(0.2f, 1f, 0.35f);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(0.15f, 0.95f, 0.3f));
                mat.SetFloat("_Glossiness", 0.1f);
            });

            // 2. Build RTSUnit Prefab
            GameObject unitRoot = new GameObject("RTSUnit");
            var collider = unitRoot.AddComponent<CapsuleCollider>();
            collider.center = new Vector3(0f, 0.75f, 0f);
            collider.radius = 0.48f;
            collider.height = 1.55f;

            var netObj = unitRoot.AddComponent<NetworkObject>();
            // Enable DestroyWhenStateAuthorityLeaves if available on this Fusion 2 version.
            SetMemberIfExists(netObj, "Flags", GetDestroyWhenLeavesFlag(netObj));

            unitRoot.AddComponent<NetworkTransform>();
            var rtsUnit = unitRoot.AddComponent<RTSUnit>();

            // Body mesh
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(unitRoot.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.75f, 0f);
            body.transform.localScale = new Vector3(0.85f, 0.75f, 0.85f);
            var bodyRenderer = body.GetComponent<Renderer>();
            bodyRenderer.sharedMaterial = unitMat;

            // Forward-facing visor so unit orientation is clearly visible
            GameObject visor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visor.name = "Visor";
            DestroyImmediate(visor.GetComponent<Collider>());
            visor.transform.SetParent(unitRoot.transform, false);
            visor.transform.localPosition = new Vector3(0f, 1.05f, 0.34f);
            visor.transform.localScale = new Vector3(0.46f, 0.2f, 0.24f);
            visor.GetComponent<Renderer>().sharedMaterial = visorMat;

            // Selection ring at feet
            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "SelectionRing";
            DestroyImmediate(ring.GetComponent<Collider>());
            ring.transform.SetParent(unitRoot.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            ring.transform.localScale = new Vector3(1.25f, 0.02f, 1.25f);
            ring.GetComponent<Renderer>().sharedMaterial = ringMat;
            ring.SetActive(false);

            // Wire serialized fields on RTSUnit
            var unitSO = new SerializedObject(rtsUnit);
            unitSO.FindProperty("bodyRenderer").objectReferenceValue = bodyRenderer;
            unitSO.FindProperty("selectionRing").objectReferenceValue = ring;
            unitSO.ApplyModifiedPropertiesWithoutUndo();

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(unitRoot, PrefabPath);
            DestroyImmediate(unitRoot);

            // 3. Build RTSArena Scene
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Directional Light
            GameObject lightObj = new GameObject("Directional Light");
            var light = lightObj.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.15f;
            light.shadows = LightShadows.Soft;
            lightObj.transform.rotation = Quaternion.Euler(52f, -32f, 0f);

            // Main RTS Camera
            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            var cam = camObj.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.11f, 0.13f, 0.17f);
            cam.fieldOfView = 45f;
            camObj.AddComponent<AudioListener>();
            camObj.AddComponent<RTSCameraController>();
            camObj.transform.position = new Vector3(0f, 19f, -16f);
            camObj.transform.rotation = Quaternion.Euler(50f, 0f, 0f);

            // Ground Plane (60x60)
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(6f, 1f, 6f);
            ground.GetComponent<Renderer>().sharedMaterial = groundMat;

            // RTS Game Manager
            GameObject managerObj = new GameObject("RTSGameManager");
            var unitController = managerObj.AddComponent<RTSUnitController>();
            var netManager = managerObj.AddComponent<RTSNetworkManager>();

            var managerSO = new SerializedObject(netManager);
            managerSO.FindProperty("unitPrefab").objectReferenceValue = savedPrefab.GetComponent<NetworkObject>();
            managerSO.FindProperty("unitController").objectReferenceValue = unitController;
            managerSO.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);

            // 4. Configure Build Settings & Player Settings for 2-window testing
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            PlayerSettings.runInBackground = true;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 960;
            PlayerSettings.defaultScreenHeight = 540;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.productName = "Fractured Alliance Network RTS";

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 5. Ask Fusion 2 to rebuild its prefab table so RTSUnit.prefab is registered
            TryRebuildFusionPrefabTable();

            Debug.Log("[Fractured Alliance] Scene, RTSUnit prefab, and PlayerSettings built successfully!");
            if (!Application.isBatchMode)
            {
                EditorUtility.DisplayDialog(
                    "RTS Scene Ready!",
                    "Created Assets/Scenes/RTSArena.unity and Assets/Prefabs/RTSUnit.prefab.\n\n" +
                    "Next: Click '2. Build Windows Player (.exe)' to build the standalone client, then '3. Launch 2 Game Windows'!",
                    "OK");
            }
#endif
        }

        [MenuItem("Fractured Alliance/2. Build Windows Player (.exe)")]
        public static void BuildWindowsPlayer()
        {
            if (!File.Exists(Path.Combine(Directory.GetCurrentDirectory(), ScenePath)))
            {
                EditorUtility.DisplayDialog("Scene Not Found",
                    "Please run '1. Build RTS Scene & Prefabs' first.", "OK");
                return;
            }

            string buildDir = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "Builds"));
            Directory.CreateDirectory(buildDir);
            string exePath = Path.Combine(buildDir, "FracturedAllianceRTS.exe");

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            var report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded)
            {
                Debug.Log($"[Fractured Alliance] Build succeeded: {exePath}");
                EditorUtility.DisplayDialog("Build Succeeded",
                    $"Built standalone player at:\n{exePath}\n\nClick '3. Launch 2 Game Windows' to test side-by-side!", "OK");
            }
            else
            {
                Debug.LogError($"[Fractured Alliance] Build failed: {report.summary.result}");
            }
        }

        private static void LaunchTwoWindows(string exePath)
        {
            if (!File.Exists(exePath))
            {
                EditorUtility.DisplayDialog("Executable Not Found",
                    "Please click '2. Build Windows Player (.exe)' first.", "OK");
                return;
            }

            string args = "-screen-width 900 -screen-height 540 -screen-fullscreen 0";
            Process.Start(new ProcessStartInfo(exePath, args) { UseShellExecute = true });
            Process.Start(new ProcessStartInfo(exePath, args) { UseShellExecute = true });
        }

        private static void EnsureFolder(string assetPath)
        {
            string full = Path.Combine(Directory.GetCurrentDirectory(), assetPath);
            if (!Directory.Exists(full))
            {
                Directory.CreateDirectory(full);
                AssetDatabase.Refresh();
            }
        }

        private static Material CreateOrUpdateMaterial(string assetPath, Action<Material> configure)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Standard"));
                configure(mat);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else
            {
                configure(mat);
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        private static Texture2D CreateGridTextureAsset(string assetPath)
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color bg = new Color(0.16f, 0.19f, 0.23f, 1f);
            Color line = new Color(0.24f, 0.29f, 0.35f, 1f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool isLine = x < 3 || y < 3;
                    tex.SetPixel(x, y, isLine ? line : bg);
                }
            }
            tex.Apply();

            string fullPath = Path.Combine(Directory.GetCurrentDirectory(), assetPath);
            File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            DestroyImmediate(tex);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Bilinear;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static void TryRebuildFusionPrefabTable()
        {
            try
            {
                var utilType = AppDomain.CurrentDomain.GetAssemblies()
                    .Select(a => a.GetType("Fusion.Editor.NetworkProjectConfigUtilities"))
                    .FirstOrDefault(t => t != null);

                var method = utilType?.GetMethod("RebuildPrefabTable",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                method?.Invoke(null, null);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Fractured Alliance] Could not auto-rebuild Fusion prefab table (run Tools > Fusion > Rebuild Prefab Table if needed): {ex.Message}");
            }
        }

        private static object GetDestroyWhenLeavesFlag(object netObj)
        {
            try
            {
                var flagsField = netObj.GetType().GetField("Flags", BindingFlags.Public | BindingFlags.Instance);
                if (flagsField == null) return null;
                var enumType = flagsField.FieldType;
                int current = Convert.ToInt32(flagsField.GetValue(netObj));
                if (Enum.IsDefined(enumType, "DestroyWhenStateAuthorityLeaves"))
                {
                    int flag = Convert.ToInt32(Enum.Parse(enumType, "DestroyWhenStateAuthorityLeaves"));
                    return Enum.ToObject(enumType, current | flag);
                }
            }
            catch { }
            return null;
        }

        private static void SetMemberIfExists(object target, string fieldName, object value)
        {
            if (target == null || value == null) return;
            try
            {
                var field = target.GetType().GetField(fieldName, BindingFlags.Public | BindingFlags.Instance);
                field?.SetValue(target, value);
            }
            catch { }
        }
    }
}
