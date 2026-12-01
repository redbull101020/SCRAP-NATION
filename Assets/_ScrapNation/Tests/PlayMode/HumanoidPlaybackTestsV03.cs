#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using ScrapNation.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace ScrapNation.Tests
{
    public sealed class HumanoidPlaybackTestsV03
    {
        [UnityTest] public IEnumerator EquipMirrorResumeAndIndependentInstances()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_ScrapNation/Experiments/HumanoidAssemblyV03/SN_Humanoid_V03.prefab");
            var a=Object.Instantiate(prefab).GetComponent<HumanoidV03>();
            var b=Object.Instantiate(prefab).GetComponent<HumanoidV03>();
            try
            {
                yield return null;
                var anim=a.GetComponent<Animator>();
                foreach(float entry in new[]{.17f,.64f})
                foreach(string action in new[]{"Idle","Walk","Work","Idle"})
                {
                    anim.Play(action,0,entry); anim.Update(0); a.SyncPose();
                    var state=anim.GetCurrentAnimatorStateInfo(0);
                    var identity=a.gameObject.GetEntityId();
                    a.FaceLeft(true); a.Dress(HumanoidV03.Mechanic & ~Outfit.Scarf);
                    Assert.AreEqual(state.normalizedTime,anim.GetCurrentAnimatorStateInfo(0).normalizedTime);
                    Assert.AreEqual(identity,a.gameObject.GetEntityId());
                    Assert.AreEqual(HumanoidV03.Mechanic,b.Appearance);
                    Assert.False(View(a,"Scarf").enabled);
                    Assert.AreEqual(action=="Work",View(a,"Spanner").enabled);
                    a.gameObject.SetActive(false); a.gameObject.SetActive(true); anim.Update(0); a.SyncPose();
                    Assert.AreEqual(state.fullPathHash,anim.GetCurrentAnimatorStateInfo(0).fullPathHash);
                    Assert.That(anim.GetCurrentAnimatorStateInfo(0).normalizedTime,Is.EqualTo(entry).Within(.002));
                    Assert.Less(a.transform.localScale.x,0); Assert.Greater(b.transform.localScale.x,0);
                }
                var before=anim.GetCurrentAnimatorStateInfo(0).normalizedTime;
                yield return null; yield return null;
                Assert.Greater(anim.GetCurrentAnimatorStateInfo(0).normalizedTime,before);
            }
            finally { Object.Destroy(a.gameObject); Object.Destroy(b.gameObject); }
        }
        [UnityTest] public IEnumerator DiscreteCutDuringBlendAndRedress()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_ScrapNation/Experiments/HumanoidAssemblyV03/SN_Humanoid_V03.prefab");
            var actor=Object.Instantiate(prefab).GetComponent<HumanoidV03>();
            try
            {
                yield return null;
                var anim=actor.GetComponent<Animator>();
                anim.SetTrigger("Work");
                anim.Update(0); anim.Update(.035f); actor.SyncPose();
                Assert.True(anim.IsInTransition(0));
                Assert.False(View(actor,"Spanner").enabled);
                var phase=anim.GetAnimatorTransitionInfo(0).normalizedTime;
                actor.Dress(HumanoidV03.Mechanic & ~Outfit.Jacket);
                Assert.AreEqual(phase,anim.GetAnimatorTransitionInfo(0).normalizedTime);
                anim.Update(.07f); actor.SyncPose();
                Assert.True(anim.IsInTransition(0)); Assert.True(View(actor,"Spanner").enabled);
                Assert.False(View(actor,"Jacket").enabled);
                float chosenPhase=anim.GetNextAnimatorStateInfo(0).normalizedTime;
                actor.gameObject.SetActive(false); actor.gameObject.SetActive(true);
                anim.Update(0); actor.SyncPose();
                Assert.False(anim.IsInTransition(0));
                Assert.AreEqual(Animator.StringToHash("Base Layer.Work"),anim.GetCurrentAnimatorStateInfo(0).fullPathHash);
                Assert.That(anim.GetCurrentAnimatorStateInfo(0).normalizedTime,Is.EqualTo(chosenPhase).Within(.002f));
                Assert.True(View(actor,"Spanner").enabled);
            }
            finally {Object.Destroy(actor.gameObject);}
        }
        [UnityTest] public IEnumerator SeekInterruptionAndPausedOutfit()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_ScrapNation/Experiments/HumanoidAssemblyV03/SN_Humanoid_V03.prefab");
            var actor=Object.Instantiate(prefab).GetComponent<HumanoidV03>();
            var panel=new GameObject("Test controls").AddComponent<AssemblyReview>();
            panel.enabled=false;
            try
            {
                yield return null;
                var anim=actor.GetComponent<Animator>();
                panel.Select(actor);
                panel.Play("Walk"); anim.Update(.04f);
                Assert.True(anim.IsInTransition(0));
                panel.Play("Work"); anim.Update(0); actor.SyncPose();
                Assert.False(anim.IsInTransition(0)); Assert.True(actor.Working);
                panel.Play("Walk"); anim.Update(.04f);
                Assert.True(anim.IsInTransition(0));
                panel.Seek(Animator.StringToHash("Base Layer.Idle"),.71f);
                Assert.False(anim.IsInTransition(0));
                Assert.That(View(actor,"Face").sprite.name,Does.EndWith("_blink"));
                anim.speed=0;
                actor.Dress(HumanoidV03.Yard);
                yield return null;
                Assert.That(anim.GetCurrentAnimatorStateInfo(0).normalizedTime,Is.EqualTo(.71f).Within(.001f));
                Assert.False(View(actor,"Jacket").enabled);
                Assert.That(View(actor,"Face").sprite.name,Does.EndWith("_blink"));
            }
            finally {Object.Destroy(panel.gameObject); Object.Destroy(actor.gameObject);}
        }
        private static SpriteRenderer View(HumanoidV03 h,string name) =>
            h.GetComponentsInChildren<SpriteRenderer>().Single(r=>r.name=="View_"+name);
    }
}
#endif
