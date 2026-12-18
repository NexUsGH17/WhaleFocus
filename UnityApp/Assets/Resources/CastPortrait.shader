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
        [HideInInspector] _Bangs ("Fringe", Float) = 0
        [HideInInspector] _QwenHair ("Cornflower hair", Float) = 0
        [HideInInspector] _WhaleHair ("Blue fringe correction", Float) = 0
        [HideInInspector] _LipLine ("Lip centre, width and bend", Vector) = (0,0,0,0)
        [HideInInspector] _Expression ("Speech and blink", Vector) = (0,0,0,0)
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
        float4 _LockLeft, _LockRight;
        float _Bangs;

        // Integrate three unit tangents from the pinned root. The hanging
        // length stays constant when the ends trail a turn or lift in a gust.
        void MoveLocks(inout float4 position, inout float3 normal, float3 bind, float4 field) {
            UNITY_BRANCH if (field.w<0 || field.x+field.z<.0001) return;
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

            // The hanging locks have their own skinning joints. Only move
            // the short fringe and the free hair down the back here.
            float flutter=field.z*_Bangs;
            delta+=float3(.004*flutter, .0006*flutter*flutter, .0012*abs(flutter));
            position.xyz+=delta;

            // Rotate the highlights as the local tangent bends.
            float2 slope=lerp(lerp(float2(a.x,b.x),float2(a.y,b.y),smoothstep(.16,.50,t)),
                              float2(a.z,b.z),smoothstep(.50,.88,t))*field.x;
            slope.x+=.027*flutter;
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
            half _Day, _Desk, _Sculpt, _WhaleHair, _QwenHair;
            float4 _LipLine, _Expression;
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
                // Jewellery carries its own material code in the fourth lane.
                o.rest=a.rest;
                if(a.locks.w<0)o.rest=a.locks;
                else if(_QwenHair>.5 && a.rest.w<1.5)o.rest.w=a.locks.y;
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
                    half3 ink=half3(.043,.033,.096)+tint*.083;
                    // Keep the pupil round as the upper lid comes down. Only
                    // the visible part of the iris should catch the window.
                    half closure=saturate(_Expression.y);
                    q.y=lerp(q.y,.28,closure*.84);
                    r=length(q);
                    visible*=1-smoothstep(.58,.94,closure);
                    half glow=smoothstep(-.50,.75,q.y);
                    half3 pigment=lerp(ink,tint,.27+.82*glow);
                    pigment+=glow*half3(.18,.16,.093);
                    float2 spokes=q/max(r,.05);
                    // Soft radial grain only at portrait size.
                    float2 twice=2*spokes.x*spokes.yx-float2(0,1);
                    float2 four=2*twice.x*twice.yx-float2(0,1);
                    float2 eight=2*four.x*four.yx-float2(0,1);
                    half stria=eight.x*(.042+.065*eight.y)*(1-smoothstep(.074,.23,res));
                    pigment+=stria*smoothstep(.30,.63,r);
                    pigment=lerp(pigment,ink,smoothstep(.70,1.05,r)*.90);
                    float d=length((q+float2(0,.044))*float2(1.13,.84));
                    pigment=lerp(ink*.74,pigment,smoothstep(.24,.32,d));
                    pigment+=tint*.092*(1-smoothstep(.02,.10,abs(d-.335)));
                    pigment*=1-.18*(1-smoothstep(-.68,-.17,q.y));
                    half crescent=(1-smoothstep(.03,.22,abs(r-.665)))*smoothstep(.32,.71,q.y);
                    pigment+=half3(.21,.209,.164)*crescent;
                    // Two window reflections. Filter out the small one first.
                    float2 sun=q+float2(.183,.397)+float2(.086,.047)*view.xy;
                    float aa=min(res,.24)*.55;
                    half gleam=1-smoothstep(.136-aa,.188+aa,length(sun));
                    half glint=1-smoothstep(.046-aa,.095+aa,length(q-float2(.384,.31)));
                    pigment=lerp(pigment,half3(1,1,.995),max(gleam,glint*.85));
                    half lightLine=1-smoothstep(.024,.086+aa,abs(r-.735));
                    pigment+=half3(.18,.20,.25)*lightLine*smoothstep(.18,.70,q.y);
                    result=lerp(original,pigment,visible*.90);
                }
                return result;
            }

            // Lip geometry moves with the jaw. Paint the dark recess and
            // tongue between the two curves in the undeformed face projection.
            half3 Lips(half3 base,float2 pixel,half3 light,half face) {
                float2 p=pixel-_LipLine.xy;
                float aa=clamp(.54*fwidth(p.y),.32,2.25);
                float width=_LipLine.z;
                UNITY_BRANCH if(width>0 && face>.02 && abs(p.x)<width+4 && abs(p.y)<16){
                    float x=p.x/width;
                    float taper=saturate(1-x*x);
                    float y=p.y+_LipLine.w*x*x;
                    half open=saturate(_Expression.x);
                    float bottom=(.58+7.7*open)*taper;
                    float top=-(.60+1.65*open)*taper;
                    float dist=max(max(y-bottom,top-y),abs(p.x)-width);
                    half cover=1-smoothstep(-aa,aa,dist);
                    half height=saturate((y-top)/max(.4,bottom-top));
                    half3 inside=lerp(half3(.32,.086,.137),half3(.67,.223,.275),height);
                    half tongue=smoothstep(.46,.68,height-.34*x*x)*smoothstep(.14,.62,open);
                    inside=lerp(inside,half3(.965,.515,.543),tongue*.87);
                    half3 lipColor=lerp(half3(.58,.28,.299),inside,smoothstep(.02,.36,open));
                    base=lerp(base,lipColor*light,cover*face*(.58+.42*open));
                    float gleam=(y-bottom-1.9);
                    half catchLight=(1-smoothstep(.32,1.29+aa,abs(gleam)))*saturate(1-6*x*x);
                    base+=half3(.062,.038,.036)*catchLight*face;
                }
                return base;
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
                half4 atlas=tex2D(_MainTex,i.uv);
                half3 paint=atlas.rgb;
                // WFC1 portraits reserve the upper half of alpha for a strand
                // mask. Plain RGB imports, clothing and hand palettes use 1.
                half fibers=saturate((1-atlas.a)*2)*saturate(_Sculpt);
                half3 low=tex2Dbias(_MainTex,float4(i.uv,0,1.22)).rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    paint=LinearToGammaSpace(paint);
                    low=LinearToGammaSpace(low);
                #endif
                // The masks travel with the skinned mesh, including the eyelids.
                half face=i.mask.x, hair=fibers, eyes=i.mask.z;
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
                // Qwen's white cloth was projected into the blue ringlets.
                // Recover the cool local pigment but retain the light/dark
                // strand pattern. The hat, pendant and eyes share this atlas.
                if(_QwenHair>.5){
                    float3 b=i.rest.xyz;
                    float x=abs(b.x);
                    half outer=smoothstep(.133,.183,x)*smoothstep(-.016,.061,-b.z);
                    half back=smoothstep(.092,.137,-b.z)*smoothstep(.056,.148,x);
                    half behind=max(outer,back)*smoothstep(.60,.70,b.y)*(1-smoothstep(1.177,1.225,b.y));
                    half front=smoothstep(.18,.69,i.rest.w);
                    half blue=smoothstep(.012,.093,paint.b-paint.r);
                    half fall=smoothstep(.139,.172,x)*smoothstep(.92,1.02,b.y)*(1-smoothstep(-.060,-.043,b.z));
                    half temple=smoothstep(.09,.102,x)*(1-smoothstep(.132,.140,x))
                        *smoothstep(1.16,1.198,b.y)*(1-smoothstep(1.293,1.304,b.y))*(1-smoothstep(.037,.051,b.z));
                    half area=max(max(behind,max(temple,fall)),max(front,max(fibers,blue*smoothstep(1.151,1.235,b.y))));
                    half hatBow=smoothstep(.073,.095,b.x)*smoothstep(1.299,1.310,b.y);
                    half amount=area*(1-eyes)*(1-face)*(1-hatBow)*(1-smoothstep(1.356,1.385,b.y));
                    half pale=smoothstep(.47,.83,paint.r);
                    half flat=1-smoothstep(.16,.40,paint.b-paint.r);
                    half lum=dot(paint,half3(.24,.65,.11));
                    half3 cool=half3(.34,.47,.838)+(lum-.56)*half3(.53,.55,.41);
                    paint=lerp(paint,cool,amount*saturate(.65*pale+.9*flat));
                    hair=fibers=max(fibers,amount*.84);
                }
                if(i.rest.w<-.5){
                    paint=i.rest.xyz;
                    hair=fibers=1;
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
                // The combed texture follows the actual curls. Only the soft
                // reflected light moves with the viewer, never the pigment.
                half pale=smoothstep(.57,.92,luma);
                color*=1-fibers*pale*(.088*(1-light)+.024);
                color+=fibers*pale*half3(.03,.052,.08)*saturate(N.y);
                half turn=dot(N,normalize(V+half3(.38,.22,-.21)));
                half flank=smoothstep(.76,.991,turn);
                half crown=smoothstep(1.14,1.30,p.y);
                half shift=N.y-.45*V.y+.12*N.x-.38;
                half ribbon=(1-smoothstep(.026,.235,abs(shift)))*crown;
                half shine=(.49*ribbon+.19*flank+.32*ribbon*flank)*fibers;
                half3 reflected=lerp(half3(.44,.57,.86),half3(.88,.90,1),_Day);
                color+=shine*lerp(paint,reflected,.69)*(.127-.071*luma);
                color+=fibers*flank*(1-crown)*lerp(paint,reflected,.46)*(.027+.029*_Day);
                // Small highlights in the iris reflect the window, independent
                // of the broad cheek shading on the surrounding geometry.
                half3 jewel=Iris(paint,pixel,eyes,V);
                color+=(jewel-paint)*tint;
                color+=.14*eyes*smoothstep(.61,.94,dot(jewel,half3(.24,.65,.11)));
                float2 offset=pixel-float2((_IrisLeft.x+_IrisRight.x)*.5,(_IrisLeft.y+_IrisRight.y)*.5);
                float2 cheek=(float2(abs(offset.x),offset.y)-float2(53,23))/float2(27,13);
                half blush=face*saturate((paint.r-paint.b)*8)*saturate(1-dot(cheek,cheek));
                half skin=face*(1-hair)*smoothstep(.46,.73,luma)*(1-eyes);
                color+=blush*half3(.061,-.024,-.009);
                // Blend the soft blush into the cheeks. Keep the nose small
                // and let the shape transition with the existing room light.
                float2 rose=float2((abs(offset.x)-52)/34,(offset.y-24)/18);
                half warm=saturate(1-dot(rose,rose))*skin;
                color+=warm*warm*half3(.027,-.031,-.018);
                float2 nose=float2((pixel.x-_LipLine.x)*.235,(offset.y-31)*.32);
                half tip=saturate(1-dot(nose,nose));
                nose.y-=1.07;
                half shade=saturate(1-dot(nose,nose));
                color+=skin*(tip*half3(.059,.046,.032)-shade*half3(.029,.048,.041));
                color=Lips(color,pixel,tint,face*(1-hair));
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
