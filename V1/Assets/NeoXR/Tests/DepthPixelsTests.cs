using NUnit.Framework;
using NeoXR.Diagnostics;
using UnityEngine;

namespace NeoXR.Tracking.Tests
{
    public class DepthPixelsTests
    {
        [Test]
        public void ReferenceIgnoresNoiseAndExposureChanges()
        {
            var before=new byte[100]; var after=new byte[100]; var result=new byte[100];
            after[14]=200;
            Assert.IsFalse(LiveOcclusion.Difference(before,after,result,10,10));
            for(int i=0;i<100;i++) after[i]=100;
            Assert.IsFalse(LiveOcclusion.Difference(before,after,result,10,10));
            for(int i=0;i<100;i++) after[i]=(byte)(i%10>=3 && i%10<7 && i/10>=3 && i/10<7 ? 90 : 5);
            Assert.IsTrue(LiveOcclusion.Difference(before,after,result,10,10));
            Assert.AreEqual(255,result[45]);
            Assert.Zero(result[11]);
            Assert.IsFalse(LiveOcclusion.Difference(before,before,result,10,10));
            Assert.Zero(result[45]);
        }
        [Test]
        public void ReferenceExpiresOnTranslationOrHeadTurn()
        {
            Assert.IsTrue(LiveOcclusion.SameView(Pose.identity,Pose.identity));
            Assert.IsFalse(LiveOcclusion.SameView(Pose.identity,new Pose(Vector3.right*.04f,Quaternion.identity)));
            Assert.IsFalse(LiveOcclusion.SameView(Pose.identity,new Pose(Vector3.zero,Quaternion.Euler(0,2,0))));
        }
        [Test]
        public void RawPointUsesAxialDepthAndImageYAxis()
        {
            var p=LiveOcclusion.Unproject(new Vector2(.75f,.25f),2,new Vector2(640,480),
                new Vector2(320,240),new Vector2(320,240),new Pose(Vector3.right,Quaternion.identity));
            Assert.AreEqual(new Vector3(2,1,2),p);
        }
        [Test]
        public void ThermalPressureBlocksTorch()
        {
            Assert.IsFalse(LabTorch.Blocked(0,float.NaN));
            Assert.IsTrue(LabTorch.Blocked(1,.1f));
            Assert.IsTrue(LabTorch.Blocked(0,.8f));
        }
        [Test]
        public void EstimatedHandNeedsFreshReliableInput()
        {
            Assert.IsTrue(PalmSilhouette.Eligible(.9f,4,.43f,.09));
            Assert.IsFalse(PalmSilhouette.Eligible(.9f,4,.43f,.19));
            Assert.IsFalse(PalmSilhouette.Eligible(.7f,4,.43f,.09));
            Assert.IsFalse(PalmSilhouette.Eligible(.9f,22,.43f,.09));
            Assert.IsFalse(PalmSilhouette.Eligible(.9f,4,1.3f,.09));
        }
        // Only an editor fixture. Keep all test depth values out of the player.
        [Test]
        public void ForegroundHidesOnlyMatchingSpecimenPixels()
        {
            var plane=GameObject.CreatePrimitive(PrimitiveType.Quad);
            var cam=new GameObject("Depth test camera").AddComponent<Camera>();
            var material=new Material(Resources.Load<Shader>("Lab"));
            var rt=RenderTexture.GetTemporary(64,64,24);
            var previous=RenderTexture.active;
            var capture=new Texture2D(64,64,TextureFormat.RGB24,false);
            var depth=new Texture2D(2,1,TextureFormat.RFloat,false,true){filterMode=FilterMode.Point};
            var sky=Shader.GetGlobalColor("_LabSky");
            var sun=Shader.GetGlobalVector("_LabSun");
            var old=Shader.GetGlobalTexture("_LabDepth");
            var oldMatrix=Shader.GetGlobalMatrix("_LabDisplay");
            var layers=Shader.GetGlobalVector("_LabLayers");
            var aux=new Texture2D(2,1,TextureFormat.RGBA32,false,true){filterMode=FilterMode.Point};
            var oldMask=Shader.GetGlobalFloat("_LabMask");
            try
            {
                plane.transform.position=Vector3.forward*2;
                plane.transform.localScale=Vector3.one*3;
                plane.layer=30;
                plane.GetComponent<Renderer>().sharedMaterial=material;
                cam.cullingMask=1<<30;
                cam.enabled=false;
                cam.backgroundColor=Color.black;
                cam.clearFlags=CameraClearFlags.SolidColor;
                cam.targetTexture=rt;
                cam.fieldOfView=55;
                cam.aspect=1;
                Shader.SetGlobalColor("_LabSky",Color.white);
                Shader.SetGlobalVector("_LabSun",Vector3.back);
                Shader.SetGlobalVector("_LabLayers",Vector4.zero);
                Shader.SetGlobalTexture("_LabDepth",depth);
                Shader.SetGlobalMatrix("_LabDisplay",Matrix4x4.identity);
                void Render(float left,float right,float mask)
                {
                    depth.SetPixelData(new float[]{left,right},0);
                    depth.Apply();
                    Shader.SetGlobalFloat("_LabMask",mask);
                    cam.Render();
                    RenderTexture.active=rt;
                    capture.ReadPixels(new Rect(0,0,64,64),0,0);
                    capture.Apply();
                }
                float L()=>capture.GetPixel(16,32).maxColorComponent;
                float R()=>capture.GetPixel(48,32).maxColorComponent;
                Render(1,3,0);
                Assert.Greater(L(),.2f,"Disabled mask");
                Render(1,3,1);
                Assert.Less(L(),.05f,"Near surface must occlude");
                Assert.Greater(R(),.2f,"Far surface must remain behind");
                Render(0,1,1);
                Assert.Greater(L(),.2f,"Unknown depth must not occlude");
                Assert.Less(R(),.05f,"Mask must move");
                Render(1.99f,1,1);
                Assert.Greater(L(),.2f,"Avoid clipping at contact");
                aux.SetPixels32(new[]{new Color32(232,3,230,255),new Color32(184,11,230,255)});
                aux.Apply();
                Shader.SetGlobalTexture("_LabFresh",aux);
                Shader.SetGlobalVector("_LabLayers",new Vector4(1,0,0,0));
                Render(3,1,1);
                Assert.Less(L(),.05f,"Fresh near hit replaces old background");
                Assert.Greater(R(),.2f,"Fresh far hit clears old foreground");
                aux.SetPixels32(new[]{new Color32(255,0,0,255),new Color32(0,0,0,255)});
                aux.Apply();
                Shader.SetGlobalTexture("_LabPalm",aux);
                Shader.SetGlobalVector("_LabLayers",new Vector4(0,.4f,0,1));
                Render(0,0,1);
                Assert.Less(L(),.05f,"Hand proxy");
                Assert.Greater(R(),.2f);
                Shader.SetGlobalTexture("_LabChange",aux);
                Shader.SetGlobalVector("_LabLayers",new Vector4(0,0,1,1));
                Render(0,0,1);
                Assert.Less(L(),.05f,"Fixed-view mask");
                Assert.Greater(R(),.2f);
                Shader.SetGlobalVector("_LabLayers",new Vector4(0,0,0,1));
                Render(0,0,1);
                Assert.Greater(L(),.2f,"Expired mask");
            }
            finally
            {
                Shader.SetGlobalTexture("_LabDepth",old);
                Shader.SetGlobalMatrix("_LabDisplay",oldMatrix);
                Shader.SetGlobalFloat("_LabMask",oldMask);
                Shader.SetGlobalColor("_LabSky",sky);
                Shader.SetGlobalVector("_LabSun",sun);
                cam.targetTexture=null;
                RenderTexture.active=previous;
                RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(plane);
                Object.DestroyImmediate(cam.gameObject);
                Object.DestroyImmediate(material);
                Object.DestroyImmediate(capture);
                Shader.SetGlobalVector("_LabLayers",layers);
                Shader.SetGlobalTexture("_LabFresh",null);
                Shader.SetGlobalTexture("_LabChange",null);
                Shader.SetGlobalTexture("_LabPalm",null);
                Object.DestroyImmediate(aux);
                Object.DestroyImmediate(depth);
            }
        }
    }
}
