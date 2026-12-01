using System.IO;
using System.Linq;
using ScrapNation.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ScrapNation.EditorArt
{
    public static class EnsembleBaker
    {
        public const string ScenePath = HumanoidBakerV03.Output + "SN_Humanoid_Ensemble_V03.unity";

        [MenuItem("Scrap Nation/V03/Rebuild ensemble review")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HumanoidBakerV03.Prefab);
            var target = AssetDatabase.LoadAllAssetsAtPath(HumanoidBakerV03.Art + "AssemblyAtlas.png")
                .OfType<Sprite>().Single(s => s.name == "ReviewNut");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var review = new GameObject("Ensemble review").AddComponent<EnsembleReview>();
            review.plate = Layer("EnsemblePlate", 1050, 640, -100);
            review.bin = Layer("EnsembleBin", 1159, 660, 0);
            review.pile = Layer("PileAssembly", 858, 650, -9);
            review.intake = Layer("IntakeAssembly", 1344, 565, -10);
            review.walker = Actor(prefab, "Walker", 2.65f, .10f, -1);
            review.carrier = Actor(prefab, "Lantern carrier", -1.35f, -.07f, 2);
            review.mechanic = Actor(prefab, "Mechanic", -3.3f, 0, 3);
            review.nut = HumanoidBakerV03.CreateReviewNut(review.mechanic.transform, target, HumanoidBakerV03.ReadLayout());
            review.reviewCamera = new GameObject("Review camera").AddComponent<Camera>();
            review.reviewCamera.tag = "MainCamera";
            review.reviewCamera.orthographic = true;
            review.reviewCamera.orthographicSize = 2.895f;
            review.reviewCamera.transform.position = new Vector3(0, 1f, -10);
            review.reviewCamera.clearFlags = CameraClearFlags.SolidColor;
            review.reviewCamera.allowHDR = review.reviewCamera.allowMSAA = false;
            string materialPath = HumanoidBakerV03.Art + "EnsembleGround.mat";
            review.originalGround = review.plate.sharedMaterial;
            review.mutedGround = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (!review.mutedGround)
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(HumanoidBakerV03.Art + "EnsembleGround.shader");
                review.mutedGround = new Material(shader);
                AssetDatabase.CreateAsset(review.mutedGround, materialPath);
            }
            review.SetContrast(true);
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException(ScenePath);
        }

        private static HumanoidV03 Actor(GameObject prefab, string label, float x, float y, int order)
        {
            var actor = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            actor.name = label;
            actor.transform.position = new Vector3(x, y);
            actor.GetComponent<SortingGroup>().sortingOrder = order;
            PrefabUtility.RecordPrefabInstancePropertyModifications(actor.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(actor.GetComponent<SortingGroup>());
            return actor.GetComponent<HumanoidV03>();
        }

        private static SpriteRenderer Layer(string label, float sourceX, float sourceY, int order)
        {
            string path = HumanoidBakerV03.Art + label + ".png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!importer) throw new FileNotFoundException("Run ensemble_art.py first", path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 88;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();
            var renderer = new GameObject(label).AddComponent<SpriteRenderer>();
            renderer.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            renderer.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            renderer.sortingOrder = order;
            renderer.transform.position = new Vector3((sourceX - 1050) / 88, (728 - sourceY) / 88);
            return renderer;
        }
    }
}
