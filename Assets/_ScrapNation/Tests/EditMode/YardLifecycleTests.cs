#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using ScrapNation.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ScrapNation.Tests
{
    public sealed class YardLifecycleTests
    {
        [UnityTest] public IEnumerator LivingYardStartsCleanInTwoPlaySessions()
        {
            const string path = "Assets/_ScrapNation/Experiments/PrototypeA/SN_Prototype_A.unity";
            for (int i = 0; i < 2; i++)
            {
                bool reload = !EditorSettings.enterPlayModeOptionsEnabled ||
                    (EditorSettings.enterPlayModeOptions & EnterPlayModeOptions.DisableDomainReload) == 0;
                yield return new EnterPlayMode(reload);
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
                var root = SceneManager.GetSceneByPath(path).GetRootGameObjects();
                var yard = root.Select(go => go.GetComponent<SalvageYard>()).Single(x => x);
                Assert.AreEqual(2, yard.Session.Population);
                Assert.AreEqual(12, yard.Session.Stock);
                Assert.False(yard.Session.PawnActive);
                Assert.AreEqual(2, root.SelectMany(go => go.GetComponentsInChildren<ResidentGear>()).Count());
                yard.Session.SetPriority(ScrapNation.Core.Site.Metalworks);
                yard.Pause(true);
                yield return new ExitPlayMode();
                Assert.False(yard);
            }
        }

        [UnityTest] public IEnumerator NewYardInTwoPlaySessions()
        {
            for (int i = 0; i < 2; i++)
            {
                bool reload = !EditorSettings.enterPlayModeOptionsEnabled ||
                    (EditorSettings.enterPlayModeOptions & EnterPlayModeOptions.DisableDomainReload) == 0;
                yield return new EnterPlayMode(reload);
                const string path = "Assets/_ScrapNation/Experiments/P0/SN_P0_SalvageYard.unity";
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
                var yard = SceneManager.GetSceneByPath(path).GetRootGameObjects().Select(g => g.GetComponent<SalvageYard>()).Single(x => x);
                Assert.That(yard.Session.Stock, Is.Zero);
                Assert.That(yard.Session.Pile, Is.EqualTo(12));
                Assert.AreEqual(2, yard.collectors.Length);
                yard.Pause(true);
                yield return new ExitPlayMode();
                Assert.False(yard);
            }
        }
    }
}
#endif
