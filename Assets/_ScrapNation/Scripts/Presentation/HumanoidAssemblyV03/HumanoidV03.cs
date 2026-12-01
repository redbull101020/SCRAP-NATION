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
        [NonSerialized] public bool reportedMissing;
    }

    [RequireComponent(typeof(Animator))]
    public sealed class HumanoidV03 : MonoBehaviour
    {
        public const Outfit Mechanic = Outfit.Jacket | Outfit.Boots | Outfit.Hair | Outfit.Goggles | Outfit.Scarf | Outfit.Tool;
        public const Outfit Yard = Outfit.Hair;
        [SerializeField] private Outfit _outfit = Mechanic;
        [SerializeField] private DrawingSlot[] _slots = Array.Empty<DrawingSlot>();
        // Written only by stepped clip curves. Every clip explicitly keys all five.
        [SerializeField] private float _blink, _liftNear, _liftFar, _workGrip, _farGrip;
        public Outfit Appearance => _outfit;
        public void Configure(DrawingSlot[] slots) { _slots = slots; ApplyDrawings(); }
        public void Dress(Outfit outfit) { _outfit = outfit; ApplyDrawings(); }
        public void FaceLeft(bool left)
        {
            var scale = transform.localScale;
            scale.x = (left ? -1 : 1) * Mathf.Abs(scale.x);
            transform.localScale = scale;
        }

        private void OnEnable() => ApplyDrawings();
        private void OnDidApplyAnimationProperties() => ApplyDrawings();
        private bool Has(Outfit item) => (_outfit & item) != 0;

        public void ApplyDrawings()
        {
            foreach (var slot in _slots)
            {
                if (slot.view == null) continue;
                bool visible = true;
                Sprite selected = slot.basic;
                bool portrait = Has(Outfit.Portrait);
                // The combined comparison portrait includes goggles and hair.
                // Individual toggles always win, including in comparison mode.
                portrait &= Has(Outfit.Hair) && Has(Outfit.Goggles);
                switch (slot.name)
                {
                    case "Face": visible = !portrait; selected = _blink > .5f ? slot.alternate : slot.basic; break;
                    case "Portrait": visible = portrait; break;
                    case "Hair": case "HairBack": visible = Has(Outfit.Hair) && !portrait; break;
                    case "UpperArmNear": case "UpperArmFar": visible = !Has(Outfit.Jacket); break;
                    case "Goggles": visible = Has(Outfit.Goggles) && !portrait;
                        selected=Has(Outfit.Hair)?slot.basic:slot.alternate; break;
                    case "Jacket": case "SleeveNear": case "SleeveFar": visible = Has(Outfit.Jacket); break;
                    case "Scarf": visible = Has(Outfit.Scarf); break;
                    case "Spanner": visible = Has(Outfit.Tool) && _workGrip > .5f; break;
                    case "HandNear": selected = _workGrip > .5f && Has(Outfit.Tool) ? slot.alternate : slot.basic; break;
                    case "HandFar": selected = _farGrip > .5f ? slot.alternate : slot.basic; break;
                    case "AnkleNear": case "AnkleFar": visible = !Has(Outfit.Boots); break;
                    case "BootShaftNear": case "BootShaftFar": visible = Has(Outfit.Boots); break;
                    case "FootNear": case "FootFar":
                        bool lift = (slot.name == "FootNear" ? _liftNear : _liftFar) > .5f;
                        selected = Has(Outfit.Boots) ? (lift ? slot.bootLift : slot.boot) : (lift ? slot.alternate : slot.basic);
                        break;
                }
                if (!selected)
                {
                    selected = Has(Outfit.Boots) && slot.boot ? slot.boot : slot.basic;
                    if (!slot.reportedMissing)
                    {
                        Debug.LogWarning("V03 missing pose drawing for " + slot.name + "; using registered rest drawing.", this);
                        slot.reportedMissing = true;
                    }
                }
                slot.view.sprite = selected;
                slot.view.enabled = visible && selected;
            }
        }
    }
}
