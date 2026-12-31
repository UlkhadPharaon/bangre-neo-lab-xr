using UnityEngine;

namespace NeoXR.Diagnostics
{
    // Camera is rendered once in stereo. Scene geometry is rendered independently per eye.
    internal sealed class SpatialBuffer
    {
        readonly Camera source,left,right;
        readonly int world;
        readonly Material mono,l,r;
        readonly GameObject monoPanel,leftPanel,rightPanel;
        RenderTexture feed;
        public SpatialBuffer(Camera camera,Camera a,Camera b)
        {
            source=camera; left=a; right=b;
            world=source.cullingMask & ~(7<<28);
            source.depth=-10;
            mono=Panel(camera,28,out monoPanel); l=Panel(a,29,out leftPanel); r=Panel(b,30,out rightPanel);
            left.cullingMask=world|(1<<29);
            right.cullingMask=world|(1<<30);
        }
        static Material Panel(Camera eye,int index,out GameObject go)
        {
            go=GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(go.GetComponent<Collider>());
            go.name="Environment depth"; go.layer=index;
            go.transform.SetParent(eye.transform,false);
            go.transform.localPosition=Vector3.forward;
            var m=new Material(Resources.Load<Shader>("SpatialBuffer"));
            m.SetFloat("_WriteColor",index==28?0:15);
            m.SetFloat("_Stereo",index==28?0:1);
            m.SetVector("_Crop",new Vector4(1,1,.5f,.5f));
            var renderer=go.GetComponent<Renderer>();
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            renderer.sharedMaterial=m;
            go.SetActive(false);
            return m;
        }
        internal static Vector4 Crop(Matrix4x4 p,Matrix4x4 eye) =>
            new(p.m00/eye.m00,p.m11/eye.m11,.5f*(1-p.m02),.5f*(1-p.m12));
        public void Bind(bool live,bool split,bool enabled,float ipdHalf)
        {
            bool two=live && split;
            monoPanel.SetActive(live && !split && enabled);
            leftPanel.SetActive(two);
            rightPanel.SetActive(two);
            Shader.SetGlobalFloat("_LabBuffer",live && enabled?1:0);
            source.cullingMask=two?0:world|(1<<28);
            if(!two)
            {
                if(feed) Release();
                return;
            }
            int width=Mathf.Min(Screen.width,1280);
            int height=Mathf.RoundToInt(width*(float)Screen.height/Screen.width);
            if(!feed || feed.width!=width || feed.height!=height)
            {
                Release();
                feed=new RenderTexture(width,height,16){wrapMode=TextureWrapMode.Clamp};
                source.targetTexture=feed;
                l.mainTexture=r.mainTexture=feed;
            }
            var p=source.projectionMatrix;
            // Retain the viewer FOV unless it would expose unseen camera pixels.
            float tangent=Mathf.Min(1/left.projectionMatrix.m11,Mathf.Min((1-Mathf.Abs(p.m12))/p.m11,
                (1-Mathf.Abs(p.m02))/(left.aspect*p.m00)));
            var eye=Matrix4x4.Perspective(2*Mathf.Atan(Mathf.Max(.05f,tangent))*Mathf.Rad2Deg,
                left.aspect,left.nearClipPlane,left.farClipPlane);
            left.projectionMatrix=right.projectionMatrix=eye;
            var crop=Crop(p,eye);
            l.SetVector("_Crop",crop); r.SetVector("_Crop",crop);
            l.SetFloat("_Shift",-.5f*p.m00*ipdHalf);
            r.SetFloat("_Shift",.5f*p.m00*ipdHalf);
        }
        void Release()
        {
            if(source) source.targetTexture=null;
            if(feed) { feed.Release(); Object.Destroy(feed); feed=null; }
        }
        public void Dispose()
        {
            Release();
            Shader.SetGlobalFloat("_LabBuffer",0);
            Object.Destroy(mono); Object.Destroy(l); Object.Destroy(r);
        }
    }
}
