using NUnit.Framework;
using UnityEngine;
using NeoXR.Diagnostics;

namespace NeoXR.Tracking.Tests
{
    public class BufferTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public void RealZStopsUnmodifiedOpaqueSurface(bool stereo)
        {
            var quad=GameObject.CreatePrimitive(PrimitiveType.Quad);
            var panel=GameObject.CreatePrimitive(PrimitiveType.Quad);
            var camera=new GameObject("Z fixture").AddComponent<Camera>();
            var material=new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            var pass=new Material(Resources.Load<Shader>("SpatialBuffer"));
            var target=RenderTexture.GetTemporary(64,64,24);
            var old=RenderTexture.active;
            var pixels=new Texture2D(64,64,TextureFormat.RGB24,false);
            var z=new Texture2D(2,1,TextureFormat.RFloat,false,true);
            var oldDepth=Shader.GetGlobalTexture("_LabDepth");
            var matrix=Shader.GetGlobalMatrix("_LabDisplay");
            var grid=Shader.GetGlobalVector("_Grid");
            var layers=Shader.GetGlobalVector("_LabLayers");
            var mask=Shader.GetGlobalFloat("_LabMask");
            try
            {
                camera.enabled=false;
                camera.cullingMask=1<<27;
                camera.backgroundColor=Color.black;
                camera.clearFlags=CameraClearFlags.SolidColor;
                camera.targetTexture=target;
                camera.aspect=1; camera.fieldOfView=50;
                quad.layer=panel.layer=27;
                quad.transform.position=Vector3.forward*2;
                quad.transform.localScale=Vector3.one*3;
                quad.GetComponent<Renderer>().sharedMaterial=material;
                panel.transform.position=Vector3.forward;
                panel.GetComponent<Renderer>().sharedMaterial=pass;
                pass.mainTexture=Texture2D.blackTexture;
                pass.SetFloat("_WriteColor",stereo?15:0);
                pass.SetFloat("_Stereo",stereo?1:0);
                pass.SetFloat("_Shift",stereo?.012f:0);
                pass.SetVector("_Crop",new Vector4(1,1,.5f,.5f));
                Shader.SetGlobalVector("_Grid",new Vector4(2,1,.5f,1));
                Shader.SetGlobalMatrix("_LabDisplay",Matrix4x4.identity);
                Shader.SetGlobalVector("_LabLayers",Vector4.zero);
                Shader.SetGlobalTexture("_LabDepth",z);
                Shader.SetGlobalFloat("_LabMask",1);
                void Frame(float left,float right)
                {
                    z.SetPixelData(new[]{left,right},0); z.Apply();
                    camera.Render();
                    RenderTexture.active=target;
                    pixels.ReadPixels(new Rect(0,0,64,64),0,0); pixels.Apply();
                }
                float L()=>pixels.GetPixel(16,32).maxColorComponent;
                float R()=>pixels.GetPixel(48,32).maxColorComponent;
                Frame(1,3);
                Assert.Less(L(),.05,"near"); Assert.Greater(R(),.5,"far");
                Frame(0,1);
                Assert.Greater(L(),.5,"cleared"); Assert.Less(R(),.05,"moving foreground");
                Frame(1.99f,3);
                Assert.Greater(L(),.5,"contact");
                // Measure a complete camera render plus synchronous sampling fence, not display FPS.
                var large=RenderTexture.GetTemporary(960,540,24);
                try
                {
                    camera.targetTexture=large;
                    camera.aspect=960f/540;
                    for(int i=0;i<5;i++) camera.Render();
                    long mem=UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
                    var timer=System.Diagnostics.Stopwatch.StartNew();
                    for(int i=0;i<60;i++)
                    {
                        camera.Render();
                        RenderTexture.active=large;
                        pixels.ReadPixels(new Rect(0,0,64,64),0,0,false);
                    }
                    timer.Stop();
                    double ms=timer.Elapsed.TotalMilliseconds/60;
                    Debug.Log(System.FormattableString.Invariant($"[RenderBench] eye={stereo} frames=60 avg_ms={ms:F3} throughput_hz={1000/ms:F1} editor_allocated_bytes={mem}"));
                }
                finally
                {
                    camera.targetTexture=target; RenderTexture.active=target;
                    RenderTexture.ReleaseTemporary(large);
                }
            }
            finally
            {
                Shader.SetGlobalTexture("_LabDepth",oldDepth);
                Shader.SetGlobalMatrix("_LabDisplay",matrix);
                Shader.SetGlobalVector("_Grid",grid);
                Shader.SetGlobalVector("_LabLayers",layers);
                Shader.SetGlobalFloat("_LabMask",mask);
                camera.targetTexture=null; RenderTexture.active=old;
                RenderTexture.ReleaseTemporary(target);
                foreach(var o in new Object[]{quad,panel,camera.gameObject,material,pass,pixels,z}) Object.DestroyImmediate(o);
            }
        }
    }
}
