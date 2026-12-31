Shader "NeoXR/Lab" {
 SubShader {
 Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
 Pass {
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 half3 _LabSun, _LabTint, _LabSky, _LabGlow;
 TEXTURE2D(_Tissue);SAMPLER(sampler_Tissue);
 TEXTURE2D(_LabDepth);
 SAMPLER(sampler_LabDepth);
 TEXTURE2D(_LabFresh);
 SAMPLER(sampler_LabFresh);
 TEXTURE2D(_LabPalm);
 SAMPLER(sampler_LabPalm);
 TEXTURE2D(_LabChange);
 SAMPLER(sampler_LabChange);
 float4 _LabLayers;
 float4x4 _LabDisplay;
 float _LabMask, _LabBuffer;
 struct V { float4 p:POSITION; float3 n:NORMAL; half4 color:COLOR; };
 struct F { float4 p:SV_POSITION; half3 rgb:TEXCOORD0; float4 screen:TEXCOORD1; half3 n:TEXCOORD2; half3 eye:TEXCOORD3; float2 sampleUV:TEXCOORD4; };
 F vert(V i) {
    F o;
    o.p = TransformObjectToHClip(i.p.xyz);
    o.screen = ComputeScreenPos(o.p);
    half3 n = TransformObjectToWorldNormal(i.n);
    half3 view = GetWorldSpaceNormalizeViewDir(TransformObjectToWorld(i.p.xyz));
    o.n=n;o.eye=view;o.sampleUV=i.p.xy*2.38+i.p.z*.76;
    half rim = 1-saturate(dot(n,view));
    half light = saturate(dot(n,_LabSun));
    half objectMask=i.color.a;
    half highlight=pow(saturate(dot(n,normalize(view+_LabSun))),22);
    half glow=saturate((i.color.g-.46)*2.3)*step(i.color.r,i.color.g);
    half3 lighting=.36 * _LabSky + .78 * light * _LabTint + .18*saturate(n.y);
    o.rgb=i.color.rgb*(lighting+glow*.65)+highlight*half3(.19,.155,.12);
    o.rgb+=(half3(.035,.065,.08)+objectMask*(half3(.08,.16,.17)+_LabGlow*.38))*rim*rim;
    return o;
 }
 half4 frag(F i):SV_Target {
    if (_LabMask > .5 && (_LabBuffer<.5 || _LabMask>1.5)) {
       // ARCore display matrix uses row-vector multiplication. Perspective clip W is axial Z in metres.
       float2 screenUV=i.screen.xy/i.screen.w;
       float2 uv=mul(float4(screenUV,1,0),_LabDisplay).xy;
       float z=0;
       bool change=false, palm=false;
       if(all(uv>=0) && all(uv<=1)) {
          if(_LabLayers.w<.5) z=SAMPLE_TEXTURE2D(_LabDepth,sampler_LabDepth,uv).r;
          if(_LabLayers.x>.5) {
             float4 fresh=SAMPLE_TEXTURE2D(_LabFresh,sampler_LabFresh,uv);
             if(fresh.a>.5) z=dot(round(fresh.rg*255),float2(.001,.256));
          }
          if(_LabLayers.z>.5) change=SAMPLE_TEXTURE2D(_LabChange,sampler_LabChange,uv).r>.5;
       }
       if(_LabLayers.y>0 && _LabLayers.y*1.35+.10<i.screen.w)
          palm=SAMPLE_TEXTURE2D(_LabPalm,sampler_LabPalm,screenUV).r>.5;
       bool valid=z>.15 && z<8;
       bool hidden=valid && z+max(.035,z*.025)<i.screen.w;
       if(_LabMask>1.5) {
          half3 color=hidden?half3(1,.15,.03):palm?half3(1,.06,.65):change?half3(.06,.3,1):valid?half3(.05,1,.4):half3(.4,.35,.5);
          return half4(lerp(i.rgb,color,.8),1);
       }
       if(hidden || palm || change) discard;
    }
    half3 n=normalize(i.n),v=normalize(i.eye);
    half nv=saturate(dot(n,v));
    half rim=(1-nv)*(1-nv);
    half tissue=SAMPLE_TEXTURE2D(_Tissue,sampler_Tissue,i.sampleUV).b;
    half pearl=pow(saturate(dot(n,normalize(v+half3(-.43,.62,-.65)))),48);
    half3 c=i.rgb*(.83+.5*tissue)*(.82+.22*nv);
    c+=rim*(half3(.06,.18,.23)+i.rgb*.32)+pearl*.16;
    return half4(c,1);
 }
 ENDHLSL
 }
 }
}
