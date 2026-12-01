using System;
using System.IO;
using ScrapNation.Core;
using ScrapNation.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace ScrapNation.Presentation
{
    public sealed class LivingYardView : MonoBehaviour
    {
        public HumanoidV03 residentPrefab;
        public Sprite cart, load, harpoon, shoulder, bracer, chest, visor;
        public SpriteRenderer pile, pawn, metal;
        private HumanoidV03[] _initial;
        private ResidentGear[] _gear;
        private Vector3 _pileScale;
        private int _selected, _eventIndex;
        private InputAction _interact, _priority;
        private StreamWriter _journal;
        private string _latest = "";
        public string JournalPath { get; private set; }
        public void SelectResident(int index) => _selected = Mathf.Clamp(index, 0, _loggedSession.Population - 1);
        public ResidentGear Gear(int index) => _gear[index];

        public void ResetSession(SalvageYard yard)
        {
            if (_initial == null)
            {
                _initial = yard.collectors;
                if (_initial.Length > yard.Session.Population)
                {
                    for (int i = yard.Session.Population; i < _initial.Length; i++)
                    {
                        _initial[i].gameObject.SetActive(false);
                        Destroy(_initial[i].gameObject);
                    }
                    Array.Resize(ref _initial, yard.Session.Population);
                    yard.collectors = _initial;
                }
                _pileScale = pile.transform.localScale;
                _interact = InputSystem.actions.FindAction("Player/Interact", true);
                _priority = InputSystem.actions.FindAction("Player/Next", true);
            }
            FlushLog();
            _journal?.Dispose();
            string folder = Path.Combine(Application.persistentDataPath, "LivingYard");
            _journal = null;
            try
            {
                Directory.CreateDirectory(folder);
                JournalPath = Path.Combine(folder, $"yard-{Guid.NewGuid():N}.csv");
                _journal = new StreamWriter(JournalPath) { AutoFlush = true };
                _journal.WriteLine("session,tick,event,npc,trade,site,amount");
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Local session log unavailable: " + e.Message);
            }
            for (int i = _initial.Length; i < yard.collectors.Length; i++)
            {
                yard.collectors[i].gameObject.SetActive(false);
                Destroy(yard.collectors[i].gameObject);
            }
            yard.collectors = _initial;
            _gear = new ResidentGear[yard.Session.Rules.Living.Value.populationLimit];
            _eventIndex = _selected = 0;
            _latest = "";
            _loggedSession = yard.Session;
            _sessionNumber = yard.SessionNumber;
        }

        private HaulSession _loggedSession;
        private int _sessionNumber;

        private void FlushLog()
        {
            if (_loggedSession == null) return;
            var events = _loggedSession.Events;
            while (_eventIndex < events.Count)
            {
                var e = events[_eventIndex++];
                _journal?.WriteLine(FormattableString.Invariant($"{_sessionNumber},{e.Tick},{e.Kind},{e.Id},{e.Trade},{e.Site},{e.Amount}"));
                if (e.Kind == YardEventKind.upgrade)
                    _latest = $"{_loggedSession.Read(e.Id - 1).Name} теперь {Role(e.Trade).ToLowerInvariant()}";
            }
        }

        private void OnDestroy()
        {
            FlushLog();
            _journal?.Dispose();
        }

        public bool BindResidents(SalvageYard yard)
        {
            var game = yard.Session;
            bool changed = _gear[0] == null || yard.collectors.Length != game.Population;
            if (yard.collectors.Length != game.Population) Array.Resize(ref yard.collectors, game.Population);
            for (int i = 0; i < game.Population; i++)
            {
                if (_gear[i]) continue;
                int id = game.Read(i).Id;
                if (!yard.collectors[i])
                {
                    var view = Instantiate(residentPrefab, yard.transform.parent);
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(view.gameObject, yard.gameObject.scene);
                    view.transform.position = new Vector3(0, -.04f - i * .055f);
                    view.GetComponent<SortingGroup>().sortingOrder = 3 + i;
                    yard.collectors[i] = view;
                }
                var actor = yard.collectors[i];
                actor.name = $"{game.Read(i).Name} #{id}";
                if (!actor.TryGetComponent(out _gear[i])) _gear[i] = actor.gameObject.AddComponent<ResidentGear>();
                _gear[i].Bind(id, this);
            }
            float fill = game.Pile / (float)Math.Max(1, game.Rules.Supply);
            pile.enabled = game.Pile > 0;
            pile.transform.localScale = _pileScale * (.45f + .55f * fill);
            pawn.color = game.PawnActive ? Color.white : new Color(.52f,.48f,.45f);
            metal.color = game.MetalActive ? Color.white : new Color(.52f,.48f,.45f);
            FlushLog();
            return changed;
        }

        public void ShowResident(HumanoidV03 view, Collector npc)
        {
            var gear = _gear[npc.Id - 1];
            if (gear.transform == view.transform) gear.Show(npc);
        }

        private static string Role(Trade t) => t switch {
            Trade.Carter => "Сборщик с тележкой", Trade.Picker => "Барахольщик",
            Trade.Harpooner => "Гарпунщик", Trade.Ironworker => "Железник", _ => "Бродяга" };
        private static string Place(Site s) => s == Site.Pawnshop ? "Ломбард" : "Металлоприёмник";
        private static string Job(Collector n) => n.Task switch {
            HaulTask.Approach => "Идёт к куче", HaulTask.Search => "Перебирает хлам",
            HaulTask.PickUp => "Подбирает находку", HaulTask.Lift => "Забирает находку",
            HaulTask.Carry => "Возвращается на площадку", HaulTask.Deposit => "Сдаёт находку",
            _ => n.Wait switch { WaitReason.NoOpening => "Ждёт места ученика", WaitReason.PileEmpty => "Куча пуста",
                WaitReason.SlotBusy => "Ждёт места у кучи", WaitReason.NeedStock => "Ждёт материал на комплект", _ => "Выбирает работу" } };
        private static Site Nearest(HaulSession game) =>
            Math.Abs(game.HeroX - game.SiteX(Site.Pawnshop)) <= Math.Abs(game.HeroX - game.SiteX(Site.Metalworks)) ? Site.Pawnshop : Site.Metalworks;

        public void ReadCommands(SalvageYard yard)
        {
            if (yard.Paused) return;
            if (_priority.WasPressedThisFrame()) FlipPriority(yard.Session);
            if (_interact.WasPressedThisFrame()) yard.Session.Build(Nearest(yard.Session));
        }

        private static void FlipPriority(HaulSession game) =>
            game.SetPriority(game.Priority == Site.Pawnshop ? Site.Metalworks : Site.Pawnshop);

        public void DrawHud(SalvageYard yard)
        {
            var game = yard.Session;
            float scale = Mathf.Min(Screen.width / 1000f, Screen.height / 560f);
            if (scale <= 0) return;
            var prior = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale,scale,1));
            float w = Screen.width / scale, h = Screen.height / scale;
            var site = Nearest(game);
            var npc = game.Read(_selected);
            Panel(new Rect(10,8,w-20,38));
            GUI.Label(new Rect(25,14,580,24), $"ЖИВАЯ СВАЛКА     •     Склад   {game.Stock}     /     Куча   {game.Pile}     /     Жители   {game.Population} из {game.Rules.Living.Value.populationLimit}");
            if (GUI.Button(new Rect(w-224,14,102,24),yard.Paused ? "Продолжить" : "Пауза")) yard.Pause(!yard.Paused);
            if (GUI.Button(new Rect(w-115,14,94,24),"Заново")) { yard.Restart(); GUI.matrix = prior; return; }
            LabelAt(yard, new Vector3(game.SiteX(Site.Metalworks)/360f,2.55f), "Приёмка" + (game.MetalActive ? " • открыта" : " • закрыта"),scale);
            LabelAt(yard, new Vector3(game.SiteX(Site.Pawnshop)/360f,2.55f), Place(Site.Pawnshop) + (game.PawnActive ? " • открыт" : " • закрыт"),scale);
            LabelAt(yard, yard.collectors[_selected].transform.position + Vector3.up * 2.12f, npc.Name,scale);
            Panel(new Rect(10,h-115,w-20,105));
            GUI.Label(new Rect(24,h-106,570,23), $"{npc.Name}    /    {Role(npc.Trade)}    •    {Job(npc)}");
            GUI.Label(new Rect(24,h-80,560,22), $"Груз {npc.Cargo}     Сдано {npc.Delivered}     Детали {npc.Plates}/3     " +
                (npc.Trade == Trade.Carter ? $"До гарпуна: {Math.Max(0,game.Rules.Living.Value.harpoonProgress-npc.Delivered)}" : _latest));
            if (GUI.Button(new Rect(24,h-47,158,26),"Другой житель  ›")) _selected = (_selected + 1) % game.Population;
            GUI.Label(new Rect(194,h-45,390,23),"A / D или стрелки — идти. E — открыть площадку.");
            var status = game.CheckBuild(site);
            string hint = status switch { BuildStatus.Active => "открыт", BuildStatus.InsufficientStock => "мало хлама",
                BuildStatus.OutOfReach => "подойдите ближе", _ => "открыть" };
            bool enabled = GUI.enabled;
            GUI.enabled = !yard.Paused && status == BuildStatus.Available;
            if (GUI.Button(new Rect(w-384,h-101,358,33), $"{Place(site)}   ·   {game.Price(site)} хл.   ·   {hint}")) game.Build(site);
            GUI.enabled = !yard.Paused;
            if (GUI.Button(new Rect(w-384,h-58,358,32),"[2] Приоритет работ: " + Place(game.Priority) + "   ⇄"))
                FlipPriority(game);
            GUI.enabled = enabled;
            GUI.matrix = prior;
        }

        private static void Panel(Rect rect)
        {
            var old = GUI.color;
            GUI.color = new Color(.095f,.088f,.079f,.94f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = new Color(.77f,.56f,.28f);
            GUI.DrawTexture(new Rect(rect.x,rect.y,3,rect.height), Texture2D.whiteTexture);
            GUI.color = old;
        }

        private static void LabelAt(SalvageYard yard, Vector3 at, string text, float scale)
        {
            var point = yard.yardCamera.WorldToScreenPoint(at);
            var rect = new Rect(Mathf.Clamp(point.x / scale - 74, 8, Screen.width / scale - 156),
                (Screen.height - point.y) / scale - 12, 148, 24);
            Panel(rect);
            GUI.Label(rect, text, GUI.skin.box);
        }
    }
}
