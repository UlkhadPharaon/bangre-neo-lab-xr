Shader "NeoXR/Solution" {
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "RenderType"="Transparent"}
 Pass {
 Blend SrcAlpha OneMinusSrcAlpha
 ZWrite On
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct Out {float4 p:SV_POSITION;half3 n:TEXCOORD0;half3 v:TEXCOORD1;half3 c:COLOR;float3 local:TEXCOORD2;};
 Out vert(float4 p:POSITION,half3 n:NORMAL,half4 c:COLOR){
    Out o;
    o.local=p.xyz;o.p=TransformObjectToHClip(p.xyz);
    o.n=TransformObjectToWorldNormal(n);
    o.v=GetWorldSpaceNormalizeViewDir(TransformObjectToWorld(p.xyz));
    o.c=c.rgb; return o;
 }
 half4 frag(Out i):SV_Target{
    half3 n=normalize(i.n),v=normalize(i.v),r=reflect(-v,n);
    half edge=1-saturate(dot(n,v));
    half caustic=saturate(sin(i.local.x*82+i.local.z*158+sin(i.local.y*53)*1.2));
    half highlight=pow(saturate(1-abs(r.x-.48)),36)+pow(saturate(1-abs(r.x+.67)),15)*.42;
    half3 liquid=i.c*(.45+.34*edge+.15*caustic+.4*saturate(n.y))+.34*edge*edge+highlight*.75;
    return half4(liquid,.63+.24*edge+.13*highlight);
 }
 ENDHLSL
 }
 }
}
