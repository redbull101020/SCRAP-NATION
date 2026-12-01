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
            _view.SamplePose(Animator.StringToHash("Base Layer."+name),phase);
        }
        [Test] public void AllBindingsResolveAndClipsOwnOnlyPose()
        {
            var clips=_hero.GetComponent<Animator>().runtimeAnimatorController.animationClips;
            Assert.That(clips.Select(c=>c.name),Is.EquivalentTo(new[]{"Idle","Walk","Work","PickUp","Carry"}));
            foreach(var c in clips)
            {
                Assert.IsEmpty(AnimationUtility.GetObjectReferenceCurveBindings(c));
                foreach(var b in AnimationUtility.GetCurveBindings(c))
                {
                    Assert.AreEqual(typeof(Transform),b.type);
                    Assert.NotNull(AnimationUtility.GetAnimatedObject(_hero,b),b.path+" "+b.propertyName);
                }
            }
            var views=_hero.GetComponentsInChildren<SpriteRenderer>();
            Assert.AreEqual(views.Length,views.Select(v=>v.sortingOrder).Distinct().Count());
            foreach(var r in views) Assert.NotNull(r.sprite,r.name);
        }
        [Test] public void WalkAlternatesLeadingFootAndLoadsTheStance()
        {
            var near = Slot("FootNear").transform.parent;
            var far = Slot("FootFar").transform.parent;
            var pelvis = _hero.transform.Find("Pelvis");
            foreach (bool left in new[] { false, true })
            {
                _view.FaceLeft(left);
                float sign = left ? -1 : 1;
                Sample("Walk",0);
                var contact = near.position;
                float contactY = pelvis.position.y;
                Assert.Greater(sign*(near.position.x-far.position.x)*360,40);
                Sample("Walk",.12f);
                Assert.Less(pelvis.position.y,contactY-8/360f);
                Sample("Walk",.5f);
                Assert.Greater(sign*(far.position.x-near.position.x)*360,40);
                Sample("Walk",1);
                Assert.Less(Vector3.Distance(near.position,contact)*360,.1f);
            }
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
        [Test] public void MissingMandatoryGripHidesWholeActorAndRecovers()
        {
            var slots=(DrawingSlot[])typeof(HumanoidV03).GetField("_slots",
                System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(_view);
            slots.Single(s=>s.name=="HandNear").alternate=null;
            LogAssert.Expect(LogType.Error,new System.Text.RegularExpressions.Regex("V03 incomplete appearance: HandNear"));
            Sample("Work",.5f);
            Assert.False(_view.Valid);
            Assert.True(slots.All(s=>!s.view.enabled));
            _view.ApplyDrawings();
            Sample("Idle",0);
            Assert.True(_view.Valid);
            Assert.True(Slot("Face").enabled);
        }
        [Test] public void OptionalLiftFallbackKeepsEquipment()
        {
            var slots=(DrawingSlot[])typeof(HumanoidV03).GetField("_slots",
                System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(_view);
            var foot=slots.Single(s=>s.name=="FootNear");
            foot.allowPlantedFallback=true; foot.bootLift=null;
            Sample("Walk",.7f);
            Assert.True(_view.Valid); Assert.AreSame(foot.boot,foot.view.sprite);
            _view.Dress(HumanoidV03.Yard);
            Assert.AreSame(foot.alternate,foot.view.sprite);
        }
        [TestCase(.679f,false)] [TestCase(.68f,true)] [TestCase(.681f,true)]
        [TestCase(.75f,false)] [TestCase(.9999f,false)] [TestCase(1f,false)]
        public void BlinkAtCutAndLoop(float phase,bool blink)
        {
            Sample("Idle",.71f); Sample("Idle",phase);
            Assert.That(Slot("Face").sprite.name.EndsWith("_blink"),Is.EqualTo(blink));
        }

    }

    public sealed class HumanoidSessionTestsV03
    {
        [UnityTest] public IEnumerator TwoConsecutivePlaySessions()
        {
            for(int i=0;i<2;i++)
            {
                bool reload = !EditorSettings.enterPlayModeOptionsEnabled ||
                    (EditorSettings.enterPlayModeOptions & EnterPlayModeOptions.DisableDomainReload) == 0;
                yield return new EnterPlayMode(reload);
                Assert.True(Application.isPlaying, "Editor did not enter session " + (i+1));
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_ScrapNation/Experiments/HumanoidAssemblyV03/SN_Humanoid_V03.prefab");
                var actor=Object.Instantiate(prefab).GetComponent<HumanoidV03>();
                Assert.AreEqual(HumanoidV03.Mechanic,actor.Appearance);
                actor.Dress(HumanoidV03.Yard);
                yield return null;
                Assert.AreEqual(HumanoidV03.Yard,actor.Appearance);
                yield return new ExitPlayMode();
                Assert.False(Application.isPlaying);
                Assert.True(!actor, "Exiting Play Mode must release the instance");
            }
        }
    }
}
