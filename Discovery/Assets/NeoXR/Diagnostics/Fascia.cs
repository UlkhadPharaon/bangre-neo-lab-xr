using UnityEngine;
using UnityEngine.UI;

namespace NeoXR.Diagnostics
{
    // A single, non-interactive vector drawing for the header and woven register.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class Fascia : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            float w=rectTransform.rect.width*.5f, h=rectTransform.rect.height*.5f;
            Color32 bronze=new(232,172,102,201),reed=new(235,188,128,87),sea=new(83,204,202,97);
            void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color32 top,Color32 bottom)
            {
                int k=vh.currentVertCount;
                vh.AddVert(a,top,Vector2.zero);vh.AddVert(b,top,Vector2.zero);
                vh.AddVert(c,bottom,Vector2.zero);vh.AddVert(d,bottom,Vector2.zero);
                vh.AddTriangle(k,k+1,k+2);vh.AddTriangle(k,k+2,k+3);
            }
            void Stroke(float x,float y,float dx,float dy,float width,Color32 ink)
            {
                var a=new Vector2(x,y);var b=a+new Vector2(dx,dy);
                var n=new Vector2(-dy,dx).normalized*width*.5f;
                Quad(a+n,b+n,b-n,a-n,ink,ink);
            }
            Quad(new(-w+4,h-17),new(w-4,h-17),new(w-4,h-241),new(-w+4,h-241),new Color32(33,119,138,70),new Color32(0,0,0,0));
            Stroke(-w+25,h-2,2*w-50,0,2,bronze);
            Stroke(-w+26,-h+2,2*w-52,0,1,reed);
            for(int j=-2;j<=2;j++)
            {
                float x=19*j;
                var ink=j==0?bronze:reed;
                Stroke(x-9,h-17,9,8,1.7f,ink);Stroke(x,h-9,9,-8,1.7f,ink);
                Stroke(x-9,h-17,9,-8,1.7f,ink);Stroke(x,h-25,9,8,1.7f,ink);
            }
            for(int side=-1;side<=1;side+=2)
            {
                Stroke(58*side,h-17,(w-90)*side,0,1,reed);
                for(int i=-4;i<=4;i++)
                {
                    float x=(w-7)*side, y=i*18;
                    Stroke(x,y-8,-6*side,8,1.55f,i%2==0?sea:reed);
                    Stroke(x-6*side,y,6*side,8,1.55f,i%2==0?sea:reed);
                }
            }
        }
    }
}

