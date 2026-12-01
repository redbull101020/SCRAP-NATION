using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using ScrapNation.Core;
using ScrapNation.Simulation;
using UnityEngine;
using UnityEngine.Profiling;

namespace ScrapNation.Spike
{
    public sealed class SpikeRunner : MonoBehaviour
    {
        private readonly List<string> _rows = new List<string> { "backend,views,n,measuredTicks,tickP50us,tickP95us,mainThreadBytesPerTick,frameP50ms,frameP95ms,allocatedUnityBytes,stock" };
        private int _code = 1;

        private IEnumerator Start()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            foreach (int n in new[] { 100, 500, 1000 })
            {
                Check(n);
                foreach (bool views in new[] { false, true })
                foreach (bool ecs in new[] { false, true })
                    yield return Run(n, ecs, views);
            }
            File.WriteAllLines("spike.csv", _rows);
            _code = 0;
            Application.Quit(_code);
        }

        private static HaulRules Rules(int count) => new HaulRules(2 * count + 1, count, 1, count, -720, 648, 12);

        private static void Check(int n)
        {
            var rules = Rules(n);
            var reference = new HaulSession(rules);
            using var ecs = new EntitiesYard(rules);
            for (int tick = 0; tick < 850; tick++)
            {
                if (tick == 1 || tick == 48)
                {
                    reference.Cancel(0);
                    ecs.Cancel(0);
                    if (ecs.Read(0).Cargo != reference.Read(0).Cargo || ecs.Ledger.SlotsUsed != reference.Reservations)
                        throw new InvalidOperationException("Cancellation diverged");
                }
                reference.Step();
                ecs.Step();
                int cargo = 0;
                for (int i = 0; i < n; i++)
                {
                    var a = ecs.Read(i);
                    var b = reference.Read(i);
                    if (a.Id != b.Id || a.X != b.X || a.Cargo != b.Cargo || a.Delivered != b.Delivered ||
                        a.Cargo < 0 || a.Cargo > rules.Capacity)
                        throw new InvalidOperationException($"Different delivery n={n} tick={tick} id={a.Id}");
                    cargo += a.Cargo;
                }
                var ledger = ecs.Ledger;
                if (ledger.Stock != reference.Stock || ledger.Pile != reference.Pile ||
                    ledger.Stock + ledger.Pile + cargo != rules.Supply)
                    throw new InvalidOperationException("Conservation failure");
            }
            if (!reference.Complete) throw new InvalidOperationException("Incomplete scenario");
        }

        private IEnumerator Run(int n, bool ecsMode, bool show)
        {
            var rules = Rules(n);
            var reference = ecsMode ? null : new HaulSession(rules);
            using var ecs = ecsMode ? new EntitiesYard(rules) : null;
            var views = new Transform[show ? n : 0];
            var group = new GameObject("Benchmark markers");
            var sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0,0,Texture2D.whiteTexture.width,Texture2D.whiteTexture.height), Vector2.one * .5f, 100);
            for (int i = 0; i < views.Length; i++)
            {
                var marker = new GameObject("Marker").AddComponent<SpriteRenderer>();
                marker.transform.SetParent(group.transform, false);
                marker.sprite = sprite;
                views[i] = marker.transform;
            }
            var ticks = new double[800];
            var frames = new double[800];
            long allocations = 0;
            long prev = Stopwatch.GetTimestamp();
            for (int i = -50; i < ticks.Length; i++)
            {
                long memory = GC.GetAllocatedBytesForCurrentThread();
                long start = Stopwatch.GetTimestamp();
                if (ecsMode) ecs.Step();
                else reference.Step();
                long end = Stopwatch.GetTimestamp();
                if (i >= 0)
                {
                    allocations += GC.GetAllocatedBytesForCurrentThread() - memory;
                    ticks[i] = (end - start) * 1e6 / Stopwatch.Frequency;
                    frames[i] = (start - prev) * 1000.0 / Stopwatch.Frequency;
                }
                prev = start;
                for (int j = 0; j < views.Length; j++)
                {
                    var npc = ecsMode ? ecs.Read(j) : reference.Read(j);
                    views[j].position = new Vector3(npc.X / 360f, j % 48 * .04f, 0);
                }
                if (show) yield return null;
            }
            Array.Sort(ticks);
            Array.Sort(frames);
            int stock = ecsMode ? ecs.Ledger.Stock : reference.Stock;
            if (stock != rules.Supply) throw new InvalidOperationException("Incomplete benchmark");
            _rows.Add(string.Format(CultureInfo.InvariantCulture,
                "{0},{1},{2},800,{3:F3},{4:F3},{5:F2},{6:F3},{7:F3},{8},{9}",
                ecsMode ? "Entities" : "CSharp", show, n, ticks[399], ticks[759], allocations / 800.0,
                show ? frames[399] : 0, show ? frames[759] : 0, Profiler.GetTotalAllocatedMemoryLong(), stock));
            File.WriteAllLines("spike.csv", _rows);
            Destroy(group);
            Destroy(sprite);
            yield return null;
        }

        private void OnEnable() => Application.logMessageReceived += OnLog;
        private void OnDisable() => Application.logMessageReceived -= OnLog;
        private void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Exception) Application.Quit(1);
        }
    }
}
