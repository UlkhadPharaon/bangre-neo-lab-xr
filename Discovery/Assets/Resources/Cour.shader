Shader "NeoXR/Cour" {
 Properties { _Surface("Grain",2D)="gray"{} }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
 Pass {
 HLSLPROGRAM
 #pragma target 3.0
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Lumiere.hlsl"
 TEXTURE2D(_Surface); SAMPLER(sampler_Surface);
 #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
 struct Input {float3 p:POSITION; half3 n:NORMAL; half4 c:COLOR;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct Output {float4 p:SV_POSITION;half4 base:COLOR;half3 n:TEXCOORD0;half3 eye:TEXCOORD1;float2 uv:TEXCOORD2;float3 local:TEXCOORD3;};
 Output vert(Input v){
    UNITY_SETUP_INSTANCE_ID(v);
    Output o;
    float3 world=TransformObjectToWorld(v.p);
    o.p=TransformWorldToHClip(world);
    o.eye=GetWorldSpaceNormalizeViewDir(world);
    o.n=TransformObjectToWorldNormal(v.n);
    o.base=half4(SRGBToLinear(v.c.rgb),v.c.a);
    o.uv=v.uv;
    o.local=v.p;
    return o;
 }
 half4 frag(Output i):SV_Target {
    half id=round(i.base.a*255);
    half3 n=normalize(i.n),v=normalize(i.eye);
    half4 tex=SAMPLE_TEXTURE2D(_Surface,sampler_Surface,i.uv);
    half3 albedo=i.base.rgb;
    if(id==6){
        // Haze and distant ridges are evaluated on the outer glazing, behind the 3D garden.
        float x=i.local.x, h=i.local.y;
        half sun=exp2(-.9*abs(x+.59)-1.38*abs(h-.39));
        half3 sky=lerp(half3(.432,.223,.141),half3(.018,.065,.142),smoothstep(.14,2.1,h));
        sky+=sun*half3(.38,.218,.08);
        half ridge=.34+.13*sin(3.2*x)+.06*sin(8.7*x+.25)+.011*sin(36*x);
        sky=lerp(half3(.143,.111,.141)+sun*.095,sky,smoothstep(ridge-.04,ridge+.02,h));
        ridge=.09+.092*sin(4.46*x+.84)+.019*sin(17*x)+.017*sin(49*x);
        sky=lerp(half3(.035,.059,.081),sky,smoothstep(ridge-.02,ridge+.01,h));
        return half4(sky,1);
    }
    if(id==4)return half4(albedo*.99,1);
    half wood=id==1,clay=id==2,metal=id==3;
    half grain=wood*(tex.r-.23)*1.71+clay*(tex.b-.22)*.87+metal*(tex.g-.22)*.36;
    albedo*=1+grain;
    half3 rgb=atelierLight(albedo,n,v,.48-.21*metal+.17*clay,metal*.86);
    if(i.local.z>3.7){
        half sconce=exp2(-5*abs(i.local.y-.35)-2.9*abs(abs(i.local.x)-.79));
        rgb=rgb*.34+albedo*sconce*half3(1.28,.77,.35);
    }
    // Honed, cool stone with a warm reflected light well and an inlaid edge.
    if(i.local.y>.918 && i.local.y<1.01 && abs(i.local.z)<.576 && id==0 && albedo.r>.8){
        float2 x=i.local.xz;
        half3 stone=lerp(half3(.092,.128,.155),half3(.27,.31,.324),tex.b);
        half vein=smoothstep(.945,.998,sin(x.x*6+x.y*12+tex.b*12+tex.r*.85));
        stone+=vein*.024;
        half r=length(x*float2(.7,1));
        rgb=atelierLight(stone,n,v,.35,.09)*(.68+.61*saturate(1-r));
        rgb+=half3(.23,.137,.059)*smoothstep(.4,.65,x.x-x.y*1.8)*saturate(.96-r*.66);
        half d=min(length((x-float2(-.86,.09))*float2(3.16,4.56)),length((x-float2(.445,-.13))*5.9));
        d=min(d,length((x-float2(.83,-.05))*float2(2.89,6.1)));
        d=min(d,length((x-float2(0,-.07))*3.1));
        rgb*=.16+.84*smoothstep(.51,1.35,d);
        rgb+=half3(.0,.086,.106)*exp2(-34*abs(length(x+float2(0,.07))-.32));
        half edgeDistance=abs(abs(x.y)-.499);
        rgb=lerp(rgb,half3(.69,.367,.14),.88*(1-smoothstep(.001,.005,edgeDistance)));
    }
    return half4(rgb,1);
 }
 ENDHLSL
 }
 }
}

