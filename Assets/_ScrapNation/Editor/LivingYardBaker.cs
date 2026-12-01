using System.IO;
using ScrapNation.Core;
using ScrapNation.Presentation;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ScrapNation.EditorArt
{
    public static class LivingYardBaker
    {
        public const string Folder = "Assets/_ScrapNation/Experiments/PrototypeA/";
        public const string ScenePath = Folder + "SN_Prototype_A.unity";
        private static Sprite Art(string name)
        {
            string path = "Assets/_ScrapNation/Art/PrototypeA/" + name + ".png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.textureType != TextureImporterType.Sprite || importer.spritePixelsPerUnit != 160 ||
                importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 160;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        [MenuItem("Scrap Nation/Prototype A/Rebuild scene")]
        public static void Bake()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            var scene = EditorSceneManager.OpenScene(SalvageYardBaker.ScenePath);
            var yard = Object.FindAnyObjectByType<SalvageYard>();
            var living = yard.gameObject.AddComponent<LivingYardView>();
            yard.livingView = living;
            var preset = AssetDatabase.LoadAssetAtPath<YardPreset>(Folder + "LivingPreset.asset");
            if (!preset)
            {
                preset = ScriptableObject.CreateInstance<YardPreset>();
                preset.livingYard = true;
                preset.supply = 40;
                preset.slots = 3;
                preset.capacity = 4;
                preset.speed = 6;
                preset.development = LivingRules.FirstPlaytest;
                AssetDatabase.CreateAsset(preset, Folder + "LivingPreset.asset");
            }
            yard.preset = preset;
            living.residentPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HumanoidBakerV03.Prefab).GetComponent<HumanoidV03>();
            living.cart = Art("Handcart");
            living.load = Art("CartLoad");
            living.harpoon = Art("Harpoon");
            living.shoulder = Art("Shoulder");
            living.bracer = Art("Bracer");
            living.chest = Art("Breastplate");
            living.visor = Art("Visor");
            living.pile = yard.ground[2];
            living.pawn = yard.ground[1];
            living.metal = yard.ground[3];
            SetX(living.pile, preset.pileX / 360f);
            SetX(living.pawn, preset.depotX / 360f);
            SetX(living.metal, preset.development.metalX / 360f);
            var flag = new GameObject("Camp flag").AddComponent<SpriteRenderer>();
            flag.sprite = Art("CampFlag");
            flag.transform.position = new Vector3(-.65f, .69f);
            flag.sortingOrder = -3;
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException(ScenePath);
        }

        private static void SetX(SpriteRenderer renderer, float x)
        {
            var pos = renderer.transform.position;
            renderer.transform.position = new Vector3(x, pos.y, pos.z);
        }

        [MenuItem("Scrap Nation/Prototype A/Build Windows player")]
        public static void BuildWindows()
        {
            var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { ScenePath }, locationPathName = "Builds/PrototypeA/ScrapNation.exe",
                target = BuildTarget.StandaloneWindows64, options = BuildOptions.Development
            });
            if (result.summary.result != BuildResult.Succeeded) throw new IOException("Prototype A build failed");
        }
    }
}
