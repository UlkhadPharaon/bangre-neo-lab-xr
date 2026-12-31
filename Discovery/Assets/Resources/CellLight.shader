Shader "NeoXR/CellLight" {
 Properties { _Tint("Pigment",Color)=(1,1,1,1) _Grain("Microstructure",2D)="gray"{} }
 SubShader { Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
 Pass { Cull Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_Grain); SAMPLER(sampler_Grain);
 CBUFFER_START(UnityPerMaterial)
 half4 _Tint;
 CBUFFER_END
 struct V{float3 p:POSITION;float3 n:NORMAL;};
 struct F{float4 p:SV_POSITION;float3 n:TEXCOORD0;float3 v:TEXCOORD1;float3 uv:TEXCOORD2;};
 F vert(V a){ F o;o.p=TransformObjectToHClip(a.p);o.n=TransformObjectToWorldNormal(a.n);o.v=GetWorldSpaceViewDir(TransformObjectToWorld(a.p));o.uv=a.p;return o;}
 float hashCell(float2 p){
  float3 q=frac(float3(p.xyx)*float3(.1031,.11369,.13787));q+=dot(q,q.yzx+19.19);return frac((q.x+q.y)*q.z);
 }
 float tissue(float2 p){
  float2 a=floor(p),f=frac(p);f=f*f*(3-2*f);
  return lerp(lerp(hashCell(a),hashCell(a+float2(1,0)),f.x),lerp(hashCell(a+float2(0,1)),hashCell(a+1),f.x),f.y);
 }
 half4 frag(F i):SV_Target{
 float3 v=normalize(i.v), n=normalize(i.n);if(dot(n,v)<0)n=-n;
 float2 uv=i.uv.xy*.75+i.uv.z*.23;
 half t=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,uv).r;
 half g=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,uv*4).g;
 float3 l=normalize(float3(-.52,.74,-.47));
 half edge=pow(1-saturate(dot(n,v)),2.5);
 half d=saturate(.48+.55*dot(n,l));
 half gloss=pow(saturate(dot(n,normalize(v+l))),36);
 half3 c=_Tint.rgb*(.24+d*.97)*(.85+.19*t+.12*g);
 c+=edge*(.43*_Tint.rgb+half3(.13,.27,.31))+gloss*half3(.48,.44,.38);
 half fibre=tissue(uv*float2(13,24)+tissue(uv*5)*2);
 half pore=tissue(uv*78);
 half veil=tissue(uv*4);
 c*=.76+.28*fibre+.13*pore+.15*veil;
 c+=.055*pow(pore,5)+.11*pow(fibre,5)*_Tint.rgb;
 return half4(c,1);}
 ENDHLSL
 }}}
