using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ScrapNation.EditorArt
{
    internal static class V03Motion
    {
        internal static readonly Vector2 WorkTarget=new Vector2(390,-200);
        private static float Heading(Vector2 v) => Mathf.Atan2(v.y,v.x)*Mathf.Rad2Deg;
        // Solve in rest-canvas coordinates (y up), then store only local Transform keys.
        private static void Chain(Dictionary<string,Vector2> p, Dictionary<string,float> angles,
            string upper,string lower,string end,Vector2 target,float bendSign,float parentAngle,float endAngle)
        {
            Vector2 a=p[lower]-p[upper], b=p[end]-p[lower], reach=target-p[upper];
            float d=Mathf.Clamp(reach.magnitude,Mathf.Abs(a.magnitude-b.magnitude)+.01f,a.magnitude+b.magnitude-.01f);
            float cos=(a.sqrMagnitude+d*d-b.sqrMagnitude)/(2*a.magnitude*d);
            float heading=Heading(reach)+bendSign*Mathf.Acos(Mathf.Clamp(cos,-1,1))*Mathf.Rad2Deg;
            var knee=(Vector2)(Quaternion.Euler(0,0,heading)*Vector2.right)*a.magnitude;
            float upperAngle=Mathf.DeltaAngle(Heading(a),heading);
            float lowerAngle=Mathf.DeltaAngle(Heading(b),Heading(reach.normalized*d-knee));
            angles[upper]=upperAngle-parentAngle;
            angles[lower]=Mathf.DeltaAngle(upperAngle,lowerAngle);
            angles[end]=Mathf.DeltaAngle(lowerAngle,endAngle);
        }
        public static void Author(AnimationClip clip,string action,Dictionary<string,Vector2> points,
            Dictionary<string,string> paths,float pelvisRestY)
        {
            float length=action=="Walk"?1:action=="Idle"?2:1.5f;
            var curves=new Dictionary<string,AnimationCurve>();
            foreach(var key in points.Keys) curves[key]=new AnimationCurve();
            var pelvisY=new AnimationCurve();
            const int samples=96;
            for(int i=0;i<=samples;i++)
            {
                float t=(float)i/samples, wave=Mathf.Sin(2*Mathf.PI*t);
                var angles=new Dictionary<string,float>();
                float rise=0;
                if(action=="Walk")
                {
                    rise=-16-4*Mathf.Cos(4*Mathf.PI*t);
                    angles["Spine"]=-2-wave; angles["Head"]=1+wave;
                    foreach(bool near in new[]{true,false})
                    {
                        string s=near?"_Near":"_Far";
                        float u=Mathf.Repeat(t+(near?0:.5f),1);
                        bool planted=u<.5f;
                        float step=planted?44-176*u:-44*Mathf.Cos(Mathf.PI*(u-.5f)*2);
                        float lift=planted?0:29*Mathf.Sin(Mathf.PI*(u-.5f)*2);
                        Vector2 ankle=points["Foot"+s]+new Vector2(step,lift-rise);
                        Chain(points,angles,"Thigh"+s,"Shin"+s,"Foot"+s,ankle,1,0,planted?0:8*Mathf.Sin(4*Mathf.PI*u));
                        angles["UpperArm"+s]=(near?-1:1)*19*Mathf.Cos(2*Mathf.PI*t);
                        angles["Forearm"+s]=6+(near?1:-1)*5*wave;
                    }
                }
                else if(action=="Work")
                {
                    // Approach, seat jaw, turn, release and recover. During the turn the jaw
                    // centre stays on the fixed review nut; a single hand owns the spanner.
                    float approach=Mathf.SmoothStep(0,1,Mathf.Clamp01(t/.26f))*
                        (1-Mathf.SmoothStep(0,1,Mathf.Clamp01((t-.73f)/.27f)));
                    float turn=Mathf.SmoothStep(0,1,Mathf.Clamp01((t-.30f)/.33f));
                    float tilt=Mathf.Lerp(-32,26,turn)*approach;
                    float lean=-24*approach;
                    angles["Spine"]=lean;
                    Vector2 shoulder=points["UpperArm_Near"];
                    Vector2 shoulderDelta=points["Spine"]+(Vector2)(Quaternion.Euler(0,0,lean)*(shoulder-points["Spine"]))-shoulder;
                    Vector2 jawOffset=new Vector2(5,63);
                    var jaw=WorkTarget;
                    Vector2 wrist=Vector2.Lerp(points["Hand_Near"],jaw-(Vector2)(Quaternion.Euler(0,0,tilt)*jawOffset),approach);
                    Chain(points,angles,"UpperArm_Near","Forearm_Near","Hand_Near",wrist-shoulderDelta,-1,lean,tilt);
                    angles["Head"]=-5*approach; angles["UpperArm_Far"]=-9*approach; angles["Forearm_Far"]=20*approach;
                }
                else
                {
                    angles["Spine"]=1.1f*wave; angles["Head"]=-1.8f*wave;
                    angles["UpperArm_Near"]=1.7f*wave; angles["UpperArm_Far"]=-wave;
                }
                foreach(var pair in curves) pair.Value.AddKey(t*length,angles.TryGetValue(pair.Key,out float value)?value:0);
                pelvisY.AddKey(t*length,pelvisRestY+rise/360);
            }
            foreach(var kv in curves)
                AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve(paths[kv.Key],typeof(Transform),"localEulerAnglesRaw.z"),kv.Value);
            AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve(paths["Pelvis"],typeof(Transform),"m_LocalPosition.y"),pelvisY);
            var settings=AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime=true; AnimationUtility.SetAnimationClipSettings(clip,settings);
            clip.frameRate=48;
        }
    }
}
