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
        [HideInInspector] _LooseHair ("Lock response", Vector) = (0,0,0,0)
        [HideInInspector] _Throat ("Collar section", Vector) = (0,0,0,0)
        [HideInInspector] _Jaw ("Chin clearance", Vector) = (0,0,0,0)
        [HideInInspector] _HairRoot ("Root pigment and height", Vector) = (0,0,0,1)
        [HideInInspector] _HairEnds ("End pigment and height", Vector) = (0,0,0,0)
        [HideInInspector] _HairStyle ("Hair palette", Float) = 0
        [HideInInspector] _QwenHair ("Cornflower hair", Float) = 0
        [HideInInspector] _WhaleHair ("Blue fringe correction", Float) = 0
        [HideInInspector] _NeutralSpeech ("Level mouth corners in speech", Range(0,1)) = 0
        [HideInInspector] _LipLine ("Lip centre, width and bend", Vector) = (0,0,0,0)
        [HideInInspector] _Expression ("Speech and blink", Vector) = (0,0,0,0)
        [HideInInspector] _LidShape ("Eyelid aperture", Vector) = (0,0,0,0)
        [HideInInspector] _LashArc ("Lash profile", Vector) = (0,0,0,0)
        [HideInInspector] _EyeSurface ("Eye surface", Vector) = (0,0,0,0)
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
        float4 _LooseHair;
        float4 _WFChair;
        // Apply the same smooth cushion limit to the visible mesh and its shadow.
        // Only the low rear locks reach this surface. The side tails can spill past it.
        void Cushion(inout float4 position, float3 bind) {
            float weight=smoothstep(.035,.096,-bind.z)*(1-smoothstep(1.04,1.19,bind.y));
            UNITY_BRANCH if(weight<=0) return;
            float3 world=mul(unity_ObjectToWorld,position).xyz;
            float2 along=world.xz-_WFChair.xy;
            float across=abs(dot(along,float2(-_WFChair.w,_WFChair.z)));
            float depth=dot(along,_WFChair.zw);
            float over=max(0,depth-.188+.044*smoothstep(.52,1.08,world.y));
            float push=weight*(1-smoothstep(.165,.269,across))*over*over/(over+.049);
            float3 delta=float3(_WFChair.z,0,_WFChair.w)*push;
            position.xyz-=mul((float3x3)unity_WorldToObject,delta);
        }

        // Integrate three unit tangents from the pinned root. The hanging
        // length stays constant when the ends trail a turn or lift in a gust.
        void MoveLocks(inout float4 position, inout float3 normal, float3 bind, float4 field) {
            UNITY_BRANCH if (field.w<0 || field.x+field.z<.0001) return;
            float side=smoothstep(-.055,.055,bind.x);
            float4 driver=lerp(_LockLeft,_LockRight,side);
            float t=saturate(field.w);
            float3 links=saturate(3*t-float3(0,1,2));
            float wave=sin(29*bind.x+11*bind.z);
            // Generated strands carry a continuous, signed release in a
            // spare lane. The welded surface keeps its original nonnegative
            // side-lock mask. One value per cross section avoids shearing.
            float loose=field.y<0 ? field.y+2 : 0;
            float drift=loose*(_LooseHair.y+loose*_LooseHair.z);
            float3 a=driver.xyz*(.164+.022*wave);
            a+=float3(.032,.101,.151)*drift;
            // Stagger the response along the length, with zero motion at the roots.
            a.yz+=float2(driver.x-driver.y,driver.y-driver.z)*wave*.024;
            float3 b=driver.w*float3(.028,.066,.092)+.016*wave*driver.xyz;
            b+=float3(.020,.053,.074)*loose*(_LooseHair.w+.58*_LooseHair.z);
            float3 invLen=rsqrt(1+a*a+b*b);
            float3 span=links*(.214*field.x);
            float3 delta=float3(dot(span,a*invLen),dot(span,1-invLen),dot(span,b*invLen));

            // The hanging locks have their own skinning joints. Only move
            // the short fringe and the free hair down the back here.
            float flick=loose*(_LooseHair.x+.6*loose*_LooseHair.w);
            float flutter=field.z*(_Bangs*(1+.24*wave)+1.32*flick);
            delta.x+=field.z*(.0026*flutter+.0032*drift);
            delta.z+=field.z*(.003*abs(flick)+.0025*abs(drift));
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
            float4 _WFTaskLight, _WFWindow;
            half3 _WFSkyTint;
            half3 _EmissionColor;
            half _Day, _Desk, _Sculpt, _WhaleHair, _QwenHair;
            half _NeutralSpeech, _HairStyle;
            float4 _HairRoot, _HairEnds, _Throat, _Jaw;
            float4 _LipLine, _Expression;
            float4 _IrisLeft, _IrisRight;
            float4 _LidShape, _LashArc, _EyeSurface;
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
                float3 world : TEXCOORD5;
            };
            Varyings vert(Attributes a) {
                Varyings o;
                MoveLocks(a.vertex,a.normal,a.rest.xyz,a.locks);
                Cushion(a.vertex,a.rest.xyz);
                o.world=mul(unity_ObjectToWorld,a.vertex).xyz;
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
                    q+=_Expression.zw*float2(.108,.073)*(1-closure)*(1-smoothstep(.32,.94,r));
                    q.y=lerp(q.y,.28,closure*.84);
                    r=length(q);
                    visible*=1-smoothstep(.58,.94,closure);
                    half glow=smoothstep(-.50,.75,q.y);
                    half3 pigment=lerp(ink,tint,.22+.76*glow);
                    pigment+=glow*half3(.16,.145,.114);
                    half2 horizon=float2(q.x, q.y+.25-.18*q.x*q.x);
                    half skylight=(1-smoothstep(.09,.34,abs(horizon.y)))*smoothstep(.14,.73,abs(q.x));
                    pigment+=half3(.105,.113,.159)*skylight;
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
                    pigment+=half3(.135,.151,.134)*crescent;
                    // Two window reflections. Filter out the small one first.
                    float2 sun=q+float2(.248,.357)+float2(.086,.047)*view.xy;
                    float aa=min(res,.24)*.55;
                    half gleam=1-smoothstep(.136-aa,.188+aa,length(sun));
                    half glint=1-smoothstep(.046-aa,.095+aa,length(q-float2(.384,.31)));
                    pigment=lerp(pigment,half3(1,1,.995),max(gleam,glint*.85));
                    half lightLine=1-smoothstep(.024,.086+aa,abs(r-.735));
                    pigment+=half3(.125,.14,.166)*lightLine*smoothstep(.18,.70,q.y);
                    result=lerp(original,pigment,visible*.965);
                    // Clean up little flecks of iris colour caught on a closed lid.
                    half shut=smoothstep(.77,.975,closure)*visibility;
                    half3 lash=half3(.076,.044,.088)+tint*.084;
                    result=lerp(result,lash,shut*(1-smoothstep(.74,.98,r)));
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
                    half open=saturate(_Expression.x);
                    float neutral=_NeutralSpeech*open;
                    width+=neutral;
                    float x=p.x/width;
                    float taper=saturate(1-x*x);
                    float y=p.y+_LipLine.w*x*x;
                    // Keep the corners level with the moving midpoint of
                    // the lips. Round the aperture as the jaw opens.
                    y-=2.85*neutral*(1-taper);
                    taper=lerp(taper,sqrt(taper),.78*neutral);
                    float bottom=(.69+7.5*open)*taper;
                    float top=-(.71+1.8*open)*taper;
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

            // Both the forehead and the fringe carry pieces of the original
            // eyebrow. Separate them by depth in the unposed mesh (mm).
            // The curve belongs to the forehead, so moving hair can occlude it.
            half WhaleBrows(float4 rest, inout half3 paint, inout half hair, inout half fibers) {
                float x=abs(rest.x)*1000;
                float y=rest.y*1000-1275;
                float gap=rest.z*1000-(119.3-.00465*x*x);
                float t=saturate((x-21)/43);
                float arch=16.5*t*(1-t)-1.7*t-3.5*t*t*t-1.2;
                float dist=abs(y-arch);
                float aa=clamp(fwidth(y-arch)*.64+.1,.20,4.2);
                half ink=0;
                UNITY_BRANCH if(rest.w<1.5 && rest.w>-.5 && x>14 && x<74 &&
                                y> -24 && y<45 && gap> -7 && gap<36){
                    half forehead=1-smoothstep(3.6,7.5,gap);
                    half span=smoothstep(14,23,x)*(1-smoothstep(62,71,x));
                    half repair=span*smoothstep(-10,-4,y)*(1-smoothstep(20,30,y));
                    half clear=forehead*repair;
                    paint=lerp(paint,half3(.99,.947,.901),clear);
                    // Reconnect the ink-stained edges to their blue locks.
                    // Avoid a horizontal break where the pointed fringe passes
                    // the tail. Continue to the tip only on the forward layer.
                    half fade=smoothstep(-22,-14,y)*(1-smoothstep(28,43,y));
                    half dye=span*(1-forehead)*fade*(1-smoothstep(30,36,gap));
                    half3 blue=lerp(half3(.468,.51,.704),half3(.336,.408,.627),smoothstep(-4,23,y));
                    paint=lerp(paint,blue,dye*.98);
                    hair=fibers=lerp(fibers*(1-clear),1,dye);
                    float width=(.62+.385*smoothstep(.0,.34,t))*(1-smoothstep(.41,1,t));
                    ink=(1-smoothstep(width-aa,width+aa,dist))*saturate(width/aa*1.3);
                    ink*=forehead*smoothstep(0,.20,t)*(1-smoothstep(.87,1,t));
                }
                return ink;
            }

            // Neutral black enamel, silver edging and white ink share one
            // intensity response on the three pins and the two sleeve prints.
            // Preserve changes in light without tinting the marks at dusk.
            half3 FoxEnamel(half pigment,half light,half glint) {
                half gain=lerp(.83,1.0,_Day)*lerp(.88,1.02,saturate(light));
                half tone=pigment*gain+.008*_Desk+(.012+.05*pigment)*glint;
                // UiGrade adds blue in the shadows and warms bright pixels.
                // Offset that split tone here, within the Z enamel only. Match
                // the exposure range in CameraGrade and leave the gems alone.
                half exposure=lerp(1.31,.82,_Day);
                half level=tone*exposure;
                half shadow=.1*(1-saturate(level*2.5))/exposure;
                half3 neutral=half3(tone,tone,tone)+half3(.1098,0,-.0941)*shadow;
                half3 white=lerp(half3(.805,.868,1.14),half3(.862,.915,1.08),_Day);
                return neutral*lerp(half3(1,1,1),white,smoothstep(.42,.81,level));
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
                if(surface.w>4.5){
                    half shade=smoothstep(-.32,.51,dot(n,l));
                    half3 fabric=surface.rgb*(.71+.19*shade+.12*front);
                    half gleam=smoothstep(.62,.98,dot(n,h));
                    // Headwear.FoxMark carries a single neutral pigment value.
                    if(surface.w>8.5)return FoxEnamel(surface.r,front,.7*gleam+.3*spec);
                    // Black silk (CastTrim.BlackSilk) takes the brightness of
                    // the room without the blue satin lobe overpowering its dye.
                    if(surface.w>7.5){
                        half warmth=1-_Day;
                        half3 sheen=half3(.068,.066,.064)*gleam;
                        return (fabric+sheen)*lerp(half3(1,.992,1),half3(.79,.78,.79),warmth)+.018*_Desk;
                    }
                    fabric+=half3(.049,.060,.107)*gleam;
                    return fabric*lerp(half3(.68,.68,.81),half3(1,.975,1),_Day)+.018*_Desk;
                }
                half3 paint=surface.rgb*(.57+.42*front+.28*metal*band);
                paint+=glass*half3(.19,.265,.31)*saturate(-n.y+.26)*(.6+fres);
                paint+=lerp(half3(.96,.98,1),surface.rgb,metal*.74)*(.68*spec+.14*band+.23*fres*fres);
                return paint*lerp(half3(.68,.69,.80),half3(.99,.96,.98),_Day)+.025*_Desk;
            }

            // Recover pigment only on the hair side of a seam. A darker atlas
            // sample may be an ink stroke, or a strip of skin baked into a lock.
            // Require geometry as well as colour for the latter. Extra locks have
            // an explicit surface type and never sample the underlying face.
            half Groom(float4 rest,half3 raw,half mask,half face,half eyes,out half3 dye) {
                float3 p=rest.xyz;
                float x=abs(p.x),y=p.y,z=p.z;
                float fall=1-smoothstep(_HairEnds.w,_HairRoot.w,y+.014*sin(29*p.x+13*z));
                dye=lerp(_HairRoot.rgb,_HairEnds.rgb,fall);
                if(rest.w>5.5 || rest.w<-.5)return 1;
                half rear=smoothstep(.072,.124,-z);
                half crown=smoothstep(1.273,1.34,y);
                half side=smoothstep(.105,.155,x);
                half zone=saturate(rear+crown+side*smoothstep(1.055,1.17,y));
                half area=mask;
                half frontLock=0;
                half style=_HairStyle;
                half lum=dot(raw,half3(.24,.65,.11));
                if(style==1 || style==2){
                    // Silver hair: exclude the ears, flower, headband and bows.
                    half dome=(1-smoothstep(.076,.101,x))*smoothstep(.089,.101,z)
                        *smoothstep(style==1?1.24:1.255,style==1?1.27:1.287,y);
                    area=max(area,dome*(1-smoothstep(.04,.16,raw.r-raw.b)));
                    half cap=smoothstep(.042,.081,-z)*smoothstep(1.05,1.13,y);
                    area=max(area,cap*smoothstep(.42,.67,raw.b));
                    frontLock=dome*smoothstep(.35,.72,raw.b);
                    if(style==2){
                        half fringe=smoothstep(.082,.097,z)*(1-smoothstep(.020,.036,x))*smoothstep(1.266,1.282,y);
                        area=max(area,fringe);
                        frontLock=max(frontLock,fringe);
                        half temple=smoothstep(.043,.078,p.x)*(1-smoothstep(.099,.12,x))*smoothstep(1.28,1.353,y);
                        area=max(area,temple*smoothstep(-.015,.011,z)*(1-smoothstep(1.375,1.399,y)));
                    }
                    if(style==1){
                        half temple=smoothstep(.074,.101,p.x)*(1-smoothstep(.119,.141,x))
                            *smoothstep(1.251,1.279,y)*(1-smoothstep(1.31,1.34,y));
                        area=max(area,temple*(1-smoothstep(.04,.13,raw.r-raw.b)));
                        area*=1-smoothstep(.065,.083,-p.x)*smoothstep(.012,.05,z)*smoothstep(1.211,1.25,y);
                    }
                    else area*=1-smoothstep(.057,.107,-p.x)*smoothstep(.001,.054,z)*smoothstep(1.288,1.33,y);
                }else if(style==3){
                    // Ink in the parting is much redder than the copper locks.
                    half copper=smoothstep(.14,.26,raw.r-raw.b)*smoothstep(.13,.31,raw.r-raw.g);
                    half petals=smoothstep(.057,.074,-p.x)*smoothstep(.015,.052,z)*smoothstep(1.233,1.27,y);
                    half cheek=smoothstep(.059,.068,-p.x)*(1-smoothstep(.089,.098,-p.x))
                        *smoothstep(.063,.076,z)*smoothstep(1.246,1.264,y)*(1-smoothstep(1.285,1.301,y));
                    frontLock=cheek;
                    area=max(cheek,max(area,zone*copper*smoothstep(.83,1.00,y))*(1-petals));
                }else if(style==4){
                    // GLM's light ear fur and the white ties are intentional.
                    half outer=smoothstep(.090,.124,x)*smoothstep(.020,.051,-z);
                    half locks=max(rear,outer)*smoothstep(.69,.81,y)*(1-smoothstep(1.32,1.36,y));
                    half streak=smoothstep(.101,.116,p.x)*(1-smoothstep(.005,.028,z))
                        *smoothstep(1.20,1.26,y)*(1-smoothstep(1.32,1.35,y));
                    half dome=smoothstep(.027,.056,-z)*(1-smoothstep(.115,.135,x))*smoothstep(1.288,1.34,y);
                    area=max(area,max(max(dome,locks)*(1-smoothstep(.34,.56,lum)),streak));
                }else if(style==5){
                    half beyond=max(rear,side*(1-smoothstep(-.082,-.044,z)));
                    float brim=y+.36*p.x;
                    half cap=smoothstep(.043,.067,-z)*(1-smoothstep(1.401,1.418,brim))*(1-smoothstep(.089,.115,x));
                    half fringe=smoothstep(.115,.128,z)*(1-smoothstep(.043,.067,x))*smoothstep(1.256,1.28,y);
                    half tip=smoothstep(.109,.117,z)*smoothstep(1.275,1.283,y)
                        *smoothstep(.031,.041,p.x)*(1-smoothstep(.050,.060,p.x));
                    // Stop at the parting. The tilted hat sits directly above
                    // the short strand and shares its depth and lateral extent.
                    fringe=max(fringe,tip)*(1-smoothstep(1.326,1.345,y));
                    half outside=smoothstep(.130,.143,x)*smoothstep(.038,.05,-z);
                    beyond=max(beyond,outside);
                    half roots=max(cap,fringe)*smoothstep(1.17,1.21,y);
                    frontLock=fringe;
                    half plait=smoothstep(.060,.083,-p.x)*smoothstep(.013,.047,z)*smoothstep(1.144,1.175,y)
                        *(1-smoothstep(1.224,1.256,y));
                    area=max(max(area,roots),max(plait,beyond*smoothstep(.71,.87,y)*(1-smoothstep(1.27,1.32,y))));
                }else if(style==6){
                    // Retain the pink ear lining and the gold stars.
                    half purple=smoothstep(.08,.19,raw.b-raw.g)*smoothstep(.02,.14,raw.b-raw.r);
                    half cap=smoothstep(1.25,1.305,y)*(1-smoothstep(.088,.125,x))*smoothstep(.05,.10,z);
                    half bun=smoothstep(.10,.145,x)*smoothstep(1.215,1.27,y)*(1-smoothstep(1.312,1.36,y));
                    half tip=smoothstep(.063,.076,x)*smoothstep(.043,.073,z)*
                        smoothstep(1.171,1.186,y)*(1-smoothstep(1.241,1.272,y));
                    frontLock=max(cap,tip);
                    area=max(area,max(cap,tip));
                    area=max(area,max(bun,zone)*purple*smoothstep(.76,.93,y));
                }else if(style==7){
                    // Grok's twin tails pass behind the arms. A flesh-coloured
                    // patch on the rear of the right curl is part of the scan.
                    half tail=smoothstep(.109,.15,x)*smoothstep(.012,.051,-z)
                        *smoothstep(.66,.74,y)*(1-smoothstep(1.162,1.196,y));
                    half part=smoothstep(1.226,1.253,y)*smoothstep(.05,.078,z)
                        *(1-smoothstep(.075,.092,x))*(1-smoothstep(1.324,1.352,y));
                    half tip=smoothstep(.087,.093,z)*smoothstep(1.187,1.198,y)*(1-smoothstep(.034,.046,x));
                    frontLock=tip;
                    area=max(area,max(tip,max(tail,part)*smoothstep(.15,.37,raw.r)));
                }
                return smoothstep(.065,.82,area)*(1-eyes)*(1-face*.94*(1-frontLock));
            }

            // A texel range is in the 4096px source atlas, before the sampled
            // mip level. A UV island can touch another part of the face at a
            // seam, so also restrict the retouch to the unposed forehead.
            half Brush(float2 texel,float2 a,float2 b,float radius) {
                float2 v=b-a;
                float t=saturate(dot(texel-a,v)/dot(v,v));
                return 1-smoothstep(radius*.62,radius,length(texel-(a+t*v)));
            }

            // Erase only the old painted shadow of a bang now covered by
            // moving geometry. Preserve the actual bangs and the eyelids.
            half UnderFringe(float3 p,float2 uv,half eyes) {
                if(p.z<.059 || p.y<1.181 || abs(p.x)>.081)return 0;
                float2 t=uv*4096;
                half opacity=0;
                if(_HairStyle==1){
                    opacity=Brush(t,float2(4066,519),float2(4033,489),16);
                    opacity=max(opacity,Brush(t,float2(3204,2905),float2(3186,2887),12));
                    opacity=max(opacity,Brush(t,float2(1102,3824),float2(1107,3822),9));
                    opacity=max(opacity,Brush(t,float2(3710,1344),float2(3714,1339),14));
                    // The bridge spans several islands, all behind the raised lock.
                    half bridge=(1-smoothstep(.013,.019,abs(p.x)))*smoothstep(1.227,1.236,p.y)
                        *(1-smoothstep(1.249,1.275,p.y))*(1-smoothstep(.089,.094,p.z));
                    opacity=max(opacity,bridge);
                }else if(_HairStyle==2){
                    opacity=Brush(t,float2(2837,3528),float2(2811,3558),13);
                    opacity=max(opacity,Brush(t,float2(3541,3),float2(3542,9),9));
                }else if(_HairStyle==3){
                    opacity=Brush(t,float2(3343,674),float2(3391,656),16);
                    opacity=max(opacity,Brush(t,float2(3860,1796),float2(3867,1807),9));
                    opacity=max(opacity,Brush(t,float2(3624,3885),float2(3625,3881),9));
                }else if(_HairStyle==4){
                    opacity=Brush(t,float2(3710,3432),float2(3754,3408),15);
                    opacity*=1-smoothstep(1.291,1.298,p.y);
                }else if(_HairStyle==5){
                    opacity=Brush(t,float2(3285,3746),float2(3296,3737),16);
                    float endOfBrow=smoothstep(1.304,1.310,p.y);
                    opacity*=smoothstep(1.297,1.303,p.y)*(1-smoothstep(.015,.019,-p.x-.009*endOfBrow));
                    opacity=max(opacity,Brush(t,float2(3254,3717),float2(3262,3711),10));
                }else if(_HairStyle==6){
                    opacity=Brush(t,float2(4050,458),float2(4046,455),9);
                    opacity=max(opacity,Brush(t,float2(3667,1129),float2(3669,1125),8));
                }
                return opacity*(1-smoothstep(.075,.39,eyes));
            }

            half3 HairPigment(half3 paint,half3 dye,half weight) {
                half3 l=half3(.24,.65,.11);
                half expected=dot(dye,l);
                half value=dot(paint,l);
                half delta=clamp(value-expected,-.32,.22);
                half silver=1-smoothstep(2,3,_HairStyle);
                half3 pigment=dye*(.952+delta*(.65-.23*silver));
                half variation=saturate(1-2.95*abs(value-expected));
                half accord=1-smoothstep(.09,.43,length(paint-dye));
                pigment=lerp(pigment,paint,(.26+.35*variation)*accord);
                if(_HairStyle==8)weight*=.27;
                return lerp(paint,pigment,weight);
            }

            // Widths and curves are in millimetres in the original bind pose.
            // Attaching the cord to that surface keeps it continuous across
            // the neck and shoulder UV seams, including during a head turn.
            half Cord(float dist,float radius,float aa) {
                return saturate((radius+aa-abs(dist))/(2*aa)) * min(1,radius/aa);
            }
            half3 CatCollar(half3 original,float3 p,float2 uv,half3 peach,half3 tint,
                            half key,half window,half fold) {
                float3 b=p*1000;
                float h=b.y;
                float axis=b.x+lerp(1.5,3,smoothstep(1078,1123,h));
                float x=abs(axis);
                float w=clamp(.57*(abs(ddx(h))+abs(ddy(h))+.48*fwidth(x)),.16,2.7);
                // Restrict the outside corners to the bodice and shoulder islands.
                // The long sidelocks pass in front of the straps at this height.
                float2 texel=uv*4096;
                half panel=step(2544,texel.x)*step(texel.x,2823)*step(1720,texel.y)*step(texel.y,2066);
                panel=max(panel,step(3234,texel.x)*step(texel.x,3388)*step(2543,texel.y)*step(texel.y,2703));
                // A curl wraps into the same UV rectangle in front of the shoulder.
                half shoulderPatch=step(1186,texel.x)*step(texel.x,1470)*step(2865,texel.y)*step(texel.y,2984);
                panel=max(panel,shoulderPatch*step(b.z,42));
                panel=max(panel,step(3325,texel.x)*step(texel.x,3395)*step(2699,texel.y)*step(texel.y,2760));
                panel=max(panel,step(3398,texel.x)*step(texel.x,3535)*step(3424,texel.y)*step(texel.y,3465));
                float span=lerp(54,35,smoothstep(1111,1155,h))+19*smoothstep(1152,1173,h);
                half inside=1-smoothstep(span-2,span+2,x);
                half area=max(inside,panel*(1-smoothstep(78,92,x)));
                area*=smoothstep(-29,-19,b.z)*smoothstep(953,970,h);
                // The jaw shadow in the source atlas contains a purple patch
                // from the left curl. Its UV island continues up the cheek.
                half chin=step(3175,texel.x)*step(texel.x,3332)*step(90,texel.y)*step(texel.y,259);
                half jaw=max(1-smoothstep(30,42,x),chin*(1-smoothstep(46,57,x)));
                half neck=max(1-smoothstep(1150,1164,h),jaw);
                area*=neck*(1-smoothstep(1187,1199,h))*smoothstep(-10,4,b.z+21*(1-smoothstep(1130,1161,h)));
                // Stop at the underside of the jaw. Mouth and expression
                // paint are on the projecting front of the face.
                area*=1-smoothstep(58,80,b.z)*smoothstep(1152,1166,h);
                float throat=1129+.78*x+4.3*smoothstep(0,14,x)-2.3*smoothstep(16,29,x);
                throat+=smoothstep(19,30,x)*3.5;
                float top=(h-throat)*.78;
                float base=(h-1087-.43*x-.007*x*x)*.78;
                float hem=(h-1080+.55*x)*.87;
                float edge=(x-39-.62*max(0,1115-h))*.86;
                float lap=min(hem,-edge);
                // Return to the original bodice below its lower row of trim.
                float bib=(h-971-1.27*x)*.62;
                area*=smoothstep(-21,-11,bib);
                half rimLight=saturate(.54+.44*key);
                half3 linen=half3(.955,.917,.968)*tint*(.99-.075*fold);
                half3 neckTone=peach*lerp(half3(.98,.93,.92),half3(.77,.65,.72),
                                    smoothstep(1131,1165,h)*(1-smoothstep(27,82,b.z)));
                neckTone*=1-.068*(1-smoothstep(0,4,top));
                half3 shoulder=peach*half3(.964,.921,.941)*(.933+.063*rimLight);
                half3 cloth=half3(.143,.119,.275)*(.81+.25*rimLight)+half3(.018,.022,.046)*window;
                cloth*=lerp(half3(.73,.73,.94),tint,.61);
                half front=smoothstep(-w,w,base);
                half3 band=cloth*lerp(1.15,.96,front);
                band+=half3(.032,.024,.062)*smoothstep(7,30,x)*(1-smoothstep(32,45,x));
                band*=1-.15*fold-.17*Cord(base-1.4,1.50,w)-.16*Cord(axis,1.65,w);
                band*=1-.08*Cord(lap-1.3,1.25,w);
                half3 field=lerp(linen,shoulder,smoothstep(-w,w,edge));
                field=lerp(field,band,smoothstep(-w,w,lap));
                field=lerp(cloth*(.94+.15*rimLight),field,smoothstep(-w,w,bib));
                field=lerp(field,neckTone,smoothstep(-w,w,top));
                // Rolled gold on the V, a narrow contrasting inset below it,
                // and a single stitched border on the crossing straps.
                half border=1-smoothstep(36,43,x);
                half lapel=smoothstep(-1.4,2,lap);
                float v=top+1.05;
                float strap=lap-2.3;
                half seam=border*Cord(v,1.06,w);
                half ring=lapel*Cord(base,.92,w);
                half strapLine=Cord(strap,.79,w)*smoothstep(12,21,x);
                half narrow=max(border*Cord(v+2.7,.29,w),lapel*Cord(base+2.32,.30,w));
                half lower=1-smoothstep(1109,1115,h);
                half piping=Cord(bib+3.3,.82,w);
                narrow=max(narrow,Cord(bib+5.6,.34,w));
                half thread=max(max(seam,ring),max(strapLine*lower,piping));
                half glint=max(max(Cord(v-.31,.34,w)*border,Cord(base-.34,.38,w)*lapel),
                                 Cord(strap-.21,.27,w)*smoothstep(12,21,x));
                glint=max(glint,Cord(bib+3.04,.35,w));
                half3 gold=half3(.92,.677,.46)*(.78+.22*rimLight)+glint*half3(.23,.30,.32);
                gold*=lerp(half3(.73,.71,.84),half3(1,.986,1),_Day);
                half lid=1-smoothstep(.0,1.2,top);
                field*=1-.19*max(Cord(lap,.87,w)*lower,seam)-.17*Cord(bib,.95,w);
                field=lerp(field,half3(.61,.53,.92)*(.71+.23*rimLight),narrow*.51*lid);
                field=lerp(field,gold,thread*lid);
                return lerp(original,field,area);
            }

            // Gemini's ears and earrings use separate islands from the cheeks.
            // Mirror the fold in head space, including the asymmetric ear tilt.
            half3 CatEars(half3 color,float3 b,half key,half window) {
                float h=b.y;
                float x=abs(b.x+4.5);
                half day=lerp(.75,1,_Day);
                half3 violet=lerp(half3(.265,.216,.542),half3(.58,.52,.89),smoothstep(1164,1439,h));
                violet*=.87+.16*key+.07*window;
                half3 lighting=half3(day,day,lerp(.85,1,_Day));
                half3 result=color;
                if(h<1330){
                    // Remove the scan's second, painted pendant behind the physical drop.
                    half pendant=smoothstep(79,91,x)*(1-smoothstep(125,140,x))*smoothstep(1150,1171,h)
                        *(1-smoothstep(1225,1240,h))*smoothstep(-20,0,b.z)*(1-smoothstep(38,61,b.z));
                    half clipMark=smoothstep(95,111,x)*smoothstep(1255,1276,h)*(1-smoothstep(1316,1329,h))
                        *smoothstep(-33,-14,b.z)*(1-smoothstep(8,30,b.z));
                    half3 fiber=violet*(.98+.075*cos(.42*x+.07*h))+.052;
                    result=lerp(color,fiber*lighting,max(pendant,clipMark));
                }
                float y=h-(b.x<0?4:0);
                float z=b.z-(b.x<0?12:0);
                half ear=smoothstep(73,86,x)*smoothstep(1332,1356,y)*smoothstep(-7,8,z)*(1-smoothstep(42,53,z));
                float w=clamp(.6*max(fwidth(x),fwidth(y)),.25,2.6);
                // Triangular inner lining with a rolled indigo binding.
                float outside=130.5+.19*(y-1352)-x;
                float inner=(1431-y-.78*(148-x))*.78;
                float base=(y-1349+.56*(x-128))*.78;
                float border=min(min(inner,outside),base);
                half3 edge=violet*lerp(.70,1.06,smoothstep(0,14,-border));
                edge+=half3(.11,.075,.10)*Cord(border+3.6,1.25,w);
                half3 coral=lerp(half3(.72,.347,.474),half3(1,.731,.768),(1-smoothstep(1355,1425,y)));
                coral*=.80+.20*smoothstep(0,10,border);
                // Three tapering tufts. Keep the base inside the triangular rim.
                float t=y-1350;
                float u=x-116-.18*t+2*sin(t*.125);
                float crown=16+14*exp2(-.021*(u+5)*(u+5))+8*exp2(-.048*(u-9)*(u-9));
                float tuft=min((crown-t)*.68,21-abs(u)-.092*t);
                float tuftEdge=min(tuft,border-1.9);
                half3 fluff=lerp(half3(.899,.722,.851),half3(1,.948,.941),smoothstep(5,38,t));
                fluff-=.1*Cord(tuftEdge,.64,w)+.067*Cord(u-.18*t+1,.9,w)*smoothstep(3,32,t);
                coral=lerp(coral,fluff,smoothstep(-w,w,tuftEdge)*.75);
                half3 silk=lerp(edge,coral,smoothstep(-w,w,border));
                return lerp(result,silk*lighting,ear);
            }

            half3 CatDress(half3 original,float3 b,half3 peach,half key,half window,half fold,half3 N,half3 V) {
                float x=abs(b.x+1.6);
                float h=b.y;
                float w=clamp(.51*(fwidth(h)+.56*fwidth(x)),.19,2.6);
                half daylight=lerp(.72,1,_Day);
                half3 light=half3(daylight,daylight,lerp(.84,1,_Day))*(.85+.16*key+.064*window);
                half3 gold=half3(1,.759,.446)*light;
                half3 navy=half3(.154,.127,.298)*light;
                half3 shoulder=peach*half3(.967,.934,.941)*(.927+.058*key);
                // Match CatShoulder (surface 5), independent of the face atlas,
                // its cheek projection and the old baked skin shadow.
                half3 abdomen=Setting(N,V,half4(1.007,.841,.796,5));
                // The forward-facing panel catches more light than the shoulders.
                half3 skin=abdomen*lerp(half3(.846,.868,.88),half3(.87,.892,.913),_Day);
                // Only the front dress panel extends onto the lap. Leave the
                // legs and the hair behind the shoulder untouched.
                half chest=smoothstep(807,960,h);
                half panel=smoothstep(52-39*chest,85-52*chest,b.z);
                panel*=1-smoothstep(130-17*chest,153-31*chest,x);
                panel*=smoothstep(568,603,h)*(1-smoothstep(1040,1080,h));
                half cap=smoothstep(936,982,h)*(1-smoothstep(1085,1104,h))*smoothstep(84,107,x)
                          *smoothstep(-3,18,b.z)*(1-smoothstep(34,60,b.z));
                half3 source=lerp(original,shoulder,cap);
                // Continue the lining around the armhole, including the return
                // faces that turn away from the front projection.
                float lining=smoothstep(58,88,x)*(1-smoothstep(114,132,x))
                    *smoothstep(-21,6,b.z)*smoothstep(827,860,h)*(1-smoothstep(1061,1080,h));
                panel=max(panel,lining);
                float side=x-(68+.18*(h-945));
                if(h>802 && h<924)panel=max(panel,smoothstep(26,52,b.z)*smoothstep(802,829,h)*(1-smoothstep(894,924,h))*(1-smoothstep(108,125,x)));
                float armhole=(x-94+.44*(h-1038)-.085*(b.z-46))*.88;
                half bare=smoothstep(-w,w,armhole)*smoothstep(958,990,h);
                panel=max(panel,smoothstep(970,1003,h)*(1-smoothstep(1071,1100,h))*smoothstep(14,30,b.z)*(1-smoothstep(139,164,x)));
                float under=h-952+.54*x+.0018*x*x;
                float top=h-907+1.12*x;
                float belt=h-781-.36*x;
                float cut=min(-top,belt)*.74;
                half3 field=navy*(.91+.16*smoothstep(0,16,abs(side))-.12*fold);
                half3 thread=gold*(.94+.14*Cord(side-.35,.38,w));
                field*=.88+.12*smoothstep(10,41,x)+.07*exp2(-.0016*(x-52)*(x-52));
                float inset=x-1.8-.136*(h-968);
                field=lerp(field,thread,Cord(inset,.72,w)*smoothstep(960,980,h));
                field=lerp(field,thread,Cord(side,.58,w)*smoothstep(0,4,under)*.48*smoothstep(69,92,b.z));
                field=lerp(field,shoulder,bare);
                field=lerp(field,gold,Cord(armhole+1.4,.75,w)*smoothstep(977,1000,h)*(1-smoothstep(1038,1058,h)));
                // Bias-cut violet sash over the two navy tails. The original
                // has a single central clasp, not a pair of horizontal loops.
                float cutaway=under-5-.08*x;
                // Keep a continuous fabric return at the side of the bust.
                float welt=abs(cutaway-11)+.51*abs(x-77);
                field=lerp(field,thread,Cord(welt-6,.69,w)*.83);
                float lower=h-906+.76*x+.0014*x*x;
                float loop=min(-under,lower)*.78;
                float t=saturate(-under/(47+.21*x));
                half3 violet=lerp(half3(.38,.25,.62),half3(.85,.52,.88),smoothstep(0,.64,t));
                violet=lerp(violet,half3(.49,.37,.86),smoothstep(.68,1,t));
                violet*=.86+.145*smoothstep(5,27,x)+.075*cos(.118*x+.9*t)-.078*fold;
                field=lerp(field,violet*light,smoothstep(-w,w,loop));
                field=lerp(field,gold,Cord(loop-1.0,.64,w)*.73);
                float knot=min(abs(x-86),abs(h-838))+.41*max(abs(x-86),abs(h-838))-4.78;
                field=lerp(field,gold,1-smoothstep(-w,w,knot));
                field=lerp(field,lerp(half3(.72,.49,.976),half3(.60,.91,1),smoothstep(833,845,h))*light,1-smoothstep(-w,w,knot+1.9));
                // The panel follows the lower point of the bow and the V at
                // the waist; independent of the baked-on belt and star shadows.
                skin*=1-.032*(1-smoothstep(0,7,cut))-.019*smoothstep(36,76,x);
                // A short, warm crescent sits above a soft highlight. Use the
                // local skin value so it follows the same light at dusk.
                float hollow=h-830+.43*x;
                half dimple=exp2(-.164*x*x-.099*hollow*hollow);
                half lip=exp2(-.14*x*x-.202*(h-826)*(h-826));
                skin*=1-half3(.075,.105,.088)*dimple+half3(.019,.016,.015)*lip;
                field=lerp(field,skin,smoothstep(-w,w,cut));
                field=lerp(field,gold,Cord(cut+1.25,1.04,w));
                field=lerp(field,half3(.57,.487,.945)*light,Cord(cut+4.3,1.13,w)*(1-smoothstep(815,856,h)));
                // Fitted skirt with two piped pleats and a suspended link chain.
                float rib=x-78-.074*(771-h);
                half pipingFade=smoothstep(623,649,h);
                half pleat=1-smoothstep(755,788,h);
                half3 satin=lerp(navy*1.06,half3(.952,.893,.965)*light,smoothstep(.6,3.2,rib));
                satin*=.94+.105*cos(x*.095+.006*(h-677))-.09*fold;
                satin=lerp(satin,gold,Cord(rib,.94,w)*pipingFade);
                satin=lerp(satin,half3(.604,.444,.922)*light,Cord(rib+3.1,.63,w)*pipingFade);
                field=lerp(field,satin,pleat);
                float curve=(h-711-.0086*x*x)*rsqrt(1+.000392*x*x);
                float arc=x*(1+.000047*x*x);
                float link=(frac(arc/10.1+.5)-.5)*10.1;
                float d=length(float2(.56*link,curve));
                half chain=max(Cord(d-2.8,.78,w),Cord(curve,.75,w)*smoothstep(2.8,4,abs(link)));
                half stop=1-smoothstep(74,80,x);
                field*=1-.22*Cord(curve+2.2,3,w)*stop;
                field=lerp(field,gold*(1.04+.16*Cord(curve-2,.71,w)),chain*stop);
                half flounce=smoothstep(93,111,x)*(1-smoothstep(690,769,h))*smoothstep(18,66,b.z);
                field=lerp(field,half3(.959,.887,.962)*light*(.96+.135*cos((x+.2*h)*.189)),flounce);
                panel=max(panel,flounce*smoothstep(548,615,h));
                return lerp(source,field,panel);
            }

            half3 CatBack(half3 original,float3 b,half key,half window){
                float x=abs(b.x);
                float h=b.y;
                half3 light=half3(.74,.73,.83)+_Day*half3(.24,.24,.17);
                light*=.90+.14*key+.07*window;
                if(b.z< -134){
                    // The outer layer has old sleeve trim baked into the hair.
                    half layer=smoothstep(202,247,x)*(1-smoothstep(736,816,h))*smoothstep(485,609,h)
                        *(1-smoothstep(359,410,x))*smoothstep(141,180,-b.z);
                    float u=.095*x+.18*sin(.067*h)+.035*h;
                    half3 curl=lerp(half3(.389,.238,.539),half3(.823,.428,.86),.52+.35*sin(u)+.12*cos(2.1*u));
                    return lerp(original,curl*light,layer);
                }
                // On the back the centre and loops share the spine joint.
                float y=h-839;
                half mask=(1-smoothstep(72,95,x))*(1-smoothstep(41,67,abs(y)))
                          *smoothstep(26,51,-b.z)*(1-smoothstep(86,114,-b.z));
                float w=clamp(.52*(fwidth(x)+fwidth(y)),.21,2.1);
                float edge=(abs(y)-14-.347*x)*.94;
                float sweep=abs(y+.09*x)-.134*x;
                half3 ribbon=lerp(half3(.19,.132,.46),half3(.77,.335,.836),smoothstep(0,24,x));
                ribbon*=.82+.25*smoothstep(-4,12,sweep)+.11*cos(.13*y);
                ribbon=lerp(ribbon,half3(.246,.156,.578),smoothstep(-w,w,edge));
                half3 gold=half3(.99,.761,.446);
                ribbon=lerp(ribbon,gold,Cord(edge+1.2,1.0,w));
                float2 v=abs(float2(.96*b.x,y));
                float star=min(v.x,v.y)+.40*max(v.x,v.y)-12.5;
                half3 jewel=lerp(half3(.575,.388,.885),half3(.996,.738,.987),saturate(.56+.018*y+.013*b.x));
                jewel+=.19*(1-smoothstep(0,5,min(v.x,v.y)));
                ribbon=lerp(ribbon,gold,smoothstep(-w,w,-star));
                ribbon=lerp(ribbon,jewel,smoothstep(-w,w,-star-2.22));
                return lerp(original,ribbon*light,mask);
            }

            // Work in the unposed millimetre coordinates of the garment.
            // The lines cross UV seams but follow the exact skinned triangles.
            half SeamInk(float d,float aa){return 1-smoothstep(-aa,aa,d);}
            // Skin and fabric share UV islands on the imported models. Use the
            // unposed neck section even after the two bones have rotated.
            half3 Neckline(half3 source,float3 b,half3 peach,half3 light,half key,half fill,half crease){
                float x=abs(b.x-_Throat.x), z=b.z-_Throat.y;
                float r=length(float2(x,z)), radius=_Throat.z, chin=_Jaw.x;
                float side=smoothstep(1,radius,x);
                float rim=_Throat.w+side*_Jaw.z;
                if(_HairStyle==7){
                    // Follow the two upturned points of the standing collar.
                    // The neck behind the points stays uncovered.
                    rim=1104+20*smoothstep(6,30,x);
                }
                if(_HairStyle==4 || _HairStyle==2 || _HairStyle==3)
                    rim+=1.35*sin(x*.57)+.7*cos(x*.98);
                // Follow the actual sides of the throat. The flared rim
                // must never take on skin pigment under the chin.
                if(_HairStyle!=7){
                    float aperture=_HairStyle==2?21:_HairStyle==1?23:_HairStyle==3?27:_HairStyle==4?26:25;
                    rim+=smoothstep(aperture-5,aperture+5,x)*(_HairStyle==2?7.5:6.4);
                    rim+=6*smoothstep(12,23,x)*smoothstep(radius+1,radius+10,r)*(1-smoothstep(chin-5,chin+3,b.y));
                }
                float edge=b.y-rim;
                float w=clamp(.51*fwidth(edge),.35,1.36);
                float rise=smoothstep(chin-9,chin+2,b.y);
                float jaw=smoothstep(_Jaw.y-18,_Jaw.y+6,b.z)*rise;
                float inner=1-smoothstep(radius+2,radius+7,r);
                float opening=smoothstep(1.1,6.2,edge);
                if(_HairStyle==3)opening*=1-smoothstep(43,49,r)*(1-rise);
                float skin=max(jaw,smoothstep(-w,w,edge)*max(inner,opening));
                if(_HairStyle==5 || _HairStyle==1 || _HairStyle==7)skin=max(jaw,smoothstep(-w,w,edge));
                float guard=1-smoothstep(radius+5,radius+13,x);
                float top=1-smoothstep(chin+12,chin+32,b.y);
                float mask=guard*top*smoothstep(-25,-7,z)*(1-smoothstep(_Jaw.y+3,_Jaw.y+20,b.z));
                if(_HairStyle==7){
                    float wing=smoothstep(21,30,r)*smoothstep(13,30,x);
                    mask=max(mask,wing*(1-smoothstep(39,44,x))*
                        smoothstep(-38,-9,z)*(1-smoothstep(1120,1127,b.y)));
                    float jawFront=smoothstep(26,38,b.z)*smoothstep(1107,1117,b.y);
                    skin=max(jawFront,smoothstep(-w,w,edge));
                }
                float shade=1-smoothstep(_Jaw.y-12,_Jaw.y+19,b.z);
                float lateral=clamp((b.x-_Throat.x)/radius,-1,1);
                float roll=1-sqrt(saturate(1-lateral*lateral));
                half3 tone=peach*lerp(half3(.997,.978,.969),half3(.866,.79,.815),
                                    shade*(.66+.34*smoothstep(chin-21,chin+4,b.y)));
                tone*=1-shade*(.038+.127*roll+.046*lateral-.052*key+.020*(1-fill));
                tone+=half3(.033,.020,.014)*shade*saturate(.34-lateral);
                tone-=half3(.027,.029,.021)*shade*rise*(1-jaw);
                tone*=1-.057*(1-smoothstep(.1,4,edge))*(1-jaw);
                float band=(1-smoothstep(radius+11,radius+21,r))*smoothstep(-11,-3,edge)*
                           (1-smoothstep(2,10,edge));
                if(_HairStyle==1||_HairStyle==2||_HairStyle==3||_HairStyle==4||_HairStyle==8){
                    half3 linen=half3(.974,.955,.959)*light;
                    linen*=.98-.11*crease-.043*side+.036*cos(x*.83);
                    linen+=half3(.051,.054,.067)*SeamInk(abs(edge+1.8)-.67,w);
                    source=lerp(source,linen,mask*band*.89);
                }
                if(_HairStyle==1 || _HairStyle==5){
                    half3 silk=half3(.954,.935,.955)*light*(.971-.13*crease+.035*cos(.235*x));
                    float border=SeamInk(abs(edge+1.42)-1.12,w);
                    half3 pipingTone=_HairStyle==5?half3(.884,.655,.351):half3(.727,.742,.843);
                    silk=lerp(silk,pipingTone*light,border);
                    source=lerp(source,silk,mask*smoothstep(-12,-6,edge));
                }
                if(_HairStyle==7){
                    float border=b.y-1096-6*side;
                    // Stop both threads on the centre panel. The upright
                    // red lining behind it crosses the same range of heights.
                    float onFront=(1-smoothstep(18,25,x))*smoothstep(7,18,z);
                    float trim=SeamInk(abs(border)-.81,w)*onFront;
                    float edge2=SeamInk(abs(border+3.4)-.47,w)*onFront;
                    half3 satin=half3(.094,.076,.109)*light;
                    satin+=half3(.063,.037,.042)*(.44+.56*cos(.58*x));
                    satin=lerp(satin,half3(.94,.701,.422)*light,max(trim,edge2));
                    source=lerp(source,satin,mask*smoothstep(-13,-5,border));
                }
                return lerp(source,tone,skin*mask);
            }

            // Axes on the sloped, puffed shoulder. Compensate for the tilt
            // before drawing the upright glyph on the two opposing sleeves.
            half3 FoxPin(half3 fabric,float3 mm,float width,half3 lighting){
                float u=(mm.z-13)*sign(mm.x),h=mm.y-1005;
                float2 p=float2(.955*u,1.235*h+.19*(mm.z-13));
                float x=abs(p.x),y=p.y;
                half3 velvet=half3(.055,.053,.066);
                float aa=clamp(.57*width,.38,1.54);
                float bow=max(max(x-17.5+.18*abs(y-30),abs(y-27-.22*x)-2.1-.345*x),-y+20);
                half wing=smoothstep(1,13,x);
                half3 satin=velvet*(.93+.55*wing);
                satin+=half3(.148,.141,.164)*SeamInk(abs(y-27-.22*x)-.42,aa)*wing;
                satin+=half3(.175,.174,.224)*SeamInk(abs(bow+1.1)-.43,aa);
                fabric=lerp(fabric,satin,SeamInk(min(bow,length(float2(.82*x,y-26))-4.1),aa));
                float link=max(x-1.25,abs(y+29)-7.6);
                fabric=lerp(fabric,velvet,SeamInk(link,aa));
                float gem=x*1.44+abs(y+31.3);
                half3 sapphire=lerp(half3(.047,.092,.193),half3(.26,.53,.87),saturate(.52-.081*(y+31)-.058*p.x));
                sapphire+=.37*SeamInk(length(p-float2(-.82,-29.7))-.85,aa);
                fabric=lerp(fabric,lerp(velvet,sapphire,SeamInk(gem-5.2,aa)),SeamInk(gem-7.4,aa));
                float d=x+abs(y);
                half enamel=lerp(.066,.113,smoothstep(-24,21,y-.30*p.x));
                enamel=lerp(enamel,.758,SeamInk(abs(d-21.9)-.69,aa));
                float stem=max(abs(y-.902*p.x)-2.15,max(x-8.92,abs(y)-7.12));
                float bars=max(abs(abs(y)-7.1)-1.65,x-8.92);
                enamel=lerp(enamel,1.0,SeamInk(min(bars,stem),aa));
                half light=dot(lighting,half3(.2126,.7152,.0722));
                half3 badge=FoxEnamel(enamel,light,0);
                return lerp(fabric*lighting,badge,SeamInk(d-24.2,aa));
            }

            half3 FoxApron(half3 original,float3 b,half3 tint,half fold){
                // The apron crosses the knee. Continue its embroidery in arc
                // length down the front, outside the black waist tabs and trim.
                float x=b.x-3;
                float down=480-b.z;
                float fall=max(0,630-b.y);
                float along=fall-down;
                float bounds=1-smoothstep(192,207,abs(x));
                float zone=bounds*smoothstep(237,321,b.z)*smoothstep(340,358,b.y);
                float aa=clamp(.43*fwidth(along),.58,2.15);
                float t=x+.043*down;
                float centre=abs(t);
                half3 pearl=half3(.963,.946,.953)*tint;
                float flute=.044*cos(t*.106+.17*sin(.056*along))+.018*cos(t*.22);
                // Average the abrupt normal changes where the two knee
                // panels overlap, without flattening their vertical folds.
                float knee=smoothstep(369,434,b.z);
                half3 ambient=lerp(half3(.506,.507,.637),half3(1,.975,1.003),_Day);
                pearl=lerp(pearl,ambient*half3(.963,.946,.953),.64*knee);
                pearl*=.972+.72*flute-(.12-.087*knee)*fold;
                float2 q=float2(t,along-12);
                float column=abs(abs(q.x)-44);
                float axis=abs(q.y);
                float d=column+.80*axis;
                float lace=abs(d-10)-1.07;
                lace=min(lace,d-4.55);
                lace=min(lace,column+abs(axis-21)*.72-3.4);
                float seam=max(column-.83,axis-48);
                float fine=max(abs(column-5)-.48,abs(axis-32)-13);
                float crest=min(centre+abs(q.y)*.72-3.7,abs(centre+.91*axis-12)-.92);
                crest=min(crest,centre+abs(axis-24)*.69-2.73);
                float stitch=min(min(lace,crest),min(seam,fine));
                half3 ink=half3(.095,.093,.136)*tint;
                pearl=lerp(pearl,ink,SeamInk(stitch,aa));
                float edge=abs(x)-121-.034*along;
                float hem=along-216+.00081*x*x;
                float inset=max(edge,hem);
                float ribbon=min(abs(inset+6)-1.2,abs(inset+10)-.61);
                float stepY=abs(frac((along-6)/42+.5)-.5)*42;
                float motif=abs(edge+20)+stepY*.72;
                ribbon=min(ribbon,min(abs(motif-6.5)-.93,motif-2.45));
                pearl=lerp(pearl,ink,SeamInk(min(ribbon,-inset),aa));
                pearl=lerp(pearl,half3(.787,.781,.871)*tint,SeamInk(abs(inset-6)-.81,aa));
                return lerp(original,pearl,zone);
            }

            half3 SleeveInk(half3 baseColour,float3 mm,float aa){
                float x=abs(mm.x), y=mm.y, z=mm.z;
                half3 ivory=half3(.958,.941,.931), pearl=half3(.845,.856,.933);
                half3 silver=half3(.60,.60,.745), navy=half3(.085,.10,.168);
                half3 gilt=half3(.902,.711,.456);
                half3 p=baseColour;
                UNITY_BRANCH if(_HairStyle==4){
                    // White balloon sleeve. The dark reflections on the inside of
                    // the scan are not part of the black ribbon at the elbow.
                    float core=smoothstep(702,725,y)*(1-smoothstep(812,832,y));
                    float clean=core*(1-smoothstep(.59,.82,p.r));
                    p=lerp(p,ivory*.964,clean);
                }
                UNITY_BRANCH if(_HairStyle==3){
                    // Seven sets of pierced eyelets and interlaced cords.
                    float t=(807-y)/16.6;
                    float u=z-17.5-5.02*t;
                    float gate=smoothstep(219,237,x-6.1*t)*SeamInk(abs(t-3.25)-3.84,.26)*SeamInk(abs(u)-19,4);
                    float v=(frac(t+.5)-.5)*16.6;
                    float distanceToEye=length(float2(abs(u)-10.5,v));
                    float crossThread=abs(abs(u)-(10.5-abs(v)*1.265))*.62;
                    half3 linen=lerp(ivory,half3(.82,.76,.742),SeamInk(abs(abs(u)-13.8)-.72,aa));
                    linen=lerp(linen,half3(.58,.368,.235),SeamInk(distanceToEye-3.25,aa));
                    linen=lerp(linen,gilt,SeamInk(distanceToEye-2.42,aa));
                    linen=lerp(linen,half3(.27,.184,.177),SeamInk(distanceToEye-1.37,aa));
                    float stitch=SeamInk(abs(t-3.5)-3.5,.08)*SeamInk(abs(u)-10.7,aa);
                    linen=lerp(linen,half3(.53,.319,.215),stitch*SeamInk(crossThread-1.61,aa));
                    linen=lerp(linen,half3(.975,.816,.624),stitch*SeamInk(crossThread-.7,aa));
                    p=lerp(p,linen,gate);
                }
                UNITY_BRANCH if(_HairStyle==2){
                    // Small four-point highlights on the existing star chart.
                    float2 a=float2(z-39,y-978);
                    float2 b=float2(z-18,y-933);
                    float2 h=abs(a);
                    float d=h.x*.96+h.y*.67+.255*h.x*h.y;
                    h=abs(b);
                    d=min(d,h.x*1.4+h.y+.31*h.x*h.y);
                    float stars=SeamInk(d-6.3,aa)*smoothstep(171,191,x)*smoothstep(.04,.14,p.b-p.r);
                    p=lerp(p,half3(1,.898,.742),stars);
                }
                UNITY_BRANCH if(_HairStyle==5){
                    // The blue stole has a pale lining. Turn the exposed scan
                    // edge back to periwinkle, leaving the narrow white cuff.
                    float sidePanel=smoothstep(122,149,x)*(1-smoothstep(930,978,y))
                                   *smoothstep(-102,-41,z)*(1-smoothstep(96,134,z));
                    float band=y-816-.48*(z-111);
                    float sleeve=smoothstep(236,271,x)*smoothstep(685,740,y)
                                *(1-smoothstep(903,959,y))*(1-smoothstep(172,192,z));
                    float satin=smoothstep(.38,.69,p.r)*(1-smoothstep(.15,.26,p.b-p.r));
                    half3 slate=lerp(half3(.185,.195,.38),half3(.316,.346,.57),saturate(p.r));
                    p=lerp(p,slate,saturate(sidePanel+sleeve)*satin);
                    float rimLine=band+24;
                    float cuff=smoothstep(264,302,x)*smoothstep(47,83,z)*SeamInk(abs(rimLine)-13,3);
                    half3 border=lerp(half3(.204,.209,.455),gilt,SeamInk(abs(abs(rimLine)-9.3)-1.2,aa));
                    float scroll=abs(rimLine-5.1*sin((z+.47*x)*.25));
                    border=lerp(border,half3(.951,.8,.53),SeamInk(scroll-1.24,aa));
                    p=lerp(p,border,cuff);
                    float trim=smoothstep(259,296,x)*SeamInk(abs(band)-11,3)*smoothstep(.05,.21,p.b-p.r);
                    float knot=abs(abs(frac((z-11)/19)-.5)*17+abs(band)-7);
                    float stitchLine=min(abs(abs(band)-9),knot);
                    p=lerp(p,gilt,trim*SeamInk(stitchLine-1.18,aa));
                    float rim=y-1044+.0028*(z-9)*(z-9);
                    float cleanRim=smoothstep(132,162,x)*SeamInk(abs(rim)-16,2);
                    p=lerp(p,ivory,cleanRim*.83);
                    p=lerp(p,gilt,smoothstep(130,151,x)*SeamInk(abs(abs(rim)-12)-1.37,aa));
                }
                UNITY_BRANCH if(_HairStyle==7){
                    float2 q=float2(z+(mm.x>0?14:11),y-914);
                    float d=.79*abs(q.x)+abs(q.y);
                    float radius=length(q);
                    float stitchLine=min(abs(d-19)-1,abs(radius-10.4)-1.65);
                    float slash=abs(.72*q.x*sign(mm.x)-.695*q.y);
                    half3 jewel=lerp(half3(.139,.10,.112),gilt,
                        SeamInk(min(stitchLine,max(slash-1.64,radius-14)),aa));
                    p=lerp(p,jewel,SeamInk(d-20.8,aa)*smoothstep(191,214,x));
                }
                return p;
            }
            // Resolve overlapping forehead and fringe islands by depth in
            // the undeformed head. Preserve the cut silhouette at any yaw.
            half3 BrowParting(half3 src,float3 p,half3 skin,half3 tint,half light){
                bool fox=_HairStyle==4;
                float h=p.y-(fox?1261:1267);
                float axis=fox?6.4:2.6;
                float x=abs(p.x-axis);
                float z=fox?89.3+.127*max(0,h-14)-.00445*(p.x-4)*(p.x-4)
                           :111.5+.051*min(38,h)-.00462*p.x*p.x-.028*p.x;
                float dist=p.z-z;
                float height=fox?34.7-.0068*(x-36)*(x-36):35.5-.0066*(x-37)*(x-37);
                float weight=smoothstep(15,28,x)*(1-smoothstep(36,59,x));
                float w=(fox?1.31:1.43)*weight;
                float browLine=SeamInk(abs(h-height)-w,clamp(fwidth(h)*.53,.29,1.19))*saturate(3*weight);
                half3 baseBrow=skin*half3(.986,.971,.973);
                baseBrow*=1-.074*smoothstep(16,55,h)-.051*smoothstep(1,5,dist);
                half3 pigment=fox?half3(.119,.109,.181):half3(.237,.306,.553);
                half3 face=lerp(baseBrow,pigment*tint,browLine*.93);
                float fringe=smoothstep(2.5,4.55,dist);
                half3 dye=fox?half3(.067,.076,.137):half3(.322,.449,.773);
                half3 hair=dye*tint*(.80+.24*light+.074*smoothstep(2,19,dist));
                // The short sides meet the crown higher than the middle.
                // Shade the underside without leaving a solid dye patch.
                float comb=saturate(.48+.46*cos((p.x-.24*h)*.35)+.06*cos(p.x*1.53));
                hair*=.85+.19*comb+.10*smoothstep(7,51,h);
                float mask=smoothstep(10,18,h)*(1-smoothstep(61,80,h));
                if(!fox)mask*=1-smoothstep(68,91,h);
                float tips=(1-smoothstep(39,69,h))*smoothstep(-7,4,h);
                float area=lerp(mask,tips,fringe);
                area*=smoothstep(-9,-3,dist)*(1-smoothstep(59,72,x));
                return lerp(src,lerp(face,hair,fringe),area);
            }

            // The new bow, piping and pin are separate skinned surfaces.
            // Neutralise the printed copy underneath, including the dark
            // strips outside the old tails. Leave the lining and hair alone.
            // The same six circular lobes, tangents and central opening as
            // the metal settings in CastDragonDress. Each window is the
            // intersection of an arc, the lower diagonal and a re-entrant
            // corner. Use one ink colour on fabric at small screen sizes.
            half3 BlossomStitch(half3 ground,half3 tint,float2 p,float aa,bool underPin){
                const float units=5.723;
                p*=units;
                float outer=200,windowCut=200,hexCut=-200;
                [loop] for(int j=0;j<6;j++){
                    float2 q=p-float2(-23.34,87.10);
                    outer=min(outer,length(q)-90.22);
                    float arc=length(float2(q.x,max(q.y,0)))-69.72;
                    float foot=-40.44-dot(p,float2(.5,.8660254));
                    float a=p.x+60.94;
                    float b=113.57+dot(p,float2(.5,-.8660254));
                    float k=max(0,1-abs(a-b)/5.5);
                    float notch=min(a,b)-1.39*k*k;
                    float r=max(0,1-abs(foot-arc)/3.6);
                    windowCut=min(windowCut,max(max(foot,arc)+.9*r*r,notch));
                    hexCut=max(hexCut,p.x-40.44);
                    p=float2(.5*p.x+.8660254*p.y,.5*p.y-.8660254*p.x);
                }
                float d=max(outer,-min(windowCut,hexCut))/units;
                // The belt clips have no coloured substrate. Shade the actual
                // silk just under each rail, keeping all seven cutouts light.
                if(underPin){
                    float soft=1-smoothstep(-.7,5.1+.4*aa,d);
                    float contact=SeamInk(d-.65,1.6+aa);
                    return ground*(1-half3(.29,.30,.23)*(.68*soft+.32*contact));
                }
                half3 silk=lerp(ground,half3(.985,.967,1)*tint,SeamInk(outer/units-1.2,aa)*.91);
                half3 thread=half3(.263,.222,.354)*tint;
                return lerp(silk,thread,SeamInk(d,aa));
            }

            // The hem is measured on the seated mesh, in millimetres. Project
            // only onto the three front panels, away from the legs and tail.
            half3 DragonEmbroidery(half3 src,float3 b,half3 tint,float aa,float sleeve){
                float x=abs(b.x),y=b.y,z=b.z;
                half3 pearl=half3(.965,.946,.983)*tint;
                half3 foil=half3(.67,.638,.771)*tint;
                half3 edge=half3(.431,.391,.53)*tint;
                half3 cloth=src;
                float2 centre=0;
                float size=1,show=0;
                UNITY_BRANCH if(y>931 && y<1046 && x>89 && x<205 && z>-49 && z<77){
                    // Follow the cut of the armlet instead of projecting a
                    // horizontal stripe through the loose ruffle behind it.
                    float u=x-132;
                    float h=y-986-.47*u+.0036*u*u;
                    float border=abs(h-1.2)-16.1;
                    float cover=SeamInk(border-11,5)*smoothstep(92,107,x)*
                        (1-smoothstep(172,187,x))*smoothstep(-50,-30,z);
                    float facets=abs(frac((u-.37*h)/19+.5)-.5)*19+abs(h)*.64;
                    half3 band=lerp(pearl,foil,.13+.19*smoothstep(3,11,facets));
                    band=lerp(band,foil,SeamInk(abs(facets-9.45)-.65,aa)*.69);
                    band=lerp(band,edge,SeamInk(abs(border+1.4)-2.24,aa));
                    band=lerp(band,pearl,SeamInk(abs(border+1.4)-.78,aa));
                    // The high point of the scanned armband used to extend
                    // above the piping. Blend it toward skin at the shoulder.
                    float shoulder=smoothstep(17,25,h)*(1-smoothstep(29,38,h));
                    shoulder*=smoothstep(102,123,x)*(1-smoothstep(158,176,x))*smoothstep(-12,6,z);
                    cloth=lerp(src,half3(.991,.888,.83)*tint,shoulder*.85);
                    cover*=1-smoothstep(18,24,h);
                    cloth=lerp(cloth,lerp(pearl*.952,band,SeamInk(border-1.4,aa)),cover);
                    centre=float2((x-144)*1.05,y-992);
                    size=.393;
                    show=smoothstep(11,22,z);
                }
                UNITY_BRANCH if(sleeve>1 && x>129 && x<274 && y<985 && y>829){
                    // The hanging silk gathers at the lower armlet. Clear the
                    // second baked crest without erasing the return fold.
                    float drop=981-y;
                    float d=x-(168+.38*drop);
                    float u=z-17-.046*drop;
                    float panel=SeamInk(abs(d)-25,11)*SeamInk(abs(u)-30,14);
                    panel*=smoothstep(0,17,drop)*(1-smoothstep(89,142,drop));
                    float flare=1+.005*drop;
                    float lateral=(u-.18*d)/flare;
                    float fold=.079*cos(.375*lateral+.23)+.034*cos(.72*lateral-.42);
                    half3 voile=pearl*(.901+fold);
                    float piping=SeamInk(abs(lateral-16.4)-.96,aa);
                    voile=lerp(voile,foil,piping*.73);
                    cloth=lerp(cloth,voile,panel*.975);
                }
                // Shaded cloth behind the raised, skinned wrist cuffs.
                UNITY_BRANCH if(sleeve>1 && y>653 && y<816 && x>211 && x<347 && z>-55 && z<107){
                    float t=dot(float3(x-220.8,y-822,z),float3(.4164,-.8848,.2082));
                    float cover=smoothstep(61,80,t)*(1-smoothstep(155,166,t));
                    cloth=lerp(src,pearl*.916,cover);
                }
                // Remove the printed knot shadows at the edges of the new
                // braid, preserving the central gathers under the waist.
                bool underPin=y>670 && y<842 && x<153 && x>32 && z>71 && z<167 && sleeve<1;
                UNITY_BRANCH if(y>626 && y<842 && x<157 && z>71 && z<176){
                    float2 p=float2(-b.x,y);
                    float rosette=length((p-(p.x>0?float2(108,741):float2(-92,783)))*float2(1,.83));
                    float strap=abs(p.x-39-(y-694)*.128);
                    float chain=abs(y-710+.65*p.x-.00145*p.x*p.x);
                    float clean=max(SeamInk(rosette-48,8),SeamInk(strap-9,6)*SeamInk(abs(y-748)-57,8));
                    clean=max(clean,SeamInk(chain-8,6)*SeamInk(abs(p.x-19)-107,8));
                    clean*=1-smoothstep(807,818,y);
                    cloth=lerp(src,pearl*.926,clean*.96*smoothstep(78,99,z));
                    if(underPin){
                        // Same two local frames as DragonBelt, in millimetres.
                        bool left=b.x<0;
                        float3 q=b-(left?float3(-98,743,109):float3(87,783,115));
                        float3 axis=left?float3(-.93969,0,-.34202):float3(-.94552,0,.32557);
                        float3 up=left?float3(.01790,.99863,-.04918):float3(-.06212,.98163,-.18041);
                        float2 local=float2(dot(q,axis),dot(q,up));
                        float depth=dot(q,cross(up,axis));
                        float panel=(1-smoothstep(13,25,abs(depth)))*SeamInk(length(local)-46,7);
                        float crease=.017*cos(local.x*.29+local.y*.087)+.014*sin(local.y*.32);
                        cloth=lerp(cloth,pearl*(.949+crease),panel*.91);
                        float fall=saturate((5-depth)/12);
                        centre=local+float2(-1.35,2.12)*(.68+fall);
                        size=left?1.260:1.212;
                        show=panel;
                    }
                }
                bool train=b.x>226 && b.x<417 && y<351 && z>156 && z<352;
                bool lap=b.x<0 && b.x>-208 && y<510 && y>231 && z>393;
                UNITY_BRANCH if(lap || train){
                    float2 oldCentre=train?float2(312,194):float2(41,419);
                    float2 uv=float2(x,y);
                    float erase=length((uv-oldCentre)*float2(1,.76));
                    if(lap)erase=min(erase,length((uv-float2(97,327))*float2(1,.8)));
                    float clean=1-smoothstep(45,60,erase);
                    float panel=train?smoothstep(230,253,x)*(1-smoothstep(393,410,x))*smoothstep(158,181,z):
                        (1-smoothstep(154,185,x))*smoothstep(397,430,z);
                    float hem=train?y-144+.14*(x-317)-.0019*(x-317)*(x-317):
                        x-72+.53*(y-340)-.00085*(y-340)*(y-340);
                    if(train)clean=max(clean,SeamInk(abs(y-218)-95,26));
                    cloth=lerp(src,pearl*.963,clean*panel);
                    float a=train?x+3:y-12;
                    float tooth=abs(frac(a/26+.5)-.5)*26;
                    float check=abs(hem)+.61*tooth;
                    float vine=abs(hem-13-3*cos(a*.24166));
                    float leaf=abs(tooth-6)+abs(hem-19+(.6*tooth))*.88;
                    half3 border=lerp(cloth,foil,.79*SeamInk(abs(hem)-4.8,aa));
                    border=lerp(border,pearl,SeamInk(check-4.6,aa));
                    border=lerp(border,foil,.94*SeamInk(abs(abs(hem)-5.3)-.77,aa));
                    border=lerp(border,foil,.84*SeamInk(min(vine-.83,leaf-3.33),aa));
                    cloth=lerp(cloth,border,panel*(train?1:SeamInk(abs(y-375)-86,24)));
                    centre=uv-(train?float2(321,198):(y>391?float2(77,425):float2(118,335)));
                    size=train?.98:(y>391?.79:.83);
                    float2 jewel=centre-float2(0,46*size);
                    float d=abs(jewel.x)+.71*abs(jewel.y);
                    float flourish=min(abs(d-8.1)-1.12,d-4);
                    cloth=lerp(cloth,foil,SeamInk(flourish,aa)*panel);
                    show=panel;
                }
                UNITY_BRANCH if(show>0 && dot(centre,centre)<(underPin?1521:1200)*size*size){
                    if(!underPin && b.x>0)centre.x=-centre.x;
                    cloth=lerp(cloth,BlossomStitch(cloth,tint,centre/size,aa/size,underPin),show);
                }
                return cloth;
            }

            // A tension fold has a narrow valley and a softer, lit upper lip.
            // Distances are in mm on the upright garment, before skinning.
            half SilverDart(float d,float width,float aa){
                float w=width+.6*aa;
                float trough=1-smoothstep(.05*w,1.15*w,abs(d));
                float crest=1-smoothstep(.12*w,1.42*w,abs(d-1.18*w));
                return (crest*.52-trough)*width/w;
            }

            half3 DragonSilk(half3 src,float3 b,half3 tint,float aa){
                float x=abs(b.x-1),y=b.y,z=b.z;
                float bias=clamp((b.x-1)/65,-1,1);
                half3 tone=src;
                // Keep the old printed criss-cross out of the new woven panel.
                // The upper limit excludes the shoulder curls and detached sleeves.
                float bib=smoothstep(964,980,y)*(1-smoothstep(1094,1108,y));
                float forward=smoothstep(38,52,z)*(1-smoothstep(56,78,x));
                float u=max(0,x-11);
                float travel=u/(1+.009*u);
                float w=2.15+.107*u;
                half pucker=SilverDart(y-1091-(.35+.15*bias)*travel,w,aa)*.8;
                pucker+=SilverDart(y-1069-(.61-.21*bias)*travel,w,aa);
                pucker+=SilverDart(y-1046-(.27+.19*bias)*travel,w*.93,aa);
                pucker+=SilverDart(y-1022+(.08-.17*bias)*travel,w*.85,aa)*.84;
                pucker+=SilverDart(y-997+(.43+.14*bias)*travel,w,aa);
                pucker+=SilverDart(y-975+(.28-.24*bias)*travel,w*1.13,aa)*.83;
                float falloff=smoothstep(4,14,x)*(1-smoothstep(14,62,x));
                float seam=1-smoothstep(1.15,5+aa,x);
                float divot=(1-smoothstep(0,5+aa,abs(x-12)))*(.5+.5*cos((y-1022)*.268));
                tone*=1+bib*forward*(pucker*falloff*.154-.104*divot-.061*seam);
                // The upper insert folds under the checked silver piping.
                float lap=y+.69*x-1113;
                float collar=(1-smoothstep(48,66,x))*smoothstep(29,43,z)*(1-smoothstep(1150,1161,y));
                tone*=1+collar*(.13*SilverDart(lap+2,3.15,aa)-.065*SeamInk(abs(lap-6)-6,aa));

                // A shallow curved side panel replaces the tangled print. Its
                // lozenges narrow towards the waist, following the side seam.
                float panel=smoothstep(802,825,y)*(1-smoothstep(953,973,y))*smoothstep(38,71,z);
                float edge=38+.00148*(y-858)*(y-858);
                float axis=x-edge;
                float mask=smoothstep(-13,-4,axis)*(1-smoothstep(70,83,x))*panel;
                float tri=abs(frac((y-851)/68)-.5)*2;
                float rise=1-smoothstep(819,949,y);
                float d=abs(axis-8.8)-8.8*tri;
                half3 white=half3(.963,.951,.982)*tint;
                half3 inset=white*(.976-.047*smoothstep(-2,5,axis)+.03*tri);
                half3 silver=half3(.62,.59,.725)*tint;
                float piping=SeamInk(abs(axis)-1.18,aa);
                float weave=SeamInk(abs(d)-.92,aa)*smoothstep(-2,2,axis);
                inset=lerp(inset,silver,.75*max(piping,weave));
                inset=lerp(inset,white,SeamInk(abs(axis+1.65)-.73,aa));
                float pin=abs(axis)+abs(frac((y-851)/68)*68-34);
                inset=lerp(inset,silver,SeamInk(pin-4.05,aa));
                inset=lerp(inset,white,SeamInk(pin-1.85,aa));
                tone=lerp(tone,inset,mask);
                // Longer folds below the fastening, then gathered folds
                // falling between the two rosettes at the hip.
                float flank=(1-smoothstep(48,66,x))*smoothstep(79,113,z);
                float anchor=smoothstep(863,932,y)*(1-smoothstep(956,971,y));
                float dip=abs(b.x-1+4*rise);
                half tuck=SilverDart(y-946+.44*dip+.0009*dip*dip,3.6+.12*dip,aa);
                tuck+=SilverDart(y-933+.68*dip-.12*bias*dip,3.3+.17*dip,aa)*.66;
                float waist=smoothstep(736,765,y)*(1-smoothstep(829,876,y));
                float catenary=.0087*x*x+3.5*bias;
                half gather=SilverDart(y-799-catenary,5.7,aa)
                           +.82*SilverDart(y-775-1.17*catenary,8.4,aa)
                           +.52*SilverDart(y-751-.93*catenary,6.4,aa);
                tone*=1+flank*(anchor*.123*tuck+waist*.136*gather);
                return tone;
            }

            // Tone down the old printed fasteners in rest space, before the
            // independent metal and cloth meshes are drawn. Use depth as well
            // as the outline, since braids can cross in front of a lapel.
            half3 CollarLining(half3 src,float3 b,half3 tint){
                float x=abs(b.x-1),y=b.y,z=b.z;
                half3 white=half3(.967,.948,.95)*tint;
                float weight=0;
                half3 lining=white;
                UNITY_BRANCH if(_HairStyle==1){
                    float bib=(1-smoothstep(22,32,x))*smoothstep(892,915,y);
                    float lapel=(1-smoothstep(26,34,abs(y+.63*x-1110)))*(1-smoothstep(60,77,x));
                    float side=1-smoothstep(53,65,z-.78*(1105-y));
                    weight=max(bib,lapel)*(1-smoothstep(1155,1163,y))*max(side,1-smoothstep(27,42,x));
                    lining=lerp(white,half3(.873,.868,.943)*tint,smoothstep(1097,1118,y+.61*x));
                    lining*=1-.058*(1-smoothstep(1,9,x))-.04*smoothstep(1060,1110,y);
                }
                UNITY_BRANCH if(_HairStyle==2){
                    x=abs(b.x+11);
                    weight=(1-smoothstep(6,13,x))*(1-smoothstep(5,11,abs(y-1149)));
                    weight=max(weight,(1-smoothstep(6,11,x))*(1-smoothstep(5,11,abs(y-1062))));
                    lining*=.977-.08*smoothstep(1132,1164,y);
                }
                UNITY_BRANCH if(_HairStyle==3){
                    float tie=1-smoothstep(5,15,x-17-.29*(1119-y));
                    float bow=(1-smoothstep(32,41,x))*(1-smoothstep(29,39,abs(y-1144)));
                    weight=max(bow,tie*(1-smoothstep(1112,1123,y))*smoothstep(1004,1015,y));
                    float fleck=(1-smoothstep(7,15,abs(x-61)))*(1-smoothstep(5,14,abs(y-1044)));
                    weight=max(weight,fleck*(1-smoothstep(129,143,z))*smoothstep(84,107,z));
                    weight*=1-smoothstep(1172,1181,y);
                    lining*=.984-.12*smoothstep(1125,1177,y);
                }
                UNITY_BRANCH if(_HairStyle==4){
                    x=abs(b.x-6);
                    float side=1-smoothstep(71,82,x);
                    float bow=side*smoothstep(1067,1075,y)*(1-smoothstep(1130,1140,y))*smoothstep(41,59,z);
                    float tail=(1-smoothstep(35,43,x-.36*(1105-y)))*smoothstep(1003,1017,y)*(1-smoothstep(1094,1106,y));
                    float buttons=(1-smoothstep(6,12,x))*smoothstep(946,969,y)*(1-smoothstep(1047,1059,y));
                    float print=(1-smoothstep(57,67,x))*smoothstep(987,1003,y)*(1-smoothstep(1038,1052,y));
                    weight=max(max(bow,tail),max(buttons,print));
                    weight*=1-smoothstep(114,129,z-.52*(1100-y));
                    lining*=.982-.085*(1-smoothstep(0,6,x))-.071*bow;
                }
                UNITY_BRANCH if(_HairStyle==5){
                    float bib=1-smoothstep(36,53,x);
                    float oldClasp=smoothstep(1045,1062,y)*(1-smoothstep(1159,1164,y));
                    float side=1-smoothstep(53,61,x);
                    float front=1-smoothstep(83,97,z-.86*max(0,1124-y));
                    float track=max(bib,side*front);
                    weight=track*oldClasp;
                    weight=max(weight,(1-smoothstep(12,24,x))*smoothstep(937,953,y)*(1-smoothstep(1056,1070,y)));
                    lining=lerp(white,half3(.883,.878,.957)*tint,smoothstep(1104,1137,y+.63*x));
                    lining*=1-.078*(1-smoothstep(1,4,x));
                }
                UNITY_BRANCH if(_HairStyle==7){
                    x=abs(b.x);
                    float d=y-(962+.91*x-.0062*x*x);
                    weight=(1-smoothstep(5,11,abs(d)))*(1-smoothstep(39,55,x))*smoothstep(80,94,z);
                    lining=half3(.978,.933,.91)*tint;
                    // The printed bow below the seam has much wider loops
                    // than the new wire clasp. Blend into the dark silk.
                    float clasp=max((1-smoothstep(21,29,x))*smoothstep(912,921,y),
                                    1-smoothstep(10,17,x));
                    clasp*=smoothstep(878,888,y)*(1-smoothstep(933,937,y-min(7,1.15*x)))*smoothstep(94,110,z);
                    half3 velvet=half3(.117,.101,.146)*tint*(.92+.08*cos(.17*x));
                    src=lerp(src,velvet,clasp);
                }
                return lerp(src,lining,weight*smoothstep(4,19,z));
            }

            half3 CravatBacking(half3 src,float3 b,half3 tint) {
                float x=abs(b.x),y=b.y,z=b.z;
                float inner=1-smoothstep(41,53,x);
                float front=smoothstep(21,33,z);
                float bib=inner*smoothstep(978,987,y)*(1-smoothstep(1040,1052,y))*front;
                float wings=(1-smoothstep(49,53,x))*smoothstep(1038,1049,y)
                         *(1-smoothstep(1085,1091,y))*front;
                float boundZ=51+.61*(1055-y);
                float backing=1-smoothstep(boundZ+8,boundZ+16,z);
                float edgeShadow=smoothstep(998,1057,y)*.13+.04*smoothstep(32,52,x);
                half3 bare=half3(.984,.891,.827)*tint*(1-edgeShadow);
                half3 baseCloth=half3(.094,.069,.115)*tint;
                float cuff=smoothstep(1043,1050,y+.095*x);
                half3 cloth=lerp(bare,baseCloth,cuff);
                half3 under=lerp(src,cloth,max(wings,bib)*backing);
                // The old gold edging extends onto the underside of the
                // curls and stops halfway across the uncovered shoulder.
                // Separate the three surfaces by their measured rest depth.
                float shoulder=smoothstep(34,47,x)*(1-smoothstep(90,112,x))
                              *smoothstep(965,992,y)*(1-smoothstep(1054,1071,y))*smoothstep(-7,6,z);
                float column=x+.51*(y-1036);
                float ribbon=smoothstep(47,51,column)*(1-smoothstep(92,100,column));
                float plane=51+.63*(1051-y)-.094*(x-65);
                float fiber=smoothstep(plane-14,plane-7,z)*ribbon;
                float lay=.92+.045*cos(.72*column)+.08*sin(column*.23);
                half3 lockTone=half3(.913,.808,.732)*tint*lay;
                float accent=x+.28*(1050-y)+.18*z;
                float trim=1-smoothstep(.8,1.45,abs(accent-73));
                float band=1-smoothstep(3,4,abs(accent-73));
                half3 panel=lerp(bare,baseCloth,band);
                panel=lerp(panel,half3(.94,.735,.409)*tint,trim);
                under=lerp(under,lerp(panel,lockTone,fiber),shoulder);
                float side=smoothstep(48,62,x)*(1-smoothstep(88,112,x));
                float red=smoothstep(1056,1069,y)*(1-smoothstep(1101,1111,y))
                       *side*(1-smoothstep(-7,2,z))*smoothstep(-39,-28,z);
                return lerp(under,half3(.61,.035,.134)*tint,red);
            }

            // The underside of the crown has its own comb UVs. Across is
            // signed distance within one lock, travel follows the centre
            // part to the bow. Filter fine lines in the distant desk view.
            half3 SweptBlonde(float2 uv, half3 dye, half3 tint, half3 N, half3 V, float3 p) {
                float t=uv.y-2, u=uv.x;
                float w=clamp(fwidth(u),.012,1.);
                float lane=u+.12*sin(7*t+28*p.y)+.06*sin(11*t+p.z*29);
                float aa=1-smoothstep(.14,.52,w);
                float cut=1-smoothstep(.018,.058+.58*w,abs(lane-.30));
                float glint=1-smoothstep(.028,.098+.57*w,abs(lane-.41));
                float flute=1-smoothstep(.034,.19+.55*w,abs(lane+.43));
                float ridge=smoothstep(.54,1,abs(u));
                float flank=smoothstep(.91,1,abs(u));
                float fade=smoothstep(.012,.16,t)*(1-smoothstep(.72,.955,t));
                float root=1-smoothstep(.002,.038+fwidth(t),t);
                float contact=1-smoothstep(.015,.147,t);
                float thread=sin(14.6*lane+2.3*t+.61*sin(6*u+t*3));
                float ink=.079*ridge+.105*flank*aa;
                ink=ink*(.47+.53*fade)+aa*fade*(.109*cut+.043*flute-.037*thread);
                ink+=.192*root+.048*contact+.14*smoothstep(.56,.933,t);
                float band=t+.052*u+.092*N.y+.034*V.y+.053*sin(p.y*32+p.z*17);
                half shine=(1-smoothstep(.025,.142,abs(band-.46)))*(1-ridge);
                half3 base=dye*lerp(tint,half3(.85,.86,.98),.21);
                base*=.986+.035*smoothstep(-.26,.73,N.y)-ink;
                base+=half3(.99,.89,.78)*(.65+.35*_Day)*(.062*glint*aa*fade+.085*shine);
                return base;
            }

            // Pulled hair has a different grain on each side of the part.
            // Work in the unposed head so the comb lines stay put on a turn.
            half3 TiedHair(half3 src, float3 b, half3 tint, half bright) {
                float x=abs(b.x), y=b.y, z=b.z;
                float top=smoothstep(1165,1210,y);
                float front=smoothstep(30,66,z);
                float side=smoothstep(100,122,x)*(1-smoothstep(-39,-9,z));
                float cap=top*(1-smoothstep(87,110,x))*smoothstep(33,71,-z);
                cap=max(cap,smoothstep(1290,1336,y)*(1-smoothstep(68,98,x)));
                float temple=smoothstep(1249,1294,y)*smoothstep(44,74,x)*(1-smoothstep(101,114,x));
                float area=max(max(cap,temple),side*smoothstep(1030,1190,y));
                area*=smoothstep(.29,.59,bright)*(1-smoothstep(1371,1387,y));

                float seam=b.x-2.1*sin(.066*y+.025*z)-.8*sin(.141*y);
                float pull=smoothstep(-7,134,abs(seam));
                float along=atan2(y-1257,-z-8);
                float comb=(along-.43*pull)/(1-.51*pull);
                float root=atan2(b.x-8, max(5.,1363-y));
                float tied=atan2(x-146+8*sin(y*.033+.2),z+86);
                float field=lerp(comb*6.3,root*8.4,front);
                field=lerp(field,tied*4.3+.7*sin(.029*y),side);
                field+=.16*sin(.061*y+.024*seam)+.094*cos(.053*z+.081*x)+.12*sin(1.96*field);
                // Anisotropic ridges and finer flyaway threads. Filter out
                // subpixel lines instead of turning the room view into noise.
                float width=clamp(fwidth(field),.008,1.);
                float channelDist=abs(frac(field+.5)-.5);
                float ridge=abs(frac(field+.66+.045*sin(field*3))-.5);
                float group=1-smoothstep(.06,.48,channelDist);
                float tight=1-smoothstep(.017,.045+width,channelDist);
                float glint=1-smoothstep(.045,.15+width,ridge);
                float fiber=sin(field*19+.37*cos(field*9+z*.056));
                float fade=1-smoothstep(.18,.48,width);
                float shade=(.067*group+.085*tight-.057*glint)*fade;
                shade+=.018*fiber*(1-smoothstep(.041,.17,width));
                shade+=.123*(1-smoothstep(.45,5.,abs(seam)))*(1-front)*(1-side);
                half3 silk=lerp(src,half3(.90,.809,.744)*tint,.26);
                silk=silk*(1-shade)+fade*glint*half3(.024,.016,.011);
                return lerp(src,silk,area);
            }

            // The copper scan contains a second orange hairline and broken
            // eyebrows on the face itself. Follow the brow ridge in bind
            // space, before the eyelid pass. The moving locks are separate.
            half3 CopperBrow(half3 src,float3 b,half3 skin,half3 tint) {
                float x=abs(b.x-1.1), y=b.y-1285;
                float depth=b.z-(101-.0062*x*x+.052*y);
                half panel=smoothstep(13,21,y)*(1-smoothstep(57,78,y))
                           *(1-smoothstep(58,69,x))*(1-smoothstep(7,15,depth));
                half side=smoothstep(53,61,x)*(1-smoothstep(65,75,x))*
                    smoothstep(-36,-15,y)*(1-smoothstep(24,50,y))*(1-smoothstep(10,18,depth));
                half pressure=smoothstep(14,22,x)*(1-smoothstep(39,56,x));
                float h=30.7-.0068*(x-36)*(x-36)+.035*(x-36);
                float aa=clamp(.56*fwidth(y),.24,1.16);
                half stroke=SeamInk(abs(y-h)-1.25*pressure,aa)*saturate(pressure*3);
                half3 forehead=skin*(.993-.055*smoothstep(14,54,y)-.047*smoothstep(49,74,x));
                half3 clean=lerp(forehead,half3(.517,.219,.141)*tint,.91*stroke);
                return lerp(src,clean,max(panel,side)*smoothstep(61,76,b.z));
            }

            // A tapered stroke in the moving lid's own coordinates. Start
            // inside the upper rim so the root stays attached during a blink.
            half LashTip(float2 q,float2 reach,float radius,float aa){
                float f=saturate(dot(q,reach)/dot(reach,reach));
                float2 delta=q-f*reach;
                delta.y-=2.95*f*(1-f);
                float edge=radius*(1-f*f)*(.98-.48*f);
                return SeamInk(length(delta)-edge,aa)*(1-smoothstep(.91,1,f));
            }

            // Work on the eyelid mesh, in the same projection as the iris.
            // x runs from the nose towards each temple. Keep lashes off the
            // bangs and off the tiny returns of hair beside the cheek.
            half3 PortraitLids(half3 source,float2 pixel,half3 skin,half3 tint,half3 view,float3 b){
                float which=step(150,pixel.x);
                float4 eye=lerp(_IrisLeft,_IrisRight,which);
                float2 p=pixel-eye.xy;
                float x=(which-.5)*2*p.x,y=p.y;
                float nose=_LidShape.x,temple=_LidShape.y;
                float t=x/(x<0?nose:temple);
                float edge=lerp(_EyeSurface.x,_EyeSurface.y,which)-_EyeSurface.z*x;
                float depth=b.z-edge;
                float aa=clamp(.54*fwidth(y)+.14*fwidth(x),.31,1.9);
                // The old inner corner on the vampire was baked onto a
                // raised return. Include it in the lid even during closure.
                float returnLip=_HairStyle==7?10.4*(1-smoothstep(-19,-8,x)):0;
                float gate=smoothstep(-17,-10,depth)*(1-smoothstep(_EyeSurface.w-2.3,_EyeSurface.w+1.2,depth-returnLip));
                gate*=smoothstep(-nose-7-.47*returnLip,-nose-1.3-.21*returnLip,x)*(1-smoothstep(temple+4,temple+8,x));
                gate*=smoothstep(-_LidShape.z-14,-_LidShape.z-8,y)*(1-smoothstep(_LidShape.w+3,_LidShape.w+9,y));
                float close=smoothstep(.68,.967,_Expression.y);
                float open=1-close;
                float arch=saturate(1-t*t);
                float top=-_LidShape.z+_LashArc.x*t*t-_LashArc.y*t;
                // Towards the temple, carry the arch into the short outer
                // lash. The cat's upper lid wraps around the iris instead
                // of sweeping upwards across it.
                float sweep=saturate(t)*saturate(t);
                float rimY=top-sweep*_LashArc.w;
                // On closure the upper lid compresses against the lower.
                // Keep the compressed rim on the same side of the fold.
                if(_HairStyle==7)rimY=lerp(rimY,-10.25+5*t*t,.92*close);
                float bottom=_LidShape.w*sqrt(arch)-1.1*t;
                float inner=smoothstep(-nose-.65,-nose+8.8,x);
                float width=_LashArc.z*(1.052+.229*t+.097*cos(5*t))*inner*(1-smoothstep(.85,1.136,t));
                float lash=SeamInk(abs(y-(rimY-.455*width))-.545*width,aa+.055);
                lash*=inner*(1-smoothstep(1.025,1.153,t));
                float tip=smoothstep(.75,.89,t)*(1-smoothstep(1.025,1.11,t));
                float endY=-_LidShape.z+_LashArc.x-_LashArc.y-_LashArc.w;
                float flick=rimY-.80*_LashArc.z-(t-.91)*(_LashArc.w*3.2+2.6);
                float roundEnd=t*t*t*t;
                bottom+=roundEnd*(t>0?endY+1.1:-_LidShape.z+_LashArc.x+_LashArc.y-1.1);
                float flickWidth=1.15*(1-smoothstep(.89,1.1,t));
                lash=max(lash,.93*tip*SeamInk(abs(y-flick)-flickWidth,aa+.06));
                // Stagger the tufts from the curve of each character's
                // lid. The pink/gold eyes retain a short, round outer corner.
                float spread=_HairStyle==6?.82:_HairStyle==1?.91:_HairStyle==4?1.05:1;
                float archRise=_LashArc.x-_LashArc.w;
                float2 q=float2(x,y+_LidShape.z);
                float r1=.33+.019*(_LashArc.y-2);
                float r2=.552+.063*(_LashArc.w-1.6);
                float r3=.769+.022*(_LashArc.z-4);
                float2 a=float2(temple*r1,archRise*r1*r1-_LashArc.y*r1-.83*_LashArc.z);
                float2 b0=float2(temple*r2,archRise*r2*r2-_LashArc.y*r2-.85*_LashArc.z);
                float2 c=float2(temple*r3,archRise*r3*r3-_LashArc.y*r3-.81*_LashArc.z);
                float inkAA=clamp(aa*.86,.25,1.41);
                half fan=LashTip(q-a,float2(3.72,-3.73)*spread,1.03,inkAA);
                fan=max(fan,LashTip(q-b0,float2(5.59,-4.51)*spread,1.31,inkAA));
                fan=max(fan,LashTip(q-c,float2(7.33,-2.85)*spread,1.48,inkAA));
                lash=max(lash,fan*lerp(.19,1,open));
                float pocket=SeamInk(max(abs(t)*temple-temple,max(rimY-y,y-bottom)),aa+.38);
                half3 cream=half3(.998,.958,.966)*lerp(tint,half3(.992,.978,1),.6);
                cream*=.985-.155*(1-smoothstep(.15,9,y-rimY))-.04*abs(t);
                half3 ink=lerp(half3(.107,.044,.094),half3(.222,.108,.162),.38+.21*t);
                if(_HairStyle==1)ink=half3(.239,.154,.218);
                if(_HairStyle==3 || _HairStyle==7)ink=half3(.194,.048,.084);
                if(_HairStyle==4 || _HairStyle==8)ink=half3(.092,.054,.116);
                ink*=lerp(.82,1,_Day);
                ink+=half3(.091,.046,.067)*smoothstep(.29,1.01,(rimY-y)/max(width,1));
                ink+=half3(.079,.038,.056)*smoothstep(.83,1.1,t);
                ink*=half3(.57,.52,.64);
                half3 tone=cream;
                if(_HairStyle==6){
                    float2 q=(p+_Expression.zw*float2(1.52,1.03))/float2(14.97,16.85);
                    float r=length(q),w=clamp(.52*fwidth(r),.014,.15);
                    half3 hue=lerp(half3(.826,.212,.524),half3(.828,.441,.096),which);
                    half3 umber=lerp(half3(.177,.034,.161),half3(.204,.075,.086),which);
                    half3 iris=lerp(umber,hue,smoothstep(-.64,.78,q.y));
                    float2 a=q/max(r,.055);
                    float spokes=sin(17*atan2(a.y,a.x+.0001));
                    iris+=half3(.022,.018,.012)*spokes*smoothstep(.28,.51,r)*(1-smoothstep(.047,.11,w));
                    iris+=half3(.114,.102,.068)*smoothstep(.25,.67,q.y);
                    float light=SeamInk(abs(r-.716)-.062,w+.035)*smoothstep(.18,.53,q.y);
                    iris+=light*half3(.24,.234,.166);
                    iris=lerp(iris,umber,smoothstep(.835,1,r)*.93);
                    float pupil=length((q+float2(0,.048))*float2(1.21,.853));
                    iris=lerp(iris,half3(.069,.032,.112),SeamInk(pupil-.325,w));
                    float catch1=SeamInk(length(q+float2(.221,.356)+.05*view.xy)-.146,w);
                    float catch2=SeamInk(length(q-float2(.392,.295))-.063,w);
                    iris=lerp(iris,half3(1.08,1.052,1.102),max(catch1,catch2));
                    iris*=.9+.10*smoothstep(-12,1,y);
                    iris=lerp(iris,half3(1,.787,.695),smoothstep(.69,.977,q.y)*.78);
                    iris+=half3(.026,.021,.038);
                    iris*=lerp(half3(.8,.79,.867),half3(1,.987,1),_Day);
                    tone=lerp(cream,iris,SeamInk(r-.997,w));
                }else{
                    // Keep the existing iris, pupil, gaze and highlights.
                    // Rebuild only the contaminated transition into the white.
                    float2 q=p/max(eye.zw,float2(1,1));
                    float r=length(q);
                    float aw=clamp(fwidth(r)*.56,.018,.17);
                    half3 pigment=lerp(_TintLeft.rgb,_TintRight.rgb,which);
                    half3 ring=lerp(ink,pigment,smoothstep(-.82,.8,q.y)*.74);
                    ring=lerp(ring,pigment*.85+.18,smoothstep(.65,.94,q.y));
                    half3 border=lerp(cream,ring,SeamInk(r-1,aw+.015));
                    tone=lerp(source,border,smoothstep(.765,.92,r));
                }
                // Feather the lower edge, keeping the upper lashes in focus.
                half3 bare=skin*half3(.991,.97,.988);
                float under=smoothstep(bottom-3.4,bottom+.88,y);
                bare-=half3(.018,.062,.045)*(1-smoothstep(0,10,abs(y-rimY)))*inner;
                float feather=lerp(.99,.41,under);
                feather*=1-.37*(1-inner);
                half3 lid=lerp(bare,tone,pocket*open*feather);
                float crease=SeamInk(abs(y-(rimY-width-2.95))-.35,aa+.29)*inner*(1-smoothstep(.22,.67,t));
                lid=lerp(lid,half3(.47,.219,.243),.26*crease*open);
                float lower=SeamInk(abs(y-bottom)-.54,aa+.14)*smoothstep(.41,.87,t)*(1-smoothstep(.92,1.05,t));
                lid=lerp(lid,ink,lower*.73*open);
                float mist=SeamInk(abs(y-(rimY-.4*width))-.76*width,aa+1.25);
                lid=lerp(lid,ink,.17*mist*inner*(1-smoothstep(.85,1.16,t)));
                lid=lerp(lid,ink,lash);
                // A fragment of the scanned outer lash sits on the separate
                // temple seam. Neutralise that pigment below the moving lid,
                // without lengthening the lash or painting over the live eye.
                if((_HairStyle==1 || _HairStyle==5) && which>.5){
                    float seam=smoothstep(temple-5,temple+1,x)*(1-smoothstep(temple+12,temple+19,x));
                    seam*=1-smoothstep(9,16,abs(y+3));
                    half stain=smoothstep(.015,.076,source.r-source.g);
                    half3 lockDye=_HairStyle==1?half3(.701,.693,.791):half3(.302,.409,.684);
                    half3 edgeDye=lerp(bare,lockDye*tint,smoothstep(2.3,8.2,depth));
                    source=lerp(source,edgeDye,seam*stain);
                }
                return lerp(source,lid,gate);
            }

            // The small enamel K is cut in the local plane of each bow.
            half3 MoonSeal(float2 p,float aa,half3 light){
                float d=length(p);
                float x=p.x,y=p.y;
                x*=1.115;y*=1.13;
                float letter=min(max(abs(x+3.74)-.88,abs(y)-6),
                    max(abs(abs(y)-.737*(x+3.35))-.98,max(abs(y)-6,abs(x-.58)-4.23)));
                half3 midnight=half3(.07,.087,.206)+.048*(1-smoothstep(-7,5,y));
                half3 silver=lerp(half3(.563,.595,.748),half3(1.081,1.062,1.12),saturate(.64+.059*y-.031*x));
                half3 tone=lerp(midnight,silver,SeamInk(letter,aa));
                tone=lerp(tone,silver,SeamInk(abs(d-8.44)-.82,aa));
                return tone*light;
            }
            half3 MoonBow(half3 source,float3 b,half3 tint,float2 texel){
                float2 c=float2(-(b.x+11),b.y-1125);
                float x=abs(c.x),y=c.y;
                if(b.y>1037 && b.y<1146 && x<55 && b.z>40){
                    float aa=clamp(.57*fwidth(y)+.29*fwidth(x),.28,1.3);
                    float t=-y;
                    float flare=abs(y+.25*x)-(.37*x+6);
                    float ribbon=max(flare,x+.23*t-48);
                    float tail=max(abs(x-7-.217*t)-(.068*t+6),max(7-t,t-77+.41*(x-23)));
                    float ink=min(ribbon,tail);
                    float core=smoothstep(40,55,b.z)*(1-smoothstep(135,154,b.z))*
                        (1-smoothstep(50,55,x))*smoothstep(1038,1045,b.y)*(1-smoothstep(1137,1146,b.y));
                    float near=min(ink,length(c)-16.45);
                    half3 base=half3(.965,.939,.938)*tint;
                    half3 velvet=half3(.074,.087,.218)+half3(.041,.062,.139)*
                        (.42+.32*cos(.32*y+.058*x)+.26*sin(.37*x-.039*t));
                    velvet*=.91+.16*smoothstep(-6,3,y);
                    velvet+=half3(.107,.109,.155)*SeamInk(abs(ink+1.2)-.48,aa);
                    base=lerp(base,velvet*tint,SeamInk(ink,aa));
                    // Eliminate pigment from the painted pendant behind the real drop.
                    base=lerp(base,MoonSeal(c*.52,aa*.53,tint),SeamInk(length(c)-15.75,aa));
                    // The multicolour tab is mounted below the K on the chest mesh.
                    float clean=max(1-smoothstep(1,7,near),SeamInk(max(x-10,abs(y+32)-10),2));
                    source=lerp(source,base,clean*core);
                }
                if(b.x< -91 && b.x> -198 && b.y>1215 && b.y<1411 && b.z> -15 && b.z<68){
                    // The pin faces outwards around the left temple.
                    float u=-.829*(b.x+142)-.559*(b.z-43);
                    float h=b.y-1318;
                    float z=-.559*(b.x+142)+.829*(b.z-43);
                    float aa=clamp(.55*fwidth(h)+.24*fwidth(u),.31,1.44);
                    float cover=smoothstep(-24,-16,z)*(1-smoothstep(58,60,b.z))*smoothstep(-15,-1,b.z);
                    // The left loop overlaps two pale hair islands. Keep
                    // those triangles clear even when they cross its plane.
                    float strand=step(3800,texel.y)*step(texel.x,490);
                    float loop=step(4014,texel.x)*step(3073,texel.y)*step(texel.y,3152);
                    float silkMask=smoothstep(-26,-15,z)*smoothstep(-11,-4,b.z)*(1-smoothstep(61,68,b.z));
                    silkMask=max(silkMask,loop)*(1-strand);
                    float wing=max(max(h-15-.11*abs(u),-h-10-.41*abs(u)),abs(u)-52);
                    float tail=max(max(h+6,abs(u-11+.122*h)-19+h*.135),-h-92+.27*(u-13));
                    float edge=min(wing,tail);
                    half3 fabric=half3(.078,.096,.241)+half3(.031,.058,.13)*(.75+.36*cos(.239*h-.082*u)+.29*sin(.294*u));
                    fabric+=half3(.176,.19,.224)*SeamInk(abs(edge+1.84)-.52,aa);
                    fabric*=.84+.16*smoothstep(-4,8,h+.17*abs(u));
                    half3 bow=fabric*tint;
                    // Only cloth lives on this surface. The medallion,
                    // letter and pendant share one fitted 3D mounting.
                    source=lerp(source,bow,silkMask*max(loop,SeamInk(edge-3.45,2.1)));
                    float T=max(31-h,abs(u+7)+.572*(h-31)-32);
                    half3 trim=lerp(half3(.091,.106,.243),half3(.766,.792,.959),SeamInk(abs(T+1.73)-.91,aa));
                    trim+=half3(.092,.137,.214)*smoothstep(36,78,h);
                    source=lerp(source,trim*tint,cover*SeamInk(T,aa));
                }
                return source;
            }

            // Redraw the cloth underneath the separate metalwork in bind
            // space. The original diffuse includes duplicate chains and clasps
            // crossing UV islands. Stop at the side seams and the lap.
            half3 DressFacing(half3 src,float3 p,half3 tint,float aa,half fold){
                float y=p.y,z=p.z,x=abs(p.x);
                float shine=.963+.034*cos(.131*p.x+.008*y)+.022*cos(.222*x-.047*y);
                half3 lightBase=tint*(shine-.12*fold);
                half3 pearl=half3(.968,.951,.973)*lightBase;
                half3 black=half3(.102,.092,.120)*lightBase;
                half3 moon=half3(.109,.117,.316)*lightBase;
                half3 silver=half3(.824,.83,.949)*tint;
                half3 brass=half3(.922,.684,.413)*tint;
                float front=smoothstep(36,63,z)*(1-smoothstep(189,213,z));
                float coverage=0;
                half3 cloth=src;
                UNITY_BRANCH if(_HairStyle==4){
                    float u=abs(p.x-6);
                    // Keep the two plackets clear of the lace previously
                    // projected through the white panel.
                    if(y>927){
                        float side=77+.134*(y-941);
                        float frame=u-side;
                        float band=abs(u-57);
                        coverage=smoothstep(927,947,y)*(1-smoothstep(1008,1034,y))
                            *SeamInk(frame-9,11)*smoothstep(74,110,z)*(1-smoothstep(164,177,z));
                        cloth=pearl*(.977+.022*cos(.23*u)-.053*SeamInk(band-4,3));
                        cloth=lerp(cloth,silver,SeamInk(abs(band-4)-.68,aa));
                        cloth=lerp(cloth,black,SeamInk(1-frame,aa));
                        coverage*=smoothstep(10,18,u);
                    }else{
                        float edge=y-(839+.0025*u*u);
                        float notch=y-(739+.57*u);
                        float flap=u-42-.21*(y-685);
                        half3 skirt=lerp(black,pearl,smoothstep(-aa,aa,flap));
                        skirt=lerp(skirt,silver*.84,SeamInk(abs(flap+5)-.86,aa));
                        half3 velvet=black*(.886+.16*cos(.053*u+.025*y));
                        velvet=lerp(velvet,silver,SeamInk(abs(edge-3)-.83,aa));
                        float strap=u-51+.0041*(y-881)*(y-881);
                        velvet=lerp(velvet,silver*.9,SeamInk(abs(strap)-.8,aa)*smoothstep(850,866,y));
                        velvet=lerp(velvet,silver*.81,SeamInk(abs(notch-6)-.92,aa));
                        cloth=lerp(skirt,velvet,smoothstep(-aa,aa,notch));
                        coverage=front*SeamInk(u-100,10)*smoothstep(644,669,y)*(1-smoothstep(917,928,y));
                        float basePin=SeamInk(abs(p.x+105)-34,7)*SeamInk(abs(y-750)-35,8)*smoothstep(128,155,z);
                        cloth=lerp(cloth,black,basePin);
                        coverage=max(coverage,basePin);
                    }
                }
                UNITY_BRANCH if(_HairStyle==2){
                    float u=p.x+8;
                    float h=837+.29*abs(u)-y;
                    float trim=abs(u)-48-.07*(y-870);
                    half3 waist=moon*(.934+.093*cos(u*.142));
                    waist=lerp(waist,silver,SeamInk(abs(trim)-1.03,aa));
                    waist=lerp(waist,silver*.93,SeamInk(abs(h+5.2)-.98,aa));
                    float wave=abs(u+.025*(817-y))-(10+.43*(829-y));
                    half3 skirt=lerp(pearl,moon,smoothstep(-aa,aa,wave));
                    skirt=lerp(skirt,silver*.85,SeamInk(abs(wave-4)-1.14,aa));
                    cloth=lerp(waist,skirt,smoothstep(-aa,aa,h));
                    coverage=front*SeamInk(abs(u)-102,12)*smoothstep(655,695,y)*(1-smoothstep(962,980,y));
                }
                UNITY_BRANCH if(_HairStyle==3){
                    float u=p.x-2;
                    float notch=y-859+.81*abs(u);
                    float drop=abs(u+51+.013*(y-780));
                    half3 velvet=lightBase*half3(.087,.070,.077);
                    float seam=abs(u)-60-.003*(y-888)*(y-888);
                    velvet=lerp(velvet,brass,SeamInk(abs(seam)-.78,aa));
                    velvet=lerp(velvet,brass,SeamInk(abs(notch-4.5)-1.06,aa));
                    float pleat=abs(frac((u+.034*(y-830))/23+.5)-.5)*23;
                    half3 linen=pearl*(.99-.095*SeamInk(pleat-1.6,3.7));
                    cloth=lerp(linen,velvet,smoothstep(-aa,aa,notch));
                    float sash=abs(u+53+.046*(y-813))-(14+.056*(844-y));
                    half3 silk=half3(.843,.303,.084)*lightBase*(.947+.101*cos(drop*.294));
                    silk=lerp(silk,brass,SeamInk(abs(sash+2)-.84,aa));
                    cloth=lerp(cloth,silk,SeamInk(sash,aa)*(1-smoothstep(846,866,y)));
                    coverage=front*SeamInk(abs(u)-104,13)*smoothstep(653,710,y)*(1-smoothstep(913,933,y));
                }
                UNITY_BRANCH if(_HairStyle==5){
                    float u=p.x-3;
                    float belt=abs(y-906-.00118*u*u);
                    float sashLine=u+54-.04*(y-820);
                    float tab=abs(sashLine)-(11+.053*(906-y));
                    half3 blue=half3(.248,.319,.697)*lightBase;
                    half3 top=lerp(pearl,blue,SeamInk(belt-16,aa));
                    top=lerp(top,brass,SeamInk(abs(belt-16)-1.17,aa));
                    top=lerp(top,brass*.74,SeamInk(abs(belt-10.3)-.65,aa));
                    float accent=abs(frac((u+2)/22+.5)-.5)*22+1.33*belt;
                    top=lerp(top,brass,SeamInk(abs(accent-5)-.87,aa));
                    top=lerp(top,blue*1.34,SeamInk(tab,aa)*(1-smoothstep(880,901,y)));
                    top=lerp(top,brass,SeamInk(abs(tab+2)-.91,aa)*(1-smoothstep(880,901,y)));
                    cloth=top;
                    float bow=smoothstep(116,130,z)*SeamInk(abs(y-889)-52,11)*SeamInk(abs(p.x+85)-53,8);
                    float fall=smoothstep(106,121,z)*SeamInk(abs(p.x+96)-29,11)*smoothstep(727,785,y)*(1-smoothstep(920,940,y));
                    float silk=max(bow,fall);
                    cloth=lerp(cloth,blue*(.91+.15*sin(.118*u+.015*y)),silk*smoothstep(68,84,-p.x));
                    coverage=max(front*SeamInk(abs(u)-87,9)*smoothstep(659,720,y)*(1-smoothstep(931,944,y)),
                        silk*(1-smoothstep(932,942,y)));
                }
                UNITY_BRANCH if(_HairStyle==7){
                    float angle=abs(p.x-1);
                    float seam=angle-49-.087*(y-835);
                    float peak=y-754-.52*angle;
                    float border=abs(peak-3);
                    half3 ink=lightBase*half3(.138,.113,.164);
                    half3 top=lightBase*half3(.103,.091,.119)*(.96+.088*cos(.097*angle));
                    top=lerp(top,brass*.83,SeamInk(abs(seam)-.69,aa)*smoothstep(783,810,y));
                    top=lerp(top,brass,SeamInk(border-1.08,aa));
                    float dart=abs(peak-26)+.81*abs(angle-34);
                    top=lerp(top,brass,SeamInk(abs(dart-6)-.9,aa));
                    cloth=lerp(ink,top,smoothstep(-aa,aa,peak));
                    coverage=front*SeamInk(angle-(101+.28*max(0,796-y)),11)*smoothstep(611,635,y)*(1-smoothstep(887,907,y));
                }
                // Clean the frayed intersections where the hand meets
                // the folded cuff. The gold piping stays on the upper lip.
                if(_HairStyle==7 && x>214 && x<356 && y<909 && y>647){
                    float dist=dot(float3(x-221,y-822,z),float3(.4164,-.8848,.2082));
                    float edge=dist-127;
                    float stitch=abs(frac((z+.39*y)/22+.5)-.5)*22;
                    float scallop=abs(edge+10)+.72*stitch;
                    float ink=min(abs(edge+3)-.94,abs(scallop-7)-.76);
                    half3 velvet=lerp(black,brass,SeamInk(ink,aa));
                    float mask=smoothstep(52,92,dist)*(1-smoothstep(124,140,dist));
                    cloth=velvet;
                    coverage=mask*(1-smoothstep(82,119,abs(z-19)))*smoothstep(214,247,x);
                }
                return lerp(src,cloth,coverage);
            }

            half4 frag(Varyings i) : SV_Target {
                half3 N=normalize(i.n);
                half3 V=normalize(i.v);
                UNITY_BRANCH if((i.rest.w>1.5 && i.rest.w<5.5) || i.rest.w>7.5){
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
                half3 wash=tex2Dbias(_MainTex,float4(i.uv,0,2.32)).rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    paint=LinearToGammaSpace(paint);
                    low=LinearToGammaSpace(low);
                    wash=LinearToGammaSpace(wash);
                #endif
                // The masks travel with the skinned mesh, including the eyelids.
                half face=i.mask.x, hair=fibers, eyes=i.mask.z;
                if(i.rest.w>5.5){
                    face=eyes=0;
                    hair=fibers=1;
                    wash=low=paint=i.mask.xyz;
                }
                // Do not amplify salt-and-pepper transfer noise on the fringe.
                half contrast=length(paint-low);
                half clean=smoothstep(.015,.13,contrast);
                // Keep ink and trim edges. Suppress the unrelated high-frequency
                // albedo grains that came from the original image projection.
                half similarity=1-smoothstep(.044,.205,length(paint-wash));
                half quiet=similarity*(1-eyes)*saturate(_Sculpt);
                paint=lerp(paint,low,.52*quiet);
                paint=lerp(paint,wash,quiet*(.33+.32*fibers));
                paint=saturate(paint+clamp((paint-low)*(.07+.16*eyes)*clean,-.019,.019));
                half eyebrow=0;
                if(_WhaleHair>.5) eyebrow=WhaleBrows(i.rest,paint,hair,fibers);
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
                if(_WhaleHair>.5){
                    // Separate the blue locks from the old cyan transfer. Keep the
                    // underlayer lighter, with the same hue family as the fringe.
                    float3 r=i.rest.xyz;
                    float sideLock=smoothstep(.033,.054,abs(r.x))*smoothstep(.99,1.07,r.y)*(1-smoothstep(1.18,1.23,r.y))
                        *smoothstep(.038,.081,r.z)*(1-smoothstep(.09,.134,abs(r.x)));
                    half blue=smoothstep(.10,.25,paint.b-paint.r);
                    half outside=smoothstep(.095,.156,abs(r.x))*smoothstep(.74,.94,r.y)*(1-smoothstep(.014,.09,r.z));
                    half fringe=smoothstep(1.22,1.27,r.y)*smoothstep(.055,.09,r.z);
                    half locks=max(fibers,max(outside,max(sideLock,fringe))*blue*(1-eyes));
                    if(i.rest.w<-.5)locks=1;
                    half value=saturate(dot(paint,half3(.19,.55,.26)));
                    half3 midnight=lerp(half3(.045,.066,.168),half3(.147,.242,.419),smoothstep(.10,.46,value));
                    midnight+=half3(.165,.213,.239)*smoothstep(.42,.87,value);
                    midnight+=half3(.01,.021,.06)*smoothstep(.11,.34,paint.b-paint.g);
                    paint=lerp(paint,midnight,locks*.91);
                    hair=fibers=locks;
                }
                half groom=0;
                half3 dye=paint;
                UNITY_BRANCH if(_HairStyle>.5 && _Sculpt>.5){
                    groom=Groom(i.rest,paint,fibers,face,eyes,dye);
                    if(i.rest.w>=0 && i.rest.w<1.5 && _HairStyle==5){
                        half tip=Brush(i.uv*4096,float2(3806,3331),float2(3809,3328),8);
                        tip=max(tip,Brush(i.uv*4096,float2(930,3808),float2(935,3810),9));
                        paint=lerp(paint,dye,tip);
                    }
                    if(i.rest.w>=0 && i.rest.w<1.5 && _HairStyle==3){
                        // The folded reverse of the copper side lock is split
                        // across two islands and baked with a strip of cheek.
                        float2 uv=i.uv*4096;
                        half side=max(Brush(uv,float2(1245,879),float2(1256,873),13),
                                      Brush(uv,float2(33,3266),float2(36,3284),12));
                        side*=1-smoothstep(-.063,-.058,i.rest.x);
                        paint=lerp(paint,dye*.94,side);
                        groom=max(groom,side);
                        face*=1-side;
                    }
                    if(_HairStyle==6 && i.rest.w>=0 && i.rest.w<1.5){
                        float3 b=i.rest.xyz;
                        // Pigment on the old clasp and on the backs of both
                        // cheek curls. Keep the ear lining and earring separate.
                        half plate=smoothstep(.073,.099,-b.x)*smoothstep(-.039,-.008,b.z)
                            *smoothstep(1.226,1.255,b.y)*(1-smoothstep(1.333,1.38,b.y));
                        half temple=smoothstep(.063,.08,abs(b.x))*smoothstep(.035,.075,b.z)
                            *smoothstep(1.178,1.194,b.y)*(1-smoothstep(1.32,1.365,b.y));
                        half under=smoothstep(.063,.075,abs(b.x))*smoothstep(.062,.077,b.z)*
                            smoothstep(1.177,1.187,b.y)*(1-smoothstep(1.215,1.238,b.y));
                        half stop=smoothstep(.058,.073,abs(b.x))*smoothstep(.101,.108,b.z)
                            *smoothstep(1.252,1.259,b.y)*(1-smoothstep(1.274,1.283,b.y));
                        half opaque=max(stop,max(plate,max(temple,under)))*(1-eyes);
                        half3 root=dye*half3(.90,.87,.94);
                        paint=lerp(paint,root,opaque*.95);
                        groom=max(groom,opaque);
                        face*=1-opaque;
                    }
                    paint=HairPigment(paint,dye,groom*(_HairStyle==6 && i.rest.w>6.5?.17:1));
                    hair=fibers=max(fibers,groom);
                    low=lerp(low,paint,.78*groom);
                }
                if(i.rest.w>=0 && i.rest.w<1.5 && _HairStyle>0 && _HairStyle<8){
                    half cover=UnderFringe(i.rest.xyz,i.uv,eyes);
                    // Match the existing forehead shadow in the brow gap.
                    float height=i.rest.y-(1.620-(_IrisRight.y+_IrisLeft.y)*.0005)/1.12;
                    half3 baseSkin=half3(.934,.781,.731)-.060*smoothstep(.020,.055,height);
                    // Qwen's upper temple lies under the hat. Use the local
                    // atlas tone and keep its original gradient of skin weights.
                    bool temple=_HairStyle==5 && i.rest.y>1.296;
                    if(temple)baseSkin=half3(.989,.957,.937);
                    paint=lerp(paint,baseSkin,cover);
                    low=lerp(low,baseSkin,cover);
                    if(!temple)face=lerp(face,1,cover);
                    hair=fibers=hair*(1-cover);
                    groom*=1-cover;
                }
                // Dyed specks on light shoulder cloth sit in front of the
                // hair. Anchor the repair to the bind pose, not the camera.
                if((_HairStyle==5 || _HairStyle==3) && i.rest.w>=0 && i.rest.w<1.5){
                    float3 b=i.rest.xyz;
                    // Only the shoulder islands in the 4096 atlas. A strand
                    // can be within a millimetre of the sleeve when seated.
                    float2 texel=i.uv*4096;
                    half patch=0;
                    if(_HairStyle==5){
                        float3 d=(b-float3(-.126,1.105,-.028))/float3(.018,.035,.017);
                        half cloth=1-smoothstep(34,51,length(texel-float2(3700,3988)));
                        patch=cloth*(1-smoothstep(.76,1.39,length(d)))*smoothstep(.03,.12,paint.b-paint.r);
                        // The side and front of the sleeve cross two UV cuts.
                        half seam=Brush(texel,float2(3228,1273),float2(3213,1271),17);
                        seam=max(seam,Brush(texel,float2(1502,3790),float2(1507,3789),10));
                        seam=max(seam,Brush(texel,float2(3715,4030),float2(3719,4034),10));
                        seam=max(seam,Brush(texel,float2(3685,3985),float2(3714,3990),24));
                        patch=max(patch,seam*(1-smoothstep(-.098,-.076,b.x)));
                    }else{
                        float3 d=(b-float3(-.121,1.154,-.004))/float3(.031,.012,.024);
                        half cloth=1-smoothstep(29,45,length(texel-float2(2527,1365)));
                        patch=cloth*(1-smoothstep(.65,1.3,length(d)))*smoothstep(.18,.38,paint.r-paint.b);
                    }
                    paint=lerp(paint,half3(.93,.91,.92),patch);
                    groom*=1-patch;hair=fibers=hair*(1-patch);
                }
                half luma=dot(paint,half3(.24,.65,.11));
                paint=lerp(luma.xxx,paint,1.04+.09*eyes);
                // A finite pool of amber light by the desk and a wider window source.
                float3 toLamp=_WFTaskLight.xyz-i.world;
                half lamp=saturate(_WFTaskLight.w*1.42/(.76+1.75*dot(toLamp,toLamp)));
                half3 L=normalize(toLamp+float3(0,.0001,0));
                half3 sky=normalize(_WFWindow.xyz+half3(.09,.24,.34));
                half side=dot(N,sky);
                half key=dot(N,L);
                half wrap=smoothstep(-.30,.63,key);
                half window=smoothstep(-.36,.73,side);
                half light=.27+.24*saturate(N.y+.42)+.25*window+.24*wrap;
                half night=1-_Day;
                half3 tint=lerp(half3(.418,.444,.595),half3(1.017,.994,1.035),light);
                // Folds fall into the chair's shadow below the lamp. Keep the
                // near cheek and white fabrics distinct from the dark water.
                half lap=smoothstep(.53,1.21,i.world.y);
                tint*=1-night*(.108+.113*(1-lap));
                tint+=(_EmissionColor-half3(.132,.116,.143))*.64;
                half warmPool=lamp*(.11+.89*wrap);
                tint+=warmPool*half3(.48,.241,.046);
                tint+=window*lerp(half3(.012,.099,.22),_WFSkyTint*.202,_Day);
                tint+=_Day*half3(.055,.056,.041);
                tint+=half3(.018,.047,.073)*_Desk*wrap;
                tint=lerp(tint,tint*.68+half3(.332,.309,.338),face*(1-hair));
                float3 clothMM=i.rest.xyz*1000;
                float clothAA=clamp(.46*length(fwidth(clothMM)),.54,3.7);
                UNITY_BRANCH if(i.mask.y>1 && i.rest.w>=0 && i.rest.w<1.5 && _Sculpt>.5){
                    half thread=smoothstep(1,1.64,i.mask.y);
                    half3 stitch=SleeveInk(paint,clothMM,clothAA);
                    // Inner faces stopped at the original arm seam. Carry
                    // the robe colour into the return without drawing cuff
                    // embroidery a second time on the layer behind it.
                    UNITY_BRANCH if(i.mask.y>2.4 && (_HairStyle==2 || _HairStyle==5)){
                        float x=abs(clothMM.x),y=clothMM.y,z=clothMM.z;
                        half3 silk=half3(.182,.202,.406);
                        float facing=smoothstep(115,152,x)*(1-smoothstep(99,144,z))
                            *smoothstep(-95,-42,z)*smoothstep(410,515,y)*(1-smoothstep(885,958,y));
                        if(_HairStyle==2){
                            silk=half3(.115,.126,.312);
                            facing=smoothstep(95,138,x)*(1-smoothstep(117,159,z))
                                *smoothstep(-91,-35,z)*smoothstep(425,515,y)*(1-smoothstep(645,712,y));
                            facing=max(facing,smoothstep(-112,-80,z)*(1-smoothstep(-36,5,z))
                                *smoothstep(581,621,y)*(1-smoothstep(683,724,y)));
                        }
                        float tinting=smoothstep(.28,.57,paint.r)
                            *(1-smoothstep(.065,.175,paint.r-paint.b));
                        float lining=smoothstep(2.4,2.73,i.mask.y);
                        stitch=lerp(stitch,lerp(paint,silk,tinting),lining);
                        thread*=lerp(1,facing,lining);
                    }
                    paint=lerp(paint,stitch,thread);
                    hair*=1-thread;
                    fibers*=1-thread;
                }
                half3 color=paint*tint;
                half grazing=1-saturate(dot(N,V));
                half edge=smoothstep(.49,.93,grazing);
                half rim=edge*saturate(.5+side)*(.047+.078*hair)*(1-face);
                // Keep enough contact tone at folds, cuffs and adjacent fingers.
                color*=1-_Sculpt*i.mask.w*half3(.22,.207,.17);
                color*=1-edge*(1-face)*(.152-.065*hair);
                color+=half3(.54,.79,1)*rim*(1.14+.24*_Day);
                color+=half3(1,.63,.29)*edge*warmPool*(.096+.18*hair)*(1-face);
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
                // Separate clumps through the original pigment, preserving the strand
                // direction baked into each portrait. Break up the moving highlight
                // with the local normal rather than painting stripes onto the UV seams.
                half rear=fibers*smoothstep(.004,.087,-p.z)*(1-face);
                half fold=dot(paint-low,half3(.31,.56,.13));
                half3 bisector=normalize(V+L);
                half arc=dot(N,bisector);
                half glint=smoothstep(.54,.98,arc);
                float flow=p.y+.075*p.x+.028*sin(p.x*21+4*p.y)+.041*N.y;
                half band=1-smoothstep(.012,.102,abs(flow-1.196));
                half lower=1-smoothstep(.006,.089,abs(flow-.891));
                // Fine streaks bend with the broad locks in bind space. Attenuate
                // frequencies below two pixels to keep them still at room distance.
                float along=p.x+.34*p.z+.011*sin(9*p.y+14*p.x)+.0035*sin(21*p.y-27*p.z);
                float aa=abs(ddx(along))+abs(ddy(along));
                half thread=(sin(324*along+sin(74*p.x))+.51*sin(757*along+32*p.z)*(1-smoothstep(.002,.005,aa)))
                            *(1-smoothstep(.004,.009,aa));
                half comb=saturate(.53+.37*N.y+fold*3+.17*thread);
                half glimmer=(.58*band+.27*lower+.25*glint)*(.32+.68*comb);
                color+=rear*(paint*(.29*(light-.68)-.082+.038*thread)+clamp(fold*1.6,-.07,.07));
                color+=rear*glimmer*(half3(1,.70,.42)*warmPool+.66*reflected*(.22+.78*window))*(.46-.117*luma);
                color*=1-rear*.21*(1-smoothstep(.55,.90,i.world.y));
                // A broad light band follows the dome, with a tighter broken
                // reflection on the ridge of each lock. Filter both in screen space.
                float rootHeight=1.344-((_IrisLeft.y+_IrisRight.y)*.5-225)*.00089;
                float dome=p.y-rootHeight+.035*abs(p.x)+.010*sin(p.x*23+1.6)+.017*N.y;
                float hilite=dome-.015-.011*N.x+.018*V.y;
                half support=smoothstep(.04,.74,N.y+.34);
                half crownBand=1-smoothstep(.004,.019,abs(hilite));
                half ridge=1-smoothstep(.0015,.0055+fwidth(hilite),abs(hilite+.004+.002*sin(96*p.x)));
                half shineCut=smoothstep(.22,.68,comb*.67+.24*flank+.16*thread+.19);
                half3 laceLight=lerp(half3(.4,.48,.73),half3(.74,.83,1.0),_Day);
                half3 silk=laceLight*(.123*crownBand+.089*ridge*shineCut)*support;
                half softShade=smoothstep(-.20,.31,side+.12*N.y);
                half3 shaded=color*(.864+.103*softShade+.028*wrap);
                half3 strand=shaded+silk*(1-.68*luma)+half3(.017,.017,.028)*flank;
                strand+=half3(.017,.032,.062)*edge*window;
                color=lerp(color,strand,fibers*(1-eyes));
                // The extra locks have their own transverse and longitudinal
                // coordinates. Carry one broad window reflection over the crown
                // and break it at each ridge, with footprint filtering at room scale.
                if(i.rest.w>6.5){
                    float u=i.uv.x, path=i.uv.y;
                    float phase=u+.135*sin(path*6.1+p.z*14);
                    float px=max(.007,fwidth(phase));
                    float lane=1-smoothstep(.05,.10+px,abs(phase+.29));
                    float groove=1-smoothstep(.015,.043+px,abs(phase-.41));
                    float safe=1-smoothstep(.14,.44,px);
                    half seam=smoothstep(.49,.99,abs(u));
                    half plane=smoothstep(-.41,.06,u+.20*N.y);
                    half3 ink=lerp(color,paint*tint*.77,.22);
                    ink*=.98+.082*plane-.105*seam;
                    ink+=safe*(lane*half3(.018,.028,.046)-groove*half3(.019,.027,.042));
                    float span=p.y-(rootHeight-.013)+.145*abs(p.x)+.0055*N.y-.009*V.y;
                    float blaze=span+.0045*u*u+.0022*u+.0016*sin(12*phase);
                    float softness=max(.0016,fwidth(blaze));
                    float sheenWidth=.0054+.004*smoothstep(-.64,-.04,u)-.003*smoothstep(.31,.9,u);
                    half bridge=(1-smoothstep(sheenWidth,sheenWidth+softness,abs(blaze)));
                    half broken=1-smoothstep(.68,.92,abs(u));
                    half shineLevel=(.62+.31*window+.12*wrap)*(.56+.44*_Day);
                    half glintLine=1-smoothstep(.001,.002+softness,abs(blaze-.010));
                    half lightBreak=broken*(bridge*(.74+.26*lane*safe)+glintLine*.28);
                    ink+=lightBreak*shineLevel*half3(.126,.162,.216);
                    half skirt=1-smoothstep(1.13,1.27,p.y);
                    half sweepLight=smoothstep(-.16,.53,N.y)*(.5+.5*window);
                    ink+=skirt*half3(.026,.045,.078)*sweepLight*(1-.70*seam);
                    ink+=half3(.014,.029,.052)*window*edge*skirt;
                    float yarn=u*13.8+1.18*sin(path*5+p.x*17);
                    half fine=(1-smoothstep(.53,2.36,fwidth(yarn)))*broken;
                    ink*=1+fine*(.027*sin(yarn)+.013*sin(2.28*yarn+3.1));
                    color=ink;
                }
                // Match the falloff of the highlights at a lock crossing.
                // Prevent the window light from clipping silver hair to yellow.
                half paleHair=smoothstep(.52,.84,dot(dye,half3(.24,.65,.11)));
                half3 baseHair=paint*lerp(tint,half3(.84,.86,.94),.16+.13*paleHair);
                half3 balanced=lerp(color,baseHair,.15+.09*paleHair);
                if(i.rest.w>6.5){
                    // The width coordinate follows the lock around bends. Use
                    // the flanks for occlusion, never a sub-pixel black edge.
                    half u=i.uv.x;
                    half rimShade=smoothstep(.54,1,abs(u));
                    half inkEdge=smoothstep(.72,.98,abs(u));
                    half stripe=1-smoothstep(.08,.36,abs(u+.33));
                    balanced*=1-(.10+.045*paleHair)*rimShade-.062*inkEdge+.048*stripe;
                    balanced+=stripe*half3(.011,.017,.026);
                }
                balanced+=paleHair*half3(.020,.032,.044)*(.48+.52*_Day);
                half peak=max(balanced.r,max(balanced.g,balanced.b));
                half extra=max(0,peak-.78);
                balanced*=1-(.34*extra+.66*extra*extra/(.72+extra))/max(.78,peak);
                balanced-=half3(.045,.034,.012)*paleHair*window;
                balanced+=paleHair*(.045*crownBand+.025*ridge)*support*half3(.74,.86,1);
                balanced-=paleHair*edge*half3(.046,.040,.021);
                if(_HairStyle==6 && i.rest.w>6.5){
                    float u=i.uv.x;
                    float a=u+.115*sin(5*i.uv.y+12*p.x);
                    float width=fwidth(a);
                    half lane=1-smoothstep(.014,.046+width,abs(a+.52));
                    half recess=1-smoothstep(.012,.03+width,abs(a-.54));
                    half mask=1-smoothstep(.12,.37,width);
                    float h=p.y-1.337+.18*abs(p.x)+.004*u*u+.002*u;
                    half crest=1-smoothstep(.004,.009+fwidth(h),abs(h));
                    half flare=1-smoothstep(.002,.007+fwidth(h),abs(h-.008));
                    half trim=1-smoothstep(.02,.28,abs(a-.05));
                    half cool=smoothstep(1.12,1.25,p.y)*smoothstep(.021,.096,p.z);
                    balanced*=1-.094*smoothstep(.83,.99,abs(u));
                    balanced+=mask*(lane*half3(.06,.078,.09)-recess*half3(.038,.046,.067));
                    half fall=smoothstep(1.255,1.36,p.y);
                    half soft=smoothstep(.04,.72,i.uv.y);
                    balanced=lerp(balanced,paint*lerp(tint,half3(.93,.95,1),.31),.16*cool);
                    balanced+=cool*half3(.037,.045,.074)*(.34+.66*fall);
                    balanced+=cool*(.53+.47*_Day)*half3(.078,.111,.144)*(crest*(.56+.26*trim)+flare*trim);
                    half body=smoothstep(.28,.65,abs(u));
                    balanced-=cool*half3(.032,.028,.041)*body*soft;
                    // Keep the tapered tips translucent in colour, while
                    // retaining an opaque silhouette for eye and lash sorting.
                    half fringe=(1-smoothstep(.052,.079,abs(p.x+.005)))*smoothstep(1.233,1.26,p.y)
                        *(1-smoothstep(1.325,1.365,p.y))*smoothstep(.093,.113,p.z);
                    half warmEnd=saturate((1.334-p.y)*12);
                    balanced+=fringe*(.62+.38*_Day)*half3(.088,.072,.083)*(.4+.6*warmEnd);
                    balanced-=fringe*half3(.029,.018,.025)*smoothstep(.72,.98,abs(u));
                }
                // Longitudinal flutes use the actual strand coordinates. Vary their
                // starting point with the part, and fade before they alias.
                UNITY_BRANCH if(i.rest.w>6.5 && _HairStyle!=8){
                    float u=i.uv.x,t=i.uv.y;
                    float shift=.114*sin(p.y*15+p.x*9)+.061*sin(9*t+p.z*14);
                    float a=u+shift;
                    float px=max(.006,fwidth(a));
                    float stable=(1-smoothstep(.17,.43,px))*smoothstep(.06,.20,t)*(1-smoothstep(.84,.99,t));
                    half split=SeamInk(abs(a-.27)-.041,px);
                    half fine=SeamInk(abs(a-.358)-.023,px);
                    half arc=SeamInk(abs(a+.58)-.071,px);
                    float flank=smoothstep(.58,1,abs(u));
                    float high=smoothstep(1.12,1.32,p.y);
                    float ink=1-smoothstep(.13,.41,luma);
                    half3 lightTone=lerp(half3(.55,.70,1),half3(.96,.96,1),paleHair);
                    if(_HairStyle==3)lightTone=half3(1,.65,.39);
                    if(_HairStyle==7)lightTone=half3(1,.84,.68);
                    half3 lit=lightTone*(.61+.39*_Day)*(.63+.24*window+.13*wrap);
                    float flare=p.y-.012*N.x+.011*V.y+.027*sin(p.x*16+p.z*13)
                               +.014*N.y+.004*sin(5.6*a+t*13);
                    float wave=flare-(rootHeight-.069)+.16*abs(p.x);
                    float span=max(.002,.65*fwidth(wave));
                    half upper=SeamInk(abs(wave)-(.006+.005*saturate(.3-a)),span+.002);
                    half bounce=SeamInk(abs(flare-1.11)-.020,span+.024);
                    half tip=SeamInk(abs(flare-.855)-.015,span+.030);
                    half spread=.40+.60*smoothstep(-.14,.51,.42-u+.31*N.y);
                    half sheen2=(.095*upper*high+.094*bounce+.076*tip)*spread;
                    half depth=smoothstep(.27,.99,u+.14*sin(t*6+p.z*11));
                    balanced*=1-(.062+.046*paleHair)*depth-.036*flank;
                    // Spread the sheen along the comb direction instead of
                    // a uniform hard reflection across the whole section.
                    half splitLight=smoothstep(.08,.82,t)*(1-smoothstep(.79,.99,t));
                    float thread=a+.145*sin(3.8*t+p.x*24)+.056*cos(9*t);
                    half edgeThread=SeamInk(abs(thread+.21)-.028,px+.021);
                    half shadowThread=SeamInk(abs(thread+.298)-.019,px+.029);
                    balanced*=1-stable*(.098*split+.036*arc+.062*shadowThread);
                    balanced+=lit*stable*edgeThread*(.041+.032*ink);
                    balanced+=lit*(.036+.036*ink)*splitLight*(1-flank)*smoothstep(-.6,.35,-u);
                    balanced+=lit*((.061+.028*ink)*fine*stable+sheen2*(1-.74*flank));
                    balanced+=lit*(.029+.048*ink)*saturate(1-abs(a+.16)*2.48)*(.43+.57*saturate(N.y+.13));
                }
                if(_HairStyle==4 && i.rest.w>6.5){
                    // Let the newly combed roots disappear under the sleep mask.
                    float crown=smoothstep(1.302,1.336,p.y)*(1-smoothstep(.053,.081,abs(p.x-.006)))*smoothstep(.069,.094,p.z);
                    half3 under=half3(.048,.057,.099)*lerp(.69,1,_Day);
                    balanced=lerp(balanced,under,crown*.86);
                }
                // Silver and pearl hair catch both the window and the desk
                // lamp. Give the flanks some headroom when the room gets dark.
                if(_HairStyle==2 || _HairStyle==1 || _HairStyle==5 || _HairStyle==7){
                    float rearFalloff=smoothstep(.023,.098,-p.z);
                    float amount=night*(.21+.79*rearFalloff);
                    half paleResponse=smoothstep(.43,.76,dot(balanced,half3(.24,.65,.11)));
                    float trough=1-saturate(abs(dot(N,V)));
                    if(i.rest.w>6.5)trough=max(trough,smoothstep(.31,.97,abs(i.uv.x)));
                    half3 depth=half3(.133,.124,.093)+trough*half3(.14,.121,.089);
                    balanced*=1-amount*paleResponse*depth;
                }
                color=lerp(color,balanced,groom);
                // The scan has a painted cobalt band with white gaps half way
                // down GLM's hair. Grade the inside and the outside of the fan
                // together, in bind space, excluding the sleeves and the tail.
                if(_HairStyle==4 && p.z<-.053 && p.y<1.15 && i.mask.y<1.5){
                    float fan=smoothstep(.166,.225,abs(p.x))*smoothstep(.058,.109,-p.z);
                    float rear=smoothstep(.146,.187,-p.z);
                    float tail=smoothstep(.211,.246,-p.x)*(1-smoothstep(.573,.619,p.y))
                        *(1-smoothstep(.143,.162,-p.z));
                    float locks=max(fan,rear)*(1-tail);
                    if(i.rest.w>6.5)locks=1;
                    float sway=.019*sin(35*p.x+9*p.z)+.012*sin(74*p.x+5*p.y);
                    float path=p.y+sway;
                    float mixTone=1-smoothstep(.46,1.04,path);
                    float amount=locks*(1-smoothstep(.91,1.137,path))*smoothstep(.32,.436,p.y);
                    half sheen=.87+.14*key+.15*window+.086*max(0,N.y);
                    half rib=.82+.18*smoothstep(.05,.83,dot(V,N))+.05*edge;
                    if(i.rest.w>6.5)rib*=1-.24*smoothstep(.23,1,abs(i.uv.x));
                    half3 root=half3(.081,.090,.135);
                    half3 endColour=half3(.279,.347,.48);
                    half3 dyed=lerp(root,endColour,mixTone)*sheen*rib;
                    dyed*=lerp(half3(.745,.73,.793),half3(1,.985,1),_Day);
                    dyed+=half3(.024,.034,.052)*edge*(.38+.62*window);
                    half variation=clamp(dot(balanced,half3(.22,.56,.22))-.2,-.084,.09);
                    color=lerp(color,dyed+variation*.16,amount);
                }
                // Keep the deep roots. Use the rest-space height of each lock so the
                // blue-to-aqua transition stays on the fibre when the head tilts.
                if(_WhaleHair>.5){
                    half tuft=saturate(fibers)*(1-eyes)*(1-face);
                    float reach=(1-smoothstep(.755,1.237,p.y+.019*sin(p.x*25+p.z*21)));
                    half frontCurl=smoothstep(.032,.086,p.z)*smoothstep(.038,.065,abs(p.x))
                        *(1-smoothstep(.106,.145,abs(p.x)))*(1-smoothstep(1.09,1.215,p.y));
                    half deep=1-smoothstep(.014,.068,p.z);
                    half island=smoothstep(.015,.135,paint.b-paint.r);
                    half lift=tuft*island*max(reach*max(deep,smoothstep(.136,.187,abs(p.x))),frontCurl*.72);
                    half value=saturate(dot(color,half3(.18,.56,.26)));
                    half3 sea=half3(.065,.305,.43)+half3(.49,.89,.82)*value;
                    sea*=.75+.17*_Day+.12*window;
                    color=lerp(color,sea,lift*.74);
                }
                // Small highlights in the iris reflect the window, independent
                // of the broad cheek shading on the surrounding geometry.
                half3 jewel=Iris(paint,pixel,eyes,V);
                color+=(jewel-paint)*tint;
                color+=.116*eyes*smoothstep(.61,.94,dot(jewel,half3(.24,.65,.11)));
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
                // Soft portrait lighting. Pigment and ambient light travel with the
                // head, while a small amount of actual window and lamp shading remains.
                half skinHue=smoothstep(.003,.066,paint.r-paint.b);
                half complexion=face*(1-hair)*smoothstep(.38,.71,luma)*skinHue;
                float2 underEye=(float2(abs(offset.x)-50,offset.y-26))/float2(38,19);
                half flush=1-smoothstep(.07,1.12,dot(underEye,underEye));
                float2 muzzle=float2(offset.x/37,(offset.y-38)/38);
                half centre=1-smoothstep(0,1,dot(muzzle,muzzle));
                half3 peach=lerp(half3(.977,.805,.738),half3(1,.906,.828),saturate(.22+.62*centre+.2*light));
                peach+=clamp(paint-low,-.026,.026)*.27;
                peach+=half3(.047,-.067,-.044)*flush;
                peach*=lerp(half3(.78,.74,.83),half3(.98,.971,.985),_Day);
                peach+=half3(.070,.037,.008)*warmPool+half3(.016,.025,.05)*window;
                peach+=half3(.047,.036,.02)*tip-half3(.053,.08,.065)*shade;
                // Mask only the ink on the two open-mouth scans. The other
                // six have procedural lips, with continuous skin underneath.
                // No projected diamond or horizontal dark band around the mouth.
                float2 lipPixel=pixel-_LipLine.xy;
                half mouthInk=(1-smoothstep(13,19,abs(lipPixel.x)))*
                    (1-smoothstep(1.8,4.4,abs(lipPixel.y)))*smoothstep(.123,.27,paint.r-paint.g);
                half painted=(_LipLine.z<.01)?mouthInk:0;
                // Use the same base illumination over the cheek and the jaw.
                // Preserve the two painted mouths. The other six use the lip
                // curve below, so no rectangular patch is needed for them.
                half jaw=saturate(-i.mask.y)*(1-eyes);
                half roll=smoothstep(.26,.94,-N.y);
                half cleanJaw=jaw*(1-smoothstep(.24,.64,abs(paint.b-paint.r)));
                // Small patches on the tip of the nose can carry a blue cast.
                float2 nasal=float2(offset.x/12,(offset.y-30)/14);
                half bridge=face*(1-hair)*(1-smoothstep(.06,1,dot(nasal,nasal)));
                half evenTone=max(bridge,lerp(complexion*.76,1,cleanJaw))*(1-eyes);
                half3 complexionLight=peach*(1-roll*half3(.016,.025,.018));
                // A little cooler bounce keeps the chin continuous with the temple.
                complexionLight+=half3(-.014,.003,.037)*cleanJaw;
                color=lerp(color,complexionLight,evenTone*(1-.93*painted));
                complexion=max(complexion,cleanJaw);
                // A warm reflected shadow at the temple and beneath the upper lash.
                half browShade=(1-smoothstep(-8,17,offset.y))*smoothstep(5,27,abs(offset.x));
                color*=1-browShade*complexion*half3(.026,.064,.061);
                // Keep the eye socket in the shadow of the forelock and
                // soften the light as the cheek turns under the jaw.
                half lateral=abs(offset.x);
                float fall=7-abs(offset.x+4)*.58;
                half brow=(1-smoothstep(fall-4,fall+7,offset.y))*(1-smoothstep(20,50,lateral));
                half temple=smoothstep(44,82,lateral)*(1-smoothstep(5,38,offset.y));
                half under=smoothstep(24,51,pixel.y-_LipLine.y)*.72;
                half occlusion=saturate(max(brow,.83*temple)+under);
                color*=1-complexion*(1-eyes)*occlusion*half3(.046,.108,.098);
                // Softly roll the terminator across the face. White pleats
                // and sleeves keep their cooler bounce on the window side.
                half shadeSide=1-smoothstep(-.37,.29,key+.16*side);
                half fabric=smoothstep(.48,.89,luma)*(1-face)*(1-fibers);
                color*=1-shadeSide*(fabric*half3(.139,.118,.072)+complexion*half3(.058,.077,.059));
                color+=saturate(key)*complexion*half3(.041,.012,.003);
                color=lerp(color,half3(.216,.198,.288)*tint,eyebrow*.84);
                color=Lips(color,pixel,tint,face*(1-hair));
                if(i.rest.w>=0 && i.rest.w<1.5 && _Sculpt>.5 && _Throat.z>0){
                    if(abs(clothMM.x-_Throat.x)<50 && clothMM.y>_Throat.w-14 &&
                       clothMM.y<_Jaw.x+33 && clothMM.z>_Throat.y-(_HairStyle==7?39:26) && clothMM.z<_Jaw.y+21)
                        color=Neckline(color,clothMM,peach,tint,key,window,i.mask.w);
                    if((_HairStyle==1 || _HairStyle==2 || _HairStyle==3 || _HairStyle==5 || _HairStyle==7)
                       && abs(clothMM.x)<78 && clothMM.z>48 && clothMM.y>1122){
                        float axis=(150-.5*(_IrisRight.x+_IrisLeft.x))/1.12;
                        float h=clothMM.y-(1620-.5*(_IrisLeft.y+_IrisRight.y))/1.12;
                        float x=abs(clothMM.x-axis);
                        float span=_HairStyle==5?96:_HairStyle==3?83:_HairStyle==7?64:69;
                        float side=smoothstep(37,47,x)*(1-smoothstep(59,69,x));
                        float cheek=side*smoothstep(-51,-32,h)*(1-smoothstep(-22,-12,h));
                        cheek*=smoothstep(span-20,span-5,clothMM.z);
                        if(_HairStyle==5 && clothMM.x>0)cheek*=1-smoothstep(86,98,clothMM.z);
                        half3 pore=peach*half3(.963,.947,.971);
                        color=lerp(color,pore,cheek);
                        float bridge=1-smoothstep(15,23,x);
                        float edge=lerp(14,-6,bridge);
                        float forehead=smoothstep(edge,edge+6,h)*(1-smoothstep(37,55,h))*
                            (1-smoothstep(43,58,x))*smoothstep(span-3,span+6,clothMM.z);
                        // The blue character has a longer, exposed brow.
                        if(_HairStyle==5)forehead*=smoothstep(-18,-10,clothMM.x)*(1-smoothstep(14,24,clothMM.x));
                        half3 bare=peach*half3(.941,.901,.927);
                        bare*=1-.072*smoothstep(17,42,h);
                        float browHeight=29.5-.008*(x-37)*(x-37);
                        half width=smoothstep(18,27,x)*(1-smoothstep(41,54,x));
                        half arch=SeamInk(abs(h-browHeight)-width*1.04,clamp(.55*fwidth(h),.66,1.34))*width;
                        half3 brow=_HairStyle==3?half3(.486,.223,.172):
                            _HairStyle==5?half3(.247,.303,.618):_HairStyle==7?half3(.472,.32,.291):half3(.462,.405,.540);
                        bare=lerp(bare,brow*tint,arch*.68);
                        color=lerp(color,bare,forehead);
                    }
                    if(_HairStyle==2 && clothMM.y>1037 && clothMM.y<1412 && clothMM.z> -16)
                        color=MoonBow(color,clothMM,tint,i.uv*4096);
                    if(_HairStyle==7 && clothMM.y>1183 && clothMM.y<1215 && abs(clothMM.x-3)<20 && clothMM.z>78){
                        float clear=SeamInk(abs(clothMM.x-3)-16,4)*smoothstep(1183,1191,clothMM.y)*
                            (1-smoothstep(1201,1214,clothMM.y));
                        color=lerp(color,peach,clear);
                    }
                    if(_HairStyle==5 && clothMM.y>1209 && clothMM.y<1366 && clothMM.z>69){
                        float h=clothMM.y,u=-clothMM.x;
                        float cheek=smoothstep(1210,1223,h)*(1-smoothstep(1243,1255,h))*
                            smoothstep(35,47,abs(u+5))*(1-smoothstep(64,72,abs(u+5)));
                        if(u<0)cheek*=1-smoothstep(86,98,clothMM.z);
                        color=lerp(color,peach*half3(.963,.93,.938),cheek);
                    }
                    if(_HairStyle==5 && clothMM.y>1182 && clothMM.y<1284 && clothMM.z>64){
                        // Dye the reverse of the two detached tips, stopping
                        // at each atlas seam instead of projecting onto the cheek.
                        float2 uv=i.uv*4096;
                        half glint=Brush(uv,float2(4067,122),float2(4073,134),10);
                        half strand=Brush(uv,float2(3554,3174),float2(3571,3172),12);
                        strand=max(strand,Brush(uv,float2(40,1501),float2(20,1518),11));
                        strand=max(strand,Brush(uv,float2(3757,2895),float2(3760,2879),10));
                        // Inner edge of the loose right lock, including
                        // the side that was painted with a second eyelash.
                        half side=smoothstep(59,65,clothMM.x)*smoothstep(92,101,clothMM.z);
                        strand*=smoothstep(48,54,clothMM.x)*smoothstep(85,96,clothMM.z);
                        strand=max(strand,side);
                        glint*=smoothstep(40,49,-clothMM.x);
                        half3 blue=half3(.288,.388,.649)*tint*(.93+.14*key+.05*window);
                        color=lerp(color,blue,max(glint,strand));
                    }
                    if((_HairStyle==1 || _HairStyle==2) && clothMM.y>1180 && clothMM.x>32){
                        // Separate the far temple wisp from the eye behind it.
                        // Depth changes by over 10 mm across the scan's seam.
                        float x=clothMM.x;
                        float h=clothMM.y-(_HairStyle==1?1239:1259);
                        float rootDepth=_HairStyle==1?83.5-.39*(x-54):75.2-.38*(x-54);
                        float fringe=smoothstep(rootDepth-1.8,rootDepth+1.1,clothMM.z);
                        fringe*=smoothstep(-51,-38,h)*(1-smoothstep(10,21,h));
                        fringe*=smoothstep(36,44,x)*(1-smoothstep(63,72,x));
                        half3 lockTone=half3(.75,.74,.829)*tint*(.922+.13*key+.073*window);
                        color=lerp(color,lockTone,fringe);
                    }
                    // Copper baked onto the low, forward face of the chin.
                    // Stop at the lower lip and the separate curls by the cheeks.
                    if(_HairStyle==3 && clothMM.y>1199 && clothMM.y<1235){
                        float side=abs(clothMM.x-1);
                        float cap=smoothstep(1199,1207,clothMM.y)*(1-smoothstep(1224,1235,clothMM.y));
                        cap*=smoothstep(32,41,clothMM.z)*(1-smoothstep(29,41,side));
                        float stain=smoothstep(.195,.239,color.r-color.b)*smoothstep(.025,.066,color.g-color.b);
                        color=lerp(color,peach*half3(.941,.927,.955),cap*stain);
                    }
                    if(_HairStyle==4){
                        float sx=abs(clothMM.x);
                        float panelZone=smoothstep(142,166,sx)*(1-smoothstep(254,282,sx))*
                            SeamInk(abs(clothMM.z-15)-53,5)*SeamInk(abs(clothMM.y-1002)-51,4);
                        if(panelZone>0 && i.mask.y>1){
                            half3 cloth=half3(.977,.967,.976)*(.958+.027*cos((clothMM.z-11)*.17));
                            float glyph=1-smoothstep(14,25,abs(clothMM.z-13));
                            half3 backing=lerp(tint,half3(.916,.912,.99)*(.78+.22*_Day),.52*glyph);
                            half3 ink=FoxPin(cloth,clothMM,clothAA,backing);
                            color=lerp(color,ink,panelZone*smoothstep(1,1.46,i.mask.y));
                        }
                        if(p.y<.702 && p.z>.224 && abs(p.x)<.212)
                            color=FoxApron(color,clothMM,tint,i.mask.w);
                        if(abs(p.x-.006)>.019 && abs(p.x-.006)<.067 && p.y>.935 && p.y<1.008 && p.z>.078){
                            half panel=smoothstep(.936,.952,p.y)*(1-smoothstep(.992,1.008,p.y))*
                                (1-smoothstep(.049,.066,abs(p.x-.006)))*smoothstep(.019,.023,abs(p.x-.006));
                            color=lerp(color,half3(.952,.934,.948)*tint*(1-.14*i.mask.w),panel*.92);
                        }
                    }
                }
                if(_HairStyle==6 && i.rest.w>=0 && i.rest.w<1.5 && p.y>1.16 && p.y<1.29 && p.z>.039){
                    float2 uv=i.uv*4096;
                    // The face UV islands run underneath the inward-pointing
                    // tips. Repair only those islands, never the hair above.
                    half jaw=step(3467,uv.x)*step(uv.x,3583)*step(1906,uv.y)*step(uv.y,2063);
                    jaw=max(jaw,step(3176,uv.x)*step(uv.x,3332)*step(91,uv.y)*step(uv.y,258));
                    jaw=max(jaw,step(82,uv.x)*step(uv.x,165)*step(1498,uv.y)*step(uv.y,1567));
                    half outer=smoothstep(.052,.063,abs(p.x));
                    jaw*=smoothstep(.032,.052,abs(p.x))*smoothstep(1.167,1.185,p.y)
                        *(1-smoothstep(1.227+outer*.008,1.235+outer*.010,p.y))*(1-eyes);
                    half temple=smoothstep(.046,.054,abs(p.x))*(1-smoothstep(.066,.076,abs(p.x)))*
                        smoothstep(.075,.092,p.z)*smoothstep(1.255,1.261,p.y)*(1-smoothstep(1.271,1.284,p.y));
                    half brow=(1-smoothstep(.023,.038,abs(p.x+.003)))*smoothstep(.097,.11,p.z)
                        *smoothstep(1.231,1.24,p.y)*(1-smoothstep(1.254,1.273,p.y));
                    // The point of the old bang has the same dark texels as
                    // the eyeliner but is on a separate island above the lid.
                    half remnant=smoothstep(.052,.058,-p.x)*(1-smoothstep(.066,.072,-p.x))*
                        smoothstep(.101,.105,p.z)*smoothstep(1.252,1.256,p.y)*(1-smoothstep(1.265,1.279,p.y));
                    color=lerp(color,peach*half3(.974,.957,.963),max(max(jaw,brow),max(temple,remnant)));
                }
                // The scan painted the old fringe and its cast shadow across
                // the forehead. Restrict the repair to the underlying head;
                // independent locks and their moving silhouettes stay in front.
                if(_HairStyle==6 && i.rest.w>=0 && i.rest.w<1.1 &&
                   p.y>1.245 && p.y<1.322 && p.z>.064 && abs(p.x)<.075){
                    float u=(p.x+.005)*1000,x=abs(u),y=p.y*1000;
                    float h=y+smoothstep(111,132,p.z*1000)*(1-smoothstep(1255,1292,y))*6;
                    float low=lerp(1247,1261.3,smoothstep(15,32,x));
                    float root=1309-.005*x*x;
                    half area=smoothstep(low,low+4.1,y)*(1-smoothstep(root-8,root+4,h));
                    area*=(1-smoothstep(54,68,x))*smoothstep(.076,.096,p.z);
                    half shade=smoothstep(1269,1308,h);
                    half3 tone=peach*half3(.976,.964,.962);
                    tone*=1-half3(.117,.169,.099)*shade;
                    // A slight arch follows the outer eyelid. Taper both ends
                    // and fade underneath the side lock rather than crossing it.
                    float t=(x-21)/32;
                    float arch=1271.2+4.35*sin(2.83*t)+.6*t;
                    float aa=clamp(.53*fwidth(h),.27,1.5);
                    float radius=(1.27-.51*t)*smoothstep(-.04,.18,t)*(1-smoothstep(.74,1.03,t));
                    half brow=1-smoothstep(max(0,radius-aa),radius+aa,abs(h-arch));
                    brow*=smoothstep(-.08,.06,t)*(1-smoothstep(.87,1.06,t));
                    half3 ink=half3(.314,.202,.422)*lerp(.76,1,_Day);
                    tone=lerp(tone,ink,.91*brow);
                    color=lerp(color,tone,area);
                }
                // Join the separate crown sections to a common whorl. Both
                // surfaces use this scalp-space colour near the buried roots.
                if(_HairStyle==6 && p.y>1.235 && i.rest.w>=0){
                    float sideX=abs(p.x);
                    half cap=smoothstep(.04,.069,p.z)*(1-smoothstep(.084,.125,sideX));
                    float a=atan2(p.x+.007,.047+max(0,1.396-p.y));
                    float hairline=p.y+.38*sideX;
                    half fade=smoothstep(1.347,1.381,hairline);
                    half lift=smoothstep(1.32,1.382,hairline);
                    half tintLine=.035*sin(18*a+.13)+.016*sin(41*a);
                    half3 root=half3(.485,.438,.856)*(.965+tintLine+.063*lift);
                    root+=half3(.087,.093,.128)*saturate(.28+N.y*.36+.19*window);
                    root*=lerp(half3(.709,.69,.83),half3(.99,.969,1),_Day);
                    half cover=cap*(1-smoothstep(1.415,1.434,p.y))*fade;
                    half nape=smoothstep(.018,.09,-p.z)*smoothstep(1.289,1.339,p.y);
                    color=lerp(color,root,max(cover,nape)*.955);
                }
                if(_HairStyle==6 && i.rest.w>=0 && i.rest.w<1.5 && p.y>1.313 && p.z>0){
                    // The inner ear spans several islands. Define its soft
                    // scalloped tufts in head coordinates to cross their seams.
                    float2 ear=float2(abs(p.x)-.109,p.y-1.375);
                    float2 axis=float2(.895*ear.x-.446*ear.y,.446*ear.x+.895*ear.y);
                    float d=length(axis*float2(36,27));
                    float tuft=sin(400*axis.y+1.2)+.41*sin(578*axis.y);
                    half inner=(1-smoothstep(.73,1.07,d+.086*tuft))*smoothstep(.006,.018,p.z)
                        *(1-smoothstep(.041,.055,p.z));
                    half3 lining=lerp(half3(.96,.676,.78),half3(.993,.91,.97),
                        1-smoothstep(.64,.74,d+.093*tuft));
                    color=lerp(color,lining*tint,inner*.89);
                }
                UNITY_BRANCH if(_HairStyle==4 && i.rest.w>=0 && i.rest.w<1.5 && p.y>1.329 && p.y<1.429){
                    // Ear lining is confined to the front cup in head space.
                    // In projection the ear overlaps both the shell and the hair.
                    float fx=abs(clothMM.x-6), fy=clothMM.y-1350;
                    float fz=clothMM.z-(clothMM.x<0?6:0);
                    float inner=fy-1.03*(fx-134)+12;
                    float rim=28+.4*(fx-123)-fy;
                    half inside=smoothstep(111,126,fx)*(1-smoothstep(169,196,fx))
                         *smoothstep(-8,2,inner)*(1-smoothstep(14,26,fz))
                         *smoothstep(-12,-2,rim)*smoothstep(-13,4,fy);
                    float depth=fz+.26*(fx-135);
                    inside*=smoothstep(-18,-4,depth);
                    // Continue the dark outer fur around the fold. Fade out at
                    // the socket before reaching the separate locks behind it.
                    half shell=smoothstep(96,110,fx)*smoothstep(-76,-61,fz)
                        *(1-smoothstep(-21,-6,depth))*smoothstep(-21,-3,fy)
                        *(1-smoothstep(58,74,fy))*(1-smoothstep(170,215,fx));
                    half3 fur=half3(.065,.074,.121)*tint*(.85+.2*key+.15*window);
                    fur+=half3(.024,.030,.047)*edge;
                    color=lerp(color,fur,shell);
                    half tuft=1-smoothstep(132,149,fx-.24*fy+1.8*sin(.53*fy));
                    half3 lining=lerp(half3(.31,.267,.42),half3(.84,.798,.878),tuft);
                    color=lerp(color,lining*tint*(.88+.13*key+.05*window),inside*.95);
                }
                UNITY_BRANCH if(_HairStyle==6 && i.rest.w>=0 && i.rest.w<1.5){
                    if(p.y>1.15 && abs(p.x)>.068)color=CatEars(color,p*1000,key,window);
                    if(p.z<-.026 && p.y<.906 && p.y>.485)
                        color=CatBack(color,p*1000,key,window);
                    if(i.rest.w<1.1 && p.y>.568 && p.y<1.105 && p.z>-.023 && abs(p.x)<.18)
                        color=CatDress(color,p*1000,peach,key,window,i.mask.w,N,V);
                }
                UNITY_BRANCH if(_HairStyle==6 && i.rest.w>=0 && i.rest.w<1.1 &&
                   p.y>.953 && p.y<1.20 && abs(p.x)<.098 && p.z>-.030){
                    color=CatCollar(color,p,i.uv,peach,tint,key,window,i.mask.w);
                }
                UNITY_BRANCH if(_HairStyle==3 && i.rest.w>=0 && i.rest.w<1.5 &&
                    abs(clothMM.x)<78 && clothMM.z>60 && clothMM.y>1247 && clothMM.y<1365)
                    color=CopperBrow(color,clothMM,peach,tint);
                UNITY_BRANCH if((_HairStyle==4 || _HairStyle==5) && i.rest.w>=0 && i.rest.w<1.5 &&
                    abs(clothMM.x)<81 && clothMM.y>1250 && clothMM.y<1344 && clothMM.z>52)
                    color=BrowParting(color,clothMM,peach,tint,light);
                UNITY_BRANCH if(i.rest.w>=0 && i.rest.w<1.5 && _LidShape.x>0 && abs(pixel.y-_IrisLeft.y)<39 && p.z>.034){
                    float2 gazePos=pixel;
                    if(_HairStyle==6){
                        // The cat's inner fringe was raised after UV projection.
                        float dist=abs(clothMM.x+5);
                        float lift=smoothstep(109-.0023*dist*dist,117-.0023*dist*dist,clothMM.z)*
                            smoothstep(1236,1248,clothMM.y)*(1-smoothstep(54,83,dist));
                        lift*=(1-smoothstep(1253,1293,clothMM.y))*(8+4*smoothstep(16,32,dist));
                        gazePos.y-=1.12*lift;
                    }
                    color=PortraitLids(color,gazePos,peach,tint,V,clothMM);
                }
                // The old trim was painted across multiple atlas islands.
                // Blend it back into the hat or temple under the raised parts.
                UNITY_BRANCH if(i.rest.w>=0 && i.rest.w<1.5 && clothMM.y>1230){
                    if(_HairStyle==5 && clothMM.y>1370 && clothMM.x>25){
                        float3 oldTrim=(clothMM-float3(116,1409,49))/float3(29,32,28);
                        float3 track=(clothMM-float3(73,1440,68))/float3(52,43,24);
                        half panel=1-smoothstep(.52,1.04,min(dot(oldTrim,oldTrim),dot(track,track)));
                        // Exclude the cream rolled brim at the edge of the cap.
                        panel*=1-smoothstep(90,99,clothMM.z);
                        half sheen=saturate(.63+.34*key+.08*window);
                        color=lerp(color,half3(.165,.173,.389)*tint*(.80+.27*sheen),panel);
                    }
                    if(_HairStyle==7 && clothMM.y<1311 && abs(clothMM.x)>85){
                        float3 spot=(float3(abs(clothMM.x),clothMM.yz)-float3(103,1275,9))/float3(17,42,32);
                        half swept=1-smoothstep(.51,1.32,dot(spot,spot));
                        half lay=.87+.073*cos(clothMM.z*.52+clothMM.y*.23);
                        color=lerp(color,half3(.85,.698,.609)*tint*lay,swept);
                    }
                }
                UNITY_BRANCH if(_HairStyle==7 && i.rest.w>=0 && i.rest.w<1.5 && p.y>1.03 &&
                    (p.y>1.17 || abs(p.x)>.1) && (p.z<.045 || p.y>1.247))
                    color=TiedHair(color,clothMM,tint,dot(paint,half3(.25,.63,.12)));
                UNITY_BRANCH if(_HairStyle==7 && i.rest.w>=0 && i.rest.w<1.5 &&
                     abs(clothMM.x)<113 && clothMM.y>965 && clothMM.y<1112 && clothMM.z>-40)
                    color=CravatBacking(color,clothMM,tint);
                UNITY_BRANCH if(i.rest.w>=0 && i.rest.w<1.5 && _HairStyle>=1 && _HairStyle!=6 && _HairStyle<=7 &&
                     abs(clothMM.x)<90 && clothMM.y>878 && clothMM.y<1182 && clothMM.z>4)
                    color=CollarLining(color,clothMM,tint);
                UNITY_BRANCH if(_HairStyle==1 && i.rest.w>=0 && i.rest.w<1.5 &&
                     abs(clothMM.x)<85 && clothMM.y>735 && clothMM.y<1162 && clothMM.z>26)
                    color=DragonSilk(color,clothMM,tint,clothAA);
                UNITY_BRANCH if(_HairStyle==1 && i.rest.w>=0 && i.rest.w<1.5 && clothMM.y<1046)
                    color=DragonEmbroidery(color,clothMM,tint,clothAA,i.mask.y);
                UNITY_BRANCH if(i.rest.w>=0 && i.rest.w<1.5 && clothMM.z>-101 && clothMM.z<213 &&
                    clothMM.y>611 && clothMM.y<1035 && abs(clothMM.x)<358 && _HairStyle>=2 && _HairStyle<=7 && _HairStyle!=6)
                    color=DressFacing(color,clothMM,tint,min(clothAA,1.85),i.mask.w);
                UNITY_BRANCH if(_HairStyle==7 && i.rest.w>6.5 && i.uv.y>=2)
                    color=SweptBlonde(i.uv,i.mask.xyz,tint,N,V,p);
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
        // A restrained, coloured silhouette. Offset away from the eye to
        // avoid outlining every small crease in the scan. Keep the width in
        // screen pixels within limits at both room and portrait distances.
        Pass
        {
            Name "Always"
            Tags { "LightMode"="Always" }
            Cull Front
            ZWrite On
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex edgeVertex
            #pragma fragment edgePixel
            sampler2D _MainTex;
            half _Day, _WhaleHair, _HairStyle;
            struct EdgeIn {
                float4 p:POSITION; float3 n:NORMAL; float2 uv:TEXCOORD0;
                float4 mask:TEXCOORD1; float4 rest:TEXCOORD2; float4 locks:TEXCOORD3;
            };
            struct EdgeOut {
                float4 p:SV_POSITION; float2 uv:TEXCOORD0; half4 dye:TEXCOORD1; half coverage:TEXCOORD2;
            };
            EdgeOut edgeVertex(EdgeIn a) {
                EdgeOut o;
                MoveLocks(a.p,a.n,a.rest.xyz,a.locks);
                Cushion(a.p,a.rest.xyz);
                float3 eye=UnityObjectToViewPos(a.p);
                float3 n=normalize(mul((float3x3)UNITY_MATRIX_IT_MV,a.n));
                float texel=2*abs(eye.z)/max(1,_ScreenParams.y*abs(UNITY_MATRIX_P._m11));
                float width=clamp(texel*.79,.00023,.00104);
                if(a.rest.w<1.5)width*=1-.38*a.mask.x;
                if(a.rest.w>1.5 && a.rest.w<5.5)width*=.47;

                eye.xy+=width*n.xy;
                eye.z-=width*2.38;
                o.p=mul(UNITY_MATRIX_P,float4(eye,1));
                o.uv=a.uv;
                o.dye=half4(a.rest.w>5.5?a.mask.xyz:a.rest.xyz,step(1.5,a.rest.w));
                if(a.locks.w<0)o.dye=half4(a.locks.xyz,1);
                // The folded apron and underskirt intersect in the seated
                // pose. Their back faces must not ink over the embroidery.
                o.coverage=(_WhaleHair>.5 && a.rest.w<1.5 && a.locks.w>=0)
                    ? a.rest.y-.864 : 1;
                // A back-facing fold can paint a solid brown patch through
                // a split ponytail. Exclude hair from the inverted hull,
                // including the shoulder-level return of the twin tails.
                if(a.rest.w>5.5||a.locks.w<0)o.coverage=-1;
                if(_HairStyle>.5 && a.rest.w<1.5 && a.locks.w>=0){
                    float back=min(-a.rest.z-.030,a.rest.y-.666);
                    float tail=min(abs(a.rest.x)-.141,a.rest.y-.71);
                    float zone=max(a.rest.y-1.172,back);
                    if(_HairStyle==7)zone=max(zone,tail);
                    // The inverted hull samples the old atlas. Suppress its
                    // internal seams under the new cloth and the waist pins.
                    if(_HairStyle>=2 && _HairStyle<=7){
                        float panel=min(.154-abs(a.rest.x),a.rest.z-.028);
                        zone=max(zone,min(panel,min(a.rest.y-.593,1.041-a.rest.y)));
                    }
                    float throat=min(.061-abs(a.rest.x),a.rest.y-1.061);
                    zone=max(zone,throat);
                    if(_HairStyle==4){
                        zone=max(zone,min(.216-abs(a.rest.x),a.rest.z-.222));
                        zone=max(zone,min(min(abs(a.rest.x)-.149,a.rest.y-.932),1.074-a.rest.y));
                    }
                    // Do not outline the back of the original raised jewels.
                    if(_HairStyle==6){
                        float inset=min(.089-abs(a.rest.x),a.rest.z+.024);
                        zone=max(zone,min(inset,a.rest.y-.957));
                        zone=max(zone,min(min(.139-abs(a.rest.x),a.rest.z-.048),a.rest.y-.598));
                    }
                    o.coverage=min(o.coverage,-zone);
                }
                return o;
            }
            half4 edgePixel(EdgeOut i):SV_Target{
                clip(i.coverage);
                half3 c=tex2D(_MainTex,i.uv).rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    c=LinearToGammaSpace(c);
                #endif
                c=lerp(c,i.dye.xyz,i.dye.w);
                half warm=smoothstep(.026,.14,c.r-c.b);
                half pale=smoothstep(.39,.88,dot(c,half3(.24,.6,.16)));
                c=c*(half3(.438,.40,.454)+.235*pale)+half3(.024,.022,.056)+warm*half3(.056,.021,.008);
                c*=lerp(.79,1.0,_Day);
                #ifndef UNITY_COLORSPACE_GAMMA
                    c=GammaToLinearSpace(c);
                #endif
                return half4(c,1);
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
                Cushion(v.vertex,v.rest.xyz);
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }
            float4 shadowFrag(ShadowOutput i) : SV_Target { SHADOW_CASTER_FRAGMENT(i) }
            ENDCG
        }
    }
    Fallback "Diffuse"
}
