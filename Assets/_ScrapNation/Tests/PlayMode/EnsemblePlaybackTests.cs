#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using ScrapNation.Presentation;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace ScrapNation.Tests
{
    public sealed class EnsemblePlaybackTests
    {
        private const string PathToScene = "Assets/_ScrapNation/Experiments/HumanoidAssemblyV03/SN_Humanoid_Ensemble_V03.unity";
        private const string Output = "Library/EnsembleFrames";
        private Scene _scene;
        private EnsembleReview _review;
        private float _clock;

        [UnitySetUp] public IEnumerator Open()
        {
            _clock = Time.captureDeltaTime;
            Time.captureDeltaTime = 1f / 24;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(PathToScene, new LoadSceneParameters(LoadSceneMode.Additive));
            _scene = SceneManager.GetSceneByPath(PathToScene);
            _review = _scene.GetRootGameObjects().Select(o => o.GetComponent<EnsembleReview>()).Single(r => r);
            yield return null;
            _review.Replay();
        }

        [UnityTearDown] public IEnumerator Close()
        {
            Time.captureDeltaTime = _clock;
            if (_scene.IsValid() && _scene.isLoaded) yield return SceneManager.UnloadSceneAsync(_scene);
        }

        private static SpriteRenderer View(HumanoidV03 actor, string name) =>
            actor.GetComponentsInChildren<SpriteRenderer>().Single(v => v.name == "View_" + name);

        [UnityTest] public IEnumerator LocalControlsAndReplay()
        {
            _review.Replay();
            var a = _review.walker;
            var b = _review.carrier;
            var c = _review.mechanic;
            var start = a.transform.position;
            var run = a.GetComponent<Animator>();
            var carry = b.GetComponent<Animator>();
            var bState = carry.GetCurrentAnimatorStateInfo(0);
            a.Dress(HumanoidV03.Mechanic);
            a.FaceLeft(false);
            _review.SetAction(0, "Work");
            run.speed = 0;
            yield return null;
            yield return null;
            Assert.True(a.Working && b.Valid && c.Valid);
            Assert.True(View(a, "Spanner").enabled && !View(b, "Spanner").enabled);
            Assert.AreEqual(HumanoidV03.Mechanic, b.Appearance);
            Assert.AreEqual(1, carry.speed);
            Assert.Greater(carry.GetCurrentAnimatorStateInfo(0).normalizedTime, bState.normalizedTime);
            Assert.IsTrue(carry.GetCurrentAnimatorStateInfo(0).IsName("PickUp"));
            Assert.Greater(b.transform.localScale.x, 0);
            Assert.AreEqual(start, a.transform.position);
            _review.Replay();
            Assert.True(run.GetCurrentAnimatorStateInfo(0).IsName("Walk"));
            Assert.AreEqual(1, run.speed);
            Assert.AreEqual(HumanoidV03.Yard, a.Appearance);
            Assert.Less(a.transform.localScale.x, 0);
            Assert.AreEqual(start, a.transform.position);
            Assert.False(View(a, "Cargo").enabled || View(c, "Cargo").enabled);
            Assert.True(View(b, "Cargo").enabled);
        }

        [UnityTest] public IEnumerator ThreeActorsCrossWithOneLantern()
        {
            _review.Replay();
            bool record = Array.IndexOf(Environment.GetCommandLineArgs(), "-snV03Record") >= 0;
            Assert.IsNotNull(_review.originalGround);
            Assert.IsNotNull(_review.mutedGround);
            Assert.IsTrue(_review.mutedGround.shader.isSupported);
            foreach (var layer in new[] { _review.plate, _review.bin, _review.pile, _review.intake })
            {
                Assert.IsNotNull(layer.sprite);
                Assert.AreEqual(_review.mutedGround, layer.sharedMaterial);
            }
            var actors = new[] { _review.walker, _review.carrier, _review.mechanic };
            var anim = actors.Select(a => a.GetComponent<Animator>()).ToArray();
            var groups = actors.Select(a => a.GetComponent<SortingGroup>()).ToArray();
            var lamps = actors.Select(a => View(a, "Cargo")).ToArray();
            Assert.That(groups[0].sortingOrder, Is.LessThan(_review.bin.sortingOrder));
            Assert.That(groups[1].sortingOrder, Is.GreaterThan(_review.bin.sortingOrder));
            Assert.AreEqual(3, groups.Select(g => g.sortingOrder).Distinct().Count());
            foreach (var a in actors)
            {
                Assert.True(a.Valid);
                foreach (var sr in a.GetComponentsInChildren<SpriteRenderer>())
                    Assert.AreEqual(a.transform, sr.GetComponentInParent<SortingGroup>().transform);
            }
            var rows = new List<string> { "frame,walkerX,carrierX,carrierState,carrierPhase,workerPhase,workerKit" };
            bool picked = false, carried = false, crossed = false, binOverlap = false, changed = false;
            float startWalker = actors[0].transform.position.x;
            float startCarrier = actors[1].transform.position.x;
            Assert.Greater(startWalker, startCarrier);
            for (int i = 0; i < 216; i++)
            {
                if (i > 0) yield return null;
                var state = anim[1].GetCurrentAnimatorStateInfo(0);
                float x = actors[0].transform.position.x;
                float y = actors[1].transform.position.x;
                bool pick = state.IsName("PickUp");
                Assert.True(pick || state.IsName("Carry"));
                picked |= pick;
                carried |= !pick;
                Assert.True(lamps[1].enabled && !lamps[0].enabled && !lamps[2].enabled);
                crossed |= x < y;
                binOverlap |= _review.bin.bounds.Intersects(View(actors[0], "FootNear").bounds);
                changed |= actors[2].Appearance == (HumanoidV03.Yard | Outfit.Tool) && _review.nut.enabled;
                rows.Add(FormattableString.Invariant($"{i},{x:F6},{y:F6},{(pick ? "PickUp" : "Carry")},{state.normalizedTime:F6},{anim[2].GetCurrentAnimatorStateInfo(0).normalizedTime:F6},{(int)actors[2].Appearance}"));
                if (record)
                {
                    // Both renders observe the same evaluated PlayerLoop frame.
                    _review.SetContrast(0);
                    if (i == 27 || i == 114 || i == 145) Capture("original", i, 640, 288);
                    if (i == 27)
                    {
                        _review.SetContrast(1);
                        Capture("full", i, 640, 288);
                    }
                    _review.SetContrast(.5f);
                    Capture("movie", i, 640, 288);
                    if (i == 27 || i == 145) Sizes(i);
                }
            }
            Assert.True(picked && carried && crossed && changed, $"pickup={picked} carry={carried} crossed={crossed} kit={changed}");
            Assert.True(binOverlap, "foreground never intersects walker's near foot");
            Assert.That(anim[1].speed, Is.EqualTo(0), "lantern did not arrive");
            float stoppedPhase = anim[1].GetCurrentAnimatorStateInfo(0).normalizedTime;
            Assert.That(stoppedPhase * 2, Is.EqualTo(Mathf.Round(stoppedPhase * 2)).Within(.001f));
            Assert.That(View(actors[1], "HandNear").sprite.name, Does.EndWith("_grip"));
            Assert.That(View(actors[1], "FootNear").sprite.name, Does.Not.EndWith("Lift"));
            Assert.That(View(actors[1], "FootFar").sprite.name, Does.Not.EndWith("Lift"));
            Assert.Less(actors[0].transform.position.x, startWalker - 2);
            Assert.AreEqual(HumanoidV03.Yard, actors[0].Appearance);
            Assert.AreEqual(HumanoidV03.Mechanic, actors[1].Appearance);
            Directory.CreateDirectory(Output);
            File.WriteAllLines(Path.Combine(Output, "playback.csv"), rows);
        }

        private void Sizes(int frame)
        {
            var layers = new[] { _review.plate, _review.bin, _review.pile, _review.intake };
            var camera = _review.reviewCamera;
            Color previous = camera.backgroundColor;
            foreach (var size in new[] { new Vector2Int(426,192), new Vector2Int(640,288), new Vector2Int(1066,480) })
            foreach (string ground in new[] { "world", "light", "dark" })
            {
                foreach (var layer in layers) layer.enabled = ground == "world";
                camera.backgroundColor = ground == "light" ? new Color(.81f,.79f,.73f) : new Color(.14f,.16f,.18f);
                Capture(ground + size.y, frame, size.x, size.y);
            }
            foreach (var layer in layers) layer.enabled = true;
            camera.backgroundColor = previous;
        }

        private void Capture(string subfolder, int frame, int width, int height)
        {
            string dir = Path.Combine(Output, subfolder);
            Directory.CreateDirectory(dir);
            var camera = _review.reviewCamera;
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                SortingGroup.UpdateAllSortingGroups();
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0,0,width,height),0,0);
                pixels.Apply();
                File.WriteAllBytes(Path.Combine(dir,frame.ToString("D3")+".png"),pixels.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(pixels);
            }
        }
    }
}
#endif
