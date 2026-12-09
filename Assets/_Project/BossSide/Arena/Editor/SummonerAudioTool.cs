using Hollow.BossSide.Boss;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hollow.BossSide.Arena.EditorTools
{
    /// <summary>
    /// Tools > Hollow Warden > Add Summoner Sounds
    /// Adds the SummonerAudio component to the Hallowed Summoner in the open scene (if missing) and
    /// fills in its clips from BossSide/Audio/Summoner. Volumes keep whatever you've set.
    /// Also run by Add Hallowed Summoner, so a rebuilt boss keeps its sounds.
    /// </summary>
    public static class SummonerAudioTool
    {
        const string SoundDir = "Assets/_Project/BossSide/Audio/Summoner/";

        static readonly (string field, string file)[] Clips =
        {
            ("throwCharge", "summoner_throw_charge"),
            ("throwRelease", "summoner_throw_release"),
            ("fireballLoop", "summoner_fireball_loop"),
            ("rise", "summoner_whoosh"),
            ("slamWarning", "summoner_slam_warning"),
            ("slamDrop", "summoner_slam_drop"),
            ("slamBoom", "summoner_slam_boom"),
            ("eruption", "summoner_eruption"),
            ("returnWhoosh", "summoner_whoosh"),
            ("notice", "summoner_notice"),
            ("phaseRoar", "summoner_roar"),
            ("deathCry", "summoner_death_cry"),
            ("deathFall", "summoner_death_fall"),
            ("idleDrone", "summoner_idle_drone"),
            ("dashCharge", "summoner_throw_charge"),
            ("dashWhoosh", "summoner_whoosh"),
        };

        [MenuItem("Tools/Hollow Warden/Add Summoner Sounds")]
        public static void AddToScene()
        {
            var boss = Object.FindAnyObjectByType<HallowedSummoner>();
            if (boss == null) { Debug.LogError("No Hallowed Summoner in the open scene."); return; }
            Assign(boss);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Selection.activeGameObject = boss.gameObject;
        }

        public static void Assign(HallowedSummoner boss)
        {
            var audio = boss.GetComponent<SummonerAudio>();
            if (audio == null) audio = Undo.AddComponent<SummonerAudio>(boss.gameObject);

            var so = new SerializedObject(audio);
            int found = 0;
            foreach (var (field, file) in Clips)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(SoundDir + file + ".wav");
                if (clip == null) { Debug.LogWarning($"Sound not found: {SoundDir}{file}.wav"); continue; }
                so.FindProperty(field + ".clip").objectReferenceValue = clip;
                found++;
            }
            so.ApplyModifiedProperties();
            MakeLoopsCompressed();
            Debug.Log($"Summoner sounds: {found} of {Clips.Length} clips assigned.");
        }

        /// The two long loops don't need to sit decompressed in memory.
        static void MakeLoopsCompressed()
        {
            foreach (var file in new[] { "summoner_fireball_loop", "summoner_idle_drone" })
            {
                if (!(AssetImporter.GetAtPath(SoundDir + file + ".wav") is AudioImporter importer)) continue;
                var settings = importer.defaultSampleSettings;
                if (settings.loadType == AudioClipLoadType.CompressedInMemory) continue;
                settings.loadType = AudioClipLoadType.CompressedInMemory;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
            }
        }
    }
}
