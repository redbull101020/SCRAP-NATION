using UnityEngine;

namespace ScrapNation.Presentation
{
    public sealed class EnsembleReview : MonoBehaviour
    {
        public HumanoidV03 walker, carrier, mechanic;
        public SpriteRenderer plate, bin, pile, intake, nut;
        public Camera reviewCamera;
        [Range(0, 1)] public float intensity = .5f;
        public Material originalGround, mutedGround;
        private readonly HumanoidV03[] _actors = new HumanoidV03[3];
        private readonly Animator[] _animators = new Animator[3];
        private readonly Vector3[] _starts = new Vector3[3];
        private readonly float[] _previous = new float[3];
        private readonly int[] _states = new int[3];
        private bool _worked, _changed;
        private int _selected;
        private float _elapsed;
        private const float WalkStride = 176f / 360f;

        private void Awake()
        {
            _actors[0] = walker;
            _actors[1] = carrier;
            _actors[2] = mechanic;
            for (int i = 0; i < _actors.Length; i++)
            {
                _starts[i] = _actors[i].transform.position;
                _animators[i] = _actors[i].GetComponent<Animator>();
            }
        }

        private void Start() => Replay();

        public void Replay()
        {
            _elapsed = 0;
            _worked = _changed = false;
            _selected = 0;
            for (int i = 0; i < _actors.Length; i++)
            {
                _actors[i].transform.position = _starts[i];
                _actors[i].FaceLeft(i == 0);
                _actors[i].Dress(i == 0 ? HumanoidV03.Yard : HumanoidV03.Mechanic);
                _animators[i].speed = 1;
            }
            SetAction(0, "Walk", .28f);
            SetAction(1, "PickUp");
            SetAction(2, "Idle", .57f);
            nut.enabled = false;
            SetContrast(intensity);
        }

        public void SetAction(int actor, string action, float phase = 0)
        {
            var animator = _animators[actor];
            animator.Play(Animator.StringToHash("Base Layer." + action), 0, phase);
            animator.Update(0);
            var state = animator.GetCurrentAnimatorStateInfo(0);
            _previous[actor] = state.normalizedTime;
            _states[actor] = state.fullPathHash;
            _actors[actor].SyncPose();

        }

        public void SetContrast(float value)
        {
            intensity = Mathf.Clamp01(value);
            GroundIntensity.Apply(intensity, mutedGround, plate, bin, pile, intake);
        }

        private void LateUpdate()
        {
            _elapsed += Time.deltaTime;
            if (!_worked && _elapsed >= 1f)
            {
                SetAction(2, "Work");
                _worked = true;
            }
            if (!_changed && _elapsed >= 3.6f)
            {
                mechanic.Dress(HumanoidV03.Yard | Outfit.Tool);
                _changed = true;
            }
            for (int i = 0; i < _actors.Length; i++)
            {
                var state = _animators[i].GetCurrentAnimatorStateInfo(0);
                float delta = state.normalizedTime - (_states[i] == state.fullPathHash ? _previous[i] : 0);
                _previous[i] = state.normalizedTime;
                _states[i] = state.fullPathHash;
                float stride = state.IsName("Walk") ? WalkStride :
                    state.IsName("Carry") ? HumanoidV03.CarryStridePx / 360f : 0;
                var actor = _actors[i].transform;
                var pos = actor.position;
                pos.x += delta * stride * Mathf.Sign(actor.localScale.x);
                float direction = Mathf.Sign(actor.localScale.x);
                float overshoot = direction * (pos.x - (direction > 0 ? 1.65f : -2.9f));
                if (stride > 0 && delta > 0 && overshoot >= 0)
                {
                    if (state.IsName("Carry"))
                    {
                        float boundaryPhase = state.normalizedTime - overshoot / stride;
                        float contact = Mathf.Ceil(boundaryPhase * 2f - .0001f) * .5f;
                        if (state.normalizedTime >= contact)
                        {
                            pos.x -= direction * stride * (state.normalizedTime - contact);
                            SetAction(i, "Carry", contact);
                            _animators[i].speed = 0;
                        }
                    }
                    else _animators[i].speed = 0;
                }
                actor.position = pos;
            }
            nut.enabled = mechanic.Working && (mechanic.Appearance & Outfit.Tool) != 0;
        }

        private void OnGUI()
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Replay")) Replay();
            if (GUILayout.Button(_actors[_selected].name)) _selected = (_selected + 1) % _actors.Length;
            var actor = _actors[_selected];
            var animator = _animators[_selected];
            if (GUILayout.Button("Pause / resume")) animator.speed = animator.speed == 0 ? 1 : 0;
            if (GUILayout.Button("Mirror")) actor.FaceLeft(actor.transform.localScale.x > 0);
            if (GUILayout.Button("Kit")) actor.Dress(actor.Appearance == HumanoidV03.Mechanic ?
                HumanoidV03.Yard | Outfit.Tool : HumanoidV03.Mechanic);
            if (GUILayout.Button("Walk")) SetAction(_selected, "Walk");
            if (GUILayout.Button($"Ground {intensity:0.0}")) SetContrast(GroundIntensity.Next(intensity));
            GUILayout.EndHorizontal();
        }
    }
}
