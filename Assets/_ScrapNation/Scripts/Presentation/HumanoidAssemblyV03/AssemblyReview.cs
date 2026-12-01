using UnityEngine;

namespace ScrapNation.Presentation
{
    public sealed class AssemblyReview : MonoBehaviour
    {
        public HumanoidV03 first, second;
        public SpriteRenderer firstNut, secondNut;
        private void LateUpdate()
        {
            UpdateTravel();
            first.SyncPose(); second.SyncPose();
            firstNut.enabled = first.Valid && first.Working && (first.Appearance & Outfit.Tool) != 0;
            secondNut.enabled = second.Valid && second.Working && (second.Appearance & Outfit.Tool) != 0;
        }
        private HumanoidV03 _actor;
        private Animator _animator;
        private bool _paused, _travel;
        private float _origin;
        private float _carryPhase;
        private static readonly int Carry = Animator.StringToHash("Base Layer.Carry");
        private const float Stride = 176f / 360f;
        private static readonly string[] Actions = {"Idle","Walk","Work","PickUp","Carry"};
        private static readonly Outfit[] Items = (Outfit[])System.Enum.GetValues(typeof(Outfit));
        private void Start() => Select(first);
        public void Select(HumanoidV03 actor)
        {
            _actor = actor;
            _animator = actor.GetComponent<Animator>();
            _paused = _animator.speed == 0;
            _origin = actor.transform.position.x;
            _travel = false;
            RebaseCarryPhase();
        }
        public void Travel(bool enabled) => _travel = enabled;
        public void Play(string action)
        {
            bool interrupt = _animator.IsInTransition(0);
            foreach (string name in Actions) _animator.ResetTrigger(name);
            int target = Animator.StringToHash("Base Layer."+action);
            if (_paused || interrupt || _animator.GetCurrentAnimatorStateInfo(0).fullPathHash == target)
                _animator.Play(target,0,0);
            else
                _animator.SetTrigger(action);
            _animator.Update(0);
            _actor.SyncPose();
            RebaseCarryPhase();
        }
        public void Seek(int stateHash, float phase)
        {
            foreach (string name in Actions) _animator.ResetTrigger(name);
            _animator.Play(stateHash, 0, phase);
            _animator.Update(0);
            _actor.SyncPose();
            RebaseCarryPhase();
        }
        private void RebaseCarryPhase()
        {
            var state = _animator.GetCurrentAnimatorStateInfo(0);
            _carryPhase = state.fullPathHash == Carry ? state.normalizedTime : 0;
        }
        private void UpdateTravel()
        {
            if (!_actor) return;
            var state = _animator.GetCurrentAnimatorStateInfo(0);
            bool carrying = state.fullPathHash == Carry;
            float phase = carrying ? state.normalizedTime : 0;
            float carryAdvance = phase - _carryPhase;
            _carryPhase = phase;
            if (!_travel || _paused || (!carrying && !state.IsName("Walk"))) return;
            float distance = carrying ? carryAdvance * HumanoidV03.CarryStridePx / 360f :
                Time.deltaTime * _animator.speed * Stride;
            var pos = _actor.transform.position;
            pos.x += distance * Mathf.Sign(_actor.transform.localScale.x);
            if (Mathf.Abs(pos.x - _origin) > .85f) pos.x = _origin;
            _actor.transform.position = pos;
        }
        private void OnGUI()
        {
            if (!_actor) return;
            GUILayout.BeginArea(new Rect(8,8,Screen.width-16,150));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(_actor == first ? "Hero A" : "Hero B")) Select(_actor == first ? second : first);
            foreach (string clip in Actions)
                if (GUILayout.Button(clip)) Play(clip);
            if (GUILayout.Button("Mirror")) _actor.FaceLeft(_actor.transform.localScale.x > 0);
            if (GUILayout.Button(_paused ? "Play" : "Pause")) { _paused = !_paused; _animator.speed = _paused ? 0 : 1; }
            _travel = GUILayout.Toggle(_travel,"Travel");
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Workshop")) _actor.Dress(HumanoidV03.Mechanic);
            if (GUILayout.Button("Yard")) _actor.Dress(HumanoidV03.Yard);
            foreach (Outfit item in Items)
                if (GUILayout.Button(item.ToString())) _actor.Dress(_actor.Appearance ^ item);
            GUILayout.EndHorizontal();
            if (_paused)
            {
                var state = _animator.GetCurrentAnimatorStateInfo(0);
                float phase = Mathf.Repeat(state.normalizedTime,1);
                float next = GUILayout.HorizontalSlider(phase,0,.9999f);
                if (!Mathf.Approximately(next,phase))
                {
                    Seek(state.fullPathHash, next);
                }
            }
            GUILayout.EndArea();
        }
    }
}
