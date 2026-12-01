using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using ScrapNation.Presentation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ScrapNation.EditorArt
{
    public static class HumanoidBakerV03
    {
        public const string Art = "Assets/_ScrapNation/Art/HumanoidAssemblyV03/";
        public const string Output = "Assets/_ScrapNation/Experiments/HumanoidAssemblyV03/";
        public const string Prefab = Output + "SN_Humanoid_V03.prefab";
        public const string ScenePath = Output + "SN_Humanoid_Assembly_V03.unity";
        [Serializable] public class Joint { public string name, parent; public int x,y; }
        [Serializable] public class Markers { public int[] grip,axis,jaw,sole,heel,toe; }
        [Serializable] public class Variant { public string variant,file; public Markers markers; }
        [Serializable] public class Slot { public string name,bone; public int order,left,top,width,height; public Variant[] variants; }
        [Serializable] public class Slice { public string name; public int x,y,w,h; }
        [Serializable] public class Cargo { public string file; public int[] grip; public int soleY,order; }
        [Serializable] public class Layout { public Cargo cargo; public Joint[] joints; public Slot[] slots; public Slice[] slices; public int ppu; public int[] ground; }
        public static Layout ReadLayout() => JsonUtility.FromJson<Layout>(File.ReadAllText("Tools/HumanoidAssemblyV03/layout.json"));

        // The versioned serializer updates known assets in place; unknown destinations are rejected.
        private const string Stamp = "SN-Assembly-V03-Baker";
        private const string Receipt = "Tools/HumanoidAssemblyV03/baked.sha256";
        private static string FileDigest(string path)
        {
            using var hash=SHA256.Create();
            byte[] bytes=Encoding.UTF8.GetBytes(File.ReadAllText(path).Replace("\r\n","\n"));
            return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
        }
        private static void EnsureOutput(string path)
        {
            if (!File.Exists(path)) return;
            var asset = AssetDatabase.LoadMainAssetAtPath(path);
            if (!asset || !AssetDatabase.GetLabels(asset).Contains(Stamp))
                throw new InvalidOperationException("Unowned V03 output: " + path);
        }
        private static void Mark(string path)
        {
            var asset = AssetDatabase.LoadMainAssetAtPath(path);
            AssetDatabase.SetLabels(asset, AssetDatabase.GetLabels(asset).Append(Stamp).Distinct().ToArray());
        }
        // The bench supports these 29 slots. Reject missing records before touching Unity assets.
        private static void ValidateLayout(Layout layout)
        {
            var required = new HashSet<string> {
                "Face", "Hair", "HairBack", "Goggles", "Portrait", "Scarf", "NeckSkin", "Shirt", "Jacket", "Belt", "Spanner"
            };
            foreach (string side in new[] {"Near", "Far"})
                foreach (string segment in new[] {"Thigh", "Shin", "UpperArm", "Forearm", "Sleeve", "Hand", "Foot", "Ankle", "BootShaft"})
                    required.Add(segment + side);
            var orders = new HashSet<int>();
            var slices = new HashSet<string>(layout.slices.Select(slice => slice.name));
            var bones = new HashSet<string>(layout.joints.Select(joint => joint.name));
            foreach (var slot in layout.slots)
            {
                if (!required.Remove(slot.name) || !orders.Add(slot.order) || !bones.Contains(slot.bone))
                    throw new InvalidDataException("Invalid slot, sorting order or attachment: " + slot.name);
                string[] expected = slot.name.StartsWith("Foot") ? new[] {"bare", "bareLift", "boot", "bootLift"} :
                    slot.name.StartsWith("Hand") ? new[] {"base", "grip"} :
                    slot.name == "Goggles" ? new[] {"base", "bald"} :
                    slot.name == "Face" ? new[] {"base", "blink"} : new[] {"base"};
                var keys = slot.variants.Select(v => v.variant).ToArray();
                if (keys.Length != expected.Length || !new HashSet<string>(keys).SetEquals(expected) ||
                    slot.variants.Any(v => !slices.Contains(Path.GetFileNameWithoutExtension(v.file))))
                    throw new InvalidDataException("Invalid drawings in " + slot.name);
            }
            if (required.Count > 0) throw new InvalidDataException("Missing slots: " + string.Join(", ", required));
        }

        [MenuItem("Scrap Nation/Humanoid V03/Bake")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Layout layout = ReadLayout();
            ValidateLayout(layout);
            string controllerPath = Output + "HumanoidV03.controller";
            string[] actions = {"Idle","Walk","Work","PickUp","Carry"};
            var outputs=actions.Select(a=>Output+a+".anim").Concat(new[]{Prefab,ScenePath,controllerPath}).ToArray();
            foreach (string path in outputs) EnsureOutput(path);
            if (File.Exists(Receipt))
            {
                var known=File.ReadAllLines(Receipt).Select(line=>line.Split(' ')).ToDictionary(p=>p[1],p=>p[0]);
                foreach (var path in outputs)
                    if (File.Exists(path) && (!known.TryGetValue(path,out string hash) || FileDigest(path)!=hash))
                        throw new InvalidOperationException("Locally edited baked asset: "+path);
            }
            Directory.CreateDirectory(Output);
            AssetDatabase.Refresh();
            var sprites=ImportAtlas(layout);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var root = new GameObject("SN_Humanoid_V03", typeof(SortingGroup),typeof(Animator),typeof(HumanoidV03));
            var bones = new Dictionary<string,Transform>();
            var coords = new Dictionary<string,Vector2>();
            var paths = new Dictionary<string,string>();
            foreach (var j in layout.joints)
            {
                var bone = new GameObject(j.name).transform;
                bool top = string.IsNullOrEmpty(j.parent);
                bone.SetParent(top ? root.transform : bones[j.parent],false);
                var point = new Vector2(j.x,-j.y);
                var parentOrigin = top ? new Vector2(layout.ground[0],-layout.ground[1]) : coords[j.parent];
                bone.localPosition = (point-parentOrigin)/layout.ppu;
                bones.Add(j.name,bone);
                coords.Add(j.name,point);
                paths.Add(j.name, AnimationUtility.CalculateTransformPath(bone,root.transform));
            }
            var drawingSlots = new List<DrawingSlot>();
            foreach (var s in layout.slots)
            {
                var view = new GameObject("View_"+s.name,typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
                view.transform.SetParent(bones[s.bone],false);
                view.transform.localPosition = (new Vector2(s.left+s.width*.5f,-s.top-s.height*.5f)-coords[s.bone])/layout.ppu;
                view.sortingOrder = s.order;
                view.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
                var slot = new DrawingSlot {name=s.name,view=view};
                foreach (var v in s.variants)
                {
                    var sprite = sprites[Path.GetFileNameWithoutExtension(v.file)];
                    switch (v.variant)
                    {
                        case "base": case "bare": slot.basic = sprite; break;
                        case "blink": case "grip": case "bareLift": case "bald": slot.alternate = sprite; break;
                        case "boot": slot.boot = sprite; break;
                        case "bootLift": slot.bootLift = sprite; break;
                        default: throw new InvalidDataException(v.variant);
                    }
                }
                bool foot=s.name=="FootNear" || s.name=="FootFar";
                bool paired=foot || s.name=="Face" || s.name=="HandNear" || s.name=="HandFar" || s.name=="Goggles";
                if (!slot.basic || (paired && !slot.alternate) || (foot && (!slot.boot || !slot.bootLift)))
                    throw new InvalidDataException("Missing required drawing in "+s.name);
                drawingSlots.Add(slot);
            }
            var cargo = layout.cargo;
            var lantern = sprites[cargo.file];
            var anchor = new GameObject("CargoAnchor").transform;
            anchor.SetParent(root.transform, false);
            var origin = new Vector2(layout.ground[0], -layout.ground[1]);
            var floorGrip = new Vector2(397, origin.y + cargo.soleY - cargo.grip[1]);
            anchor.localPosition = (floorGrip - origin) / layout.ppu;
            var load = new GameObject("View_Cargo", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            load.transform.SetParent(anchor, false);
            var grip = new Vector2(cargo.grip[0], lantern.rect.height - cargo.grip[1]);
            load.transform.localPosition = (lantern.pivot - grip) / layout.ppu;
            load.sortingOrder = cargo.order;
            load.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            drawingSlots.Add(new DrawingSlot {name="Cargo", view=load, basic=lantern});
            root.GetComponent<HumanoidV03>().Configure(drawingSlots.ToArray());
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (!controller) controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            Mark(controllerPath);
            var machine = controller.layers[0].stateMachine;
            foreach (string action in actions)
            {
                string path = Output + action + ".anim";
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (!clip) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip,path); }
                clip.ClearCurves();
                clip.name = action;
                V03Motion.Author(clip,action,coords,paths,bones["Pelvis"].localPosition.y,origin,floorGrip);
                Mark(path);
                EditorUtility.SetDirty(clip);
                var state = machine.states.Select(s=>s.state).FirstOrDefault(s=>s.name==action) ?? machine.AddState(action);
                state.motion = clip;
                if (action=="Idle") machine.defaultState = state;
            }
            foreach (var target in machine.states.Select(item => item.state))
            {
                if (!controller.parameters.Any(p => p.name == target.name))
                    controller.AddParameter(target.name,AnimatorControllerParameterType.Trigger);
                foreach (var source in machine.states.Select(item => item.state))
                {
                    if (source == target || source.transitions.Any(t => t.destinationState == target)) continue;
                    var transition = source.AddTransition(target);
                    transition.hasExitTime = false;
                    transition.hasFixedDuration = true;
                    bool cargoCut = source.name == "PickUp" || target.name == "PickUp" ||
                                    source.name == "Carry" || target.name == "Carry";
                    transition.duration = cargoCut ? 0 : .16f;
                    transition.AddCondition(AnimatorConditionMode.If,0,target.name);
                }
            }
            var pickup = machine.states.Single(s => s.state.name == "PickUp").state;
            var carry = machine.states.Single(s => s.state.name == "Carry").state;
            if (!pickup.transitions.Any(t => t.destinationState == carry && t.hasExitTime))
            {
                var finish = pickup.AddTransition(carry);
                finish.hasExitTime = true;
                finish.exitTime = 1;
                finish.duration = 0;
            }
            var animator = root.GetComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.keepAnimatorStateOnDisable = true;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var prefab = PrefabUtility.SaveAsPrefabAsset(root,Prefab);
            Mark(Prefab);
            UnityEngine.Object.DestroyImmediate(root);
            var a = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            a.name="A - Workshop"; a.transform.position=new Vector3(0,0,0);
            var b = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            b.name="B - Yard"; b.transform.position=new Vector3(1.38f,0,0);
            var actor = b.GetComponent<HumanoidV03>();
            actor.Dress(HumanoidV03.Yard); actor.FaceLeft(true);
            PrefabUtility.RecordPrefabInstancePropertyModifications(actor);
            PrefabUtility.RecordPrefabInstancePropertyModifications(b.transform);
            foreach (var r in b.GetComponentsInChildren<SpriteRenderer>()) PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            var targets = new[] {a,b}.Select(hero => CreateReviewNut(hero.transform, sprites["ReviewNut"], layout)).ToArray();
            var camera = new GameObject("Review Camera",typeof(Camera)).GetComponent<Camera>();
            camera.tag = "MainCamera"; camera.orthographic=true; camera.orthographicSize=1.42f;
            camera.transform.position=new Vector3(0,1.08f,-10);
            camera.clearFlags=CameraClearFlags.SolidColor; camera.backgroundColor=new Color(.19f,.21f,.22f);
            Reference("V01 approved reference",sprites["ReferenceV01"],-1.4f,(705-362)/360f);
            Reference("Ground scale",sprites["GroundScale"],0,-.015f);
            // Use unlit sprites in this diagnostic scene so captures do not depend on a Light2D.
            var review = new GameObject("Review controls",typeof(AssemblyReview)).GetComponent<AssemblyReview>();
            review.first=a.GetComponent<HumanoidV03>(); review.second=actor; review.firstNut=targets[0]; review.secondNut=targets[1];
            if (!EditorSceneManager.SaveScene(scene,ScenePath)) throw new IOException(ScenePath);
            Mark(ScenePath); AssetDatabase.SaveAssets();
            File.WriteAllLines(Receipt,outputs.Select(path=>FileDigest(path)+" "+path));
        }

        internal static SpriteRenderer CreateReviewNut(Transform hero, Sprite sprite, Layout layout)
        {
            var prop = new GameObject("Review nut",typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            prop.sprite = sprite;
            prop.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            prop.transform.SetParent(hero,false);
            prop.transform.localPosition = (V03Motion.WorkTarget-new Vector2(layout.ground[0],-layout.ground[1]))/layout.ppu;
            prop.sortingOrder=26;
            prop.enabled=false;
            return prop;
        }

        private static void Reference(string name,Sprite sprite,float x,float y)
        {
            var view=new GameObject(name,typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            view.sprite=sprite;
            view.sharedMaterial=AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            view.sortingOrder=-1;
            view.transform.position=new Vector3(x,y,0);
        }

        private static Dictionary<string,Sprite> ImportAtlas(Layout layout)
        {
            string path=Art+"AssemblyAtlas.png";
            var t=(TextureImporter)AssetImporter.GetAtPath(path);
            t.textureType=TextureImporterType.Sprite; t.spriteImportMode=SpriteImportMode.Multiple;
            t.spritePixelsPerUnit=layout.ppu; t.alphaIsTransparency=true; t.mipmapEnabled=false;
            t.textureCompression=TextureImporterCompression.Uncompressed; t.filterMode=FilterMode.Bilinear;
            t.npotScale=TextureImporterNPOTScale.None;
            var settings=new TextureImporterSettings(); t.ReadTextureSettings(settings);
            settings.spriteMeshType=SpriteMeshType.FullRect; t.SetTextureSettings(settings);
            var factory=new SpriteDataProviderFactories(); factory.Init();
            var provider=factory.GetSpriteEditorDataProviderFromObject(t);
            provider.InitSpriteEditorDataProvider();
            var old=provider.GetSpriteRects().ToDictionary(r=>r.name);
            var rects=layout.slices.Select(s=>new SpriteRect {
                name=s.name,rect=new Rect(s.x,s.y,s.w,s.h),alignment=SpriteAlignment.Center,pivot=new Vector2(.5f,.5f),
                spriteID=old.TryGetValue(s.name,out var prev)?prev.spriteID:GUID.Generate()
            }).ToArray();
            provider.SetSpriteRects(rects);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(
                rects.Select(r=>new SpriteNameFileIdPair(r.name,r.spriteID)));
            provider.Apply(); t.SaveAndReimport();
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(s=>s.name);
        }
    }
}
