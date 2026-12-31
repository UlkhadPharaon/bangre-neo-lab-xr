Shader "NeoXR/CollectionLit" {
 Properties { _BaseMap("Base & metal",2D)="white"{} _Relief("Object normals & roughness",2D)="gray"{} }
 SubShader { Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
 Pass {
 HLSLPROGRAM
 #pragma target 3.0
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Lumiere.hlsl"
 TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);
 TEXTURE2D(_Relief);SAMPLER(sampler_Relief);
 struct In {float3 p:POSITION;half3 n:NORMAL;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct Out {float4 p:SV_POSITION;float2 uv:TEXCOORD0;half3 n:TEXCOORD1;half3 eye:TEXCOORD2;half height:TEXCOORD3;UNITY_VERTEX_INPUT_INSTANCE_ID};
 Out vert(In i){
  UNITY_SETUP_INSTANCE_ID(i);Out o;UNITY_TRANSFER_INSTANCE_ID(i,o);
  o.p=TransformObjectToHClip(i.p);o.uv=i.uv;o.n=TransformObjectToWorldNormal(i.n);
  o.eye=GetWorldSpaceNormalizeViewDir(TransformObjectToWorld(i.p));o.height=i.p.y;return o;
 }
 half4 frag(Out i):SV_Target{
  UNITY_SETUP_INSTANCE_ID(i);
  half4 base=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);
  half4 tex=SAMPLE_TEXTURE2D(_Relief,sampler_Relief,i.uv);
  half3 N=tex.xyz*2-1;
  half3 mapped=TransformObjectToWorldNormal(N,false);
  half3 n=normalize(lerp(i.n,mapped,smoothstep(-.22,.4,dot(i.n,mapped))*.93));
  half3 color=atelierLight(base.rgb,n,normalize(i.eye),tex.a*.86,base.a);
  half turquoise=saturate((min(base.g,base.b)-base.r)*3.5);
  color+=turquoise*half3(.018,.235,.26);
  color*=lerp(1,.68,saturate((i.height-.84)*3));
  return half4(color*(.53+.47*smoothstep(0,.072,i.height)),1);
 }
 ENDHLSL
 }
 }
}
