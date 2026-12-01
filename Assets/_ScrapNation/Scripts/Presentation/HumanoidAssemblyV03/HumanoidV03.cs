using System;
using UnityEngine;

namespace ScrapNation.Presentation
{
    [Flags]
    public enum Outfit { Jacket = 1, Boots = 2, Hair = 4, Goggles = 8, Scarf = 16, Tool = 32, Portrait = 64 }

    [Serializable]
    public sealed class DrawingSlot
    {
        public string name;
        public SpriteRenderer view;
        public Sprite basic, alternate, boot, bootLift;
        public bool allowPlantedFallback;
        [NonSerialized] public Sprite pending;
        [NonSerialized] public bool visible;
    }

    [RequireComponent(typeof(Animator))]
    public sealed class HumanoidV03 : MonoBehaviour
    {
        public const Outfit Mechanic = Outfit.Jacket | Outfit.Boots | Outfit.Hair | Outfit.Goggles | Outfit.Scarf | Outfit.Tool;
        public const Outfit Yard = Outfit.Hair;
        [SerializeField] private Outfit _outfit = Mechanic;
        [SerializeField] private DrawingSlot[] _slots = Array.Empty<DrawingSlot>();
        [Flags] private enum Pose { Rest=0, Blink=1, LiftNear=2, LiftFar=4, Work=8, Brace=16, Cargo=32, Holding=64 }
        private static readonly int Idle = Animator.StringToHash("Base Layer.Idle");
        private static readonly int Walk = Animator.StringToHash("Base Layer.Walk");
        private static readonly int Work = Animator.StringToHash("Base Layer.Work");
        private static readonly int PickUp = Animator.StringToHash("Base Layer.PickUp");
        private static readonly int Carry = Animator.StringToHash("Base Layer.Carry");
        public const float GraspPhase = .44f;
        public const float CarryStridePx = 228;
        public const float CarrySeconds = 1.25f;
        public const float PoseCut01 = .5f;
        private const int ScarfAtNeck = 32;
        private const int ScarfBehindReachingArm = 22;
        private Animator _animator;
        private Pose _pose;
        private int _blendState;
        private float _blendPhase;
        private bool _resumeBlend;
        private string _missing;
        public bool Valid => _missing == null;
        private bool _hideLantern;
        public void SetLanternHidden(bool hidden)
        {
            if (_hideLantern == hidden) return;
            _hideLantern = hidden;
            ApplyDrawings();
        }
        public bool Working => (_pose & Pose.Work) != 0;
        public Outfit Appearance => _outfit;
        public void Configure(DrawingSlot[] slots) { _slots = slots; ApplyDrawings(); }
        public void Dress(Outfit outfit) { _outfit = outfit; ApplyDrawings(); }

        public void SamplePose(int stateHash, float normalizedTime)
        {
            float phase = Mathf.Repeat(normalizedTime, 1);
            Pose pose = Pose.Rest;
            if (stateHash == Idle && phase >= .68f && phase < .75f) pose = Pose.Blink;
            if (stateHash == Walk)
            {
                if (phase >= .55f && phase < .94f) pose = Pose.LiftNear;
                if (phase >= .05f && phase < .44f) pose = Pose.LiftFar;
            }
            if (stateHash == Work)
                pose = Pose.Work | (phase >= .29f && phase < .71f ? Pose.Brace : Pose.Rest);
            if (stateHash == PickUp)
                pose = Pose.Cargo | (normalizedTime >= GraspPhase ? Pose.Holding : Pose.Rest);
            if (stateHash == Carry)
            {
                pose = Pose.Cargo | Pose.Holding;
                if (phase >= .05f && phase < .44f) pose |= Pose.LiftNear;
                if (phase >= .55f && phase < .94f) pose |= Pose.LiftFar;
            }
            if (_pose == pose) return;
            _pose = pose;
            ApplyDrawings();
        }

        public void SyncPose()
        {
            if (!_animator || !_animator.isInitialized) return;
            if (_resumeBlend)
            {
                _resumeBlend = false;
                _animator.Play(_blendState, 0, _blendPhase);
                _animator.Update(0);
            }
            var state = SelectedState();
            _blendState = _animator.IsInTransition(0) ? state.fullPathHash : 0;
            _blendPhase = state.normalizedTime;
            SamplePose(state.fullPathHash,state.normalizedTime);
        }
        private AnimatorStateInfo SelectedState()
        {
            bool target = _animator.IsInTransition(0) &&
                          _animator.GetAnimatorTransitionInfo(0).normalizedTime >= PoseCut01;
            return target ? _animator.GetNextAnimatorStateInfo(0) : _animator.GetCurrentAnimatorStateInfo(0);
        }
        private void LateUpdate() => SyncPose();
        private void OnDisable() => _resumeBlend = _blendState != 0;
        private void OnEnable()
        {
            _animator = GetComponent<Animator>();
            SyncPose();
            ApplyDrawings();
        }
        public void FaceLeft(bool left)
        {
            var scale = transform.localScale;
            scale.x = (left ? -1 : 1) * Mathf.Abs(scale.x);
            transform.localScale = scale;
        }

        private bool Has(Outfit item) => (_outfit & item) != 0;

        public void ApplyDrawings()
        {
            string missing = null;
            foreach (var slot in _slots)
            {
                if (slot == null || !slot.view) { missing = slot?.name ?? "binding"; break; }
                bool visible = true;
                Sprite selected = slot.basic;
                bool portrait = Has(Outfit.Portrait);
                // The combined comparison portrait includes goggles and hair.
                // Individual toggles always win, including in comparison mode.
                portrait &= Has(Outfit.Hair) && Has(Outfit.Goggles);
                switch (slot.name)
                {
                    case "Face": visible = !portrait; selected = (_pose & Pose.Blink) != 0 ? slot.alternate : slot.basic; break;
                    case "Portrait": visible = portrait; break;
                    case "Hair": case "HairBack": visible = Has(Outfit.Hair) && !portrait; break;
                    case "UpperArmNear": case "UpperArmFar": visible = !Has(Outfit.Jacket); break;
                    case "Goggles": visible = Has(Outfit.Goggles) && !portrait;
                        selected=Has(Outfit.Hair)?slot.basic:slot.alternate; break;
                    case "Jacket": case "SleeveNear": case "SleeveFar": visible = Has(Outfit.Jacket); break;
                    case "Scarf": visible = Has(Outfit.Scarf); break;
                    case "Spanner": visible = Has(Outfit.Tool) && (_pose & Pose.Work) != 0; break;
                    case "Cargo": visible = !_hideLantern && (_pose & Pose.Cargo) != 0; break;
                    case "HandNear":
                        bool grip = (_pose & Pose.Holding) != 0 || (Working && Has(Outfit.Tool));
                        selected = grip ? slot.alternate : slot.basic;
                        break;
                    case "HandFar": selected = (_pose & Pose.Brace) != 0 ? slot.alternate : slot.basic; break;
                    case "AnkleNear": case "AnkleFar": visible = !Has(Outfit.Boots); break;
                    case "BootShaftNear": case "BootShaftFar": visible = Has(Outfit.Boots); break;
                    case "FootNear": case "FootFar":
                        bool lift = (_pose & (slot.name == "FootNear" ? Pose.LiftNear : Pose.LiftFar)) != 0;
                        selected = Has(Outfit.Boots) ? (lift ? slot.bootLift : slot.boot) : (lift ? slot.alternate : slot.basic);
                        if (!selected && lift && slot.allowPlantedFallback) selected = Has(Outfit.Boots) ? slot.boot : slot.basic;
                        break;
                }
                if (visible && !selected)
                {
                    missing = $"{slot.name} / {_outfit} / {_pose}";
                    break;
                }
                slot.pending = selected;
                slot.visible = visible;
            }
            if (missing != null && missing != _missing)
                Debug.LogError("V03 incomplete appearance: " + missing, this);
            _missing = missing;
            foreach (var slot in _slots)
            {
                if (slot == null || !slot.view) continue;
                bool enabled = Valid && slot.visible;
                if (Valid && slot.view.sprite != slot.pending) slot.view.sprite = slot.pending;
                if (Valid && slot.name == "Scarf")
                {
                    int order = (_pose & Pose.Cargo) != 0 ? ScarfBehindReachingArm : ScarfAtNeck;
                    if (slot.view.sortingOrder != order) slot.view.sortingOrder = order;
                }
                if (slot.view.enabled != enabled) slot.view.enabled = enabled;
            }
        }
    }
}
