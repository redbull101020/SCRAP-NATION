#if !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using ScrapNation.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace ScrapNation.Presentation
{
    public sealed class LivingPlayerWalkthrough : MonoBehaviour
    {
        private string _folder;
        private SalvageYard _yard;
        private Gamepad _pad;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Attach()
        {
            if (!Debug.isDebugBuild) return;
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-snLivingCheck");
            if (index < 0 || index + 1 >= args.Length) return;
            var yard = FindAnyObjectByType<SalvageYard>();
            var probe = yard.gameObject.AddComponent<LivingPlayerWalkthrough>();
            probe._folder = args[index+1];
            probe._yard = yard;
        }

        private void OnEnable() => Application.logMessageReceived += OnLog;
        private void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error) Application.Quit(1);
        }
        private void OnDisable()
        {
            Application.logMessageReceived -= OnLog;
            InputSystem.onBeforeUpdate -= Drive;
            if (_pad != null) InputSystem.RemoveDevice(_pad);
        }

        private void Drive()
        {
            var game = _yard.Session;
            var target = game.PawnActive ? Site.Metalworks : Site.Pawnshop;
            bool ready = game.Tick >= (target == Site.Pawnshop ? 240 : 1160);
            bool operate = ready && game.CheckBuild(target) == BuildStatus.Available;
            float move = ready && !operate && !game.Active(target) ? Math.Sign(game.SiteX(target) - game.HeroX) : 0;
            var state = new GamepadState { leftStick = Vector2.right * move };
            state = state.WithButton(GamepadButton.North, operate);
            var preferred = game.Tick >= 1100 && game.Tick < 3000 ? Site.Metalworks : Site.Pawnshop;
            state = state.WithButton(GamepadButton.DpadRight, game.Priority != preferred);
            InputSystem.QueueStateEvent(_pad, state);
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(_folder);
            _pad = InputSystem.AddDevice<Gamepad>();
            InputSystem.onBeforeUpdate += Drive;
            QualitySettings.vSyncCount = 0;
            Application.runInBackground = true;
            Time.captureDeltaTime = .1f;
            var game = _yard.Session;
            var end = new WaitForEndOfFrame();
            int stages = 0, upgrades = 0, cursor = 0;
            string routeFinish = null;
            bool cart = false, loadedCart = false, ironWorked = false, harpoonWorked = false;
            for (int frame = 0; frame < 5500; frame++)
            {
                yield return end;
                if (game.MaterialTotal != game.Rules.Supply + game.Rules.Living.Value.startingStock)
                    throw new InvalidOperationException("Material balance changed");
                if (frame == 3) Capture("start");
                if (!cart && game.Read(0).Trade == Trade.Carter)
                {
                    if (!_yard.livingView.Gear(0).Cart.enabled) throw new InvalidOperationException("Missing cart");
                    Capture("cart"); cart = true;
                }
                if (!loadedCart && game.Read(0).Task == HaulTask.Carry && game.Read(0).Cargo > 0 && game.Read(0).Travel > 400)
                {
                    if (!_yard.livingView.Gear(0).Load.enabled) throw new InvalidOperationException("Missing cart load");
                    Capture("loaded-cart");
                    loadedCart = true;
                }
                for (int i = 0; i < game.Population; i++)
                {
                    var n = game.Read(i);
                    if (n.Trade != Trade.Picker || n.Task != HaulTask.Deposit || n.Plates == 0 || (stages & (1 << n.Plates)) != 0) continue;
                    var gear = _yard.livingView.Gear(i);
                    if (!gear.Shoulder.enabled || gear.Bracer.enabled != (n.Plates >= 2) || gear.Chest.enabled != (n.Plates >= 3))
                        throw new InvalidOperationException("Fittings diverged");
                    stages |= 1 << n.Plates;
                    _yard.livingView.SelectResident(i);
                    yield return end;
                    Capture("plates-" + n.Plates);
                }
                while (cursor < game.Events.Count)
                {
                    var e = game.Events[cursor++];
                    if (e.Kind == YardEventKind.upgrade)
                    {
                        upgrades++;
                        _yard.livingView.SelectResident(e.Id-1);
                        yield return end;
                        Capture("upgrade-" + upgrades + "-" + e.Trade);
                    }
                    if (e.Kind == YardEventKind.deposit && e.Trade == Trade.Ironworker) ironWorked = true;
                    if (e.Kind == YardEventKind.deposit && e.Trade == Trade.Harpooner) harpoonWorked = true;
                }
                if (!ironWorked || !harpoonWorked || game.Population != 4 || upgrades < 3) continue;
                if (!loadedCart || stages != 14) throw new InvalidOperationException("Incomplete equipment sequence");
                if (routeFinish == null)
                {
                    Capture("working");
                    routeFinish = $"routeTick={game.Tick}, pile={game.Pile}, stock={game.Stock}, total={game.MaterialTotal}";
                }
                if (game.Pile != 0 || Enumerable.Range(0,game.Population).Any(i => game.Read(i).Task != HaulTask.Waiting)) continue;
                if (_yard.livingView.pile.enabled) throw new InvalidOperationException("Empty pile is still visible");
                Capture("exhausted");
                File.Copy(_yard.livingView.JournalPath, Path.Combine(_folder,"events.csv"), true);
                string finish = $"tick={game.Tick}, pile={game.Pile}, stock={game.Stock}, residents={game.Population}, buildingSpend={game.BuildingSpend}, gearSpend={game.GearSpend}, total={game.MaterialTotal}";
                string residents = string.Join("\n", Enumerable.Range(0, game.Population).Select(i => {
                    var n = game.Read(i);
                    return $"{n.Id},{n.Name},{n.Trade},{n.Delivered},{n.Cargo},{n.Plates}"; }));
                _yard.Restart();
                _yard.Pause(true);
                yield return end;
                if (_yard.Session.Population != 2 || _yard.Session.Stock != 12 || _yard.Session.Tick != 0 ||
                    _yard.Session.PawnActive || _yard.Session.MetalActive) throw new InvalidOperationException("Restart leaked");
                Capture("restart");
                File.WriteAllText(Path.Combine(_folder,"result.txt"), routeFinish + "\n" + finish + "\n" + residents + "\nRestart: tick=0 stock=12 residents=2");
                Application.Quit(0);
                yield break;
            }
            throw new TimeoutException("Both routes did not finish: tick=" + game.Tick + " events=" + game.Events.Count);
        }

        private void Capture(string name)
        {
            var frame = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(_folder,name+".png"), frame.EncodeToPNG());
            Destroy(frame);
        }
    }
}
#endif
