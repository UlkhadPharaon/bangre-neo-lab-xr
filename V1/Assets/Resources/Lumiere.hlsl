#ifndef BNL_LIGHT
#define BNL_LIGHT
// Two softboxes and warm bounced light from the curved gallery. No per-eye scene copy.
half3 atelierLight(half3 base,half3 n,half3 eye,half rough,half metal) {
 half3 key=half3(-.516,.718,-.468);
 half3 refl=reflect(-eye,n);
 half nv=saturate(dot(n,eye));
 half grazing=1-nv; grazing=grazing*grazing*grazing*grazing;
 half3 f0=lerp(half3(.038,.038,.038),base,metal);
 half3 F=f0+(1-f0)*grazing*(1-rough);
 half ndl=saturate(.16+.84*dot(n,key));
 half3 diffuse=half3(.104,.137,.217)+half3(.22,.205,.183)*(.5+.5*n.y)
    +half3(.93,.754,.543)*ndl+.29*half3(.37,.76,1)*saturate(dot(n,half3(.64,.45,.62)));
 half3 sky=lerp(half3(.08,.05,.064),half3(.29,.45,.57),saturate(.5+refl.y));
 half strip=smoothstep(.95-.24*rough,.994,1-abs(refl.x+.54))*smoothstep(-.4,.3,refl.y);
 half horizon=smoothstep(.95-.35*rough,.997,1-abs(refl.y-.18));
 half glint=pow(saturate(dot(refl,key)),lerp(96,9,rough*rough));
 half3 env=sky+(strip*half3(1.38,1.22,1.06)+half3(.36,.67,.95)*horizon+glint*3.2)*(1-.88*rough);
 return diffuse*base*(1-.71*metal)+F*env;
}
#endif
