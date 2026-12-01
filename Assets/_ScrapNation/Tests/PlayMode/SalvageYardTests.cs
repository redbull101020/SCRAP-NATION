#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using ScrapNation.Core;
using ScrapNation.Presentation;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace ScrapNation.Tests
{
    public sealed class SalvageYardTests
    {
        [UnityTest] public IEnumerator DeliveredSceneCompletesPausesRestartsAndRebinds()
        {
            const string path = "Assets/_ScrapNation/Experiments/P0/SN_P0_SalvageYard.unity";
            var load = EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return load;
            var scene = SceneManager.GetSceneByPath(path);
            var yard = scene.GetRootGameObjects().Select(go => go.GetComponent<SalvageYard>()).Single(x => x);
            float previousDelta = Time.captureDeltaTime;
            Keyboard keyboard = null;
            var inputRouting = InputSystem.settings.editorInputBehaviorInPlayMode;
            try
            {
                Time.captureDeltaTime = .1f;
                yard.Restart();
                InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                keyboard = InputSystem.AddDevice<Keyboard>();
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D));
                InputSystem.Update();
                yield return null;
                yield return null;
                yield return null;
                Assert.Greater(yard.Session.HeroX, 0, $"tick={yard.Session.Tick}, key={keyboard.dKey.isPressed}, move={InputSystem.actions.FindAction("Player/Move").ReadValue<Vector2>()}");
                Assert.AreEqual(yard.Session.HeroX / 360f, yard.hero.transform.position.x, .0001f);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                yard.Restart();
                var old = yard.Session;
                Assert.AreEqual(.5f, yard.Intensity);
                Assert.IsTrue(yard.yardCamera.orthographic);
                var views = yard.collectors;
                var cargo = views.Select(v => v.GetComponentsInChildren<SpriteRenderer>().Single(r => r.name == "View_Cargo")).ToArray();
                var animators = views.Select(v => v.GetComponent<Animator>()).ToArray();
                bool held = false, both = false, rebound = false;
                for (int frame = 0; frame < 2400 && !old.Complete; frame++)
                {
                    yield return null;
                    if (!views[0].gameObject.activeSelf)
                    {
                        views[0].gameObject.SetActive(true);
                        yield return null;
                        rebound = true;
                    }
                    int goods = 0;
                    for (int i = 0; i < 2; i++)
                    {
                        var npc = old.Read(i);
                        goods += npc.Cargo;
                        Assert.AreEqual(npc.X / 360f, views[i].transform.position.x, .0001);
                        Assert.AreEqual(npc.Cargo > 0 || npc.Task == HaulTask.PickUp && yard.FindVisible(i), cargo[i].enabled);
                        if (npc.Task == HaulTask.Deposit)
                        {
                            held = true;
                            Assert.AreEqual(1, npc.Cargo);
                            var state = animators[i].GetCurrentAnimatorStateInfo(0);
                            Assert.IsTrue(state.IsName("Carry"));
                            Assert.That(state.normalizedTime * 2, Is.EqualTo(Mathf.Round(state.normalizedTime * 2)).Within(.001));
                        }
                    }
                    if (goods == 2) both = true;
                    Assert.AreEqual(old.Rules.Supply, goods + old.Stock + old.Pile);
                    if (!rebound && old.Read(0).Task == HaulTask.Carry)
                        views[0].gameObject.SetActive(false);
                }
                Assert.True(held && both && rebound && old.Complete);
                Assert.AreEqual(12, old.Stock);
                Assert.That(yard.HudLine(0), Does.Contain("Груз 0"));
                yard.Restart();
                Assert.AreNotSame(old, yard.Session);
                Assert.AreEqual(12, yard.Session.Pile);
                Assert.Zero(yard.Session.Tick);
                Assert.Zero(yard.Session.Reservations);
                yard.Pause(true);
                yield return null;
                yield return null;
                Assert.Zero(yard.Session.Tick);
                Assert.Zero(yard.Session.Stock);
                yard.Pause(false);
                yield return null;
                yield return null;
                Assert.Greater(yard.Session.Tick, 0);
            }
            finally
            {
                InputSystem.settings.editorInputBehaviorInPlayMode = inputRouting;
                if (keyboard != null) InputSystem.RemoveDevice(keyboard);
                Time.captureDeltaTime = previousDelta;
            }
            yield return SceneManager.UnloadSceneAsync(scene);
        }
    }
}
#endif
