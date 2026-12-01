using System;
using UnityEngine;

namespace ScrapNation.Presentation
{
    [Flags]
    public enum HumanoidWear { Jacket=1, Boots=2, Scarf=4, Hair=8, Goggles=16, Tool=32, CombinedHead=64 }

    [Serializable]
    public sealed class DrawingSlot
    {
        public string name;
        public SpriteRenderer renderer;
        public Sprite[] drawings;
        [NonSerialized] private bool _warned;

        public void Set(int index, bool visible, UnityEngine.Object owner)
        {
            Sprite sprite = index >= 0 && index < drawings.Length ? drawings[index] : null;
            if (!sprite)
            {
                if (!_warned)
                {
                    Debug.LogWarning($"Missing drawing {name}[{index}]. Using the registered default.", owner);
                    _warned = true;
                }
                sprite = drawings.Length > 0 ? drawings[0] : null;
            }
            renderer.sprite = sprite;
            renderer.enabled = visible && sprite;
        }
    }

    public sealed class HumanoidPreviewV03 : MonoBehaviour
    {
        public DrawingSlot[] slots = Array.Empty<DrawingSlot>();
        public HumanoidWear wear = HumanoidWear.Boots | HumanoidWear.Hair | HumanoidWear.Goggles | HumanoidWear.Tool;
        // Only these discrete pose channels are animated. Re-evaluation also works when clips are scrubbed.
        public float facePose, nearSwing, farSwing, work, farGrip;
        public void Dress(HumanoidWear value) { wear = value; Resolve(); }
        public void FaceLeft(bool left) => transform.localScale = new Vector3(left ? -1 : 1, 1, 1);
        public bool Has(HumanoidWear flag) => (wear & flag) != 0;
        private void OnEnable() => Resolve();
        private (HumanoidWear,float,float,float,float,float) _applied;
        private (HumanoidWear,float,float,float,float,float) Current => (wear,facePose,nearSwing,farSwing,work,farGrip);
        private void LateUpdate() { if (_applied != Current) Resolve(); }
        private void OnDidApplyAnimationProperties() { if (_applied != Current) Resolve(); }

        public void SampleForReview(AnimationClip clip,float seconds)
        {
            // SampleAnimation writes serialized channels synchronously, including outside Play Mode.
            clip.SampleAnimation(gameObject,seconds);
            Resolve();
        }

        public void Resolve()
        {
            _applied = Current;
            bool combined = Has(HumanoidWear.CombinedHead);
            bool tool = Has(HumanoidWear.Tool) && work > .5f;
            foreach (var slot in slots)
            {
                int pose = 0;
                bool visible = true;
                switch (slot.name)
                {
                    case "Jacket_Torso": case "Jacket_Sleeve_Near": case "Jacket_Sleeve_Far":
                        visible = Has(HumanoidWear.Jacket); break;
                    case "UpperArm_Near": case "UpperArm_Far": pose = Has(HumanoidWear.Jacket) ? 1 : 0; break;
                    case "Torso": visible = !Has(HumanoidWear.Jacket); break;
                    case "Scarf": visible = Has(HumanoidWear.Scarf); break;
                    case "Face": visible = !combined; pose = Mathf.RoundToInt(facePose); break;
                    case "Head": visible = combined; break;
                    case "Hair": visible = !combined && Has(HumanoidWear.Hair); break;
                    case "Goggles": visible = !combined && Has(HumanoidWear.Goggles); break;
                    case "Hand_Near": pose = tool ? 1 : 0; break;
                    case "Hand_Far": pose = farGrip > .5f ? 1 : 0; break;
                    case "Wrench": visible = tool; break;
                    case "Boot_Near": case "Boot_Far": case "Foot_Near": case "Foot_Far":
                        bool near = slot.name == "Boot_Near" || slot.name == "Foot_Near";
                        visible = (slot.name == "Boot_Near" || slot.name == "Boot_Far") == Has(HumanoidWear.Boots);
                        pose = (near ? nearSwing : farSwing) > .5f ? 1 : 0; break;
                }
                slot.Set(pose, visible, this);
            }
        }
    }
}