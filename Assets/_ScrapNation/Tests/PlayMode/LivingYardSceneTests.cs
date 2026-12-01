#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using ScrapNation.Core;
using ScrapNation.Presentation;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ScrapNation.Tests
{
    public sealed class LivingYardSceneTests
    {
        [UnityTest] public IEnumerator PlayerOpensSitesAndResidentsWearTheirProgress()
        {
            string path = "Assets/_ScrapNation/Experiments/PrototypeA/SN_Prototype_A.unity";
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path,new LoadSceneParameters(LoadSceneMode.Additive));
            var scene = SceneManager.GetSceneByPath(path);
            var yard = scene.GetRootGameObjects().Select(o => o.GetComponent<SalvageYard>()).Single(y => y);
            var game = yard.Session;
            var input = InputSystem.settings;
            var routing = input.editorInputBehaviorInPlayMode;
            var focus = input.backgroundBehavior;
            float oldDelta = Time.captureDeltaTime;
            var pad = InputSystem.AddDevice<Gamepad>();
            void Drive()
            {
                var site = !game.PawnActive ? Site.Pawnshop : Site.Metalworks;
                int dx = game.SiteX(site) - game.HeroX;
                bool build = game.CheckBuild(site) == BuildStatus.Available;
                var state = new GamepadState { leftStick = !game.Active(site) && !build ? Vector2.right * System.Math.Sign(dx) : Vector2.zero };
                state = state.WithButton(GamepadButton.North, build);
                state = state.WithButton(GamepadButton.DpadRight, game.PawnActive && game.Priority == Site.Pawnshop);
                InputSystem.QueueStateEvent(pad, state);
            }
            try
            {
                input.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                input.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                InputSystem.EnableDevice(pad);
                InputSystem.onBeforeUpdate += Drive;
                Time.captureDeltaTime = .25f;
                Assert.AreEqual(2, game.Population);
                int seen = 0, hidden = -1;
                bool cart = false, spear = false, suit = false, rebound = false;
                for (int frame = 0; frame < 1800; frame++)
                {
                    yield return null;
                    Assert.AreEqual(52, game.MaterialTotal);
                    Assert.AreEqual(game.Population, yard.collectors.Length);
                    for (int i = 0; i < game.Population; i++)
                    {
                        var npc = game.Read(i);
                        var gear = yard.livingView.Gear(i);
                        Assert.AreEqual(npc.Id, gear.ResidentId);
                        if (npc.Trade == Trade.Carter) cart |= gear.Cart.enabled;
                        if (npc.Trade == Trade.Harpooner) spear |= gear.Harpoon.enabled && gear.Cart.enabled;
                        if (npc.Trade == Trade.Picker && npc.Plates > 0)
                        {
                            Assert.IsTrue(gear.Shoulder.enabled);
                            Assert.AreEqual(npc.Plates >= 2, gear.Bracer.enabled);
                            Assert.AreEqual(npc.Plates == 3, gear.Chest.enabled);
                            seen |= 1 << npc.Plates;
                            if (npc.Plates == 3 && hidden < 0)
                            {
                                hidden = i;
                                yard.collectors[i].gameObject.SetActive(false);
                            }
                        }
                        if (npc.Trade == Trade.Ironworker && i == hidden && !rebound)
                        {
                            yard.Pause(true);
                            int tick = game.Tick;
                            yard.collectors[i].gameObject.SetActive(true);
                            yield return null;
                            Assert.AreEqual(tick, game.Tick);
                            Assert.AreEqual(npc.X / 360f, gear.transform.position.x, .0001f);
                            Assert.True(gear.Visor.enabled && gear.Chest.enabled && gear.Bracer.enabled && gear.Shoulder.enabled);
                            Assert.Zero(npc.Plates);
                            suit = rebound = true;
                            yard.Pause(false);
                        }
                    }
                    if (suit && spear && game.Population == 4) break;
                }
                Assert.True(game.PawnActive && game.MetalActive);
                Assert.AreEqual(Site.Metalworks, game.Priority);
                Assert.AreNotEqual(0, game.HeroX);
                Assert.AreEqual(14, seen);
                Assert.True(cart && spear && suit && rebound);
                Assert.AreEqual(4, yard.collectors.Distinct().Count());
                yard.Restart();
                yard.Pause(true);
                yield return null;
                Assert.AreNotSame(game, yard.Session);
                Assert.AreEqual(2, yard.collectors.Length);
                Assert.AreEqual(2, scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<ResidentGear>(true)).Count());
                Assert.False(yard.livingView.Gear(0).Harpoon.enabled);
                Assert.AreEqual(12, yard.Session.Stock);
                Assert.Zero(yard.Session.Tick);
            }
            finally
            {
                InputSystem.onBeforeUpdate -= Drive;
                InputSystem.RemoveDevice(pad);
                input.editorInputBehaviorInPlayMode = routing;
                input.backgroundBehavior = focus;
                Time.captureDeltaTime = oldDelta;
                SceneManager.UnloadSceneAsync(scene);
            }
        }
    }
}
#endif
