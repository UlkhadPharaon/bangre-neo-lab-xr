Shader "NeoXR/SpatialBuffer" {
 Properties { _MainTex("Camera",2D)="black" {} _WriteColor("Mask",Float)=0 }
 SubShader {
 Tags { "Queue"="Geometry-400" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
 Pass {
 Cull Off ZWrite On ZTest Always
 ColorMask [_WriteColor]
 HLSLPROGRAM
 #pragma target 3.0
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 sampler2D _ZipMap,_Palm2;
 float _ZipOn,_Palm2Z;
 sampler2D _MainTex, _LabDepth, _LabFresh, _LabChange, _LabPalm;
 float4x4 _LabDisplay;
 float4 _LabLayers, _Crop, _Grid;
 float _Shift, _Stereo, _LabMask;
 struct Varying { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
 Varying vert(float4 v:POSITION) {
    Varying o;
    o.pos=float4(v.xy*2,0,1);
    o.uv=v.xy*float2(1,_ProjectionParams.x)*_Crop.xy+_Crop.zw;
    return o;
 }
 float2 sensor(float2 uv) { return mul(float4(uv,1,0),_LabDisplay).xy; }
 float measure(float2 uv) {
    float2 d=sensor(uv);
    if(any(d<0)||any(d>1)) return 0;
    if(_LabLayers.x>.5) {
       float4 raw=tex2D(_LabFresh,d);
       if(raw.a>.5) return dot(round(raw.rg*255),float2(.001,.256));
    }
    if(_LabLayers.w>.5) return 0;
    // Snap to the nearest depth texel. Bilinear blending across an edge invents a surface.
    float2 q=(floor(d*_Grid.xy)+.5)*_Grid.zw;
    float z=tex2D(_LabDepth,q).r;
    if(_ZipOn>.5) {
       float4 neural=tex2D(_ZipMap,d);
       float estimate=dot(round(neural.rg*255),float2(.001,.256));
       if(neural.a>.5 && (neural.b>.5 || z<=.15 || z>=8)) return estimate;
    }
    return z>.15 && z<8 ? z : 0;
 }
 struct Result { half4 color:SV_Target; float depth:SV_Depth; };
 Result frag(Varying i) {
    Result o;
    float2 uv=i.uv;
    float z=_LabMask>.5 ? measure(uv) : 0;
    if(_Stereo>.5 && z>0) {
       uv.x+=_Shift/max(.25,z);
       float z2=measure(uv);
       if(z2>0) uv.x=i.uv.x+_Shift/max(.25,z2);
       z=measure(uv);
    }
    float contact=z>0 ? z+max(.035,z*.025) : _ProjectionParams.z;
    // Explicit estimates only. Never feed these back to reconstruction.
    if(_LabLayers.y>0) {
       float2 palmUV=i.uv+float2(_Shift/max(.25,_LabLayers.y),0);
       if(tex2D(_LabPalm,palmUV).r>.5) {
          contact=min(contact,_LabLayers.y*1.35+.10);
          uv=palmUV;
       }
    }
    if(_Palm2Z>0) {
       float2 handUV=i.uv+float2(_Shift/max(.25,_Palm2Z),0);
       if(tex2D(_Palm2,handUV).r>.5 && _Palm2Z*1.35+.10<contact) {
          contact=_Palm2Z*1.35+.10;
          uv=handUV;
       }
    }
    if(_LabLayers.z>.5 && tex2D(_LabChange,sensor(uv)).r>.5) contact=_ProjectionParams.y;
    o.color=_Stereo>.5 ? tex2D(_MainTex,saturate(uv)) : half4(0,0,0,0);
    // Inverse of URP LinearEyeDepth, also valid with reversed Z.
    o.depth=saturate((rcp(clamp(contact,_ProjectionParams.y,_ProjectionParams.z))-_ZBufferParams.w)/_ZBufferParams.z);
    if(_LabMask<.5 || _LabMask>1.5) {
       #if UNITY_REVERSED_Z
       o.depth=0;
       #else
       o.depth=1;
       #endif
    }
    return o;
 }
 ENDHLSL
 }
 }
}
