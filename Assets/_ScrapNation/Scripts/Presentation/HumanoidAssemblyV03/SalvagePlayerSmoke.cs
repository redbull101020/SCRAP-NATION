#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using ScrapNation.Core;
using UnityEngine;

namespace ScrapNation.Presentation
{
    // An opt-in observer for a real Development Player, including its rendered HUD.
    public sealed class SalvagePlayerSmoke : MonoBehaviour
    {
        private string _output;
        private SalvageYard _yard;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Attach()
        {
            var args = Environment.GetCommandLineArgs();
            int arg = Array.IndexOf(args, "-snP0Smoke");
            if (arg < 0 || arg + 1 >= args.Length) return;
            var yard = FindAnyObjectByType<SalvageYard>();
            var probe = yard.gameObject.AddComponent<SalvagePlayerSmoke>();
            probe._yard = yard;
            probe._output = args[arg + 1];
        }

        private void OnEnable() => Application.logMessageReceived += FailOnException;
        private void OnDisable() => Application.logMessageReceived -= FailOnException;
        private void FailOnException(string message, string stack, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error) Application.Quit(1);
        }

        private IEnumerator Start()
        {
            QualitySettings.vSyncCount = 0;
            Time.captureDeltaTime = 1f / 24;
            string movie = Path.Combine(_output, "movie");
            Directory.CreateDirectory(movie);
            var session = _yard.Session;
            var rows = new List<string> { "frame,tick,pile,cargo1,cargo2,stock,task1,task2,heroX,heroWorldPx,heroPelvisPx,collector1WorldPx,collector2WorldPx" };
            var pelvis = _yard.hero.transform.Find("Pelvis");
            var endFrame = new WaitForEndOfFrame();
            bool hold = false;
            for (int frame = 0; frame < 5000; frame++)
            {
                yield return endFrame;
                var a = session.Read(0);
                var b = session.Read(1);
                if (session.Pile + a.Cargo + b.Cargo + session.Stock != session.Rules.Supply)
                    throw new InvalidOperationException("Lost scrap in Player");
                float heroX = _yard.hero.transform.position.x * 360;
                float firstX = _yard.collectors[0].transform.position.x * 360;
                float secondX = _yard.collectors[1].transform.position.x * 360;
                if (Mathf.Abs(heroX - session.HeroX) > .01f || Mathf.Abs(firstX - a.X) > .01f || Mathf.Abs(secondX - b.X) > .01f)
                    throw new InvalidOperationException("A view left its authoritative X");
                rows.Add(FormattableString.Invariant($"{frame},{session.Tick},{session.Pile},{a.Cargo},{b.Cargo},{session.Stock},{a.Task},{b.Task},{session.HeroX},{heroX:F3},{pelvis.position.x*360:F3},{firstX:F3},{secondX:F3}"));
                if (frame < 312) Save(Path.Combine(movie, frame.ToString("D4") + ".png"));
                if (!hold && a.Task == HaulTask.Deposit)
                {
                    hold = true;
                    Save(Path.Combine(_output, "arrival.png"));
                }
                if (!session.Complete) continue;
                Save(Path.Combine(_output, "complete.png"));
                File.WriteAllLines(Path.Combine(_output, "ledger.csv"), rows);
                if (!hold || session.Stock != 12 || a.Cargo + b.Cargo != 0) throw new InvalidOperationException("Invalid finish");
                _yard.Restart();
                _yard.Pause(true);
                for (int i = 0; i < 6; i++) yield return endFrame;
                if (_yard.Session == session || _yard.Session.Tick != 0 || _yard.Session.Stock != 0 ||
                    _yard.Session.Pile != 12 || _yard.Session.Reservations != 0) throw new InvalidOperationException("Restart leaked");
                Save(Path.Combine(_output, "restart.png"));
                File.WriteAllText(Path.Combine(_output, "success.txt"), $"Stock={session.Stock} Tick={session.Tick} RestartPile={_yard.Session.Pile}");
                Application.Quit(0);
                yield break;
            }
            throw new TimeoutException("No complete delivery");
        }

        private static void Save(string path)
        {
            var shot = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(path, shot.EncodeToPNG());
            Destroy(shot);
        }
    }
}
#endif
