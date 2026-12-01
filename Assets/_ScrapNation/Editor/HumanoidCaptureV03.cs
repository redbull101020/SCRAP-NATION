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
            var layout=HumanoidBakerV03.ReadLayout();
            var nutSprite=AssetDatabase.LoadAllAssetsAtPath(HumanoidBakerV03.Art+"AssemblyAtlas.png")
                .OfType<Sprite>().Single(s=>s.name=="ReviewNut");
            var nut=HumanoidBakerV03.CreateReviewNut(hero.transform,nutSprite,layout);
            var markers=layout.slots.SelectMany(slot=>slot.variants).ToDictionary(
                v=>Path.GetFileNameWithoutExtension(v.file),v=>v.markers);
            var views=hero.GetComponentsInChildren<SpriteRenderer>().ToDictionary(r=>r.name);
            Vector2 Point(string slot,Func<HumanoidBakerV03.Markers,int[]> select)
            {
                var view=views["View_"+slot];
                var sprite=view.sprite;
                var px=select(markers[sprite.name]);
                var local=(new Vector2(px[0],sprite.rect.height-px[1])-sprite.pivot)/sprite.pixelsPerUnit;
                return view.transform.TransformPoint(local);
            }
            float GripError() => Vector2.Distance(Point("Spanner",m=>m.grip),Point("HandNear",m=>m.grip))*layout.ppu;
            var metrics=new List<string>{"action,kit,left,phase,nearX,nearY,farX,farY,jawX,jawY,gripPx,axisDeg,targetPx"};
            Directory.CreateDirectory(Frames);
            camera.targetTexture=rt;
            try
            {
                foreach(var action in new[]{"Idle","Walk","Work"})
                {
                    nut.enabled = action == "Work";
                    var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(HumanoidBakerV03.Output+action+".anim");
                    // Regular 24 fps plus both sides of every internal drawing switch.
                    int count=Mathf.RoundToInt(clip.length*24);
                    var phases=Enumerable.Range(0,count).Select(i=>(float)i/count).ToList();
                    float[] edges=action=="Idle"?new[]{.68f,.75f}:action=="Walk"?new[]{.05f,.44f,.55f,.94f}:new[]{.29f,.71f};
                    foreach(float edge in edges) { phases.Add(edge-.001f); phases.Add(edge+.001f); }
                    phases.AddRange(edges); phases.Add(.9999f); phases.Add(1f);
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
                            float travel=action=="Walk"?phase*176/layout.ppu*(left?-1:1):0;
                            hero.transform.position=new Vector3(travel,0);
                            camera.transform.position=new Vector3(travel,.97f,-10);
                            clip.SampleAnimation(hero.gameObject,phase*clip.length);
                            hero.SamplePose(Animator.StringToHash("Base Layer."+action),phase);
                            if (!hero.Valid) throw new InvalidDataException(folder);
                            Save(camera,rt,tex,Path.Combine(folder,i.ToString("D3")+".png"));
                            Vector2 n=Point("FootNear",m=>m.sole), f=Point("FootFar",m=>m.sole);
                            Vector2 jaw=Vector2.zero;
                            float grip=0,axis=0,targetError=0;
                            if (action=="Work")
                            {
                                jaw=Point("Spanner",m=>m.jaw);
                                targetError=Vector2.Distance(jaw,nut.transform.position)*layout.ppu;
                                grip=GripError();
                                Vector2 shaft=Point("Spanner",m=>m.axis)-Point("Spanner",m=>m.grip);
                                Vector2 palm=Point("HandNear",m=>m.axis)-Point("HandNear",m=>m.grip);
                                axis=Vector2.Angle(shaft,palm);
                                if (i==0)
                                {
                                    var tool=views["View_Spanner"].transform;
                                    var saved=tool.localPosition;
                                    tool.localPosition+=Vector3.right*(4f/layout.ppu);
                                    if (GripError()<3) throw new InvalidDataException("Missed 4 px tool displacement");
                                    tool.localPosition=saved;
                                }
                            }
                            metrics.Add(FormattableString.Invariant($"{action},{kit},{left},{phase:F6},{n.x:F6},{n.y:F6},{f.x:F6},{f.y:F6},{jaw.x:F6},{jaw.y:F6},{grip:F6},{axis:F6},{targetError:F6}"));
                        }
                    }
                }
                File.WriteAllLines(Path.Combine(Frames,"contacts.csv"),metrics);
                nut.enabled=false;
                var idle=AssetDatabase.LoadAssetAtPath<AnimationClip>(HumanoidBakerV03.Output+"Idle.anim");
                idle.SampleAnimation(hero.gameObject,0);
                hero.transform.position=Vector3.zero;
                camera.transform.position=new Vector3(0,.97f,-10);
                hero.SamplePose(Animator.StringToHash("Base Layer.Idle"),0);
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
