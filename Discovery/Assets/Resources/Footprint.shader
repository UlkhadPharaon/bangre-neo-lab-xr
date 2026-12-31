Shader "NeoXR/Footprint" {
 SubShader {
 Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
 Pass {
 Blend SrcAlpha OneMinusSrcAlpha
 Cull Off ZWrite Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct F { float4 p:SV_POSITION; half2 uv:TEXCOORD0; };
 F vert(float4 p:POSITION) {
    F o; o.p=TransformObjectToHClip(p.xyz); o.uv=p.xy*2; return o;
 }
 half4 frag(F i):SV_Target {
    half a=saturate(1-dot(i.uv,i.uv));
    return half4(.01,.015,.025,.39*a*a);
 }
 ENDHLSL
 }
 }
}
