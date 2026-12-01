using System.IO;
using ScrapNation.Presentation;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace ScrapNation.EditorArt
{
    public static class SalvageYardBaker
    {
        public const string Folder = "Assets/_ScrapNation/Experiments/P0/";
        public const string ScenePath = Folder + "SN_P0_SalvageYard.unity";

        [MenuItem("Scrap Nation/P0/Rebuild salvage yard")]
        public static void Bake()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            var scene = EditorSceneManager.OpenScene(EnsembleBaker.ScenePath);
            var review = Object.FindAnyObjectByType<EnsembleReview>();
            var yard = review.gameObject.AddComponent<SalvageYard>();
            yard.name = "Salvage session";
            yard.collectors = new[] { review.carrier, review.walker };
            yard.hero = review.mechanic;
            yard.hero.name = "Player";
            yard.collectors[0].name = "Collector 1";
            yard.collectors[1].name = "Collector 2";
            string path = Folder + "SalvagePreset.asset";
            yard.preset = AssetDatabase.LoadAssetAtPath<YardPreset>(path);
            if (!yard.preset)
            {
                yard.preset = ScriptableObject.CreateInstance<YardPreset>();
                AssetDatabase.CreateAsset(yard.preset, path);
            }
            var rules = yard.preset.Copy();
            for (int i = 0; i < yard.collectors.Length; i++)
            {
                var go = yard.collectors[i];
                go.transform.position = new Vector3(rules.StartX(i) / (float)ScrapNation.Core.HaulRules.UnitsPerMetre, -.08f + i * .14f, 0);
                go.GetComponent<SortingGroup>().sortingOrder = 2 - i;
                PrefabUtility.RecordPrefabInstancePropertyModifications(go.GetComponent<SortingGroup>());
                PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
            }
            yard.hero.transform.position = new Vector3(0, -.24f, 0);
            PrefabUtility.RecordPrefabInstancePropertyModifications(yard.hero.transform);
            yard.ground = new[] { review.plate, review.bin, review.pile, review.intake };
            yard.mutedGround = review.mutedGround;
            yard.yardCamera = review.reviewCamera;
            Object.DestroyImmediate(review.nut.gameObject);
            Object.DestroyImmediate(review);
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException(ScenePath);
        }

        [MenuItem("Scrap Nation/P0/Build Windows development player")]
        public static void BuildWindows()
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { ScenePath }, locationPathName = "Builds/P0Windows/ScrapNation.exe",
                target = BuildTarget.StandaloneWindows64, options = BuildOptions.Development
            });
            if (report == null || report.summary.result != BuildResult.Succeeded)
                throw new IOException("Windows Player build failed; see the Editor build log.");
        }
    }
}
