#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using ScrapNation.Presentation;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ScrapNation.Tests
{
    public sealed class HumanoidV03PlaybackTests
    {
        [UnityTest] public IEnumerator ChangingDrawingsPreservesActorDirectionAndPhase()
        {
            const string scene="Assets/_ScrapNation/Experiments/HumanoidAssemblyV03/SN_Humanoid_Assembly_V03.unity";
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(scene,new LoadSceneParameters(LoadSceneMode.Single));
            var demo=Object.FindAnyObjectByType<AssemblyComparisonV03>();demo.enabled=false;
            var v=demo.first;var other=demo.second;var otherWear=other.wear;
            var anim=v.GetComponent<Animator>();anim.speed=0;v.FaceLeft(true);
            var otherAnim=other.GetComponent<Animator>();
            otherAnim.speed=0;otherAnim.Play("Walk",0,.68f);otherAnim.Update(0);other.Resolve();
            var otherFoot=other.slots.Single(s=>s.name=="Foot_Near");
            Assert.AreSame(otherFoot.drawings[1],otherFoot.renderer.sprite);
            var id=v.GetEntityId();
            DrawingSlot Slot(string s)=>v.slots.Single(x=>x.name==s);
            foreach(float phase in new[]{.10f,.40f,.74f,.95f})
            foreach(string action in new[]{"Idle","Walk","Work","Idle"})
            {
                anim.Play(action,0,phase);anim.Update(0);v.Resolve();
                var state=anim.GetCurrentAnimatorStateInfo(0);
                foreach(var mask in new[]{HumanoidWear.Tool|HumanoidWear.Jacket,HumanoidWear.Boots|HumanoidWear.Goggles|HumanoidWear.Hair|HumanoidWear.Tool})
                {
                    v.Dress(mask);
                    Assert.AreEqual(state.fullPathHash,anim.GetCurrentAnimatorStateInfo(0).fullPathHash);
                    Assert.AreEqual(state.normalizedTime,anim.GetCurrentAnimatorStateInfo(0).normalizedTime);
                    Assert.AreEqual(id,v.GetEntityId());Assert.Less(v.transform.localScale.x,0);
                    Assert.AreEqual(otherWear,other.wear);
                    Assert.IsTrue(otherAnim.GetCurrentAnimatorStateInfo(0).IsName("Walk"));
                    Assert.AreSame(otherFoot.drawings[1],otherFoot.renderer.sprite);
                    Assert.AreEqual(v.Has(HumanoidWear.Jacket),Slot("Jacket_Sleeve_Near").renderer.enabled);
                    Assert.AreEqual(v.Has(HumanoidWear.Boots),Slot("Boot_Near").renderer.enabled);
                    Assert.AreEqual(v.Has(HumanoidWear.Goggles),Slot("Goggles").renderer.enabled);
                    Assert.AreEqual(action=="Work",Slot("Wrench").renderer.enabled);
                    Assert.AreSame(Slot("Hand_Near").drawings[action=="Work"?1:0],Slot("Hand_Near").renderer.sprite);
                    var foot=Slot(v.Has(HumanoidWear.Boots)?"Boot_Near":"Foot_Near");
                    Assert.AreSame(foot.drawings[action=="Walk" && phase>=.56f && phase<.92f?1:0],foot.renderer.sprite);
                    var face=Slot("Face");
                    Assert.AreSame(face.drawings[action=="Idle" && phase>=.70f && phase<.78f?1:action=="Work" && phase>=.31f && phase<.73f?2:0],face.renderer.sprite);
                }
                v.gameObject.SetActive(false);v.gameObject.SetActive(true);anim.Update(0);v.Resolve();
                Assert.That(anim.GetCurrentAnimatorStateInfo(0).normalizedTime,Is.EqualTo(state.normalizedTime).Within(.001f));
            }
        }
    }
}
#endif