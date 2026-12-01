using System.Collections;
using System.Linq;
using NUnit.Framework;
using ScrapNation.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace ScrapNation.Tests
{
    public sealed class HumanoidAssetTestsV03
    {
        private const string Folder="Assets/_ScrapNation/Experiments/HumanoidAssemblyV03/";
        private GameObject _hero;
        private HumanoidV03 _view;
        [SetUp] public void SetUp()
        {
            _hero=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"SN_Humanoid_V03.prefab"));
            _view=_hero.GetComponent<HumanoidV03>();
        }
        [TearDown] public void TearDown() { if(_hero) Object.DestroyImmediate(_hero); }
        private SpriteRenderer Slot(string name) => _hero.GetComponentsInChildren<SpriteRenderer>().Single(r=>r.name=="View_"+name);
        private void Sample(string name,float phase)
        {
            var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder+name+".anim");
            clip.SampleAnimation(_hero,phase*clip.length);
            _view.ApplyDrawings();
        }
        [Test] public void AllBindingsResolveAndClipsOwnOnlyPose()
        {
            var clips=_hero.GetComponent<Animator>().runtimeAnimatorController.animationClips;
            Assert.That(clips.Select(c=>c.name),Is.EquivalentTo(new[]{"Idle","Walk","Work"}));
            foreach(var c in clips)
            {
                Assert.IsEmpty(AnimationUtility.GetObjectReferenceCurveBindings(c));
                foreach(var b in AnimationUtility.GetCurveBindings(c))
                {
                    Assert.True(b.type==typeof(Transform)||b.type==typeof(HumanoidV03));
                    Assert.NotNull(AnimationUtility.GetAnimatedObject(_hero,b),b.path+" "+b.propertyName);
                }
            }
            var views=_hero.GetComponentsInChildren<SpriteRenderer>();
            Assert.AreEqual(views.Length,views.Select(v=>v.sortingOrder).Distinct().Count());
            foreach(var r in views) Assert.NotNull(r.sprite,r.name);
        }
        [Test] public void FeetRetainAnkleAcrossEquipmentAndPhaseChanges()
        {
            var foot=Slot("FootNear"); var anchor=foot.transform.localPosition;
            Sample("Walk",.72f); Assert.That(foot.sprite.name,Does.EndWith("bootLift"));
            var pivot=foot.sprite.pivot;
            _view.Dress(HumanoidV03.Yard);
            Assert.That(foot.sprite.name,Does.EndWith("bareLift"));
            Assert.AreEqual(pivot,foot.sprite.pivot); Assert.AreEqual(anchor,foot.transform.localPosition);
            Sample("Walk",.2f); Assert.That(foot.sprite.name,Does.EndWith("_bare"));
            Assert.False(Slot("Jacket").enabled);
        }
        [Test] public void DirectSamplingRestoresDrawingsAndTogglePrecedence()
        {
            Sample("Idle",.71f); Assert.That(Slot("Face").sprite.name,Does.EndWith("blink"));
            Sample("Work",.5f); Assert.True(Slot("Spanner").enabled); Assert.That(Slot("HandNear").sprite.name,Does.EndWith("grip"));
            Sample("Idle",.1f); Assert.False(Slot("Spanner").enabled); Assert.That(Slot("Face").sprite.name,Does.EndWith("base"));
            foreach(bool hair in new[]{true,false}) foreach(bool goggles in new[]{true,false})
            {
                _view.Dress((hair?Outfit.Hair:0)|(goggles?Outfit.Goggles:0));
                Assert.AreEqual(hair,Slot("Hair").enabled); Assert.AreEqual(goggles,Slot("Goggles").enabled);
                Assert.True(Slot("Face").enabled); Assert.False(Slot("Portrait").enabled);
            }
        }
        [Test] public void MissingBlinkFallsBackOnce()
        {
            var slot=new DrawingSlot{name="Face",view=Slot("Face"),basic=Slot("Face").sprite};
            _view.Configure(new[]{slot});
            LogAssert.Expect(LogType.Warning,"V03 missing pose drawing for Face; using registered rest drawing.");
            Sample("Idle",.71f); _view.ApplyDrawings();
            Assert.AreSame(slot.basic,slot.view.sprite);
        }
    }

    public sealed class HumanoidSessionTestsV03
    {
        [UnityTest] public IEnumerator TwoConsecutivePlaySessions()
        {
            for(int i=0;i<2;i++)
            {
                yield return new EnterPlayMode();
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_ScrapNation/Experiments/HumanoidAssemblyV03/SN_Humanoid_V03.prefab");
                var actor=Object.Instantiate(prefab).GetComponent<HumanoidV03>();
                Assert.AreEqual(HumanoidV03.Mechanic,actor.Appearance);
                actor.Dress(HumanoidV03.Yard);
                yield return null;
                Object.Destroy(actor.gameObject);
                yield return new ExitPlayMode();
            }
        }
    }
}
