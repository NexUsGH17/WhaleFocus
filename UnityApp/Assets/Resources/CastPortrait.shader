Shader "WhaleFocus/Portrait"
{
    Properties
    {
        _MainTex ("Paint", 2D) = "white" {}
        _EmissionColor ("Room bounce", Color) = (.13,.12,.14,1)
        _Day ("Window light", Range(0,1)) = .5
        _Sculpt ("Scan detail", Float) = 0
        _Desk ("Monitor", Range(0,1)) = 0
        [HideInInspector] _LockLeft ("Left locks", Vector) = (0,0,0,0)
        [HideInInspector] _LockRight ("Right locks", Vector) = (0,0,0,0)
        [HideInInspector] _LockFront ("Curls and fringe", Vector) = (0,0,0,0)
        [HideInInspector] _WhaleHair ("Blue fringe correction", Float) = 0
        [HideInInspector] _IrisLeft ("Left iris", Vector) = (0,0,1,1)
        [HideInInspector] _IrisRight ("Right iris", Vector) = (0,0,1,1)
        [HideInInspector] _TintLeft ("Left colour", Vector) = (0,0,0,0)
        [HideInInspector] _TintRight ("Right colour", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        CGINCLUDE
        #include "UnityCG.cginc"
        float4 _LockLeft, _LockRight, _LockFront;

        // Integrate three unit tangents from the pinned root. The hanging
        // length stays constant when the ends trail a turn or lift in a gust.
        void MoveLocks(inout float4 position, inout float3 normal, float3 bind, float4 field) {
            UNITY_BRANCH if (field.x+field.y+field.z<.0001) return;
            float side=smoothstep(-.055,.055,bind.x);
            float4 driver=lerp(_LockLeft,_LockRight,side);
            float t=saturate(field.w);
            float3 links=saturate(3*t-float3(0,1,2));
            float wave=sin(29*bind.x+11*bind.z);
            float3 a=driver.xyz*(.138+.016*wave);
            float3 b=driver.w*float3(.028,.066,.092)+.016*wave*driver.xyz;
            float3 invLen=rsqrt(1+a*a+b*b);
            float3 span=links*(.214*field.x);
            float3 delta=float3(dot(span,a*invLen),dot(span,1-invLen),dot(span,b*invLen));

            // Short curls slide over the shoulders. Fringe stays close to the brow.
            float front=lerp(_LockFront.x,_LockFront.y,side);
            float drop=1-smoothstep(.93,1.195,bind.y);
            float pull=field.y*(.006+.014*drop);
            float flutter=field.z*_LockFront.z;
            delta+=float3(front*pull+.004*flutter, .15*front*front*pull+.0006*flutter*flutter,
                          .38*pull*_LockFront.w+.0012*abs(flutter));
            position.xyz+=delta;

            // Rotate the highlights as the local tangent bends.
            float2 slope=lerp(lerp(float2(a.x,b.x),float2(a.y,b.y),smoothstep(.16,.50,t)),
                              float2(a.z,b.z),smoothstep(.50,.88,t))*field.x;
            slope+=float2(.064*front*field.y+.027*flutter,.026*field.y*_LockFront.w);
            normal=normalize(normal+float3(-normal.y*slope.x,dot(normal.xz,slope),-normal.y*slope.y));
        }
        ENDCG
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            sampler2D _MainTex;
            half3 _EmissionColor;
            half _Day, _Desk, _Sculpt, _WhaleHair;
            float4 _IrisLeft, _IrisRight;
            half4 _TintLeft, _TintRight;
            struct Attributes {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float4 mask : TEXCOORD1;
                float4 rest : TEXCOORD2;
                float4 locks : TEXCOORD3;
            };
            struct Varyings {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 n : TEXCOORD1;
                float3 v : TEXCOORD2;
                half4 mask : TEXCOORD3;
                float4 rest : TEXCOORD4;
            };
            Varyings vert(Attributes a) {
                Varyings o;
                MoveLocks(a.vertex,a.normal,a.rest.xyz,a.locks);
                o.pos=UnityObjectToClipPos(a.vertex);
                o.n=UnityObjectToWorldNormal(a.normal);
                o.v=WorldSpaceViewDir(a.vertex);
                o.uv=a.uv;
                o.mask=a.mask;
                half lockWeight=saturate(a.locks.x+a.locks.y+a.locks.z);
                o.mask.y=max(o.mask.y,lockWeight);
                o.rest=a.rest;
                // Jewellery carries its own material code in the fourth lane.
                if(a.rest.w<=1.5)o.rest.w=lockWeight;
                return o;
            }
            // Ellipse coordinates use the undeformed surface. The pupil follows
            // every gaze and lid shape, even when the head is in profile.
            half3 Iris(half3 original, float2 pixel, half visibility, half3 view) {
                float which=step(150,pixel.x);
                float4 ellipse=lerp(_IrisLeft,_IrisRight,which);
                float2 q=(pixel-ellipse.xy)/max(ellipse.zw,float2(1,1));
                float r=length(q);
                float res=max(length(ddx(q)),length(ddy(q)));
                half visible=visibility*(1-smoothstep(.84,1.04,r))*(1-smoothstep(.36,1.15,res));
                half3 result=original;
                UNITY_BRANCH if(visible>.001){
                    // Blend back to the scan at the lashes and the lower lid.
                    visible*=smoothstep(-.92,-.57,q.y)*(1-smoothstep(.76,1.02,q.y));
                    half3 tint=lerp(_TintLeft.rgb,_TintRight.rgb,which);
                    half3 ink=half3(.061,.044,.133)+tint*.095;
                    half glow=smoothstep(-.44,.80,q.y);
                    half3 pigment=lerp(ink,tint,.27+.82*glow);
                    pigment+=glow*half3(.18,.16,.093);
                    float2 spokes=q/max(r,.05);
                    // Soft radial grain only at portrait size.
                    float2 twice=2*spokes.x*spokes.yx-float2(0,1);
                    float2 four=2*twice.x*twice.yx-float2(0,1);
                    float2 eight=2*four.x*four.yx-float2(0,1);
                    half stria=eight.x*(.028+.039*eight.y)*(1-smoothstep(.065,.18,res));
                    pigment+=stria*smoothstep(.30,.63,r);
                    pigment=lerp(pigment,ink,smoothstep(.70,1.05,r)*.90);
                    float d=length((q+float2(0,.044))*float2(1.13,.84));
                    pigment=lerp(ink*.82,pigment,smoothstep(.21,.34,d));
                    half crescent=(1-smoothstep(.03,.22,abs(r-.665)))*smoothstep(.32,.71,q.y);
                    pigment+=half3(.21,.209,.164)*crescent;
                    // Two window reflections. Filter out the small one first.
                    float2 sun=q+float2(.185,.422)+float2(.055,.038)*view.xy;
                    float aa=min(res,.24)*.55;
                    half gleam=1-smoothstep(.136-aa,.188+aa,length(sun));
                    half glint=1-smoothstep(.046-aa,.095+aa,length(q-float2(.384,.31)));
                    pigment=lerp(pigment,half3(1,1,.995),max(gleam,glint*.85));
                    result=lerp(original,pigment,visible*.78);
                }
                return result;
            }

            // A strand field tied to the crown, independent of the texture
            // islands. Attenuate before a strand becomes smaller than a pixel.
            half Locks(float3 p) {
                float fall=saturate((1.35-p.y)*4.6);
                float3 dir=normalize(p-float3(0,1.276,-.024)+float3(0,0,.00001));
                float stream=dir.x*.144 + dir.z*.037;
                float u=lerp(stream,p.x*.73+p.z*.32+.012*sin(19*p.y+14*p.x),fall);
                float t=u*1290;
                float rate=fwidth(t);
                half result=0;
                UNITY_BRANCH if(rate<3.3){
                    half stripes=sin(t+1.5*sin(t*.092))*.52+sin(t*.55)*.33+sin(t*1.71)*.15;
                    result=stripes*(1-smoothstep(1.12,3.3,rate));
                }
                return result;
            }
            half3 Setting(half3 n,half3 v,half4 surface) {
                half metal=1-step(2.5,surface.w);
                half glass=step(2.5,surface.w)*(1-step(3.5,surface.w));
                half3 l=normalize(half3(-.55,.78,-.36));
                half3 h=normalize(l+v);
                half fres=1-saturate(dot(n,v));
                half spec=pow(saturate(dot(n,h)),40);
                half3 bounce=reflect(-v,n);
                half band=smoothstep(.25,.71,bounce.y);
                half front=saturate(dot(n,l)*.46+.54);
                half3 paint=surface.rgb*(.57+.42*front+.28*metal*band);
                paint+=glass*half3(.19,.265,.31)*saturate(-n.y+.26)*(.6+fres);
                paint+=lerp(half3(.96,.98,1),surface.rgb,metal*.74)*(.68*spec+.14*band+.23*fres*fres);
                return paint*lerp(half3(.68,.69,.80),half3(.99,.96,.98),_Day)+.025*_Desk;
            }

            half4 frag(Varyings i) : SV_Target {
                half3 N=normalize(i.n);
                half3 V=normalize(i.v);
                UNITY_BRANCH if(i.rest.w>1.5){
                    half3 setting=Setting(N,V,i.rest);
                    #ifndef UNITY_COLORSPACE_GAMMA
                        setting=GammaToLinearSpace(setting);
                    #endif
                    return half4(setting,1);
                }
                half3 paint=tex2D(_MainTex,i.uv).rgb;
                half3 low=tex2Dbias(_MainTex,float4(i.uv,0,1.22)).rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    paint=LinearToGammaSpace(paint);
                    low=LinearToGammaSpace(low);
                #endif
                // The masks travel with the skinned mesh, including the eyelids.
                half face=i.mask.x, hair=i.mask.y, eyes=i.mask.z;
                // Do not amplify salt-and-pepper transfer noise on the fringe.
                half contrast=length(paint-low);
                half clean=smoothstep(.015,.13,contrast);
                paint=saturate(paint+clamp((paint-low)*lerp(-.30,.16+.21*eyes,clean),-.025,.025));
                // Two stray pieces of the white headband baked onto the blue
                // parting and into the rear locks of the whale portrait.
                if(_WhaleHair>.5){
                    float3 b=i.rest.xyz;
                    half top=(1-smoothstep(.034,.055,abs(b.x)))*smoothstep(1.34,1.365,b.y)
                        *smoothstep(.079,.089,b.z);
                    half behind=(1-smoothstep(.062,.08,abs(b.x)))*(1-smoothstep(-.032,0,b.z))
                        *smoothstep(1.097,1.124,b.y)*(1-smoothstep(1.19,1.21,b.y));
                    paint=lerp(paint,lerp(half3(.27,.35,.63),half3(.115,.197,.432),top),
                        max(top,behind)*smoothstep(.19,.44,paint.r));
                }
                half luma=dot(paint,half3(.24,.65,.11));
                paint=lerp(luma.xxx,paint,1.04+.09*eyes);
                // Broad soft key from the table, cool fill from the window.
                half key=dot(N,half3(-.75,.64,-.16));
                half side=dot(N,half3(.28,.48,.83));
                half wrap=smoothstep(-.33,.39,key);
                half light=.29*wrap+.47*saturate(.48+.55*key)+.24*saturate(.5+.55*N.y);
                light=lerp(light,.73+.19*key,face);
                half3 tint=lerp(half3(.621,.625,.732),half3(1.075,1.039,1.022),light);
                tint*=lerp(half3(.858,.85,.95),half3(.976,.981,1),_Day);
                tint+=(_EmissionColor-half3(.132,.116,.143))*.72;
                tint+=half3(.006,.02,.034)*_Desk*wrap;
                half3 color=paint*tint;
                half grazing=1-saturate(dot(N,V));
                half edge=smoothstep(.49,.93,grazing);
                half rim=edge*saturate(.5+side)*(.049+.105*hair)*(1-face);
                // Keep enough contact tone at folds, cuffs and adjacent fingers.
                color*=1-_Sculpt*i.mask.w*half3(.22,.207,.17);
                color*=1-edge*(1-face)*(.152-.065*hair);
                color+=half3(.63,.84,1)*rim*(.66+.34*_Day);
                // Wide sheen along the crown, no sparkle on cloth or skin.
                half sheen=smoothstep(.69,.98,dot(N,normalize(V+half3(-.46,.80,.37))));
                color+=half3(.84,.91,1)*sheen*hair*(.064-.028*luma);
                half catchLight=saturate(dot(N,normalize(V+half3(-.45,.75,-.48))));
                color+=half3(1,.90,.79)*.039*pow(catchLight,12)*(1-face)*(1-hair);
                // Keep reflected bands broad on hair and matte on the uniform.
                float3 p=i.rest.xyz;
                float2 pixel=float2(150-1120*p.x,1620-1120*p.y);
                // Allow copper and blonde hair to keep the fine strands too.
                half tintHair=max(i.rest.w,1-smoothstep(.024,.094,paint.r-paint.b));
                half fibers=hair*tintHair*(1-smoothstep(.92,1.05,luma));
                // Give light and dark locks comparable separation in the shade.
                half pale=smoothstep(.57,.92,luma);
                color*=1-fibers*pale*(.077*(1-light)+.028);
                color+=fibers*pale*half3(.03,.058,.082)*saturate(N.y);
                float y=p.y+.011*sin(48*p.x+7*p.z)+.005*sin(92*p.x);
                half ribbon=(1-smoothstep(.007,.045,abs(y-1.362)))*smoothstep(.07,.48,N.y+.28);
                color*=1+fibers*(Locks(p)*.080+.093*ribbon-.024);
                color+=fibers*ribbon*half3(.032,.041,.068);
                // A softer second reflection follows the bend of the longer locks.
                half comb=dot(N,normalize(V+half3(.52,.18,-.21)));
                half glint=smoothstep(.84,.985,comb)*i.rest.w*(1-face);
                color+=glint*lerp(paint,half3(.89,.91,1),.46)*(.023+.024*_Day);
                // Small highlights in the iris reflect the window, independent
                // of the broad cheek shading on the surrounding geometry.
                half3 jewel=Iris(paint,pixel,eyes,V);
                color+=(jewel-paint)*tint;
                color+=.14*eyes*smoothstep(.61,.94,dot(jewel,half3(.24,.65,.11)));
                float2 offset=pixel-float2((_IrisLeft.x+_IrisRight.x)*.5,(_IrisLeft.y+_IrisRight.y)*.5);
                float2 cheek=(float2(abs(offset.x),offset.y)-float2(53,23))/float2(27,13);
                half blush=face*saturate((paint.r-paint.b)*8)*saturate(1-dot(cheek,cheek));
                color+=blush*half3(.046,-.017,-.004);
                // Very light contact under painted bangs and collar seams.
                half proximity=(1-smoothstep(.20,.98,abs(offset.y+8)*.037))*face;
                color*=1-.052*proximity*(1-eyes)*(1-smoothstep(.00,.21,abs(paint.r-paint.b)));
                #ifndef UNITY_COLORSPACE_GAMMA
                    color=GammaToLinearSpace(color);
                #endif
                return half4(color,1);
            }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex shadowVert
            #pragma fragment shadowFrag
            #pragma multi_compile_shadowcaster
            struct ShadowInput {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 rest : TEXCOORD2;
                float4 locks : TEXCOORD3;
            };
            struct ShadowOutput { V2F_SHADOW_CASTER; };
            ShadowOutput shadowVert(ShadowInput v) {
                ShadowOutput o;
                MoveLocks(v.vertex,v.normal,v.rest.xyz,v.locks);
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }
            float4 shadowFrag(ShadowOutput i) : SV_Target { SHADOW_CASTER_FRAGMENT(i) }
            ENDCG
        }
    }
    Fallback "Diffuse"
}
