#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using ScrapNation.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace ScrapNation.Tests
{
    public sealed class HumanoidCargoTests
    {
        private const string Folder = "Assets/_ScrapNation/Experiments/HumanoidAssemblyV03/";
        private const string Output = "Library/HumanoidCargoFrames";
        private const float Ppu = 360;
        [Serializable] private class Markers { public int[] grip, sole; }
        [Serializable] private class Variant { public string file; public Markers markers; }
        [Serializable] private class Slot { public Variant[] variants; }
        [Serializable] private class Cargo { public int[] grip; public int soleY; }
        [Serializable] private class Layout { public Slot[] slots; public Cargo cargo; }
        private HumanoidV03 _hero;
        private Animator _anim;
        private Dictionary<string,SpriteRenderer> _views;
        private Dictionary<string,Markers> _markers;
        private Layout _layout;

        [SetUp] public void CreateHero()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"SN_Humanoid_V03.prefab");
            _hero = Object.Instantiate(prefab).GetComponent<HumanoidV03>();
            _anim = _hero.GetComponent<Animator>();
            _views = _hero.GetComponentsInChildren<SpriteRenderer>().ToDictionary(v=>v.name);
            _layout = JsonUtility.FromJson<Layout>(File.ReadAllText("Tools/HumanoidAssemblyV03/layout.json"));
            _markers = _layout.slots.SelectMany(s=>s.variants).ToDictionary(v=>Path.GetFileNameWithoutExtension(v.file),v=>v.markers);
        }
        private Scene _reviewScene;
        [UnityTearDown] public IEnumerator RemoveHero()
        {
            Object.Destroy(_hero.gameObject);
            if (_reviewScene.IsValid() && _reviewScene.isLoaded)
                yield return SceneManager.UnloadSceneAsync(_reviewScene);
        }

        private Vector2 Pixel(string name,int[] marker) => Pixel(_views["View_"+name],marker);
        private static Vector2 Pixel(SpriteRenderer view,int[] marker)
        {
            var sprite=view.sprite;
            return view.transform.TransformPoint((new Vector2(marker[0],sprite.rect.height-marker[1])-sprite.pivot)/sprite.pixelsPerUnit);
        }
        private Vector2 MarkedPoint(string name, bool sole)
        {
            var markers=_markers[_views["View_"+name].sprite.name];
            return Pixel(name,sole ? markers.sole : markers.grip);
        }
        private Vector2 Handle() => Pixel("Cargo",_layout.cargo.grip);
        private void Sample(string name,float phase)
        {
            _anim.Play(Animator.StringToHash("Base Layer."+name),0,phase);
            _anim.Update(0);
            _hero.SyncPose();
        }

        [UnityTest] public IEnumerator CargoContactAndPlantedSoles()
        {
            yield return null;
            Directory.CreateDirectory(Output);
            var rows=new List<string>{"left,kit,maxGripPx,maxPlantDriftPx,maxGroundMotionPx,joinPx"};
            foreach (bool left in new[]{false,true})
            foreach (bool boots in new[]{true,false})
            {
                _hero.transform.position=Vector3.zero;
                _hero.FaceLeft(left);
                _hero.Dress(boots ? HumanoidV03.Mechanic : HumanoidV03.Yard);
                Sample("PickUp",0);
                Vector2 ground=Handle();
                Assert.That(Pixel("Cargo",new[]{_layout.cargo.grip[0],_layout.cargo.soleY}).y*Ppu,Is.EqualTo(0).Within(.1));
                Vector2[] planted={MarkedPoint("FootNear",true),MarkedPoint("FootFar",true)};
                float maxGrip=0, maxPlant=0, maxGround=0;
                for (int i=0;i<=99;i++)
                {
                    float t=i/100f;
                    Sample("PickUp",t);
                    Assert.True(_views["View_Cargo"].enabled);
                    Assert.AreEqual(t>=HumanoidV03.GraspPhase,_views["View_HandNear"].sprite.name.EndsWith("_grip"));
                    if (t >= .40f && t <= .55f)
                    {
                        var wrist=_views["View_HandFar"].transform.parent;
                        Assert.Less(Quaternion.Angle(wrist.localRotation,Quaternion.identity),5,"free glove folded back across forearm");
                        var freeHand=_views["View_HandFar"].bounds;
                        var boot=_views["View_FootFar"].bounds;
                        Assert.Greater((freeHand.min.y-boot.max.y)*Ppu,35,"free hand overlaps far footwear");
                    }
                    if(t<=.52f) maxGround=Mathf.Max(maxGround,Vector2.Distance(ground,Handle())*Ppu);
                    if(t>=HumanoidV03.GraspPhase) maxGrip=Mathf.Max(maxGrip,Vector2.Distance(Handle(),MarkedPoint("HandNear",false))*Ppu);
                    maxPlant=Mathf.Max(maxPlant,Vector2.Distance(planted[0],MarkedPoint("FootNear",true))*Ppu,
                        Vector2.Distance(planted[1],MarkedPoint("FootFar",true))*Ppu);
                }
                var pickupClip=AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder+"PickUp.anim");
                pickupClip.SampleAnimation(_hero.gameObject,pickupClip.length);
                _hero.SamplePose(Animator.StringToHash("Base Layer.PickUp"),1);
                var end=Handle();
                var transforms=_hero.GetComponentsInChildren<Transform>().Where(t=>t!=_hero.transform && !t.name.StartsWith("View_")).ToArray();
                var positions=transforms.Select(t=>t.position).ToArray();
                var rotations=transforms.Select(t=>t.rotation).ToArray();
                Sample("Carry",0);
                float join=Vector2.Distance(end,Handle())*Ppu;
                for(int i=0;i<positions.Length;i++)
                {
                    Assert.Less(Vector3.Distance(transforms[i].position,positions[i])*Ppu,.3f,transforms[i].name+" handoff position");
                    Assert.Less(Quaternion.Angle(transforms[i].rotation,rotations[i]),.1f,transforms[i].name+" handoff angle");
                }
                Vector2 stance=Vector2.zero;
                for(int i=0;i<96;i++)
                {
                    float t=i/96f;
                    _hero.transform.position=Vector3.right*(left?-1:1)*t*HumanoidV03.CarryStridePx/Ppu;
                    Sample("Carry",t);
                    maxGrip=Mathf.Max(maxGrip,Vector2.Distance(Handle(),MarkedPoint("HandNear",false))*Ppu);
                    string foot=t<.5f ? "FootFar" : "FootNear";
                    Vector2 sole=MarkedPoint(foot,true);
                    if(i==0 || i==48) stance=sole;
                    maxPlant=Mathf.Max(maxPlant,Vector2.Distance(sole,stance)*Ppu);
                    Assert.Less(Mathf.Abs(sole.y*Ppu),4,foot);
                }
                Assert.Less(maxGrip,1,"hand / handle, author pixels");
                Assert.Less(maxGround,.1f,"cargo moved before lift");
                Assert.Less(maxPlant,1,"sole drift, author pixels");
                Assert.Less(join,.3f,"handoff moved cargo");
                rows.Add(FormattableString.Invariant($"{left},{(boots?"Workshop":"Yard")},{maxGrip:F5},{maxPlant:F5},{maxGround:F5},{join:F5}"));
                var cargo=_views["View_Cargo"].transform;
                var saved=cargo.localPosition;
                cargo.localPosition+=Vector3.right*4/Ppu;
                Assert.Greater(Vector2.Distance(Handle(),MarkedPoint("HandNear",false))*Ppu,3);
                cargo.localPosition=saved;
                Sample("Idle",0); Assert.False(_views["View_Cargo"].enabled);
            }
            File.WriteAllLines(Path.Combine(Output,"contacts.csv"),rows);
        }

        [UnityTest] public IEnumerator LoadedStopsPlantBothSolesAndKeepHandle()
        {
            yield return null;
            foreach (bool left in new[] { false, true })
            foreach (var kit in new[] { HumanoidV03.Mechanic, HumanoidV03.Yard })
            foreach (float contact in new[] { 0f, .5f })
            {
                _hero.FaceLeft(left);
                _hero.Dress(kit);
                Sample("Carry", contact);
                Assert.True(_views["View_Cargo"].enabled);
                Assert.Less(Vector2.Distance(Handle(), MarkedPoint("HandNear", false)) * Ppu, 1);
                foreach (string side in new[] { "Near", "Far" })
                    Assert.Less(Mathf.Abs(MarkedPoint("Foot" + side, true).y * Ppu), 4);
            }
        }

        private static void CheckHandWindow(float minimum, float maximum)
        {
            Assert.GreaterOrEqual(minimum, 55f, "free wrist too close to bail");
            Assert.LessOrEqual(maximum, 110f, "free wrist reaches too far back");
        }

        [Test] public void IsolatedExcursionFailsPickupWindow()
        {
            // Only the middle sample violates the window. A minimum-only test would pass.
            float[] samples = { 68f, 111f, 69f };
            Assert.Throws<AssertionException>(() => CheckHandWindow(samples.Min(), samples.Max()));
        }

        [UnityTest] public IEnumerator CargoSilhouetteAtContactAndPassingPoses()
        {
            yield return null;
            var rows = new List<string> { "left,kit,maxShinFromVerticalDeg,minHandSeparationPx,maxHandSeparationPx,minSwingSoleHeightPx,minHandleAheadOfBeltPx" };
            var pelvis = _hero.transform.Find("Pelvis");
            foreach (bool left in new[] { false, true })
            foreach (bool boots in new[] { true, false })
            {
                _hero.FaceLeft(left);
                _hero.Dress(boots ? HumanoidV03.Mechanic : HumanoidV03.Yard);
                float facing = left ? -1 : 1;
                float maxAngle = 0, minHands = float.MaxValue, maxHands = float.MinValue, minSwing = float.MaxValue, minLead = float.MaxValue;
                for (int i = 40; i <= 55; i++)
                {
                    Sample("PickUp", i / 100f);
                    foreach (string side in new[] { "Near", "Far" })
                    {
                        var ankle = _views["View_Foot" + side].transform.parent;
                        float angle = Vector2.Angle(ankle.position - ankle.parent.position, Vector2.down);
                        maxAngle = Mathf.Max(maxAngle, angle);
                    }
                    float lead = _views["View_HandNear"].transform.parent.position.x -
                                 _views["View_HandFar"].transform.parent.position.x;
                    float distance = facing * lead * Ppu;
                    minHands = Mathf.Min(minHands, distance);
                    maxHands = Mathf.Max(maxHands, distance);
                    Assert.Less(_views["View_Scarf"].sortingOrder, _views["View_ForearmNear"].sortingOrder);
                    Assert.Greater(_views["View_Scarf"].sortingOrder, _views["View_Jacket"].sortingOrder);
                }
                for (int i = 0; i < 96; i++)
                {
                    Sample("Carry", i / 96f);
                    var belt = _views["View_Belt"].bounds;
                    float clearance = facing * (Handle().x - (left ? belt.min.x : belt.max.x)) * Ppu;
                    minLead = Mathf.Min(minLead, clearance);
                    if (i == 24 || i == 72)
                    {
                        var swing = MarkedPoint(i == 24 ? "FootNear" : "FootFar", true);
                        var planted = MarkedPoint(i == 24 ? "FootFar" : "FootNear", true);
                        minSwing = Mathf.Min(minSwing, (swing.y - planted.y) * Ppu);
                    }
                }
                Assert.Less(maxAngle, 42, "shin tilted across the planted boot during pickup");
                CheckHandWindow(minHands, maxHands);
                Assert.Greater(minSwing, 55, "passing foot merges with the planted boot");
                Assert.Greater(minLead, 28, "lantern handle merges with belt");
                Sample("Idle", 0);
                Assert.Greater(_views["View_Scarf"].sortingOrder, _views["View_SleeveNear"].sortingOrder);
                Assert.That(pelvis.localPosition.x * Ppu, Is.EqualTo(0).Within(.01f), "cargo hip offset leaked into Idle");
                rows.Add(FormattableString.Invariant($"{left},{(boots ? "Workshop" : "Yard")},{maxAngle:F2},{minHands:F2},{maxHands:F2},{minSwing:F2},{minLead:F2}"));
            }
            Directory.CreateDirectory(Output);
            File.WriteAllLines(Path.Combine(Output, "silhouette.csv"), rows);
        }

        [UnityTest] public IEnumerator SceneTravelMatchesCarryPhaseAtHandoffAndTrackBoundary()
        {
            const int fps=23; // The pickup ends between displayed frames at this rate.
            const string scenePath=Folder+"SN_Humanoid_Assembly_V03.unity";
            var original=SceneManager.GetActiveScene();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(scenePath,new LoadSceneParameters(LoadSceneMode.Additive));
            _reviewScene=SceneManager.GetSceneByPath(scenePath);
            var panel=_reviewScene.GetRootGameObjects().Select(o=>o.GetComponent<AssemblyReview>()).Single(p=>p);
            float clock=Time.captureDeltaTime;
            var rows=new List<string>{"left,speed,maxRootErrorPx,boundaryResets,handoffRootPx,handoffHandleWorldPx,handoffGripPx"};
            try
            {
                Time.captureDeltaTime=1f/fps;
                yield return null;
                foreach(bool left in new[]{false,true})
                {
                    var actor=left ? panel.second : panel.first;
                    var anim=actor.GetComponent<Animator>();
                    var cargo=actor.GetComponentsInChildren<SpriteRenderer>().Single(r=>r.name=="View_Cargo");
                    var hand=actor.GetComponentsInChildren<SpriteRenderer>().Single(r=>r.name=="View_HandNear");
                    float origin=actor.transform.position.x,previousX=origin,previousPhase=0,maxError=0;
                    float handoffRoot=0,handoffHandle=0,handoffGrip=0;
                    Vector2 previousHandle=Vector2.zero;
                    bool seenPickup=false,seenCarry=false;
                    int wraps=0;
                    actor.FaceLeft(left);
                    panel.Select(actor);
                    panel.Play("PickUp");
                    panel.Travel(true);
                    for(int frame=0;frame<240 && (wraps==0 || previousPhase<1.9f);frame++)
                    {
                        yield return null;
                        var state=anim.GetCurrentAnimatorStateInfo(0);
                        float x=actor.transform.position.x;
                        var handle=Pixel(cargo,_layout.cargo.grip);
                        if(state.IsName("PickUp"))
                        {
                            seenPickup=true;
                            Assert.That(x,Is.EqualTo(origin).Within(.00001f));
                        }
                        else if(state.IsName("Carry"))
                        {
                            Assert.True(seenPickup);
                            float step=(state.normalizedTime-previousPhase)*HumanoidV03.CarryStridePx*(left?-1:1)/Ppu;
                            float expected=previousX+step;
                            if(Mathf.Abs(expected-origin)>.85f) { expected=origin; wraps++; }
                            float error=Mathf.Abs(x-expected)*Ppu;
                            maxError=Mathf.Max(maxError,error);
                            Assert.Less(error,.05f,"scene root / evaluated Carry phase");
                            if(!seenCarry)
                            {
                                handoffRoot=Mathf.Abs(x-previousX)*Ppu;
                                handoffHandle=Vector2.Distance(handle,previousHandle)*Ppu;
                                handoffGrip=Vector2.Distance(handle,Pixel(hand,_markers[hand.sprite.name].grip))*Ppu;
                                Assert.Less(handoffGrip,1);
                                Assert.Less(handoffHandle,12,"single displayed frame of motion");
                                seenCarry=true;
                                if(left) anim.speed=.5f;
                            }
                            previousPhase=state.normalizedTime;
                        }
                        previousHandle=handle;
                        previousX=x;
                    }
                    Assert.True(seenCarry);
                    Assert.AreEqual(1,wraps);
                    rows.Add(FormattableString.Invariant($"{left},{anim.speed:F1},{maxError:F5},{wraps},{handoffRoot:F5},{handoffHandle:F5},{handoffGrip:F5}"));
                    anim.speed=1;
                    panel.Travel(false);
                }
                Directory.CreateDirectory(Output);
                File.WriteAllLines(Path.Combine(Output,"scene-travel.csv"),rows);
            }
            finally
            {
                Time.captureDeltaTime=clock;
                SceneManager.SetActiveScene(original);
            }
        }

        [UnityTest] public IEnumerator PickupFlowsIntoCarryAndRecordsWhenRequested()
        {
            yield return null;
            const int fps=24, width=768, height=448;
            bool record=Array.IndexOf(Environment.GetCommandLineArgs(),"-snV03Record")>=0;
            var camera=new GameObject("Cargo camera",typeof(Camera)).GetComponent<Camera>();
            camera.enabled=false; camera.orthographic=true; camera.orthographicSize=1.16f;
            camera.transform.position=new Vector3(100.53f,.96f,-10);
            camera.clearFlags=CameraClearFlags.SolidColor; camera.backgroundColor=Color.clear;
            camera.allowHDR=false; camera.allowMSAA=false;
            var oldRT=RenderTexture.active;
            var rt=record ? new RenderTexture(width,height,24,RenderTextureFormat.ARGB32) : null;
            var tex=record ? new Texture2D(width,height,TextureFormat.RGBA32,false) : null;
            try
            {
                if(record)
                {
                    camera.targetTexture=rt;
                    foreach(string action in new[]{"PickUp","Carry"}) Directory.CreateDirectory(Path.Combine(Output,action));
                }
                _hero.transform.position=Vector3.right*100;
                Sample("PickUp",0);
                int pickupFrames=0,carryFrames=0;
                for(int i=0;i<160 && carryFrames<90;i++)
                {
                    if(i>0) { _anim.Update(1f/fps); _hero.SyncPose(); }
                    var state=_anim.GetCurrentAnimatorStateInfo(0);
                    bool carry=state.IsName("Carry");
                    Assert.True(carry || state.IsName("PickUp"));
                    Assert.True(_views["View_Cargo"].enabled);
                    int index=carry ? carryFrames++ : pickupFrames++;
                    if(carry)
                    {
                        _hero.transform.position=Vector3.right*(100+state.normalizedTime*HumanoidV03.CarryStridePx/Ppu);
                        Assert.That(_views["View_HandNear"].sprite.name,Does.EndWith("_grip"));
                    }
                    if(!record) continue;
                    // Offline capture samples several poses in one frame, before Unity's normal sorting update.
                    UnityEngine.Rendering.SortingGroup.UpdateAllSortingGroups();
                    camera.Render(); RenderTexture.active=rt;
                    tex.ReadPixels(new Rect(0,0,width,height),0,0); tex.Apply();
                    File.WriteAllBytes(Path.Combine(Output,carry?"Carry":"PickUp",index.ToString("D3")+".png"),tex.EncodeToPNG());
                }
                Assert.That(pickupFrames,Is.InRange(59,62));
                Assert.AreEqual(90,carryFrames,"three carry cycles");
            }
            finally
            {
                camera.targetTexture=null; RenderTexture.active=oldRT;
                if(rt){rt.Release(); Object.Destroy(rt);}
                if(tex) Object.Destroy(tex);
                Object.Destroy(camera.gameObject);
            }
        }
    }
}
#endif
