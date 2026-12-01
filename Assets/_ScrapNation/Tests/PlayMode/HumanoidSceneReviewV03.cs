#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using ScrapNation.Presentation;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ScrapNation.Tests
{
    public sealed class HumanoidSceneReviewV03
    {
        [UnityTest] public IEnumerator SceneSwitchesAndRecordsWhenRequested()
        {
            const string path="Assets/_ScrapNation/Experiments/HumanoidAssemblyV03/SN_Humanoid_Assembly_V03.unity";
            var original=SceneManager.GetActiveScene();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path,new LoadSceneParameters(LoadSceneMode.Additive));
            var scene=SceneManager.GetSceneByPath(path);
            AssemblyReview panel=null;
            Camera camera=null;
            foreach(var obj in scene.GetRootGameObjects())
            {
                if(obj.TryGetComponent<AssemblyReview>(out var controls)) panel=controls;
                if(obj.TryGetComponent<Camera>(out var found)) camera=found;
            }
            Assert.NotNull(panel); Assert.NotNull(camera);
            yield return null;
            var a=panel.first; var b=panel.second;
            Assert.AreEqual(HumanoidV03.Yard,b.Appearance);
            Assert.Less(b.transform.localScale.x,0);
            float clock=Time.captureDeltaTime;
            const string output="Library/HumanoidV03Movie";
            bool record=Array.IndexOf(Environment.GetCommandLineArgs(),"-snV03Record")>=0;
            RenderTexture rt=null; Texture2D texture=null;
            var old=RenderTexture.active;
            try
            {
                if(record)
                {
                    Directory.CreateDirectory(output);
                    rt=new RenderTexture(896,480,24,RenderTextureFormat.ARGB32);
                    texture=new Texture2D(896,480,TextureFormat.RGB24,false);
                    camera.targetTexture=rt;
                }
                Time.captureDeltaTime=1/24f;
                for(int i=0;i<216;i++)
                {
                    switch(i)
                    {
                        case 0: panel.Select(a); panel.Play("Idle"); break;
                        case 48: panel.Select(b); panel.Play("Walk"); panel.Select(a); panel.Play("Walk"); panel.Travel(true); break;
                        case 72: panel.Travel(false); a.FaceLeft(true); break;
                        case 96: panel.Select(b); b.Dress(HumanoidV03.Yard|Outfit.Tool); panel.Play("Work"); panel.Select(a); panel.Play("Work"); break;
                        case 125: a.Dress(HumanoidV03.Mechanic & ~(Outfit.Jacket|Outfit.Scarf|Outfit.Goggles)); break;
                        case 144: b.FaceLeft(false); a.Dress(a.Appearance & ~Outfit.Boots); break;
                        case 168: panel.Select(b); panel.Play("Idle"); panel.Select(a); panel.Play("Idle"); a.FaceLeft(false); break;
                        case 192: a.Dress(HumanoidV03.Mechanic); break;
                    }
                    yield return null;
                    if(record)
                    {
                        camera.Render(); RenderTexture.active=rt;
                        texture.ReadPixels(new Rect(0,0,896,480),0,0); texture.Apply();
                        File.WriteAllBytes(Path.Combine(output,i.ToString("D3")+".png"),texture.EncodeToPNG());
                    }
                }
                Assert.AreEqual(HumanoidV03.Mechanic,a.Appearance);
                Assert.AreEqual(HumanoidV03.Yard|Outfit.Tool,b.Appearance);
                Assert.True(a.GetComponent<Animator>().GetCurrentAnimatorStateInfo(0).IsName("Idle"));
            }
            finally
            {
                Time.captureDeltaTime=clock;
                camera.targetTexture=null; RenderTexture.active=old;
                if(rt) { rt.Release(); UnityEngine.Object.Destroy(rt); }
                if(texture) UnityEngine.Object.Destroy(texture);
            }
            SceneManager.SetActiveScene(original);
            yield return SceneManager.UnloadSceneAsync(scene);
        }
    }
}
#endif
