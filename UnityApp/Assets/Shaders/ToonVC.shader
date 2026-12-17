Shader "Custom/ToonVC"
{
    // 皮肤/脸用的两段式卡通着色。WO-022：之前没有 LightMode，不吃灯光颜色/强度，
    // 脸永远是贴图原色（发白）。现在走 ForwardBase（主平行光 + 环境）+ ForwardAdd（点/聚光补光）。
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _ShadeColor ("Shade Tint", Color) = (0.353,0.361,0.541,1)   // #5A5C8A 冷紫暗部
        _ShadeStrength ("Shade Strength", Range(0,1)) = 0.45
        _Threshold ("Lit Threshold", Range(0,1)) = 0.5
        _Soft ("Terminator Softness", Range(0.001,0.5)) = 0.08
        _LightGain ("Light Gain", Float) = 1.0
        _AmbientGain ("Ambient Gain", Float) = 1.0
        _AddGain ("Additional Light Gain", Float) = 1.0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        CGINCLUDE
        #include "UnityCG.cginc"
        #include "AutoLight.cginc"
        #include "Lighting.cginc"

        sampler2D _MainTex;
        float4 _MainTex_ST;
        fixed4 _Color;
        fixed4 _ShadeColor;
        float _ShadeStrength, _Threshold, _Soft, _LightGain, _AmbientGain, _AddGain;

        struct appdata
        {
            float4 vertex : POSITION;
            float3 normal : NORMAL;
            float2 uv : TEXCOORD0;
            fixed4 color : COLOR;
        };

        struct v2f
        {
            float4 pos : SV_POSITION;
            float2 uv : TEXCOORD0;
            fixed4 col : COLOR;
            float3 wn : TEXCOORD1;
            float3 wp : TEXCOORD2;
        };

        v2f vert (appdata v)
        {
            v2f o;
            o.pos = UnityObjectToClipPos(v.vertex);
            o.uv = TRANSFORM_TEX(v.uv, _MainTex);
            o.col = v.color;
            o.wn = UnityObjectToWorldNormal(v.normal);
            o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
            return o;
        }

        // 卡通明暗：亮部 = 1，暗部 = 冷紫 ShadeColor
        float3 Band(float ndl)
        {
            float lit = smoothstep(_Threshold - _Soft, _Threshold + _Soft, ndl);
            float3 dark = lerp(float3(1,1,1), _ShadeColor.rgb, _ShadeStrength * 2.0);
            return lerp(dark, float3(1,1,1), lit);
        }
        ENDCG

        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragBase
            #pragma multi_compile_fwdbase

            fixed4 fragBase (v2f i) : SV_Target
            {
                float3 n = normalize(i.wn);
                fixed4 tex = tex2D(_MainTex, i.uv) * i.col * _Color;
                float3 L = normalize(_WorldSpaceLightPos0.xyz);
                float ndl = dot(n, L) * 0.5 + 0.5;          // half-lambert，保留脸颊/鼻梁过渡
                float3 direct = _LightColor0.rgb * Band(ndl) * _LightGain;
                float3 amb = ShadeSH9(float4(n, 1)) * _ShadeColor.rgb * 2.0 * _AmbientGain;   // 环境光偏冷紫
                return fixed4(tex.rgb * (direct + amb), 1);
            }
            ENDCG
        }

        Pass
        {
            Tags { "LightMode"="ForwardAdd" }
            Blend One One
            ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragAdd
            #pragma multi_compile_fwdadd

            fixed4 fragAdd (v2f i) : SV_Target
            {
                float3 n = normalize(i.wn);
                fixed4 tex = tex2D(_MainTex, i.uv) * i.col * _Color;
                float3 L = _WorldSpaceLightPos0.w > 0.5 ? normalize(_WorldSpaceLightPos0.xyz - i.wp) : normalize(_WorldSpaceLightPos0.xyz);
                UNITY_LIGHT_ATTENUATION(atten, 0, i.wp);
                float ndl = saturate(dot(n, L));
                return fixed4(tex.rgb * _LightColor0.rgb * atten * smoothstep(0.0, 0.35, ndl) * _AddGain, 1);
            }
            ENDCG
        }
    }
    Fallback "Diffuse"
}
