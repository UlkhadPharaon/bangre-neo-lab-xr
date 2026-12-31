using UnityEngine;

namespace NeoXR.Diagnostics
{
    public sealed partial class LabSpecimen
    {
        // Rounded, uneven sections. Signed exponents give plant walls broad faces
        // while the folded membrane and uncoiled coiled-coils remain distinct.
        static float Curve(float x,float power)=>Mathf.Sign(x)*Mathf.Pow(Mathf.Abs(x),power);
        void Envelope(Vector3 centre,Vector3 size,float power,int pigment,float ripple=0,float phase=0,int sides=28)
        {
            var colour=Pigment(pigment);
            int start=vertices.Count;
            for(int j=0;j<=sides/2;j++)
            for(int k=0;k<sides;k++)
            {
                float a=j*Mathf.PI*2/sides,b=k*Mathf.PI*2/sides;
                var u=V(Mathf.Sin(a)*Mathf.Cos(b),Mathf.Cos(a),Mathf.Sin(a)*Mathf.Sin(b));
                float rumple=1+ripple*Mathf.Sin(5*b+phase+2*a)*Mathf.Sin(a)*Mathf.Cos(6*a+phase);
                var pos=V(Curve(u.x,power),Curve(u.y,power),Curve(u.z,power));
                var norm=V(Curve(u.x,2-power)/size.x,Curve(u.y,2-power)/size.y,Curve(u.z,2-power)/size.z);
                vertices.Add(centre+Vector3.Scale(size,pos)*rumple);
                normals.Add(norm.normalized);
                colors.Add(colour*(.92f+.08f*Mathf.Cos(3*a+b+phase)));
                if(j==0)continue;
                int q=start+j*sides+k, r=start+j*sides+(k+1)%sides;
                if(j>1){indices.Add(q-sides);indices.Add(r-sides);indices.Add(q);}
                if(j<sides/2){indices.Add(q);indices.Add(r-sides);indices.Add(r);}
            }
        }
        void Micrograph(System.Action<int> bake)
        {
            // Water, 104.5 degree H–O–H geometry, pedagogical colour convention.
            Ball(Vector3.zero,Vector3.one*.71f,0x2599F2,null,10);
            for(int side=-1;side<=1;side+=2)
                Ball(V(side*.755f,.585f),Vector3.one*.414f,0xE8FBFF,null,8);
            bake(24);
            Envelope(Vector3.zero,Vector3.one,.22f,0x519C6F,.017f);
            bake(25);
            Envelope(Vector3.zero,Vector3.one,.61f,0x42B5E9,.054f);
            bake(26);
            // Pore in section. The open lumen is centred at y=0, the same
            // +/- 0.055 interval as the swept transport test.
            for(int side=-1;side<=1;side+=2)
            {
                Envelope(V(0,side*.093f,.002f),V(.081f,.04f,.079f),.79f,0x1D7984,.14f,side,20);
                for(int j=0;j<3;j++){
                    Vector3 prev=default;
                    for(int i=0;i<=16;i++){
                        float a=i*1.5f+j;
                        var p=V((i-8)*.0096f,side*(.071f+.021f*j+.009f*Mathf.Cos(a)),-.064f+.01f*Mathf.Sin(a));
                        if(i>0)Rod(prev,p,.0057f,j==1?0x6DCEBA:0x43ADBB,6);
                        prev=p;
                    }
                }
            }
            bake(27);
            // Two ribosomal subunits cradle the messenger strand.
            Envelope(V(0,.004f,.049f),V(.154f,.093f,.087f),.85f,0x526BAB,.13f);
            Envelope(V(0,-.141f,.044f),V(.135f,.048f,.068f),.73f,0x299591,.12f,2);
            bake(28);
            // Chromatin fibre on a histone core.
            Envelope(Vector3.zero,V(.038f,.035f,.031f),.78f,0xCE704A,.064f,1,16);
            Vector3 last=default;
            for(int i=0;i<=25;i++){
                float a=i*.42f;
                var p=V(.043f*Mathf.Cos(a),.0023f*(i-12),.039f*Mathf.Sin(a));
                if(i>0)Rod(last,p,.004f,Gold,6);
                last=p;
            }
            bake(29);
            for(int j=0;j<2;j++){
                int col=j==0?Blue:Violet;
                Envelope(Vector3.zero,V(.5f,.5f,.5f),.72f,col,.049f,j,14);
                for(int i=0;i<8;i++){
                    float t=i*.78f;
                    Ball(V(.29f*Mathf.Cos(t),(i-3.5f)*.114f,-.31f),V(.222f,.061f,.205f),col,null,8);
                }
                bake(30+j);
            }
            for(int k=-4;k<=4;k++){
                float a=k*.046f;
                LineTick(a,k%2==0?.033f:.019f);
            }
            void LineTick(float y,float w)=>Box(V(.087f+w*.5f,y,-.006f),V(w,.0037f,.005f),Ivory);
            bake(32);
            Envelope(Vector3.zero,V(.976f,.95f,.71f),.82f,0x237880,.051f,0,14);
            Envelope(V(-.1f,.06f,-.53f),V(.47f,.44f,.36f),1,Violet,.04f,0,12);
            bake(33);
        }
    }
}
