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
using UnityEngine.TestTools;

namespace ScrapNation.Tests
{
    public sealed class SalvageYardTests
    {
        private Scene _scene;
        private SalvageYard _yard;
        private float _oldDelta;

        [UnitySetUp] public IEnumerator Open()
        {
            _oldDelta = Time.captureDeltaTime;
            Time.captureDeltaTime = .1f;
            const string path = "Assets/_ScrapNation/Experiments/P0/SN_P0_SalvageYard.unity";
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
            _scene = SceneManager.GetSceneByPath(path);
            _yard = _scene.GetRootGameObjects().Select(go => go.GetComponent<SalvageYard>()).Single(x => x);
            _yard.Restart();
        }

        [UnityTearDown] public IEnumerator Close()
        {
            Time.captureDeltaTime = _oldDelta;
            if (_scene.IsValid() && _scene.isLoaded) yield return SceneManager.UnloadSceneAsync(_scene);
        }

        [UnityTest] public IEnumerator HeroUsesProjectMove()
        {
            var yard = _yard;
            Gamepad gamepad = null;
            var focus = InputSystem.settings.backgroundBehavior;
            bool moving = true;
            void SupplyStick()
            {
                if (gamepad != null && moving)
                    InputSystem.QueueDeltaStateEvent(gamepad.leftStick, Vector2.right);
            }
            var inputRouting = InputSystem.settings.editorInputBehaviorInPlayMode;
            try
            {
                InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                gamepad = InputSystem.AddDevice<Gamepad>();
                InputSystem.EnableDevice(gamepad);
                InputSystem.onBeforeUpdate += SupplyStick;
                for (int i = 0; i < 8 && yard.Session.HeroX == 0; i++) yield return null;
                Assert.Greater(yard.Session.HeroX, 0, $"tick={yard.Session.Tick}, stick={gamepad.leftStick.ReadValue()}, action={InputSystem.actions.FindAction("Player/Move").enabled}");
                Assert.AreEqual(yard.Session.HeroX / 360f, yard.hero.transform.position.x, .0001f);
                moving = false;
                InputSystem.QueueDeltaStateEvent(gamepad.leftStick, Vector2.zero);
                yield return null;
                yard.Restart();
            }
            finally
            {
                InputSystem.settings.editorInputBehaviorInPlayMode = inputRouting;
                InputSystem.onBeforeUpdate -= SupplyStick;
                InputSystem.settings.backgroundBehavior = focus;
                if (gamepad != null) InputSystem.RemoveDevice(gamepad);
            }
        }

        [UnityTest] public IEnumerator DeliveredSceneCompletesPausesRestartsAndRebinds()
        {
            var yard = _yard;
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
    }
}
#endif
