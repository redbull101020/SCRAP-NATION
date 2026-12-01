using UnityEngine;
using UnityEngine.InputSystem;

namespace ScrapNation.Presentation
{
    public sealed class AssemblyComparisonV03 : MonoBehaviour
    {
        public Animator baseline;
        public HumanoidPreviewV03 first, second;
        public bool automatic = true, paused, left, independentSecond;
        public int action, selected;
        public float seconds;
        private float _travel;
        private Vector3[] _origins;
        private Animator[] _animators;
        private int _loops;
        private HumanoidPreviewV02 _old;
        private HumanoidWear? _oldWear;
        public static readonly string[] Names = {"Idle","Walk","Work"};
        public static float Length(int index) => index == 0 ? 2 : index == 1 ? 1 : 1.5f;
        private HumanoidPreviewV03 Selected => selected == 0 ? first : second;
        private void Start()
        {
            _old=baseline.GetComponent<HumanoidPreviewV02>();
            _animators = new[]{baseline,first.GetComponent<Animator>(),second.GetComponent<Animator>()};
            _origins = new Vector3[_animators.Length];
            for (int i=0; i<_animators.Length; ++i)
            {
                _origins[i]=_animators[i].transform.position;
                _animators[i].speed=0;
            }
            Apply();
        }
        public void Play(int index) { action=index; seconds=0; _loops=0; }
        private void Update()
        {
            var k=Keyboard.current;
            if (k!=null)
            {
                if (k.digit1Key.wasPressedThisFrame || k.digit2Key.wasPressedThisFrame || k.digit3Key.wasPressedThisFrame)
                { automatic=false; Play(k.digit1Key.wasPressedThisFrame?0:k.digit2Key.wasPressedThisFrame?1:2); }
                if (k.pKey.wasPressedThisFrame) independentSecond=!independentSecond;
                if (k.tabKey.wasPressedThisFrame) selected=1-selected;
                if (k.spaceKey.wasPressedThisFrame) paused=!paused;
                if (k.rightArrowKey.wasPressedThisFrame) {paused=true;seconds+=Length(action)/48;}
                if (k.leftArrowKey.wasPressedThisFrame) {paused=true;seconds=Mathf.Repeat(seconds-Length(action)/48,Length(action));}
                if (k.fKey.wasPressedThisFrame) left=!left;
                if (k.aKey.wasPressedThisFrame) automatic=!automatic;
                void Toggle(HumanoidWear flag) => Selected.Dress(Selected.wear ^ flag);
                if (k.cKey.wasPressedThisFrame) Toggle(HumanoidWear.Jacket);
                if (k.bKey.wasPressedThisFrame) Toggle(HumanoidWear.Boots);
                if (k.sKey.wasPressedThisFrame) Toggle(HumanoidWear.Scarf);
                if (k.hKey.wasPressedThisFrame) Toggle(HumanoidWear.Hair);
                if (k.gKey.wasPressedThisFrame) Toggle(HumanoidWear.Goggles);
                if (k.tKey.wasPressedThisFrame) Toggle(HumanoidWear.Tool);
                if (k.vKey.wasPressedThisFrame) Toggle(HumanoidWear.CombinedHead);
            }
            if (!paused) seconds+=Time.deltaTime;
            if (action==1 && !paused) _travel+=(left?-1:1)*80f/360*Time.deltaTime;
            if (seconds>=Length(action))
            {
                seconds%=Length(action);
                if (automatic && ++_loops >= (action==1?2:1))
                {
                    Play((action+1)%3);
                    if (action==0)
                    {
                        left=!left;
                        var outfit=first.wear;first.Dress(second.wear);second.Dress(outfit);
                    }
                }
            }
            Apply();
        }
        private void Apply()
        {
            if (_oldWear != first.wear)
            {
                _old.SetClothing(first.Has(HumanoidWear.Jacket));
                _old.SetBoots(first.Has(HumanoidWear.Boots));
                _old.SetScarf(first.Has(HumanoidWear.Scarf));
                _oldWear=first.wear;
            }
            float phase=seconds/Length(action);
            for(int i=0;i<_animators.Length;i++)
            {
                var a=_animators[i];
                a.transform.position=_origins[i]+Vector3.right*_travel;
                a.transform.localScale=new Vector3(left?-1:1,1,1);
                bool independent=i==2 && independentSecond;
                int motion=independent?(action+1)%3:action;
                a.Play(Names[motion],0,independent?Mathf.Repeat(phase+.25f,1):phase);a.Update(0);
            }
            // The comparison camera tracks the translating roots; fixed ground ticks reveal travel.
            transform.position=new Vector3(_travel,transform.position.y,transform.position.z);
            first.Resolve();second.Resolve();
        }
        private void OnGUI()
        {
            GUI.Box(new Rect(5,5,Screen.width-10,25),"V02                         V03 A                         V03 B       |       "+Names[action]+"   "+(selected==0?"A":"B"));
            GUI.Box(new Rect(5,Screen.height-29,Screen.width-10,24),"1/2/3 motion   |   Space / arrows pause & step   |   Tab actor   |   F mirror   |   C B S H G T equipment   |   V fallback   |   P independent B   |   A auto");
        }
    }
}