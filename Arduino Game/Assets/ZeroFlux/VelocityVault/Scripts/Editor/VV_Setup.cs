// Velocity Vault - ZeroFlux Games
// One-click setup: materials for the active render pipeline (Built-in / URP / HDRP), prefabs and demo scene.
// Tested API surface: Unity 2022.3 LTS and Unity 6. No hard dependency on URP or HDRP packages.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ZeroFlux.VelocityVault.EditorTools
{
    public enum VVPipeline { BuiltIn, URP, HDRP }

#pragma warning disable 0649 // fields are filled by JsonUtility
    [Serializable] class MatDef { public string name; public string color; public float metallic; public float smoothness; public float emission; public float alpha = 1f; }
    [Serializable] class MatList { public MatDef[] materials; }
    [Serializable] class ObjDef { public string prefab; public string group; public float[] pos; public float[] fwd; public float[] up; public float[] scale; }
    [Serializable] class LightDef { public string name; public string type; public float[] pos; public float[] fwd; public float[] up; public float[] color; public float energy; }
    [Serializable] class CamDef { public string name; public float[] pos; public float[] fwd; public float[] up; public float vfov; }
    [Serializable] class Layout { public ObjDef[] objects; public ObjDef[] cars; public LightDef[] lights; public CamDef[] cameras; }

#pragma warning restore 0649

    public static class VV_Setup
    {
        // ------------------------------------------------------------------ paths
        static string cachedRoot;
        public static string Root
        {
            get
            {
                if (cachedRoot != null && AssetDatabase.IsValidFolder(cachedRoot)) return cachedRoot;
                foreach (var g in AssetDatabase.FindAssets("vv_layout"))
                {
                    var p = AssetDatabase.GUIDToAssetPath(g);
                    if (p.EndsWith("/Data/vv_layout.json")) return cachedRoot = p.Substring(0, p.Length - "/Data/vv_layout.json".Length);
                }
                return "Assets/ZeroFlux/VelocityVault";
            }
        }

        static string Data(string f) { return Root + "/Data/" + f; }
        public static string MaterialsDir { get { return Root + "/Materials"; } }
        public static string PrefabDir { get { return Root + "/Prefabs"; } }
        public static string ScenePath { get { return Root + "/Scenes/VelocityVault_Demo.unity"; } }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        /// <summary>FindAssets limited to a folder; returns nothing (and logs nothing) if the folder does not exist yet.</summary>
        static string[] FindIn(string filter, string folder)
        {
            return AssetDatabase.IsValidFolder(folder) ? AssetDatabase.FindAssets(filter, new[] { folder }) : new string[0];
        }

        static T ReadJson<T>(string file)
        {
            var ta = AssetDatabase.LoadAssetAtPath<TextAsset>(Data(file));
            if (ta == null) throw new Exception("Velocity Vault data file missing: " + Data(file));
            return JsonUtility.FromJson<T>(ta.text);
        }

        // ------------------------------------------------------------------ pipeline
        public static VVPipeline Detect()
        {
            var rp = GraphicsSettings.currentRenderPipeline;
            if (rp == null) return VVPipeline.BuiltIn;
            string n = rp.GetType().FullName;
            if (n.Contains("HighDefinition")) return VVPipeline.HDRP;
            if (n.Contains("Universal")) return VVPipeline.URP;
            return VVPipeline.BuiltIn;
        }

        public static string ShaderName(VVPipeline p)
        {
            switch (p)
            {
                case VVPipeline.URP: return "Universal Render Pipeline/Lit";
                case VVPipeline.HDRP: return "HDRP/Lit";
                default: return "Standard";
            }
        }

        /// <summary>True when the generated materials exist and use the shader of the given pipeline.</summary>
        public static bool MaterialsMatch(VVPipeline p)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/ZF_Chrome.mat");
            if (m == null)
                foreach (var g in FindIn("t:Material", MaterialsDir)) { m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g)); if (m != null) break; }
            return m != null && m.shader != null && m.shader.name == ShaderName(p);
        }

        /// <summary>True for the full pack (garage kit included). Car-only editions ship without Models/Garage_Kit.</summary>
        public static bool HasKit() { return FindIn("t:Model", Root + "/Models/Garage_Kit").Length > 0; }

        public static bool PrefabsExist()
        {
            int carModels = FindIn("t:Model", Root + "/Models/Cars").Length;
            int kitModels = FindIn("t:Model", Root + "/Models/Garage_Kit").Length;
            return carModels > 0 && FindIn("t:Prefab", PrefabDir + "/Cars").Length >= carModels
                && FindIn("t:Prefab", PrefabDir + "/Garage_Kit").Length >= kitModels;
        }

        // ------------------------------------------------------------------ materials
        static Color Hex(string h)
        {
            Color c;
            return ColorUtility.TryParseHtmlString(h, out c) ? c : Color.magenta;
        }

        static void SetF(Material m, string p, float v) { if (m.HasProperty(p)) m.SetFloat(p, v); }
        static void SetC(Material m, string p, Color v) { if (m.HasProperty(p)) m.SetColor(p, v); }

        public static int BuildMaterials(VVPipeline p, bool automatic = false)
        {
            var shader = Shader.Find(ShaderName(p));
            if (shader == null)
            {
                string msg = "Shader '" + ShaderName(p) + "' was not found. Install / activate the matching render pipeline first.";
                if (automatic) Debug.LogWarning("[Velocity Vault] " + msg);
                else EditorUtility.DisplayDialog("Velocity Vault", msg, "OK");
                return 0;
            }
            EnsureFolder(MaterialsDir);
            var list = ReadJson<MatList>("vv_materials.json");
            bool carsOnly = !HasKit();   // car-only editions ship only the materials their cars use: convert those, create nothing extra
            int n = 0;
            foreach (var d in list.materials)
            {
                string path = MaterialsDir + "/" + d.name + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                bool create = m == null;
                if (create && carsOnly) continue;
                if (create) m = new Material(shader);
                m.shader = shader;
                m.shaderKeywords = new string[0];
                m.name = d.name;
                Apply(m, d, p);
                if (create) AssetDatabase.CreateAsset(m, path);
                else EditorUtility.SetDirty(m);
                n++;
            }
            if (AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/ZF_Lineup_Floor.mat") != null) LineupFloor(p);
            AssetDatabase.SaveAssets();
            return n;
        }

        static void Apply(Material m, MatDef d, VVPipeline p)
        {
            Color col = Hex(d.color);
            bool transparent = d.alpha < 0.999f;
            col.a = d.alpha;
            float emit = d.emission;
            m.globalIlluminationFlags = emit > 0f ? MaterialGlobalIlluminationFlags.RealtimeEmissive : MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            m.enableInstancing = true;

            if (p == VVPipeline.BuiltIn)
            {
                SetC(m, "_Color", col);
                SetF(m, "_Metallic", d.metallic);
                SetF(m, "_Glossiness", d.smoothness);
                SetF(m, "_GlossMapScale", d.smoothness);
                if (emit > 0f) { m.EnableKeyword("_EMISSION"); SetC(m, "_EmissionColor", Hex(d.color) * Mathf.Min(emit, 2.5f)); }
                else SetC(m, "_EmissionColor", Color.black);
                if (transparent)
                {
                    SetF(m, "_Mode", 3f);
                    m.SetOverrideTag("RenderType", "Transparent");
                    SetF(m, "_SrcBlend", (float)BlendMode.One);
                    SetF(m, "_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    SetF(m, "_ZWrite", 0f);
                    m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                    m.renderQueue = (int)RenderQueue.Transparent;
                }
                else
                {
                    SetF(m, "_Mode", 0f);
                    m.SetOverrideTag("RenderType", "");
                    SetF(m, "_SrcBlend", (float)BlendMode.One);
                    SetF(m, "_DstBlend", (float)BlendMode.Zero);
                    SetF(m, "_ZWrite", 1f);
                    m.renderQueue = -1;
                }
            }
            else if (p == VVPipeline.URP)
            {
                SetC(m, "_BaseColor", col);
                SetC(m, "_Color", col);
                SetF(m, "_Metallic", d.metallic);
                SetF(m, "_Smoothness", d.smoothness);
                SetF(m, "_WorkflowMode", 1f);
                SetF(m, "_EnvironmentReflections", 1f);
                SetF(m, "_SpecularHighlights", 1f);
                if (emit > 0f) { m.EnableKeyword("_EMISSION"); SetC(m, "_EmissionColor", Hex(d.color) * Mathf.Min(emit, 2.5f)); }
                else SetC(m, "_EmissionColor", Color.black);
                SetF(m, "_AlphaClip", 0f);
                if (transparent)
                {
                    SetF(m, "_Surface", 1f);
                    SetF(m, "_Blend", 1f); // premultiply: keeps reflections on glass
                    SetF(m, "_SrcBlend", (float)BlendMode.One);
                    SetF(m, "_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    SetF(m, "_SrcBlendAlpha", (float)BlendMode.One);
                    SetF(m, "_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                    SetF(m, "_ZWrite", 0f);
                    m.SetOverrideTag("RenderType", "Transparent");
                    m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                    m.renderQueue = (int)RenderQueue.Transparent;
                    m.SetShaderPassEnabled("ShadowCaster", false);
                    m.SetShaderPassEnabled("DepthOnly", false);
                }
                else
                {
                    SetF(m, "_Surface", 0f);
                    SetF(m, "_Blend", 0f);
                    SetF(m, "_SrcBlend", (float)BlendMode.One);
                    SetF(m, "_DstBlend", (float)BlendMode.Zero);
                    SetF(m, "_SrcBlendAlpha", (float)BlendMode.One);
                    SetF(m, "_DstBlendAlpha", (float)BlendMode.Zero);
                    SetF(m, "_ZWrite", 1f);
                    m.SetOverrideTag("RenderType", "Opaque");
                    m.renderQueue = (int)RenderQueue.Geometry;
                    m.SetShaderPassEnabled("ShadowCaster", true);
                    m.SetShaderPassEnabled("DepthOnly", true);
                }
            }
            else // HDRP
            {
                SetC(m, "_BaseColor", col);
                SetF(m, "_Metallic", d.metallic);
                SetF(m, "_Smoothness", d.smoothness);
                if (emit > 0f)
                {
                    float nits = emit * 400f;
                    SetF(m, "_UseEmissiveIntensity", 1f);
                    SetF(m, "_EmissiveIntensityUnit", 0f);
                    SetF(m, "_EmissiveIntensity", nits);
                    SetC(m, "_EmissiveColorLDR", Hex(d.color));
                    SetC(m, "_EmissiveColor", Hex(d.color).linear * nits);
                }
                else
                {
                    SetC(m, "_EmissiveColor", Color.black);
                    SetC(m, "_EmissiveColorLDR", Color.black);
                }
                SetF(m, "_SurfaceType", transparent ? 1f : 0f);
                SetF(m, "_BlendMode", transparent ? 4f : 0f); // 4 = premultiply
                SetF(m, "_EnableBlendModePreserveSpecularLighting", 1f);
                SetF(m, "_TransparentDepthPrepassEnable", 0f);
                HdrpResetKeywords(m);
            }
        }

        static void HdrpResetKeywords(Material m)
        {
            try
            {
                var t = Type.GetType("UnityEditor.Rendering.HighDefinition.HDShaderUtils, Unity.RenderPipelines.HighDefinition.Editor");
                var mi = t == null ? null : t.GetMethod("ResetMaterialKeywords", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static, null, new[] { typeof(Material) }, null);
                if (mi != null) mi.Invoke(null, new object[] { m });
                else Debug.LogWarning("[Velocity Vault] HDShaderUtils.ResetMaterialKeywords not found. Select the materials once in the Inspector to refresh HDRP keywords.");
            }
            catch (Exception e) { Debug.LogWarning("[Velocity Vault] HDRP keyword reset failed: " + e.Message); }
        }

        // ------------------------------------------------------------------ model remap
        static IEnumerable<string> ModelPaths()
        {
            foreach (var g in FindIn("t:Model", Root + "/Models"))
                yield return AssetDatabase.GUIDToAssetPath(g);
        }

        public static int RemapModels()
        {
            var mats = new Dictionary<string, Material>();
            foreach (var g in FindIn("t:Material", MaterialsDir))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
                if (m != null) mats[m.name] = m;
            }
            if (mats.Count == 0) throw new Exception("Build the materials first.");

            var paths = new List<string>(ModelPaths());
            int n = 0;
            try
            {
                AssetDatabase.StartAssetEditing();
                for (int i = 0; i < paths.Count; i++)
                {
                    EditorUtility.DisplayProgressBar("Velocity Vault", "Assigning materials " + Path.GetFileName(paths[i]), (float)i / paths.Count);
                    var mi = AssetImporter.GetAtPath(paths[i]) as ModelImporter;
                    var model = AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);
                    if (mi == null || model == null) continue;
                    var names = new HashSet<string>();
                    foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                        foreach (var sm in r.sharedMaterials)
                            if (sm != null) names.Add(sm.name);
                    bool changed = false;
                    foreach (var nm in names)
                    {
                        Material target;
                        if (!mats.TryGetValue(nm, out target)) continue;
                        mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), nm), target);
                        changed = true;
                    }
                    if (changed) { mi.SaveAndReimport(); n++; }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                EditorUtility.ClearProgressBar();
            }
            AssetDatabase.Refresh();
            return n;
        }

        // ------------------------------------------------------------------ prefabs
        static readonly HashSet<string> NoCollider = new HashSet<string> { "Parking_Line_6m", "Rug_3x2", "Sign_Text", "Rope_1_5m", "Wall_Light" };
        static readonly HashSet<string> NoGI = new HashSet<string> { "Ground_Grass_240m", "Turntable_6m" };

        class CarRow { public string id, name, cls; public int tris; public float l, w, h; }

        static Dictionary<string, CarRow> ReadCars()
        {
            var res = new Dictionary<string, CarRow>();
            var ta = AssetDatabase.LoadAssetAtPath<TextAsset>(Data("vv_cars.csv"));
            if (ta == null) return res;
            var lines = ta.text.Split('\n');
            for (int i = 1; i < lines.Length; i++)
            {
                var c = lines[i].Trim().Split(',');
                if (c.Length < 10) continue;
                var r = new CarRow { id = c[0], name = c[1], cls = c[2] };
                int.TryParse(c[4], out r.tris);
                float.TryParse(c[6], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out r.l);
                float.TryParse(c[7], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out r.w);
                float.TryParse(c[8], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out r.h);
                res[Path.GetFileNameWithoutExtension(c[9])] = r;
            }
            return res;
        }

        public static int BuildPrefabs()
        {
            EnsureFolder(PrefabDir + "/Cars");
            if (HasKit()) EnsureFolder(PrefabDir + "/Garage_Kit");
            var cars = ReadCars();
            var paths = new List<string>(ModelPaths());
            int n = 0;
            try
            {
                for (int i = 0; i < paths.Count; i++)
                {
                    string path = paths[i];
                    string name = Path.GetFileNameWithoutExtension(path);
                    bool isCar = path.Replace('\\', '/').Contains("/Models/Cars/");
                    EditorUtility.DisplayProgressBar("Velocity Vault", "Prefab " + name, (float)i / paths.Count);
                    var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (model == null) continue;

                    var root = new GameObject(name);
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
                    inst.transform.SetParent(root.transform, false);
                    inst.transform.localPosition = Vector3.zero;
                    inst.transform.localRotation = Quaternion.identity;
                    inst.transform.localScale = Vector3.one;

                    if (isCar) SetupCar(root, name, cars);
                    else SetupKit(root, name);

                    string outPath = PrefabDir + (isCar ? "/Cars/" : "/Garage_Kit/") + name + ".prefab";
                    PrefabUtility.SaveAsPrefabAsset(root, outPath);
                    UnityEngine.Object.DestroyImmediate(root);
                    n++;
                }
            }
            finally { EditorUtility.ClearProgressBar(); }
            AssetDatabase.SaveAssets();
            return n;
        }

        static void SetupCar(GameObject root, string name, Dictionary<string, CarRow> cars)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.EndsWith("_Collider")) continue;
                var mf = t.GetComponent<MeshFilter>();
                var mr = t.GetComponent<MeshRenderer>();
                if (mr != null) mr.enabled = false;  // collision-only hull (<=255 tris, convex)
                if (mf != null && mf.sharedMesh != null)
                {
                    var mc = t.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    mc.convex = true;
                }
            }
            var info = root.AddComponent<VV_CarInfo>();
            CarRow r;
            if (cars.TryGetValue(name, out r))
            {
                info.carId = r.id; info.displayName = r.name; info.carClass = r.cls;
                info.triangles = r.tris; info.lengthMeters = r.l; info.widthMeters = r.w; info.heightMeters = r.h;
            }
            else info.carId = name;
        }

        static void SetupKit(GameObject root, string name)
        {
            bool turntable = name == "Turntable_6m";
            if (!NoCollider.Contains(name))
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                    if (mf.sharedMesh != null)
                    {
                        var mc = mf.gameObject.AddComponent<MeshCollider>();
                        mc.sharedMesh = mf.sharedMesh;
                    }
            if (turntable) root.AddComponent<VV_Turntable>();
            else
            {
                var flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;
                if (!NoGI.Contains(name)) flags |= StaticEditorFlags.ContributeGI;
                if (name.StartsWith("Wall_") || name.StartsWith("Column") || name.StartsWith("Roof") || name.StartsWith("Floor"))
                    flags |= StaticEditorFlags.OccluderStatic;
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);
            }
        }

        // ------------------------------------------------------------------ demo scene
        static Vector3 V(float[] a) { return new Vector3(a[0], a[1], a[2]); }
        static Quaternion Q(float[] fwd, float[] up) { return Quaternion.LookRotation(V(fwd), V(up)); }

        /// <summary>
        /// Builds the demo scene in its own scene file. It is created additively so the scene the user has open is not touched
        /// (in automatic mode nothing is ever closed, discarded or saved except the new demo scene).
        /// </summary>
        public static bool BuildScene(VVPipeline p, bool automatic = false)
        {
            var layout = ReadJson<Layout>("vv_layout.json");
            // Rebuilding while the old demo scene is open: let the user save other changes, then unload it first.
            for (int s = SceneManager.sceneCount - 1; s >= 0; s--)
            {
                var sc = SceneManager.GetSceneAt(s);
                if (sc.path != ScenePath) continue;
                if (automatic) return false;
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
                if (SceneManager.sceneCount == 1) EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                else EditorSceneManager.CloseScene(sc, true);
            }
            var previous = SceneManager.GetActiveScene();
            bool untitledOpen = false, untitledDirty = false;
            for (int s = 0; s < SceneManager.sceneCount; s++)
            {
                var sc = SceneManager.GetSceneAt(s);
                if (string.IsNullOrEmpty(sc.path)) { untitledOpen = true; untitledDirty |= sc.isDirty; }
            }
            Scene scene;
            bool additive = !untitledOpen;           // Unity does not allow a second untitled scene next to an untitled one
            if (additive)
                scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            else
            {
                if (untitledDirty)
                {
                    if (automatic)
                    {
                        Debug.Log("[Velocity Vault] Demo scene not built yet because an unsaved scene is open. Save it, then use Tools > ZeroFlux > Velocity Vault > Setup Window > Build Demo Scene.");
                        return false;
                    }
                    if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
                }
                scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
            SceneManager.SetActiveScene(scene);       // new objects + RenderSettings go to the demo scene only

            var top = new GameObject("Velocity Vault").transform;
            var groups = new Dictionary<string, Transform>();
            var turntables = new List<Transform>();
            int missing = 0;

            Func<string, Transform> group = g =>
            {
                Transform t;
                if (!groups.TryGetValue(g, out t))
                {
                    t = new GameObject(g).transform;
                    t.SetParent(top, false);
                    groups[g] = t;
                }
                return t;
            };

            Func<ObjDef, string, Transform> place = (o, folder) =>
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/" + folder + "/" + o.prefab + ".prefab");
                if (prefab == null) { missing++; return null; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                go.transform.SetParent(group(o.group), false);
                go.transform.SetPositionAndRotation(V(o.pos), Q(o.fwd, o.up));
                go.transform.localScale = V(o.scale);
                return go.transform;
            };

            try
            {
                int i = 0;
                foreach (var o in layout.objects)
                {
                    if ((i++ & 15) == 0) EditorUtility.DisplayProgressBar("Velocity Vault", "Building demo scene", (float)i / layout.objects.Length);
                    var t = place(o, "Garage_Kit");
                    if (t != null && o.prefab == "Turntable_6m") turntables.Add(t);
                }
                foreach (var o in layout.cars)
                {
                    var t = place(o, "Cars");
                    if (t == null || t.position.y < 0.05f) continue;
                    foreach (var tt in turntables)
                    {
                        var d = t.position - tt.position; d.y = 0f;
                        if (d.magnitude < 3f) { t.SetParent(tt, true); break; }
                    }
                }
            }
            finally { EditorUtility.ClearProgressBar(); }

            var dayNight = BuildLighting(layout, top, p);
            BuildCamera(layout, top, dayNight);

            if (p != VVPipeline.HDRP)
            {
                var probe = new GameObject("Interior Reflection Probe").AddComponent<ReflectionProbe>();
                probe.transform.SetParent(top, false);
                probe.transform.position = new Vector3(0f, 3.1f, 0f);
                probe.size = new Vector3(39.5f, 6.2f, 47.5f);
                probe.boxProjection = true;
                probe.mode = ReflectionProbeMode.Realtime;
                probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
                probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
                probe.resolution = 256;
            }
            RenderSettings.fog = false;

            EnsureFolder(Path.GetDirectoryName(ScenePath).Replace('\\', '/'));
            EditorSceneManager.SaveScene(scene, ScenePath);
            if (additive && previous.IsValid() && previous.isLoaded)
            {
                SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
            if (missing > 0) Debug.LogWarning("[Velocity Vault] " + missing + " prefabs were missing while building the demo scene. Run 'Build Prefabs' first.");
            return true;
        }

        static VV_DayNight BuildLighting(Layout layout, Transform top, VVPipeline p)
        {
            var root = new GameObject("Lighting").transform;
            root.SetParent(top, false);
            var dn = root.gameObject.AddComponent<VV_DayNight>();
            var nightOnly = new List<Light>();

            // Day sun (not in the Blender night setup)
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(root, false);
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(42f, 155f, 0f);
            sun.color = new Color(1f, 0.96f, 0.88f);
            sun.intensity = 1.3f;
            sun.shadows = LightShadows.Soft;
            Intensity(sun, p, 80000f, "Lux");
            dn.sun = sun;

            foreach (var l in layout.lights)
            {
                var light = new GameObject(l.name).AddComponent<Light>();
                light.transform.SetParent(root, false);
                light.transform.SetPositionAndRotation(V(l.pos), Q(l.fwd, l.up));
                light.color = new Color(l.color[0], l.color[1], l.color[2]);
                if (l.type == "SUN")
                {
                    light.type = LightType.Directional;
                    light.intensity = 0.25f;
                    light.shadows = LightShadows.Soft;
                    Intensity(light, p, 2f, "Lux");
                    dn.moon = light;
                    continue;
                }
                light.type = LightType.Spot;
                light.shadows = LightShadows.None;
                if (l.name.StartsWith("L_int"))
                {
                    light.spotAngle = 120f; light.range = 14f; light.intensity = 2.2f;
                    Intensity(light, p, 6000f, "Lumen");
                }
                else if (l.name.StartsWith("L_canopy"))
                {
                    light.spotAngle = 120f; light.range = 10f; light.intensity = 2.0f;
                    Intensity(light, p, 4000f, "Lumen");
                    nightOnly.Add(light);
                }
                else
                {
                    light.spotAngle = 110f; light.range = 12f; light.intensity = 2.5f;
                    Intensity(light, p, 3000f, "Lumen");
                    nightOnly.Add(light);
                }
            }
            dn.nightOnly = nightOnly.ToArray();
            dn.night = false;
            dn.Apply();
            return dn;
        }

        /// <summary>HDRP uses physical light units. Set them through reflection so the package has no HDRP dependency.</summary>
        static void Intensity(Light light, VVPipeline p, float physical, string unit)
        {
            if (p != VVPipeline.HDRP) return;
            try
            {
                // Unity 2023.1+ / Unity 6: unit + intensity live on the Light component.
                var lu = typeof(Light).GetProperty("lightUnit", BindingFlags.Public | BindingFlags.Instance);
                if (lu != null && lu.CanWrite)
                {
                    lu.SetValue(light, Enum.Parse(lu.PropertyType, unit));
                    light.intensity = physical;
                }
                // Unity 2022.3 (HDRP 14): HDAdditionalLightData.SetIntensity(float, LightUnit)
                var t = Type.GetType("UnityEngine.Rendering.HighDefinition.HDAdditionalLightData, Unity.RenderPipelines.HighDefinition.Runtime");
                if (t == null) return;
                var data = light.GetComponent(t);
                if (data == null) data = light.gameObject.AddComponent(t);
                if (lu != null && lu.CanWrite) return;
                foreach (var m in t.GetMethods(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (m.Name != "SetIntensity") continue;
                    var ps = m.GetParameters();
                    if (ps.Length == 2 && ps[0].ParameterType == typeof(float) && ps[1].ParameterType.IsEnum)
                    {
                        m.Invoke(data, new object[] { physical, Enum.Parse(ps[1].ParameterType, unit) });
                        return;
                    }
                }
            }
            catch (Exception e) { Debug.LogWarning("[Velocity Vault] Could not set HDRP light intensity on " + light.name + ": " + e.Message); }
        }

        static void BuildCamera(Layout layout, Transform top, VV_DayNight dn)
        {
            var go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            go.transform.SetParent(top, false);
            var cam = go.AddComponent<Camera>();
            cam.nearClipPlane = 0.1f;   // sane near/far ratio = no depth flicker
            cam.farClipPlane = 600f;
            go.AddComponent<AudioListener>();
            var demo = go.AddComponent<VV_DemoCamera>();
            var presets = new List<VV_CameraPreset>();
            foreach (var c in layout.cameras)
                presets.Add(new VV_CameraPreset
                {
                    name = c.name.Replace("Cam_", "").Replace('_', ' '),
                    position = V(c.pos),
                    rotation = Q(c.fwd, c.up),
                    fieldOfView = c.vfov
                });
            demo.presets = presets.ToArray();
            demo.dayNight = dn;
            if (presets.Count > 0)
            {
                go.transform.SetPositionAndRotation(presets[0].position, presets[0].rotation);
                cam.fieldOfView = presets[0].fieldOfView;
            }
        }

        // ------------------------------------------------------------------ car lineup demo scenes (car-only editions)
        public const string LineupSuffix = "_Lineup.unity";
        public static string DefaultLineupPath { get { return Root + "/Scenes/VelocityVault_Cars" + LineupSuffix; } }

        public static List<string> LineupScenes()
        {
            var res = new List<string>();
            foreach (var g in FindIn("t:Scene", Root + "/Scenes"))
            {
                var path = AssetDatabase.GUIDToAssetPath(g);
                if (path.EndsWith(LineupSuffix)) res.Add(path);
            }
            res.Sort();
            return res;
        }

        // The scene importer's userData stores "<pipeline>|<car>;<car>;..." so a shipped lineup scene is rebuilt
        // for the active pipeline with exactly the cars it was made with.
        static string[] LineupCars(string scenePath, out string pipeline)
        {
            pipeline = "";
            var imp = AssetImporter.GetAtPath(scenePath);
            if (imp == null || string.IsNullOrEmpty(imp.userData)) return null;
            var parts = imp.userData.Split('|');
            pipeline = parts[0];
            return parts.Length > 1 && parts[1].Length > 0 ? parts[1].Split(';') : null;
        }

        static List<string> AllCarNames()
        {
            var res = new List<string>();
            foreach (var g in FindIn("t:Prefab", PrefabDir + "/Cars"))
                res.Add(Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(g)));
            res.Sort();
            return res;
        }

        /// <summary>Creates the default lineup (car-only packs) and rebuilds lineup scenes made for another pipeline.</summary>
        public static bool UpdateLineups(VVPipeline p, bool automatic, bool force = false)
        {
            bool changed = false;
            var scenes = LineupScenes();
            if (scenes.Count == 0 && !HasKit())
                return BuildLineup(p, DefaultLineupPath, AllCarNames(), automatic);
            foreach (var s in scenes)
            {
                string pipe;
                var cars = LineupCars(s, out pipe);
                if (!force && pipe == p.ToString()) continue;
                changed |= BuildLineup(p, s, cars != null ? new List<string>(cars) : AllCarNames(), automatic);
            }
            return changed;
        }

        static Material LineupFloor(VVPipeline p)
        {
            string path = MaterialsDir + "/ZF_Lineup_Floor.mat";
            var shader = Shader.Find(ShaderName(p));
            if (shader == null) return null;
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool create = m == null;
            if (create) m = new Material(shader);
            m.shader = shader;
            m.shaderKeywords = new string[0];
            m.name = "ZF_Lineup_Floor";
            Apply(m, new MatDef { name = "ZF_Lineup_Floor", color = "#3A3D42", metallic = 0f, smoothness = 0.35f, emission = 0f, alpha = 1f }, p);
            if (create) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Builds a clean showroom-style scene with the given cars side by side (rows of 5, fronts towards the camera).</summary>
        public static bool BuildLineup(VVPipeline p, string scenePath, List<string> carNames, bool automatic)
        {
            var prefabs = new List<GameObject>();
            foreach (var n in carNames)
            {
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/Cars/" + n + ".prefab");
                if (pf != null) prefabs.Add(pf);
            }
            if (prefabs.Count == 0) return false;

            for (int s = SceneManager.sceneCount - 1; s >= 0; s--)
            {
                var sc = SceneManager.GetSceneAt(s);
                if (sc.path != scenePath) continue;
                if (automatic) return false;
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
                if (SceneManager.sceneCount == 1) EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                else EditorSceneManager.CloseScene(sc, true);
            }
            var previous = SceneManager.GetActiveScene();
            bool untitledOpen = false, untitledDirty = false;
            for (int s = 0; s < SceneManager.sceneCount; s++)
            {
                var sc = SceneManager.GetSceneAt(s);
                if (string.IsNullOrEmpty(sc.path)) { untitledOpen = true; untitledDirty |= sc.isDirty; }
            }
            Scene scene;
            bool additive = !untitledOpen;
            if (additive) scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            else
            {
                if (untitledDirty)
                {
                    if (automatic)
                    {
                        Debug.Log("[Velocity Vault] Lineup scene not built yet because an unsaved scene is open. Save it, then use Tools > ZeroFlux > Velocity Vault > Run Full Setup.");
                        return false;
                    }
                    if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
                }
                scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
            SceneManager.SetActiveScene(scene);

            const int perRow = 5;
            const float dx = 4.2f, dz = 9f;
            int rows = (prefabs.Count + perRow - 1) / perRow;
            float width = (Mathf.Min(perRow, prefabs.Count) - 1) * dx;
            float depth = (rows - 1) * dz;

            var top = new GameObject("Velocity Vault Lineup").transform;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor";
            floor.transform.SetParent(top, false);
            floor.transform.position = new Vector3(0f, 0f, depth * 0.5f);
            floor.transform.localScale = new Vector3((width + 30f) / 10f, 1f, (depth + 30f) / 10f);
            var fm = LineupFloor(p);
            if (fm != null) floor.GetComponent<MeshRenderer>().sharedMaterial = fm;
            GameObjectUtility.SetStaticEditorFlags(floor, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic);

            var carsRoot = new GameObject("Cars").transform;
            carsRoot.SetParent(top, false);
            for (int i = 0; i < prefabs.Count; i++)
            {
                int row = i / perRow, col = i % perRow;
                int inRow = Mathf.Min(perRow, prefabs.Count - row * perRow);
                float x = (col - (inRow - 1) * 0.5f) * dx;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[i], scene);
                go.transform.SetParent(carsRoot, false);
                go.transform.SetPositionAndRotation(new Vector3(x, 0f, row * dz), Quaternion.Euler(0f, 180f, 0f)); // cars face +Z: turn them to the camera
            }

            // Lighting: one sun + soft fill (physical units in HDRP)
            var lroot = new GameObject("Lighting").transform;
            lroot.SetParent(top, false);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(lroot, false);
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(45f, 200f, 0f);
            sun.color = new Color(1f, 0.96f, 0.9f);
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            Intensity(sun, p, 60000f, "Lux");
            var fill = new GameObject("Fill").AddComponent<Light>();
            fill.transform.SetParent(lroot, false);
            fill.type = LightType.Directional;
            fill.transform.rotation = Quaternion.Euler(25f, 20f, 0f);
            fill.color = new Color(0.8f, 0.86f, 1f);
            fill.intensity = 0.35f;
            fill.shadows = LightShadows.None;
            Intensity(fill, p, 8000f, "Lux");
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.70f, 0.80f);
            RenderSettings.ambientEquatorColor = new Color(0.50f, 0.50f, 0.48f);
            RenderSettings.ambientGroundColor = new Color(0.25f, 0.24f, 0.22f);
            RenderSettings.sun = sun;
            RenderSettings.fog = false;

            // Camera with preset shots: overview + one per row
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(top, false);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 500f;
            camGo.AddComponent<AudioListener>();
            var demo = camGo.AddComponent<VV_DemoCamera>();
            var presets = new List<VV_CameraPreset>();
            Func<string, Vector3, Vector3, float, VV_CameraPreset> shot = (n, pos, target, fov) =>
                new VV_CameraPreset { name = n, position = pos, rotation = Quaternion.LookRotation(target - pos, Vector3.up), fieldOfView = fov };
            float span = Mathf.Max(width, depth) + 8f;
            presets.Add(shot("Overview", new Vector3(width * 0.45f + 4f, 4f + span * 0.35f, -span * 0.9f), new Vector3(0f, 0.6f, depth * 0.5f), 40f));
            for (int r = 0; r < rows && presets.Count < 6; r++)
                presets.Add(shot("Row " + (r + 1), new Vector3(0f, 1.6f, r * dz - 12f - width * 0.35f), new Vector3(0f, 0.7f, r * dz), 38f));
            if (presets.Count < 6)
                presets.Add(shot("Low Angle", new Vector3(-width * 0.5f - 3f, 0.6f, -5f), new Vector3(width * 0.2f, 0.8f, 0f), 45f));
            demo.presets = presets.ToArray();
            camGo.transform.SetPositionAndRotation(presets[0].position, presets[0].rotation);
            cam.fieldOfView = presets[0].fieldOfView;

            if (p != VVPipeline.HDRP)
            {
                var probe = new GameObject("Reflection Probe").AddComponent<ReflectionProbe>();
                probe.transform.SetParent(top, false);
                probe.transform.position = new Vector3(0f, 2f, depth * 0.5f);
                probe.size = new Vector3(width + 30f, 8f, depth + 30f);
                probe.mode = ReflectionProbeMode.Realtime;
                probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
                probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
                probe.resolution = 128;
            }

            EnsureFolder(Path.GetDirectoryName(scenePath).Replace('\\', '/'));
            EditorSceneManager.SaveScene(scene, scenePath);
            if (additive && previous.IsValid() && previous.isLoaded)
            {
                SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
            var imp = AssetImporter.GetAtPath(scenePath);
            if (imp != null)
            {
                var names = new List<string>();
                foreach (var pf in prefabs) names.Add(pf.name);
                imp.userData = p + "|" + string.Join(";", names.ToArray());
                imp.SaveAndReimport();
            }
            return true;
        }

        // ------------------------------------------------------------------ checks
        /// <summary>True when every model renderer already uses the pack's material assets.</summary>
        public static bool ModelsUseOurMaterials()
        {
            string dir = MaterialsDir + "/";
            foreach (var path in ModelPaths())
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (model == null) return false;
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name.EndsWith("_Collider")) continue;
                    foreach (var m in r.sharedMaterials)
                        if (m == null || !AssetDatabase.GetAssetPath(m).StartsWith(dir)) return false;
                }
            }
            return true;
        }

        public static bool ModelsReady()
        {
            int n = 0, total = 0;
            foreach (var path in ModelPaths())
            {
                total++;
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) n++;
            }
            return total > 0 && n == total;
        }

        /// <summary>Checks the generated content and logs one summary line. Returns the number of problems.</summary>
        public static int Validate(VVPipeline p)
        {
            var problems = new List<string>();
            if (!MaterialsMatch(p)) problems.Add("materials are not set up for " + p);
            if (!ModelsUseOurMaterials()) problems.Add("some models use embedded materials");
            int cars = 0, kit = 0;
            foreach (var g in FindIn("t:Prefab", PrefabDir + "/Cars"))
            {
                cars++;
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g));
                if (go == null) continue;
                if (go.GetComponent<VV_CarInfo>() == null) problems.Add(go.name + ": no VV_CarInfo");
                var mc = go.GetComponentInChildren<MeshCollider>(true);
                if (mc == null || !mc.convex) problems.Add(go.name + ": no convex collider");
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!mf.name.EndsWith("_Body") || mf.sharedMesh == null) continue;
                    float len = mf.sharedMesh.bounds.size.z;
                    if (len < 3f || len > 7.5f) problems.Add(go.name + ": unexpected length " + len.ToString("0.00") + " m (check import scale)");
                }
            }
            kit = FindIn("t:Prefab", PrefabDir + "/Garage_Kit").Length;
            int carModels = FindIn("t:Model", Root + "/Models/Cars").Length;
            int kitModels = FindIn("t:Model", Root + "/Models/Garage_Kit").Length;
            if (cars < carModels) problems.Add("car prefabs: " + cars + " / " + carModels);
            if (kit < kitModels) problems.Add("kit prefabs: " + kit + " / " + kitModels);
            string sceneInfo;
            if (HasKit())
            {
                if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(ScenePath) == null) problems.Add("demo scene missing");
                sceneInfo = ScenePath;
            }
            else
            {
                var ls = LineupScenes();
                if (ls.Count == 0) problems.Add("lineup demo scene missing");
                sceneInfo = string.Join(", ", ls.ToArray());
            }
            if (problems.Count == 0)
                Debug.Log("[Velocity Vault] Ready (" + p + "): " + cars + " cars, " + kit + " kit prefabs, demo scene " + sceneInfo);
            else
                Debug.LogWarning("[Velocity Vault] Setup check found " + problems.Count + " issue(s):\n - " + string.Join("\n - ", problems.ToArray()) +
                                 "\nOpen Tools > ZeroFlux > Velocity Vault > Setup Window and click Run Full Setup.");
            return problems.Count;
        }

        /// <summary>Called automatically after import / script reload. Only creates what is missing; never touches user content.</summary>
        public static void AutoSetup()
        {
            var p = Detect();
            bool changed = false;
            if (!MaterialsMatch(p))
            {
                if (BuildMaterials(p, true) == 0) return;
                changed = true;
            }
            if (!ModelsUseOurMaterials()) { RemapModels(); changed = true; }
            if (!PrefabsExist()) { BuildPrefabs(); changed = true; }
            if (HasKit() && AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(ScenePath) == null) changed |= BuildScene(p, true);
            changed |= UpdateLineups(p, true);
            if (changed) Validate(p);
        }

        // ------------------------------------------------------------------ all-in-one
        public static void RunAll(VVPipeline p)
        {
            try
            {
                int m = BuildMaterials(p);
                if (m == 0) return;
                RemapModels();
                int pf = BuildPrefabs();
                bool sc = HasKit() ? BuildScene(p) : true;
                UpdateLineups(p, false, true);
                Debug.Log("[Velocity Vault] Setup done for " + p + ": " + m + " materials, " + pf + " prefabs" + (sc ? ", demo scene " + ScenePath : ""));
                int issues = Validate(p);
                if (sc) EditorUtility.DisplayDialog("Velocity Vault", issues == 0 ? "Setup complete (" + p + ").\n\nOpen " + (HasKit() ? ScenePath : string.Join(", ", LineupScenes().ToArray())) + " and press Play."
                                                                             : "Setup finished with " + issues + " warning(s). See the Console.", "OK");
            }
            catch (Exception e)
            {
                EditorUtility.ClearProgressBar();
                Debug.LogException(e);
                EditorUtility.DisplayDialog("Velocity Vault", "Setup failed: " + e.Message, "OK");
            }
        }
    }
}
