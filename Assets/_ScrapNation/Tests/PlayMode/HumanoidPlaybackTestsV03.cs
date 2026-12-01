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
                    anim.Play(action,0,entry); anim.Update(0);
                    var state=anim.GetCurrentAnimatorStateInfo(0);
                    var identity=a.gameObject.GetEntityId();
                    a.FaceLeft(true); a.Dress(HumanoidV03.Mechanic & ~Outfit.Scarf);
                    Assert.AreEqual(state.normalizedTime,anim.GetCurrentAnimatorStateInfo(0).normalizedTime);
                    Assert.AreEqual(identity,a.gameObject.GetEntityId());
                    Assert.AreEqual(HumanoidV03.Mechanic,b.Appearance);
                    Assert.False(View(a,"Scarf").enabled);
                    Assert.AreEqual(action=="Work",View(a,"Spanner").enabled);
                    a.gameObject.SetActive(false); a.gameObject.SetActive(true); anim.Update(0);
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
        private static SpriteRenderer View(HumanoidV03 h,string name) =>
            h.GetComponentsInChildren<SpriteRenderer>().Single(r=>r.name=="View_"+name);
    }
}
#endif
