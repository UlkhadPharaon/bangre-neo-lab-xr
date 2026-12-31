using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.XR.ARSubsystems;

namespace BangreNeoLab.Hands
{
    // Read only model pixels. This synchronous Burst pass finishes while the AR image is owned.
    [BurstCompile]
    internal struct HandPixels : IJob
    {
        [ReadOnly] public NativeArray<byte> Y,U,V;
        [WriteOnly] public NativeArray<float> RGB;
        public int Width,Height,Size,YRow,URow,VRow,YStep,UStep,VStep;
        public Vector2 First,Right,Down;
        public float Gain;

        static bool Fits(int length,int row,int step,int w,int h) =>
            row>0 && step>0 && w>0 && h>0 && (long)(h-1)*row+(long)(w-1)*step<length;

        public bool Valid => Fits(Y.Length,YRow,YStep,Width,Height)
            && Fits(U.Length,URow,UStep,(Width+1)/2,(Height+1)/2)
            && Fits(V.Length,VRow,VStep,(Width+1)/2,(Height+1)/2)
            && RGB.Length==Size*Size*3 && Size>0;

        public static bool TrySample(XRCpuImage image,HandRegion? crop,int size,NativeArray<float> rgb,out float light)
        {
            light=-1;
            if(image.format!=XRCpuImage.Format.AndroidYuv420_888 || image.planeCount!=3) return false;
            var y=image.GetPlane(0); var u=image.GetPlane(1); var v=image.GetPlane(2);
            var job=new HandPixels {
                Y=y.data,U=u.data,V=v.data,RGB=rgb,Width=image.width,Height=image.height,Size=size,
                YRow=y.rowStride,URow=u.rowStride,VRow=v.rowStride,
                YStep=y.pixelStride,UStep=u.pixelStride,VStep=v.pixelStride
            };
            if(!job.Valid) return false;
            var r=crop??new HandRegion { center=new Vector2(image.width,image.height)*.5f,size=Mathf.Max(image.width,image.height) };
            job.Right=HandRegion.Rotate(new Vector2(r.size/size,0),r.rotation);
            job.Down=new Vector2(-job.Right.y,job.Right.x);
            job.First=r.center-(job.Right+job.Down)*((size-1)*.5f)-Vector2.one*.5f;
            int n=0,sum=0;
            for(int j=1;j<16;j+=2) for(int i=1;i<16;i+=2)
            {
                Vector2 p=r.CropToImage(new Vector2(i/16f,j/16f));
                if(p.x<0 || p.y<0 || p.x>=image.width || p.y>=image.height) continue;
                sum+=job.Y[(int)p.y*job.YRow+(int)p.x*job.YStep]; n++;
            }
            light=n==0 ? 0 : (float)sum/n;
            job.Gain=ExposureGain(light);
            job.Run();
            return true;
        }

        // Leave normal illumination alone. Avoid amplifying the black floor.
        internal static float ExposureGain(float y)=> y>175?Mathf.Max(.82f,175f/y):
            1+.52f*Mathf.InverseLerp(92,46,y)*Mathf.InverseLerp(18,38,y)
              +.86f*Mathf.InverseLerp(60,34,y)*Mathf.InverseLerp(19,28,y);

        public void Execute()
        {
            int dst=0;
            for(int iy=0;iy<Size;iy++)
            {
                Vector2 origin=First+Down*iy;
                for(int ix=0;ix<Size;ix++)
                {
                    Vector2 p=origin+Right*ix;
                    if(!(p.x>=0 && p.x<Width && p.y>=0 && p.y<Height))
                    {
                        RGB[dst++]=0; RGB[dst++]=0; RGB[dst++]=0;
                        continue;
                    }
                    int x=(int)p.x,y=(int)p.y;
                    int k=y*YRow+x*YStep,dx=x+1<Width?YStep:0,dy=y+1<Height?YRow:0;
                    float a=Y[k]+(Y[k+dx]-Y[k])*(p.x-x);
                    float b=Y[k+dy]+(Y[k+dy+dx]-Y[k+dy])*(p.x-x);
                    float l=1.16438f*(a+(b-a)*(p.y-y)-16);
                    // Soft shoulder on the already bilinearly sampled crop, only in dim light.
                    if(Gain>1.08f)l*=1-.28f*(Gain-1)*Mathf.Clamp01(l/150);
                    float u=U[(y>>1)*URow+(x>>1)*UStep]-128;
                    float v=V[(y>>1)*VRow+(x>>1)*VStep]-128;
                    RGB[dst++]=Mathf.Clamp01((l+1.596f*v)*(Gain/255f));
                    RGB[dst++]=Mathf.Clamp01((l-.392f*u-.813f*v)*(Gain/255f));
                    RGB[dst++]=Mathf.Clamp01((l+2.017f*u)*(Gain/255f));
                }
            }
        }
    }
}
