Shader "WhaleFocus/WideDisplay"
{
    Properties
    {
        _MainTex ("Codex or task", 2D) = "black" {}
        _Desktop ("Panorama", 2D) = "black" {}
        _Secondary ("Optional left image", 2D) = "black" {}
        _ShowSecondary ("Show left image", Float) = 0
        _PanelRatio ("Native aspect", Float) = 3.555556
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex, _Desktop, _Secondary;
            float _ShowSecondary, _PanelRatio;
            struct Vertex { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            Vertex vert(appdata_base v)
            {
                Vertex o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }
            // Each floating window is 16:9. Distances here use panel height.
            half3 window(half3 bg, sampler2D image, float2 p)
            {
                float2 d = (p - .5)*float2(16.0/9.0,1);
                float2 q = abs(d)-float2(.799111,.441);
                float dist = length(max(q,0))+min(max(q.x,q.y),0)-.021;
                float aa = max(.0004,.6*fwidth(dist));
                float mask = 1-smoothstep(-aa,aa,dist);
                half3 color = tex2D(image,(p-.5)/.924+.5).rgb;
                half outline = 1-smoothstep(0,aa+.002,abs(dist));
                bg *= .71+.29*smoothstep(0,.035,dist);
                return lerp(bg,color,mask)+outline*half3(.065,.074,.094);
            }
            half4 frag(Vertex i) : SV_Target
            {
                float2 uv = i.uv;
                // Keep both the wallpaper and the live task text at their
                // native aspect. Smaller panels use a single larger work area.
                float2 crop=float2((uv.x-.36)*(_PanelRatio/(32.0/9.0))+.36,uv.y);
                half3 c = tex2D(_Desktop,crop).rgb;
                if (_PanelRatio>3)
                {
                    float2 left = float2(uv.x*2,uv.y);
                    if (_ShowSecondary>.5) c = window(c,_Secondary,left);
                    c = window(c,_MainTex,left-float2(1,0));
                }
                else if (_PanelRatio>2)
                    c=window(c,_MainTex,float2((uv.x-.597)*_PanelRatio/(16.0/9.0)+.5,uv.y));
                else
                    c=tex2D(_MainTex,uv).rgb;
                // Broad, faint sheen on the glass, independent of the room's exposure.
                float glint = saturate(1-abs(uv.x+.105*uv.y-.21)*4);
                c += half3(.018,.023,.037)*glint*glint;
                return half4(c,1);
            }
            ENDCG
        }
    }
}
