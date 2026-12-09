using System;
using Hollow.BossSide.Boss;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Hollow.BossSide.Arena.EditorTools
{
    /// <summary>
    /// Tools > Hollow Warden > Set Up Visual Polish
    /// Run it once in the Arena scene and once in the Title scene. It:
    ///   1. makes the two Hollow/Sprite Lit FX materials (the boss's body flashes white when hit,
    ///      its flames glow) and puts them on the Summoner;
    ///   2. makes the Deepnest post-processing profile (bloom, vignette, colour grade) and a global
    ///      Volume using it, with ArenaPostFX for the fight's reactions;
    ///   3. turns post-processing on for the cameras in the scene and in the CameraRig prefab.
    /// Running it again keeps your tweaks to the materials and the profile.
    /// </summary>
    public static class VisualPolishTool
    {
        const string ShaderName = "Hollow/Sprite Lit FX";
        const string MaterialDir = "Assets/_Project/BossSide/Boss/Materials";
        const string BodyMaterialPath = MaterialDir + "/Summoner Body.mat";
        const string FlameMaterialPath = MaterialDir + "/Summoner Flame.mat";
        const string ProfileDir = "Assets/_Project/BossSide/Arena/PostFX";
        const string ProfilePath = ProfileDir + "/Deepnest PostFX.asset";
        const string CameraRigPath = "Assets/_Project/PlayerSide/Camera/CameraRig.prefab";

        [MenuItem("Tools/Hollow Warden/Set Up Visual Polish")]
        public static void SetUp()
        {
            if (Shader.Find(ShaderName) == null)
            {
                Debug.LogError($"Shader '{ShaderName}' not found. Wait for Unity to finish importing, then run this again.");
                return;
            }

            MakeMaterials();
            var boss = Object.FindAnyObjectByType<HallowedSummoner>();
            if (boss != null) ApplyBossMaterials(boss);

            var profile = GetOrCreateProfile();
            SetUpVolume(profile);
            int cameras = EnablePostProcessing();

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Debug.Log($"Visual polish set up: post-processing on {cameras} camera(s)" +
                      (boss != null ? ", Summoner materials assigned." : " (no Summoner in this scene)."));
        }

        // ---------- Materials ----------

        static void MakeMaterials()
        {
            GetOrCreateMaterial(BodyMaterialPath, m =>
            {
                m.SetColor("_FlashColor", Color.white);
                m.SetFloat("_GlowStrength", 0f);
            });
            GetOrCreateMaterial(FlameMaterialPath, m =>
            {
                m.SetColor("_GlowColor", new Color(0.75f, 0.88f, 1f));
                m.SetFloat("_GlowStrength", 1.6f);   // pushes the flames past the bloom threshold
            });
        }

        static Material GetOrCreateMaterial(string path, Action<Material> init)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            EnsureFolder(MaterialDir);
            var m = new Material(Shader.Find(ShaderName));
            init(m);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>The body gets the flash material; the flames, the charge glow and the floor markers glow.</summary>
        public static void ApplyBossMaterials(HallowedSummoner boss)
        {
            var bodyMat = AssetDatabase.LoadAssetAtPath<Material>(BodyMaterialPath);
            var flameMat = AssetDatabase.LoadAssetAtPath<Material>(FlameMaterialPath);
            if (bodyMat == null || flameMat == null) return;   // Set Up Visual Polish hasn't been run yet

            var so = new SerializedObject(boss);
            Assign(so.FindProperty("body").objectReferenceValue as SpriteRenderer, bodyMat);
            Assign(so.FindProperty("chargeGlow").objectReferenceValue as SpriteRenderer, flameMat);
            Assign(so.FindProperty("markerTemplate").objectReferenceValue as SpriteRenderer, flameMat);
            if (so.FindProperty("flameTemplate").objectReferenceValue is Component flame)
                foreach (var r in flame.GetComponentsInChildren<SpriteRenderer>(true)) Assign(r, flameMat);
        }

        static void Assign(SpriteRenderer r, Material m)
        {
            if (r == null || m == null) return;
            Undo.RecordObject(r, "Assign material");
            r.sharedMaterial = m;
            PrefabUtility.RecordPrefabInstancePropertyModifications(r);
        }

        // ---------- Post-processing ----------

        static VolumeProfile GetOrCreateProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile == null)
            {
                EnsureFolder(ProfileDir);
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }

            // Only effects missing from the profile are added, so tweaks made in the Inspector survive.
            Ensure<Bloom>(profile, b =>
            {
                b.threshold.Override(0.95f);
                b.intensity.Override(1.1f);
                b.scatter.Override(0.65f);
                b.tint.Override(new Color(0.85f, 0.92f, 1f));
            });
            Ensure<Vignette>(profile, v =>
            {
                v.intensity.Override(0.32f);
                v.smoothness.Override(0.45f);
                v.color.Override(Color.black);
            });
            Ensure<ColorAdjustments>(profile, c =>
            {
                c.contrast.Override(10f);
                c.saturation.Override(-8f);
            });
            Ensure<ChromaticAberration>(profile, c => c.intensity.Override(0f));   // ArenaPostFX drives it

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        static void Ensure<T>(VolumeProfile profile, Action<T> init) where T : VolumeComponent
        {
            if (profile.Has<T>()) return;
            var c = profile.Add<T>();
            c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            init(c);
            AssetDatabase.AddObjectToAsset(c, profile);
        }

        static void SetUpVolume(VolumeProfile profile)
        {
            var go = GameObject.Find("Post Processing");
            if (go == null)
            {
                go = new GameObject("Post Processing");
                Undo.RegisterCreatedObjectUndo(go, "Add Post Processing");
            }
            var volume = go.GetComponent<Volume>();
            if (volume == null) volume = Undo.AddComponent<Volume>(go);
            Undo.RecordObject(volume, "Post Processing");
            volume.isGlobal = true;
            volume.priority = 1f;
            volume.sharedProfile = profile;
            if (go.GetComponent<ArenaPostFX>() == null) Undo.AddComponent<ArenaPostFX>(go);
        }

        static int EnablePostProcessing()
        {
            int count = 0;
            foreach (var cam in Object.FindObjectsByType<Camera>())
            {
                var data = cam.GetUniversalAdditionalCameraData();
                Undo.RecordObject(data, "Enable post-processing");
                data.renderPostProcessing = true;
                PrefabUtility.RecordPrefabInstancePropertyModifications(data);
                count++;
            }

            // The rig prefab too, so every scene that uses it gets it.
            if (AssetDatabase.LoadAssetAtPath<GameObject>(CameraRigPath) != null)
            {
                var root = PrefabUtility.LoadPrefabContents(CameraRigPath);
                foreach (var cam in root.GetComponentsInChildren<Camera>(true))
                    cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
                PrefabUtility.SaveAsPrefabAsset(root, CameraRigPath);
                PrefabUtility.UnloadPrefabContents(root);
            }
            return count;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
