using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ScrapNation.Spike
{
    public static class SpikeBuild
    {
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.orthographic = true;
            cam.transform.position = new Vector3(0, 1, -10);
            new GameObject("Runner").AddComponent<SpikeRunner>();
            EditorSceneManager.SaveScene(scene, "Assets/Spike.unity");
            var result = BuildPipeline.BuildPlayer(new[] { "Assets/Spike.unity" }, "Build/Spike.exe",
                BuildTarget.StandaloneWindows64, BuildOptions.Development);
            if (result.summary.result != BuildResult.Succeeded) throw new IOException(result.summary.result.ToString());
        }
    }
}
