using System.Collections;
using System.IO;
using ScrapNation.Presentation;
using UnityEditor;
using UnityEngine;

namespace ScrapNation.EditorTools
{
    public static class HumanoidMovieV03
    {
        [MenuItem("Tools/Scrap Nation/Record V03 comparison in Play Mode")]
        public static void Record()
        {
            if(!Application.isPlaying)throw new System.InvalidOperationException("Enter Play Mode in the V03 comparison scene.");
            var demo=Object.FindAnyObjectByType<AssemblyComparisonV03>();
            if(!demo)throw new System.InvalidOperationException("Open the V03 comparison scene.");
            demo.StartCoroutine(Frames(demo));
        }
        private static IEnumerator Frames(AssemblyComparisonV03 demo)
        {
            const string dir="Library/HumanoidMovieV03";Directory.CreateDirectory(dir);
            var cam=demo.GetComponent<Camera>();
            var a=demo.first.wear;var b=demo.second.wear;
            var rt=RenderTexture.GetTemporary(960,540,24);
            var px=new Texture2D(960,540,TextureFormat.RGB24,false);
            int oldRate=Time.captureFramerate;
            try
            {
                Time.captureFramerate=24;demo.automatic=true;demo.paused=false;demo.left=false;demo.Play(0);
                demo.first.Dress(HumanoidWear.Goggles|HumanoidWear.Hair|HumanoidWear.Boots|HumanoidWear.Tool);
                demo.second.Dress(HumanoidWear.Jacket|HumanoidWear.Scarf|HumanoidWear.Hair|HumanoidWear.Tool);
                var end=new WaitForEndOfFrame();
                using var log=new StreamWriter(dir+"/frames.csv");
                log.WriteLine("frame,action,left,a,b");
                for(int i=0;i<288;i++)
                {
                    yield return end;
                    if(i==115)demo.first.Dress(demo.first.wear ^ HumanoidWear.Goggles ^ HumanoidWear.Scarf);
                    var prev=RenderTexture.active;var target=cam.targetTexture;
                    try
                    {
                        cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
                        px.ReadPixels(new Rect(0,0,960,540),0,0);px.Apply();
                        File.WriteAllBytes(dir+"/"+i.ToString("0000")+".jpg",px.EncodeToJPG(92));
                        log.WriteLine($"{i},{AssemblyComparisonV03.Names[demo.action]},{demo.left},{(int)demo.first.wear},{(int)demo.second.wear}");
                    }
                    finally {cam.targetTexture=target;RenderTexture.active=prev;}
                }
            }
            finally
            {
                Time.captureFramerate=oldRate;demo.first.Dress(a);demo.second.Dress(b);
                RenderTexture.ReleaseTemporary(rt);Object.Destroy(px);
            }
        }
    }
}