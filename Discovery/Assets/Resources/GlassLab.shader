Shader "NeoXR/GlassLab" {
 Properties { _Tint("Body",Color)=(.26,.8,1,.2) _Fill("Fill",Float)=2 _Tilt("Tilt",Float)=0 _Mix("Mix",Float)=0 }
 SubShader { Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
 Pass { Cull Back ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float4 _Tint;
 float _Fill,_Tilt,_Mix;
 CBUFFER_END
 struct V {float3 p:POSITION;float3 n:NORMAL;};
 struct F {float4 p:SV_POSITION; float3 n:TEXCOORD0;float3 v:TEXCOORD1;float3 local:TEXCOORD2;};
 F vert(V a){F o;o.p=TransformObjectToHClip(a.p);o.n=TransformObjectToWorldNormal(a.n);o.v=GetWorldSpaceViewDir(TransformObjectToWorld(a.p));o.local=a.p;return o;}
 half4 frag(F i):SV_Target{
 float3 n=normalize(i.n),v=normalize(i.v);
 float y=i.local.y*cos(_Tilt)-i.local.x*sin(_Tilt);
 clip(_Fill-y);
 float edge=pow(1-saturate(dot(n,v)),2.1)*(1-.72*abs(n.y));
 float strip=pow(saturate(dot(n,normalize(float3(-.65,.04,-.76)))),80)+.7*pow(saturate(dot(n,normalize(float3(.82,.04,-.56)))),135);
 float h=saturate(1-abs(y-_Fill)*500);
 float flow=_Time.y*3;
 float ripples=sin(i.local.y*16+4*sin(i.local.x*25+flow+i.local.y*3)+flow)*_Mix;
 ripples+=.7*cos(i.local.x*45+3*sin(i.local.y*9-flow))*_Mix;
 float3 c=_Tint.rgb*(.7+.21*n.y+.12*ripples)+float3(.45,.76,1)*edge*.64+strip*.78+h*.32;
 return half4(c,saturate(_Tint.a+edge*.6+strip*.45+h*.25));}
 ENDHLSL
 }}}
