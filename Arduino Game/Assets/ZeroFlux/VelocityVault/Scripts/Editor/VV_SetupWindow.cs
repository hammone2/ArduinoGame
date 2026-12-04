// Velocity Vault - ZeroFlux Games
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ZeroFlux.VelocityVault.EditorTools
{
    public class VV_SetupWindow : EditorWindow
    {
        [MenuItem("Tools/ZeroFlux/Velocity Vault/Setup Window", false, 0)]
        public static void Open()
        {
            var w = GetWindow<VV_SetupWindow>(true, "Velocity Vault Setup");
            w.minSize = new Vector2(420, 430);
            w.Show();
        }

        [MenuItem("Tools/ZeroFlux/Velocity Vault/Run Full Setup (current pipeline)", false, 20)]
        static void RunAllMenu() { VV_Setup.RunAll(VV_Setup.Detect()); }

        [MenuItem("Tools/ZeroFlux/Velocity Vault/Open Demo Scene", false, 21)]
        static void OpenDemo()
        {
            string path = DemoScene();
            if (path == null)
            {
                EditorUtility.DisplayDialog("Velocity Vault", "The demo scene does not exist yet. Run the setup first.", "OK");
                return;
            }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(path);
        }

        static string DemoScene()
        {
            if (VV_Setup.HasKit() && AssetDatabase.LoadAssetAtPath<Object>(VV_Setup.ScenePath) != null) return VV_Setup.ScenePath;
            var ls = VV_Setup.LineupScenes();
            return ls.Count > 0 ? ls[ls.Count - 1] : null;
        }

        void OnGUI()
        {
            var p = VV_Setup.Detect();
            var title = new GUIStyle(EditorStyles.boldLabel); title.fontSize = 16;
            GUILayout.Label("VELOCITY VAULT", title);
            bool kit = VV_Setup.HasKit();
            GUILayout.Label((kit ? "Low Poly Luxury Garage & 50 Cars" : "Low Poly Car Pack") + "  -  ZeroFlux Games", EditorStyles.wordWrappedLabel);
            EditorGUILayout.Space();

            EditorGUILayout.LabelField("Detected render pipeline", p.ToString());
            bool mats = VV_Setup.MaterialsMatch(p);
            bool prefabs = VV_Setup.PrefabsExist();
            bool scene = DemoScene() != null;
            EditorGUILayout.LabelField("Materials for " + p, mats ? "OK" : "Not set up");
            EditorGUILayout.LabelField(kit ? "Prefabs (cars + garage kit)" : "Car prefabs", prefabs ? "OK" : "Not built");
            EditorGUILayout.LabelField("Demo scene", scene ? "OK" : "Not built");
            EditorGUILayout.Space();

            if (!mats)
                EditorGUILayout.HelpBox("Materials do not match the active render pipeline (pink models). Click 'Run Full Setup' or 'Convert Materials'.", MessageType.Warning);

            if (GUILayout.Button("Run Full Setup  (materials + prefabs + demo scene)", GUILayout.Height(36)))
                VV_Setup.RunAll(p);
            EditorGUILayout.Space();

            GUILayout.Label("Individual steps", EditorStyles.boldLabel);
            if (GUILayout.Button("1. Convert / Create Materials for " + p)) { VV_Setup.BuildMaterials(p); VV_Setup.RemapModels(); }
            if (GUILayout.Button("2. Build Prefabs")) VV_Setup.BuildPrefabs();
            if (GUILayout.Button("3. Build Demo Scene"))
            {
                if (kit) VV_Setup.BuildScene(p);
                VV_Setup.UpdateLineups(p, false, true);
            }
            EditorGUILayout.Space();

            GUILayout.Label("Switch materials manually", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Built-in")) { VV_Setup.BuildMaterials(VVPipeline.BuiltIn); VV_Setup.RemapModels(); }
            if (GUILayout.Button("URP")) { VV_Setup.BuildMaterials(VVPipeline.URP); VV_Setup.RemapModels(); }
            if (GUILayout.Button("HDRP")) { VV_Setup.BuildMaterials(VVPipeline.HDRP); VV_Setup.RemapModels(); }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space();
            EditorGUILayout.HelpBox("Converting materials edits the same material assets in place, so every prefab and scene keeps working. " +
                                    "See Documentation/VelocityVault_Documentation.pdf for details.", MessageType.Info);
        }
    }

    /// <summary>
    /// Zero-click setup: after the package is imported (or scripts reload) it waits until Unity is idle, then makes the
    /// materials match the active render pipeline and creates any missing prefabs / demo scene. The full check runs once per session and again after a package import; script reloads only re-check the materials.
    /// </summary>
    [InitializeOnLoad]
    static class VV_AutoSetup
    {
        const string Key = "VelocityVault.AutoSetupDone";
        static int waitFrames;

        static VV_AutoSetup()
        {
            if (Application.isBatchMode) return;
            EditorApplication.update += Watch;
            // Full setup once per session; after that every script reload only re-checks the materials (cheap).
            EditorApplication.update += Tick;
            // Re-importing / updating the pack replaces its materials with the packaged Built-in versions:
            // run the check again so they are converted back to the active render pipeline.
            AssetDatabase.importPackageCompleted += packageName => Rearm();
        }

        /// <summary>Runs the automatic check again after a package import in the same editor session.</summary>
        internal static void Rearm()
        {
            if (Application.isBatchMode) return;
            SessionState.SetBool(Key, false);
            waitFrames = 0;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        // Follows a render pipeline change (Graphics settings / quality level) without any user action.
        static int watchFrames;
        static VVPipeline? lastPipeline;
        static void Watch()
        {
            if (++watchFrames % 120 != 0 || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            var p = VV_Setup.Detect();
            if (lastPipeline.HasValue && lastPipeline.Value != p && !VV_Setup.MaterialsMatch(p))
            {
                try
                {
                    if (VV_Setup.BuildMaterials(p, true) > 0) Debug.Log("[Velocity Vault] Render pipeline changed: materials converted to " + p + ".");
                    VV_Setup.UpdateLineups(p, true);
                }
                catch (System.Exception e) { Debug.LogException(e); }
            }
            lastPipeline = p;
        }

        static void Tick()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (++waitFrames < 30) return;                       // let the import settle
            if (!VV_Setup.ModelsReady())
            {
                if (waitFrames < 3000) return;                   // models still importing: try again later
                EditorApplication.update -= Tick;
                return;
            }
            EditorApplication.update -= Tick;
            if (SessionState.GetBool(Key, false))
            {
                // Already set up in this session (e.g. a script reload after an update): only make sure the
                // materials still match the active pipeline. Never recreates prefabs or scenes the user removed.
                try
                {
                    var p = VV_Setup.Detect();
                    if (!VV_Setup.MaterialsMatch(p) && VV_Setup.BuildMaterials(p, true) > 0)
                        Debug.Log("[Velocity Vault] Materials converted to " + p + ".");
                }
                catch (System.Exception e) { Debug.LogException(e); }
                return;
            }
            SessionState.SetBool(Key, true);
            try { VV_Setup.AutoSetup(); }
            catch (System.Exception e)
            {
                EditorUtility.ClearProgressBar();
                Debug.LogException(e);
                Debug.LogWarning("[Velocity Vault] Automatic setup failed. Open Tools > ZeroFlux > Velocity Vault > Setup Window and click Run Full Setup.");
                VV_SetupWindow.Open();
            }
        }
    }
}
