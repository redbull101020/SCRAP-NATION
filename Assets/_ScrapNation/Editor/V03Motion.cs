using System.Collections.Generic;
using UnityEditor;
using ScrapNation.Presentation;
using UnityEngine;

namespace ScrapNation.EditorArt
{
    internal static class V03Motion
    {
        internal static readonly Vector2 WorkTarget=new Vector2(390,-200);
        private static float Heading(Vector2 v) => Mathf.Atan2(v.y,v.x)*Mathf.Rad2Deg;
        // Solve in rest-canvas coordinates (y up), then store only local Transform keys.
        private static void Chain(Dictionary<string,Vector2> p, Dictionary<string,float> angles,
            string upper,string lower,string end,Vector2 target,float bendSign,float parentAngle,float? endAngle)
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
            // Unconstrained free hands keep the natural wrist angle relative to the forearm.
            angles[end]=endAngle.HasValue ? Mathf.DeltaAngle(lowerAngle,endAngle.Value) : 0;
        }
        // Targets use the same authoring canvas as the rig, with positive Y pointing up.
        private static float CargoPose(bool walking, float t, Dictionary<string,Vector2> points,
            Dictionary<string,float> angles, Vector2 floorGrip, out Vector2 grip, out float tilt, out float hipX)
        {
            float reach = walking ? 1 : Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / .42f));
            float lift = walking ? 1 : Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - .53f) / .43f));
            float wave = walking ? Mathf.Sin(2 * Mathf.PI * t) : 0;
            float crouch = reach * (1 - lift);
            // Hinge at the hip over planted ankles. Sliding the pelvis back lets
            // the wrist reach the bail without folding the shin across the boot.
            hipX = -72 * crouch + 12 * lift + 5 * wave;
            float rise = -150 * crouch - 26 * lift + 15 * wave * wave;
            Vector2 hipShift = new Vector2(hipX, rise);
            float lean = -83 * crouch - 22 * lift + 4 * wave;
            angles["Spine"] = lean;
            float lookDown = walking ? 0 : Mathf.Sin(Mathf.PI * reach);
            angles["Head"] = 43 * crouch + 9 * lift - 2 * wave - 7 * lookDown;
            // Fold the free arm toward the far thigh as the working hand reaches the bail.
            var freeShoulder = points["UpperArm_Far"];
            var rotation = Quaternion.Euler(0,0,lean);
            Vector2 freeShift = points["Spine"] + hipShift +
                (Vector2)(rotation*(freeShoulder-points["Spine"])) - freeShoulder;
            float armSwing = walking ? 1 - Mathf.Cos(2 * Mathf.PI * t) : 0;
            var counterweight = Vector2.Lerp(new Vector2(328,-523),new Vector2(196+58*armSwing,-360+9*wave),lift);
            var freeWrist = Vector2.Lerp(points["Hand_Far"],counterweight,reach);
            Chain(points,angles,"UpperArm_Far","Forearm_Far","Hand_Far",freeWrist-freeShift,-1,lean,null);


            foreach (bool near in new[] {true, false})
            {
                string side = near ? "_Near" : "_Far";
                float u = walking ? Mathf.Repeat(t + (near ? 0 : .5f), 1) : 0;
                float step = 0, height = 0, pitch = 0;
                if (walking)
                {
                    // Start in the exact stance at the end of the lift. During contact,
                    // backward ankle speed cancels forward root travel.
                    step = HumanoidV03.CarryStridePx * (Mathf.SmoothStep(0, 1, Mathf.Clamp01(2*u)) - u);
                    if (!near) step -= HumanoidV03.CarryStridePx * .5f;
                    if (u < .5f)
                    {
                        float swing = Mathf.Sin(2*Mathf.PI*u);
                        // Bring the swing foot past the standing leg before its heel drops.
                        step += .20f * HumanoidV03.CarryStridePx * swing * swing;
                        height = 72 * swing * swing;
                        pitch = -14 * Mathf.Sin(4*Mathf.PI*u);
                    }
                }
                Vector2 foot = points["Foot"+side] + new Vector2(step, height) - hipShift;
                Chain(points,angles,"Thigh"+side,"Shin"+side,"Foot"+side,foot,1,0,pitch);
            }
            var carryGrip = new Vector2(398 + 6*wave, -318 + 10*wave*wave);
            grip = Vector2.Lerp(floorGrip, carryGrip, lift);
            tilt = 8 * wave + 6 * Mathf.Sin(Mathf.PI*lift);
            var shoulder = points["UpperArm_Near"];
            Vector2 shoulderShift = points["Spine"] + hipShift +
                (Vector2)(Quaternion.Euler(0,0,lean)*(shoulder-points["Spine"])) - shoulder;
            Vector2 wrist = Vector2.Lerp(points["Hand_Near"], grip + Vector2.up*12, reach);
            Chain(points,angles,"UpperArm_Near","Forearm_Near","Hand_Near",wrist-shoulderShift,-1,lean,0);
            return rise;
        }

        public static void Author(AnimationClip clip,string action,Dictionary<string,Vector2> points,
            Dictionary<string,string> paths,float pelvisRestY,Vector2 origin,Vector2 floorGrip)
        {
            bool cargo = action=="PickUp" || action=="Carry";
            float length = action=="PickUp" ? 2.5f : action=="Carry" ? HumanoidV03.CarrySeconds :
                action=="Walk" ? 1 : action=="Idle" ? 2 : 1.5f;
            var cargoX=new AnimationCurve();
            var cargoY=new AnimationCurve();
            var cargoAngle=new AnimationCurve();
            var curves=new Dictionary<string,AnimationCurve>();
            foreach(var key in points.Keys) curves[key]=new AnimationCurve();
            var pelvisY=new AnimationCurve();
            var pelvisX=new AnimationCurve();
            const int samples=96;
            for(int i=0;i<=samples;i++)
            {
                float t=(float)i/samples, wave=Mathf.Sin(2*Mathf.PI*t);
                var angles=new Dictionary<string,float>();
                float rise=0;
                if (cargo)
                {
                    rise = CargoPose(action=="Carry",t,points,angles,floorGrip,out var grip,out float tilt,out float hipX);
                    pelvisX.AddKey(t*length,(points["Pelvis"].x-origin.x+hipX)/360);
                    cargoX.AddKey(t*length,(grip.x-origin.x)/360);
                    cargoY.AddKey(t*length,(grip.y-origin.y)/360);
                    cargoAngle.AddKey(t*length,tilt);
                }
                else if(action=="Walk")
                {
                    float half = Mathf.Repeat(t,.5f);
                    // Heel contact, weight acceptance, passing and push-off.
                    rise = half < .12f ? Mathf.SmoothStep(-23,-38,half/.12f) :
                           half < .27f ? Mathf.SmoothStep(-38,-21,(half-.12f)/.15f) :
                           half < .39f ? Mathf.SmoothStep(-21,-16,(half-.27f)/.12f) :
                                        Mathf.SmoothStep(-16,-23,(half-.39f)/.11f);
                    float load = Mathf.Clamp01((-23-rise)/15);
                    angles["Spine"]=-5-4*load+2*wave;
                    angles["Head"]=3+2*load-wave;
                    foreach(bool near in new[]{true,false})
                    {
                        string s=near?"_Near":"_Far";
                        float u=Mathf.Repeat(t+(near?0:.5f),1);
                        bool planted=u<.5f;
                        float swing=Mathf.Clamp01(2*u-1);
                        float arc=Mathf.Pow(Mathf.Sin(Mathf.PI*swing),2);
                        float step=(near?49:-49)+44-176*u+176*(Mathf.SmoothStep(0,1,swing)+.13f*arc);
                        float lift=51*arc;
                        Vector2 ankle=points["Foot"+s]+new Vector2(step,lift-rise);
                        Chain(points,angles,"Thigh"+s,"Shin"+s,"Foot"+s,ankle,1,0,planted?0:-12*Mathf.Sin(2*Mathf.PI*swing));
                        float arm = -Mathf.Cos(2*Mathf.PI*(u-.025f));
                        angles["UpperArm"+s]=(near ? 7 : -9)+16*arm-angles["Spine"];
                        angles["Forearm"+s]=9+8*arm;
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
            if (cargo)
            {
                AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve(paths["Pelvis"],typeof(Transform),"m_LocalPosition.x"),pelvisX);
                AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve("CargoAnchor",typeof(Transform),"m_LocalPosition.x"),cargoX);
                AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve("CargoAnchor",typeof(Transform),"m_LocalPosition.y"),cargoY);
                AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve("CargoAnchor",typeof(Transform),"localEulerAnglesRaw.z"),cargoAngle);
            }
            var settings=AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime=action!="PickUp"; AnimationUtility.SetAnimationClipSettings(clip,settings);
            clip.frameRate=48;
        }
    }
}
