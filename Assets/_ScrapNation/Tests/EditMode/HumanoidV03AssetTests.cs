using System.Collections;
using System.Linq;
using NUnit.Framework;
using ScrapNation.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

namespace ScrapNation.Tests
{
    public sealed class HumanoidV03AssetTests
    {
        private const string Dir="Assets/_ScrapNation/Experiments/HumanoidAssemblyV03/";
        private static GameObject Asset => AssetDatabase.LoadAssetAtPath<GameObject>(Dir+"SN_Humanoid_V03.prefab");
        [Test] public void CompatibleRigAndDisjointWriters()
        {
            var v=Asset.GetComponent<HumanoidPreviewV03>();
            var old=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_ScrapNation/Experiments/HumanoidAssemblyV02/SN_Humanoid_V02.prefab");
            var bones=old.GetComponentsInChildren<Transform>().Where(t=>t!=old.transform && !t.GetComponent<SpriteRenderer>()).ToArray();
            Assert.AreEqual(16,bones.Length);
            foreach(var b in bones)
            {
                var t=v.transform.Find(AnimationUtility.CalculateTransformPath(b,old.transform));
                Assert.IsNotNull(t,b.name);Assert.AreEqual(b.localPosition,t.localPosition);
            }
            Assert.AreEqual(1,v.GetComponentsInChildren<SortingGroup>().Length);
            Assert.AreEqual(1,v.GetComponentsInChildren<Animator>().Length);
            Assert.AreEqual(v.slots.Length,v.slots.Select(s=>s.renderer).Distinct().Count());
            foreach(var slot in v.slots)
            {
                int count=slot.name=="Face"?3:slot.name.StartsWith("Boot_")||slot.name.StartsWith("Foot_")||
                    slot.name.StartsWith("Hand_")||slot.name.StartsWith("UpperArm_")?2:1;
                Assert.AreEqual(count,slot.drawings.Length,slot.name);
                foreach(var sprite in slot.drawings)
                {
                    Assert.IsNotNull(sprite,slot.name);
                    Assert.AreEqual(360,sprite.pixelsPerUnit);
                    Assert.AreEqual(slot.drawings[0].rect.size,sprite.rect.size);
                    Assert.AreEqual(slot.drawings[0].pivot,sprite.pivot);
                }
            }
            foreach(var clip in v.GetComponent<Animator>().runtimeAnimatorController.animationClips)
            {
                Assert.That(AssetDatabase.GetAssetPath(clip),Does.StartWith(Dir));
                foreach(var b in AnimationUtility.GetCurveBindings(clip))
                {
                    if(b.type==typeof(Transform))Assert.IsNotNull(v.transform.Find(b.path),b.path);
                    else Assert.AreEqual(typeof(HumanoidPreviewV03),b.type);
                }
                Assert.IsEmpty(AnimationUtility.GetObjectReferenceCurveBindings(clip));
            }
        }
        [TestCase(false)] [TestCase(true)]
        public void MovingRootPlantsSolesAndWorkJawStaysFixed(bool left)
        {
            var go=Object.Instantiate(Asset);
            try
            {
                var v=go.GetComponent<HumanoidPreviewV03>();v.FaceLeft(left);
                var walk=AssetDatabase.LoadAssetAtPath<AnimationClip>(Dir+"Walk.anim");
                var work=AssetDatabase.LoadAssetAtPath<AnimationClip>(Dir+"Work.anim");
                foreach(var part in v.slots.Where(s=>s.name.StartsWith("Boot_")||s.name.StartsWith("Foot_")))
                {
                    float start=part.name.EndsWith("Near")?0:.5f;
                    var ankle=part.renderer.transform.parent;Vector3 initial=Vector3.zero;
                    for(int i=0;i<=48;i++)
                    {
                        float t=i/96f;walk.SampleAnimation(go,start+t);v.Resolve();
                        go.transform.position=Vector3.right*(left?-1:1)*80*t/360;
                        var sole=ankle.TransformPoint(new Vector3(0,part.name.EndsWith("Near")?-72:-73,0)/360);
                        if(i==0)initial=sole;
                        Assert.Less(Vector3.Distance(initial,sole)*360,1f,part.name);
                    }
                }
                go.transform.position=Vector3.zero;
                var hand=v.slots.Single(s=>s.name=="Hand_Near").renderer.transform.parent;
                var tool=v.slots.Single(s=>s.name=="Wrench");
                Assert.AreSame(hand,tool.renderer.transform.parent);
                for(int i=0;i<144;i++)
                {
                    work.SampleAnimation(go,work.length*i/144f);v.Resolve();
                    Assert.IsTrue(tool.renderer.enabled);
                    Vector3 jaw=hand.TransformPoint(new Vector3(17,51)/360);
                    Assert.Less(Vector3.Distance(jaw,new Vector3((left?-1:1)*118,458)/360)*360,.7f);
                }
            }
            finally {Object.DestroyImmediate(go);}
        }
        [Test] public void DirectSamplingResolvesBeforeAndAfterEveryBlink()
        {
            var go=Object.Instantiate(Asset);
            try
            {
                var v=go.GetComponent<HumanoidPreviewV03>();var face=v.slots.Single(s=>s.name=="Face");
                var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(Dir+"Idle.anim");
                foreach(float t in new[]{1.4f-.0001f,1.4f+.0001f,1.56f+.0001f,1.56f-.0001f})
                {
                    v.SampleForReview(clip,t);
                    Assert.AreSame(face.drawings[t>=1.4f && t<1.56f?1:0],face.renderer.sprite);
                }
            }
            finally { Object.DestroyImmediate(go); }
        }
        [Test] public void MissingPoseUsesRegisteredDefaultAndWarns()
        {
            var go=Object.Instantiate(Asset);
            try
            {
                var v=go.GetComponent<HumanoidPreviewV03>();
                var slot=v.slots.Single(s=>s.name=="Face");slot.drawings[1]=null;
                LogAssert.Expect(LogType.Warning,"Missing drawing Face[1]. Using the registered default.");
                v.facePose=1;v.Resolve();Assert.AreSame(slot.drawings[0],slot.renderer.sprite);
            }
            finally {Object.DestroyImmediate(go);}
        }
        [UnityTest] public IEnumerator DefaultOutfitAcrossTwoEntries()
        {
            for(int i=0;i<2;i++)
            {
                yield return new EnterPlayMode();
                var v=Object.Instantiate(Asset).GetComponent<HumanoidPreviewV03>();
                Assert.IsTrue(v.Has(HumanoidWear.Goggles));Assert.IsFalse(v.Has(HumanoidWear.Jacket));
                v.Dress(HumanoidWear.Jacket);
                yield return new ExitPlayMode();
            }
        }
    }
}