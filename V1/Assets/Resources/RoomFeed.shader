Shader "NeoXR/RoomFeed" {
Properties { _MainTex ("Camera", 2D) = "black" {} _DepthTex ("Depth", 2D) = "black" {} }
SubShader {
 Tags { "Queue"="Background" "RenderPipeline"="UniversalPipeline" }
 Pass {
 Cull Off ZWrite Off ZTest Always
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 sampler2D _MainTex, _DepthTex;
 float4x4 _Display;
 float _Shift;
 struct Out { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
 Out vert(float3 vertex : POSITION, float2 uv : TEXCOORD0) {
    Out o;
    o.pos = float4(vertex.xy * 2, 0, 1);
    o.uv = float2(.25 + .5 * uv.x, uv.y);
    return o;
 }
 half4 frag(Out i) : SV_Target {
    float2 sampleUV = i.uv;
    [unroll] for (int n=0; n<2; n++) {
       float2 d = mul(float4(sampleUV,1,0), _Display).xy;
       float z = tex2D(_DepthTex,d).r;
       sampleUV.x = i.uv.x + (z > .15 && z < 20 ? _Shift / max(z,.25) : 0);
    }
    return tex2D(_MainTex, sampleUV);
 }
 ENDHLSL
 }
}
}
