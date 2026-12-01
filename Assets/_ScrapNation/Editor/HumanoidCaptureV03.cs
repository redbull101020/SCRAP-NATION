using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Text;
using ScrapNation.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace ScrapNation.EditorTools
{
    public static class HumanoidCaptureV03
    {
        [MenuItem("Tools/Scrap Nation/Capture Humanoid Assembly V03")]
        public static void Capture()
        {
            const string dir="Library/HumanoidFramesV03";
            Directory.CreateDirectory(dir);
            var previous=SceneManager.GetActiveScene();
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            var rt=RenderTexture.GetTemporary(360,390,24,RenderTextureFormat.ARGB32);
            var px=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            var old=RenderTexture.active;
            try
            {
                var cam=new GameObject("Capture").AddComponent<Camera>();cam.enabled=false;
                cam.cullingMask=1<<31;cam.orthographic=true;cam.orthographicSize=1.09f;
                cam.transform.position=new Vector3(0,.98f,-10);cam.clearFlags=CameraClearFlags.SolidColor;
                cam.backgroundColor=Color.green;cam.targetTexture=rt;
                void Shot(string name)
                {
                    cam.Render();RenderTexture.active=rt;
                    px.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);px.Apply();
                    File.WriteAllBytes(Path.Combine(dir,name+".png"),px.EncodeToPNG());
                }
                var trace=new StringBuilder("action,frame,kit,left,face,nearSwing,farSwing,tool,jawX,jawY\n");
                foreach(bool v3 in new[]{false,true})
                {
                    var actor=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(v3?HumanoidBakerV03.Prefab:HumanoidBakerV02.Prefab));
                    foreach(var t in actor.GetComponentsInChildren<Transform>())t.gameObject.layer=31;
                    var v=actor.GetComponent<HumanoidPreviewV03>();
                    var prev=actor.GetComponent<HumanoidPreviewV02>();
                    var anim=actor.GetComponent<Animator>();
                    var hand=actor.GetComponentsInChildren<Transform>().Single(t=>t.name=="Hand_Near");
                    var rest=actor.GetComponentsInChildren<Transform>().Where(t=>t!=actor.transform).ToDictionary(t=>t,t=>(t.localPosition,t.localRotation));
                    cam.Render();
                    foreach(var clip in anim.runtimeAnimatorController.animationClips)
                    {
                        foreach(var node in rest)node.Key.SetLocalPositionAndRotation(node.Value.localPosition,node.Value.localRotation);
                        for(int kit=0;kit<2;kit++)
                        for(int face=0;face<2;face++)
                        {
                            var outfit=HumanoidWear.Tool|HumanoidWear.Hair|(kit==0?HumanoidWear.Boots|HumanoidWear.Goggles:HumanoidWear.Jacket|HumanoidWear.Scarf);
                            actor.transform.localScale=new Vector3(face==1?-1:1,1,1);
                            if(v3)v.Dress(outfit);
                            else {prev.SetClothing(kit!=0);prev.SetBoots(kit==0);prev.SetScarf(kit!=0);}
                            for(int i=0;i<48;i++)
                            {
                                if (v3) v.SampleForReview(clip,clip.length*i/48f);
                                else clip.SampleAnimation(actor,clip.length*i/48f);
                                if(v3)
                                {
                                    Vector3 jaw=hand.TransformPoint(new Vector3(17,51)/360);
                                    trace.AppendLine(FormattableString.Invariant($"{clip.name},{i},{kit},{face},{v.facePose},{v.nearSwing},{v.farSwing},{v.work},{jaw.x:F6},{jaw.y:F6}"));
                                }
                                if(v3 || (face==0 && i%6==0))
                                    Shot($"{(v3?"V03":"V02")}-{clip.name}-{kit}-{face}-{i:00}");
                            }
                            if(v3 && kit==0 && face==0)
                            {
                                var times=AnimationUtility.GetCurveBindings(clip).Where(b=>b.type==typeof(HumanoidPreviewV03))
                                    .SelectMany(b=>AnimationUtility.GetEditorCurve(clip,b).keys.Select(k=>k.time)).Distinct().Where(t=>t>0);
                                foreach(float key in times)
                                foreach(int sign in new[]{-1,1})
                                {
                                    v.SampleForReview(clip,key+sign*.0001f);
                                    Shot($"Edge-{clip.name}-{Mathf.RoundToInt(key*10000):00000}-{(sign<0?"pre":"post")}");
                                }
                                if(clip.name=="Idle")
                                {
                                    v.SampleForReview(clip,0);
                                    for(int mask=0;mask<4;mask++)
                                    {
                                        var bits=HumanoidWear.Boots;
                                        if((mask&1)!=0)bits|=HumanoidWear.Hair;
                                        if((mask&2)!=0)bits|=HumanoidWear.Goggles;
                                        v.Dress(bits);Shot("Head-"+mask);
                                    }
                                }
                            }
                        }
                    }
                    Object.DestroyImmediate(actor);
                }
                File.WriteAllText(Path.Combine(dir,"phases.csv"),trace.ToString());
            }
            finally
            {
                RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(px);
                SceneManager.SetActiveScene(previous);EditorSceneManager.CloseScene(scene,true);
            }
        }
    }
}