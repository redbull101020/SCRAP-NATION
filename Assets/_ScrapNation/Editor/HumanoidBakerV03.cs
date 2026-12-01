using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using ScrapNation.Presentation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ScrapNation.EditorTools
{
    public static class HumanoidBakerV03
    {
        public const string Folder="Assets/_ScrapNation/Experiments/HumanoidAssemblyV03";
        public const string Prefab=Folder+"/SN_Humanoid_V03.prefab";
        public const string Scene=Folder+"/SN_Humanoid_Assembly_V03.unity";
        [Serializable] private class Layout { public Part[] slots; }
        [Serializable] private class Part
        {
            public string name,joint,source;
            public int order;
            public float offsetX,offsetY;
            public bool shared;
            public Drawing[] variants;
        }
        [Serializable] private class Drawing { public string path; }
        private static readonly string[] Motions={"Idle","Walk","Work"};

        [MenuItem("Tools/Scrap Nation/Bake Humanoid Assembly V03")]
        public static void Bake()
        {
            var outputs=Motions.Select(m=>Folder+"/"+m+".anim").Concat(new[]{Folder+"/Assembly.controller",Prefab,Scene}).ToArray();
            const string receipt="Tools/HumanoidAssemblyV03/bake.sha256";
            bool existing=outputs.All(File.Exists);
            string Hash(string file)
            {
                using var sha=SHA256.Create();
                return BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(File.ReadAllText(file).Replace("\r\n","\n")))).Replace("-","").ToLowerInvariant();
            }
            string inputs=Hash("Tools/HumanoidAssemblyV03/layout.json")+Hash("Assets/_ScrapNation/Editor/HumanoidBakerV03.cs")+Hash(HumanoidBakerV02.Prefab)
                +string.Concat(Motions.Select(m=>Hash(HumanoidAssemblyBaker.Folder+"/"+m+".anim")));
            if(existing)
            {
                var lines=File.ReadAllLines(receipt);
                if (!outputs.Select(Hash).SequenceEqual(lines.Skip(1)))
                    throw new IOException("V03 outputs have local edits. Preserve them before baking.");
                if(lines[0]==inputs)return;
                if(SceneManager.GetSceneByPath(Scene).isLoaded)
                    throw new InvalidOperationException("Close the saved V03 scene before rebaking.");
            }
            else if(outputs.Any(p=>File.Exists(p)||File.Exists(p+".meta")))
                throw new IOException("Partial V03 output. Inspect before rebuilding.");
            var specs=JsonUtility.FromJson<Layout>(File.ReadAllText("Tools/HumanoidAssemblyV03/layout.json")).slots;
            var drawings=new Dictionary<string,Sprite[]>();
            foreach(var p in specs)
                drawings[p.name]=p.shared ? new[]{AssetDatabase.LoadAssetAtPath<Sprite>(p.source)} : p.variants.Select(d=>Import(d.path)).ToArray();
            if(drawings.Values.Any(set=>set.Any(s=>!s))) throw new InvalidDataException("Missing V03 drawing");
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            var previous=SceneManager.GetActiveScene();
            if(string.IsNullOrEmpty(previous.path))
            {
                if(previous.isDirty) throw new InvalidOperationException("Save the open scene first.");
                previous=EditorSceneManager.OpenScene(HumanoidBakerV02.Scene);
            }
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try
            {
                var original=AssetDatabase.LoadAssetAtPath<GameObject>(HumanoidBakerV02.Prefab);
                var actor=Object.Instantiate(original);actor.name="SN_Humanoid_V03";
                Object.DestroyImmediate(actor.GetComponent<HumanoidPreviewV02>());
                var v=actor.AddComponent<HumanoidPreviewV03>();
                var bones=actor.GetComponentsInChildren<Transform>().ToDictionary(t=>t.name);
                var renderers=actor.GetComponentsInChildren<SpriteRenderer>().ToDictionary(t=>t.name);
                var slots=new List<DrawingSlot>();
                foreach(var p in specs)
                {
                    if(!renderers.TryGetValue(p.name+"_View",out var sr))
                        sr=new GameObject(p.name+"_View").AddComponent<SpriteRenderer>();
                    sr.transform.SetParent(bones[p.joint],false);
                    sr.transform.localPosition=new Vector3(p.offsetX,p.offsetY)/360f;
                    sr.sharedMaterial=renderers["Torso_View"].sharedMaterial;sr.sortingOrder=p.order;
                    slots.Add(new DrawingSlot{name=p.name,renderer=sr,drawings=drawings[p.name]});
                }
                v.slots=slots.ToArray();v.Resolve();
                var controller=existing ? AssetDatabase.LoadAssetAtPath<AnimatorController>(Folder+"/Assembly.controller") : AnimatorController.CreateAnimatorControllerAtPath(Folder+"/Assembly.controller");
                var animator=actor.GetComponent<Animator>();animator.keepAnimatorStateOnDisable=true;
                foreach(string motion in Motions)
                {
                    var src=AssetDatabase.LoadAssetAtPath<AnimationClip>(HumanoidAssemblyBaker.Folder+"/"+motion+".anim");
                    var clip=Object.Instantiate(src);clip.name=motion;
                    foreach(string side in new[]{"Near","Far"})
                    foreach(string limb in new[]{"Thigh","Shin","Foot","Hand"})
                    {
                        var bind=Rotation(actor.transform,bones[limb+"_"+side]);
                        if(AnimationUtility.GetEditorCurve(clip,bind)==null)
                            AnimationUtility.SetEditorCurve(clip,bind,AnimationCurve.Constant(0,src.length,0));
                    }
                    if(motion=="Work") KeyWork(clip,actor.transform,bones);
                    SetPoses(clip,motion,src.length);
                    string path=Folder+"/"+motion+".anim";
                    if(existing)
                    {
                        var destination=AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                        EditorUtility.CopySerialized(clip,destination);EditorUtility.SetDirty(destination);Object.DestroyImmediate(clip);
                    }
                    else { AssetDatabase.CreateAsset(clip,path);controller.AddMotion(clip); }
                }
                animator.runtimeAnimatorController=controller;
                PrefabUtility.SaveAsPrefabAssetAndConnect(actor,Prefab,InteractionMode.AutomatedAction,out bool saved);
                if(!saved)throw new IOException(Prefab);
                var other=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab));
                var v2=(GameObject)PrefabUtility.InstantiatePrefab(original);
                v2.transform.position=Vector3.left*1.32f;v2.GetComponent<HumanoidPreviewV02>().enabled=false;
                other.transform.position=Vector3.right*1.32f;
                var second=other.GetComponent<HumanoidPreviewV03>();
                second.Dress(HumanoidWear.Jacket|HumanoidWear.Scarf|HumanoidWear.Hair|HumanoidWear.Tool);
                PrefabUtility.RecordPrefabInstancePropertyModifications(second);
                var camera=new GameObject("Comparison camera").AddComponent<Camera>();
                camera.tag="MainCamera";camera.orthographic=true;camera.orthographicSize=1.38f;
                camera.transform.position=new Vector3(0,.97f,-10);
                camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.46f,.43f,.39f);
                var comparison=camera.gameObject.AddComponent<AssemblyComparisonV03>();
                comparison.first=v;comparison.second=second;comparison.baseline=v2.GetComponent<Animator>();
                var guide=new GameObject("Ground marks").transform;
                for(int i=-20;i<=20;i++)
                {
                    var line=new GameObject("Ground tick").AddComponent<LineRenderer>();
                    line.transform.SetParent(guide,false);line.sharedMaterial=renderers["Torso_View"].sharedMaterial;
                    line.startWidth=line.endWidth=.008f;line.positionCount=2;
                    line.SetPosition(0,new Vector3(i*.222222f,.024f,1));line.SetPosition(1,new Vector3(i*.222222f,-.012f,1));
                    line.startColor=line.endColor=new Color(.35f,.31f,.28f);
                }
                if(!EditorSceneManager.SaveScene(scene,Scene))throw new IOException(Scene);
                AssetDatabase.SaveAssets();
                File.WriteAllLines(receipt,new[]{inputs}.Concat(outputs.Select(Hash)));
            }
            finally {SceneManager.SetActiveScene(previous);EditorSceneManager.CloseScene(scene,true);}
        }

        private static Sprite Import(string path)
        {
            var imp=AssetImporter.GetAtPath(path) as TextureImporter;
            if(!imp)throw new FileNotFoundException(path);
            imp.textureType=TextureImporterType.Sprite;imp.spriteImportMode=SpriteImportMode.Single;
            var s=new TextureImporterSettings();imp.ReadTextureSettings(s);
            s.spriteMeshType=SpriteMeshType.FullRect;s.spriteAlignment=(int)SpriteAlignment.Center;
            s.spriteGenerateFallbackPhysicsShape=false;imp.SetTextureSettings(s);
            imp.spritePixelsPerUnit=360;imp.mipmapEnabled=false;imp.alphaIsTransparency=true;
            imp.filterMode=FilterMode.Bilinear;imp.textureCompression=TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        private static EditorCurveBinding Rotation(Transform root,Transform bone) =>
            EditorCurveBinding.FloatCurve(AnimationUtility.CalculateTransformPath(bone,root),typeof(Transform),"localEulerAnglesRaw.z");
        private static void SetPoses(AnimationClip clip,string motion,float length)
        {
            void Channel(string name,params float[] pairs)
            {
                var c=new AnimationCurve();
                for(int i=0;i<pairs.Length;i+=2)c.AddKey(pairs[i]*length,pairs[i+1]);
                for(int i=0;i<c.length;i++)AnimationUtility.SetKeyRightTangentMode(c,i,AnimationUtility.TangentMode.Constant);
                AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve("",typeof(HumanoidPreviewV03),name),c);
            }
            Channel("facePose",0,0,motion=="Idle"?.70f:.31f,motion=="Idle"?1:motion=="Work"?2:0,motion=="Idle"?.78f:.73f,0);
            Channel("nearSwing",0,0,.56f,motion=="Walk"?1:0,.92f,0);
            Channel("farSwing",0,0,.06f,motion=="Walk"?1:0,.42f,0);
            Channel("work",0,motion=="Work"?1:0);
            Channel("farGrip",0,0,.25f,motion=="Work"?1:0,.81f,0);
        }
        private static void KeyWork(AnimationClip clip,Transform root,Dictionary<string,Transform> bones)
        {
            // In rig coordinates, rotate the wrist around the wrench jaw during the torque stroke.
            var upper=bones["UpperArm_Near"];var lower=bones["Forearm_Near"];var hand=bones["Hand_Near"];
            Vector2 a=lower.localPosition,b=hand.localPosition;
            var curves=Enumerable.Range(0,4).Select(_=>new AnimationCurve()).ToArray();
            for(int i=0;i<=96;i++)
            {
                float phase=i/96f;
                float stroke=phase<.24f ? Mathf.SmoothStep(0,-16,phase/.24f) :
                    phase<.63f ? Mathf.SmoothStep(-16,34,(phase-.24f)/.39f) :
                    phase<.77f ? 34 : Mathf.SmoothStep(34,0,(phase-.77f)/.23f);
                float lean=-3f-stroke*.10f;
                float wrenchAngle=stroke-57f;
                Quaternion parent=Quaternion.Euler(0,0,lean);
                Vector2 jaw=(new Vector2(391-273,703-245))/360;
                Vector2 wrist=jaw-(Vector2)(Quaternion.Euler(0,0,wrenchAngle)*new Vector3(17,51)/360);
                Vector2 delta=(Vector2)(Quaternion.Inverse(parent)*(wrist-(Vector2)upper.parent.position))-(Vector2)upper.localPosition;
                float d=delta.magnitude;
                float along=(a.sqrMagnitude-b.sqrMagnitude+d*d)/(2*d);
                Vector2 axis=delta.normalized;
                Vector2 elbow=axis*along+new Vector2(axis.y,-axis.x)*Mathf.Sqrt(Mathf.Max(0,a.sqrMagnitude-along*along));
                float shoulder=Vector2.SignedAngle(a,elbow);
                float forearm=Mathf.DeltaAngle(shoulder,Vector2.SignedAngle(b,delta-elbow));
                float t=phase*clip.length;
                curves[0].AddKey(t,lean);curves[1].AddKey(t,shoulder);curves[2].AddKey(t,forearm);
                curves[3].AddKey(t,wrenchAngle-lean-shoulder-forearm);
            }
            var nodes=new[]{upper.parent,upper,lower,hand};
            for(int i=0;i<nodes.Length;i++)AnimationUtility.SetEditorCurve(clip,Rotation(root,nodes[i]),curves[i]);
        }
    }
}