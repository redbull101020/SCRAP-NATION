using ScrapNation.Core;
using ScrapNation.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ScrapNation.Presentation
{
    public sealed class SalvageYard : MonoBehaviour
    {
        public YardPreset preset;
        public HumanoidV03 hero;
        public HumanoidV03[] collectors;
        public SpriteRenderer[] ground;
        public Material mutedGround;
        public Camera yardCamera;
        public LivingYardView livingView;
        public int SessionNumber { get; private set; }
        public HaulSession Session { get; private set; }
        public bool Paused { get; private set; }
        public float Intensity { get; private set; }
        private double _debt;
        private Animator[] _animators;
        private Animator _heroAnimator;
        private InputAction _move;
        private int _previousHeroX;
        private float _heroPhase;
        private static readonly int Idle = Animator.StringToHash("Base Layer.Idle");
        private static readonly int Walk = Animator.StringToHash("Base Layer.Walk");
        private static readonly int PickUp = Animator.StringToHash("Base Layer.PickUp");
        private static readonly int Carry = Animator.StringToHash("Base Layer.Carry");

        private void Awake()
        {
            _move = InputSystem.actions.FindAction("Player/Move", true);
            CacheAnimators();
            _heroAnimator = hero.GetComponent<Animator>();
            Restart();
        }

        private void CacheAnimators()
        {
            _animators = new Animator[collectors.Length];
            for (int i = 0; i < collectors.Length; i++)
                _animators[i] = collectors[i].GetComponent<Animator>();
        }

        public void Restart()
        {
            Session = new HaulSession(preset.Copy());
            SessionNumber++;
            if (livingView) livingView.ResetSession(this);
            _debt = 0;
            _previousHeroX = 0;
            _heroPhase = 0;
            _lastHeroTick = -1;
            _heroMoving = false;
            Paused = false;
            hero.FaceLeft(false);
            hero.Dress(HumanoidV03.Mechanic & ~Outfit.Tool);
            for (int i = 0; i < collectors.Length; i++)
                collectors[i].Dress(i == 0 ? HumanoidV03.Yard : HumanoidV03.Mechanic);
            SetIntensity(.5f);
            Show(0);
        }

        public void SetIntensity(float value)
        {
            Intensity = Mathf.Clamp01(value);
            GroundIntensity.Apply(Intensity, mutedGround, ground);
        }

        public void Pause(bool value) => Paused = value;

        private void Update()
        {
            if (livingView) livingView.ReadCommands(this);
            if (!Paused) AdvanceSimulation();
            // The retained fraction keeps the displayed pose stable while a view rebinds on pause.
            Show((float)System.Math.Min(1, _debt * HaulRules.Hz));
        }

        private void AdvanceSimulation()
        {
            float input = _move.ReadValue<Vector2>().x;
            int axis = Mathf.Abs(input) > .15f ? System.Math.Sign(input) : 0;
            // Capture mode supplies a fixed duration per actual PlayerLoop frame.
            _debt += Time.captureDeltaTime > 0 ? Time.captureDeltaTime : Time.unscaledDeltaTime;
            int steps = 0;
            while (_debt >= 1.0 / HaulRules.Hz && steps < 8)
            {
                Session.Step(axis);
                _debt -= 1.0 / HaulRules.Hz;
                steps++;
            }
        }

        private static void Pose(HumanoidV03 view, Animator animator, int clip, float phase)
        {
            if (!view.isActiveAndEnabled) return;
            animator.speed = 0;
            animator.Play(clip, 0, phase);
            animator.Update(0);
            view.SamplePose(clip, phase);
        }

        private void Show(float fraction)
        {
            if (livingView && livingView.BindResidents(this)) CacheAnimators();
            if (_lastHeroTick != Session.Tick)
            {
                int dx = Session.HeroX - _previousHeroX;
                _heroMoving = dx != 0;
                if (_heroMoving)
                {
                    hero.FaceLeft(dx < 0);
                    _heroPhase += Mathf.Abs(dx) / 176f;
                }
                _lastHeroTick = Session.Tick;
                _previousHeroX = Session.HeroX;
            }
            var hp = hero.transform.position;
            hp.x = Session.HeroX / 360f;
            hero.transform.position = hp;
            Pose(hero, _heroAnimator, _heroMoving ? Walk : Idle,
                _heroMoving ? _heroPhase : (Session.Tick + fraction) / 40f);
            for (int i = 0; i < collectors.Length; i++)
            {
                var view = collectors[i];
                if (!view.isActiveAndEnabled) continue;
                var npc = Session.Read(i);
                if (livingView) livingView.ShowResident(view, npc);
                var pos = view.transform.position;
                pos.x = npc.X / 360f;
                view.transform.position = pos;
                view.FaceLeft(npc.Left);
                int clip = Idle;
                float phase = (Session.Tick + fraction) / 40f;
                switch (npc.Task)
                {
                    case HaulTask.Search:
                        clip = Animator.StringToHash("Base Layer.Work");
                        phase = (npc.Age + fraction) / 30f;
                        break;
                    case HaulTask.Approach:
                        clip = Walk;
                        phase = npc.Travel / 176f;
                        break;
                    case HaulTask.PickUp:
                        if (FindVisible(i))
                        {
                            clip = PickUp;
                            phase = Mathf.Min(HumanoidV03.GraspPhase - .0001f, (npc.Age + fraction) / HaulRules.PickupTicks);
                        }
                        break;
                    case HaulTask.Lift:
                        clip = PickUp;
                        phase = Mathf.Min(.9999f, (HaulRules.GraspTick + npc.Age + fraction) / HaulRules.PickupTicks);
                        break;
                    case HaulTask.Carry:
                    case HaulTask.Deposit:
                        clip = Carry;
                        float distance = Mathf.Max(1, Mathf.Abs(Session.Destination(i) - HaulRules.Lane(i) - Session.Rules.PileX));
                        float halfSteps = Mathf.Max(1, Mathf.Round(distance * 2 / HumanoidV03.CarryStridePx));
                        phase = npc.Travel / distance * halfSteps * .5f;
                        break;
                }
                Pose(view, _animators[i], clip, phase);
            }
        }

        private int _lastHeroTick;
        private bool _heroMoving;

        // With two lanes, only the earlier claimant sees the last loose find.
        // The tick still revalidates the pile when ownership actually changes.
        public bool FindVisible(int i)
        {
            if (Session.Pile == 0) return false;
            var npc = Session.Read(i);
            int remaining = Session.Pile;
            for (int j = 0; j < Session.Population; j++)
            {
                if (i == j) continue;
                var other = Session.Read(j);
                if (other.Task == HaulTask.PickUp && (other.Age > npc.Age || other.Age == npc.Age && other.Id < npc.Id))
                    remaining -= other.Trade == Trade.Picker ? 1 : Session.Capacity(j);
            }
            return remaining > 0;

        }

        public string HudLine(int i)
        {
            var n = Session.Read(i);
            string action = n.Task switch
            {
                HaulTask.Approach => "Идёт к куче",
                HaulTask.PickUp => "Подбирает",
                HaulTask.Lift => "Поднимает хлам",
                HaulTask.Carry => "Несёт в ломбард",
                HaulTask.Deposit => "Сдаёт",
                _ => n.Wait == WaitReason.PileEmpty ? "Куча пуста" :
                    n.Wait == WaitReason.SlotBusy ? "Ждёт место" : "Ищет работу"
            };
            return $"#{n.Id}   {action}   |   Груз {n.Cargo}   |   Сдал {n.Delivered}";
        }

        private void OnGUI()
        {
            if (livingView) { livingView.DrawHud(this); return; }
            GUILayout.BeginArea(new Rect(10, 8, 380, 170), GUI.skin.box);
            GUILayout.Label($"Куча {Session.Pile}     Ломбард {Session.Stock}/{Session.Rules.Supply}     " +
                ((Paused ? "Пауза " : "") + (Session.Complete ? "Доставка завершена" : "")));
            for (int i = 0; i < collectors.Length; i++) GUILayout.Label(HudLine(i));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Paused ? "Продолжить" : "Пауза")) Pause(!Paused);
            if (GUILayout.Button("Заново")) Restart();
            if (GUILayout.Button($"Фон {Intensity:0.0}")) SetIntensity(GroundIntensity.Next(Intensity));
            GUILayout.EndHorizontal();
            GUILayout.Label("Движение героя: A / D или стрелки");
            GUILayout.EndArea();
        }
    }
}
