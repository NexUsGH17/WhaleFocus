Shader "WhaleFocus/RiverCurrent"
{
    Properties
    {
        _MainTex ("Waterfront", 2D) = "white" {}
        _Color ("Sky tint", Color) = (1,1,1,1)
        _Waves ("Ripple profile", 2D) = "gray" {}
        _River ("Waterline, first light, spacing, night", Vector) = (248,31,112,0)
        _Current ("Phase, roughness, glints, unused", Vector) = (0,1,1,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex, _Waves;
            float4 _MainTex_TexelSize, _River, _Current;
            half4 _Color;

            struct Varying
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varying vert(appdata_base input)
            {
                Varying o;
                o.pos = UnityObjectToClipPos(input.vertex);
                o.uv = input.texcoord;
                return o;
            }

            half4 frag(Varying i) : SV_Target
            {
                float2 p = i.uv * _MainTex_TexelSize.zw;
                float depth = _River.x - p.y;
                // Keep the original mip footprint when a wave bends the reflection.
                float2 dx = ddx(i.uv), dy = ddy(i.uv);
                UNITY_BRANCH if (depth <= 0.0)
                    return tex2Dgrad(_MainTex,i.uv,dx,dy) * _Color;

                float v = saturate(depth / _River.x);
                float bank = smoothstep(0.0,14.0,depth);
                float time = _Current.x;
                // The far bank compresses the wave spacing. Integer turns over
                // a shared cycle let both tileable currents wrap without a cut.
                float2 q = float2(p.x,depth*(1.68-0.58*v));
                q.y += 2.4*sin(p.x*0.017+depth*0.035);
                float2 large = float2(536.0,232.0), small = float2(333.0,140.0);
                float2 longUV = q / large - time * float2(7.0,1.0);
                float2 shortUV = q / small - time * float2(14.0,-2.0);
                float2 rate = _MainTex_TexelSize.zw * float2(1,1.68-1.16*v);
                float2 slow = tex2Dgrad(_Waves,longUV,dx*rate/large,dy*rate/large).rg * 2.0 - 1.0;
                float2 fast = tex2Dgrad(_Waves,shortUV+slow*float2(0.009,0.005),
                    dx*rate/small,dy*rate/small).rg * 2.0 - 1.0;
                float2 slope = lerp(slow,fast,0.16 + 0.22*v);
                float2 offset = float2(slope.y*14.0, slope.x*5.0)
                    * bank * (0.43+0.78*v) * _Current.y;
                float2 uv = i.uv + offset * _MainTex_TexelSize.xy;
                // Defocus the static sky grain as it recedes under the moving facets.
                float footprint = 1.0 + bank * 0.74;
                half4 base = tex2Dgrad(_MainTex,uv,dx*footprint,dy*footprint);

                // Broken columns below the actual promenade lamps. Only the
                // glitter travels downstream, the light sources stay anchored.
                float lamp = abs(frac((p.x+offset.x-_River.y)/_River.z+0.5)-0.5)*_River.z;
                float glow = (1.0-smoothstep(1.5,9.0+v*32.0,lamp)) * (1.0-v) * _River.w;
                float crest = smoothstep(0.12,0.72,slope.x + 0.17*fast.x);
                float trough = saturate(-slope.x*1.6);
                float3 light = lerp(float3(0.69,0.92,1),float3(0.33,0.58,0.96),_River.w);
                float3 glitter = light*(0.225*crest + 0.095*slope.x)
                    + float3(1,0.69,0.32)*glow*(0.54*crest+0.12*slope.x);
                base.rgb += bank * (glitter*_Current.z - base.rgb*(0.18*trough));
                return half4(max(0.0,base.rgb),base.a) * _Color;
            }
            ENDCG
        }
    }
}
