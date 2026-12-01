using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Globalization;
using ScrapNation.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ScrapNation.EditorArt
{
    public static class HumanoidCaptureV03
    {
        private const string Frames = "Library/HumanoidV03Frames";
        [MenuItem("Scrap Nation/Humanoid V03/Capture phase sheets")]
        public static void Run()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var previous = EditorSceneManager.GetSceneManagerSetup();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HumanoidBakerV03.Prefab);
            var hero = ((GameObject)PrefabUtility.InstantiatePrefab(prefab)).GetComponent<HumanoidV03>();
            var camera = new GameObject("Capture",typeof(Camera)).GetComponent<Camera>();
            camera.orthographic=true; camera.orthographicSize=1.05f;
            camera.transform.position=new Vector3(0,.97f,-10);
            camera.clearFlags=CameraClearFlags.SolidColor; camera.backgroundColor=Color.clear;
            camera.allowHDR=false; camera.allowMSAA=false;
            var rt=new RenderTexture(356,450,24,RenderTextureFormat.ARGB32);
            var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGBA32,false);
            var oldRT=RenderTexture.active;
            var metrics=new List<string>{"action,kit,left,phase,nearX,nearY,farX,farY,jawX,jawY"};
            var near=hero.transform.Find("Pelvis/ThighNear/ShinNear/FootNear");
            var far=hero.transform.Find("Pelvis/ThighFar/ShinFar/FootFar");
            var hand=hero.transform.Find("Pelvis/Spine/UpperArmNear/ForearmNear/HandNear");
            Directory.CreateDirectory(Frames);
            camera.targetTexture=rt;
            try
            {
                foreach(var action in new[]{"Idle","Walk","Work"})
                {
                    var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(HumanoidBakerV03.Output+action+".anim");
                    // Regular 24 fps plus both sides of every internal drawing switch.
                    int count=Mathf.RoundToInt(clip.length*24);
                    var phases=Enumerable.Range(0,count).Select(i=>(float)i/count).ToList();
                    float[] edges=action=="Idle"?new[]{.68f,.75f}:action=="Walk"?new[]{.05f,.44f,.55f,.94f}:new[]{.29f,.71f};
                    foreach(float edge in edges) { phases.Add(edge-.001f); phases.Add(edge+.001f); }
                    foreach(bool left in new[]{false,true})
                    foreach(string kit in new[]{"Shop","Yard"})
                    {
                        hero.Dress(kit=="Shop"?HumanoidV03.Mechanic:HumanoidV03.Yard|Outfit.Tool);
                        hero.FaceLeft(left);
                        string folder=Path.Combine(Frames,action+"_"+kit+"_"+(left?"L":"R"));
                        Directory.CreateDirectory(folder);
                        for(int i=0;i<phases.Count;i++)
                        {
                            float phase=phases[i];
                            clip.SampleAnimation(hero.gameObject,phase*clip.length); hero.ApplyDrawings();
                            Save(camera,rt,tex,Path.Combine(folder,i.ToString("D3")+".png"));
                            var n=near.TransformPoint(new Vector3(8,-50)/360);
                            var f=far.TransformPoint(new Vector3(14,-55)/360);
                            var jaw=hand.TransformPoint(new Vector3(3,64)/360);
                            metrics.Add(FormattableString.Invariant($"{action},{kit},{left},{phase:F6},{n.x:F6},{n.y:F6},{f.x:F6},{f.y:F6},{jaw.x:F6},{jaw.y:F6}"));
                        }
                    }
                }
                File.WriteAllLines(Path.Combine(Frames,"contacts.csv"),metrics);
                var idle=AssetDatabase.LoadAssetAtPath<AnimationClip>(HumanoidBakerV03.Output+"Idle.anim");
                idle.SampleAnimation(hero.gameObject,0);
                hero.FaceLeft(false);
                for(int i=0;i<4;i++)
                {
                    hero.Dress((HumanoidV03.Mechanic & ~(Outfit.Hair|Outfit.Goggles)) |
                              ((i&1)>0?Outfit.Hair:0) | ((i&2)>0?Outfit.Goggles:0));
                    Save(camera,rt,tex,Path.Combine(Frames,"Head"+i+".png"));
                }
                hero.Dress(HumanoidV03.Mechanic|Outfit.Portrait);
                Save(camera,rt,tex,Path.Combine(Frames,"Portrait.png"));
            }
            finally
            {
                camera.targetTexture=null; RenderTexture.active=oldRT;
                UnityEngine.Object.DestroyImmediate(tex); rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
                if (previous.Length>0 && previous.All(s=>!string.IsNullOrEmpty(s.path))) EditorSceneManager.RestoreSceneManagerSetup(previous);
                else EditorSceneManager.OpenScene(HumanoidBakerV03.ScenePath);
            }
        }
        private static void Save(Camera camera,RenderTexture rt,Texture2D texture,string path)
        {
            camera.Render(); RenderTexture.active=rt;
            texture.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0); texture.Apply();
            File.WriteAllBytes(path,texture.EncodeToPNG());
        }
    }
}
