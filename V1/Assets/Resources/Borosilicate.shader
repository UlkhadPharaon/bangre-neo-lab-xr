Shader "NeoXR/Borosilicate" {
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
 Pass {
 Blend SrcAlpha OneMinusSrcAlpha
 ZWrite Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct Out {float4 pos:SV_POSITION;half3 n:TEXCOORD0;half3 v:TEXCOORD1;};
 Out vert(float4 p:POSITION,half3 n:NORMAL){
    Out o;o.pos=TransformObjectToHClip(p.xyz);o.v=GetWorldSpaceNormalizeViewDir(TransformObjectToWorld(p.xyz));
    o.n=TransformObjectToWorldNormal(n);return o;
 }
 half4 frag(Out i):SV_Target{
    half3 n=normalize(i.n);half3 v=normalize(i.v);
    half edge=1-saturate(dot(n,v));
    half shine=pow(saturate(1-abs(reflect(-v,n).x+.76)),18);
    half3 r=reflect(-v,n);
    half flute=pow(saturate(1-abs(r.x-.68)),47);
    half spec=flute*.85+shine*.33+pow(saturate(1-abs(r.y-.24)),56)*.63;
    half fresnel=edge*edge*edge;
    return half4(half3(.28,.66,.79)+spec+fresnel*.42,.055+.7*fresnel+.63*spec);
 }
 ENDHLSL
 }
 }
}
