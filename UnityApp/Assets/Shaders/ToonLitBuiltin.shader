// Toon Lit, ported from URP 17 (Scripts For Unity, MIT) to Built-in.
// Two-band cel from _WorldSpaceLightPos0, hard specular, rim, inverted-hull outline (~1.4px).
Shader "WhaleFocus/ToonLitBuiltin"
{
    Properties
    {
        [MainTexture] _MainTex ("Base Map", 2D) = "white" {}
        [MainColor] _Color ("Base Color", Color) = (1, 0.62, 0.38, 1)
        _ShadowColor ("Shadow Color", Color) = (0.42, 0.33, 0.55, 1)
        _ShadowThreshold ("Shadow Threshold", Range(-1, 1)) = 0
        _BandSoftness ("Band Softness", Range(0.001, 0.2)) = 0.02
        [HDR] _SpecularColor ("Specular Color", Color) = (0.9, 0.9, 0.9, 1)
        _Glossiness ("Specular Size", Range(4, 256)) = 48
        [HDR] _RimColor ("Rim Color", Color) = (1, 1, 1, 1)
        _RimPower ("Rim Power", Range(0.25, 8)) = 1
        _RimAmount ("Rim Amount", Range(0, 1)) = 0.72
        _RimThreshold ("Rim Threshold", Range(0.01, 1)) = 0.12
        _AmbientStrength ("Ambient Strength", Range(0, 1)) = 0.35
        _LightGain ("Light Gain", Float) = 1
        _AddGain ("Additional Light Gain", Float) = 1
        _OutlineColor ("Outline Color", Color) = (0.09, 0.07, 0.11, 1)
        _OutlineWidth ("Outline Width (px)", Range(0, 8)) = 1.4
        [Enum(UnityEngine.Rendering.CullMode)] _CullMode ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }

        CGINCLUDE
        #include "UnityCG.cginc"
        #include "Lighting.cginc"
        #include "AutoLight.cginc"

        sampler2D _MainTex;
        float4 _MainTex_ST;
        fixed4 _Color, _ShadowColor, _SpecularColor, _RimColor, _OutlineColor;
        float _ShadowThreshold, _BandSoftness, _Glossiness, _RimPower, _RimAmount, _RimThreshold;
        float _AmbientStrength, _LightGain, _AddGain, _OutlineWidth;

        float3 LightDir(float3 wp)
        {
            return normalize(_WorldSpaceLightPos0.xyz - wp * _WorldSpaceLightPos0.w);
        }

        float3 SafeVC(fixed4 c)
        {
            return dot(c.rgb, 1) < 0.001 ? float3(1, 1, 1) : c.rgb;
        }

        // Source formula. Shadow tint is multiplied by the same light energy so a dim key
        // (this scene's key is ~0.18) cannot invert the bands. At intensity 1, gain 1, it matches URP.
        float3 Cel(float3 n, float3 wp, float2 uv, fixed4 vcol, float atten, float isAdd, out float band)
        {
            float3 L = LightDir(wp);
            float ndl = dot(n, L);
            band = smoothstep(_ShadowThreshold - _BandSoftness, _ShadowThreshold + _BandSoftness, ndl);
            float3 albedo = tex2D(_MainTex, uv).rgb * _Color.rgb * SafeVC(vcol);
            float3 lc = _LightColor0.rgb * (isAdd > 0.5 ? _AddGain : _LightGain);
            if (isAdd > 0.5)
            {
                band = smoothstep(0.0, 0.45, ndl);
                return albedo * lc * atten * band;
            }
            band *= atten;
            float3 color = lerp(albedo * _ShadowColor.rgb, albedo, band) * lc;
            float3 V = normalize(_WorldSpaceCameraPos.xyz - wp);
            float3 H = normalize(L + V);
            float spec = pow(saturate(dot(n, H)), _Glossiness) * band;
            float3 boost = max(lc, 0.35);
            color += smoothstep(0.48, 0.52, spec) * _SpecularColor.rgb * boost;
            float rim = pow(1.0 - saturate(dot(V, n)), _RimPower) * pow(saturate(ndl), _RimThreshold);
            color += smoothstep(_RimAmount - 0.01, _RimAmount + 0.01, rim) * _RimColor.rgb * boost;
            color += albedo * ShadeSH9(float4(n, 1)) * _AmbientStrength;
            return color;
        }
        ENDCG

        Pass
        {
            Name "OUTLINE"
            Tags { "LightMode"="Always" }
            Cull Front
            ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; UNITY_FOG_COORDS(0) };
            v2f vert(appdata v)
            {
                v2f o;
                float3 vp = UnityObjectToViewPos(v.vertex.xyz);
                float4 cp = mul(UNITY_MATRIX_P, float4(vp, 1));
                float4 cb = mul(UNITY_MATRIX_P, float4(vp.xy, vp.z - 0.004, 1));
                cp.z = cb.z / max(cb.w, 1e-5) * cp.w;
                float3 vn = mul((float3x3)UNITY_MATRIX_IT_MV, v.normal);
                float2 dir = TransformViewToProjection(vn.xy);
                float len = length(dir);
                dir = len > 1e-5 ? dir / len : float2(0, 0);
                cp.xy += dir * (_OutlineWidth * 2.0 / _ScreenParams.xy) * cp.w;
                o.pos = cp;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                clip(_OutlineWidth - 1e-4);
                fixed3 c = _OutlineColor.rgb;
                UNITY_APPLY_FOG(i.fogCoord, c);
                return fixed4(c, 1);
            }
            ENDCG
        }

        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull [_CullMode]
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #pragma multi_compile_fog
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 wn : TEXCOORD1;
                float3 wp : TEXCOORD2;
                fixed4 col : COLOR;
                UNITY_FOG_COORDS(3)
            };
            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.wn = UnityObjectToWorldNormal(v.normal);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.col = v.color;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                // 角色主光不投影；衰减按 1，和 ToonVC 的 ForwardBase 一致。
                float band;
                float3 c = Cel(normalize(i.wn), i.wp, i.uv, i.col, 1, 0, band);
                UNITY_APPLY_FOG(i.fogCoord, c);
                return fixed4(c, 1);
            }
            ENDCG
        }

        Pass
        {
            Tags { "LightMode"="ForwardAdd" }
            Cull [_CullMode]
            Blend One One
            ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdadd
            #pragma multi_compile_fog
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 wn : TEXCOORD1;
                float3 wp : TEXCOORD2;
                fixed4 col : COLOR;
                UNITY_FOG_COORDS(3)
            };
            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.wn = UnityObjectToWorldNormal(v.normal);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.col = v.color;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_LIGHT_ATTENUATION(atten, 0, i.wp);
                float band;
                float3 c = Cel(normalize(i.wn), i.wp, i.uv, i.col, atten, 1, band);
                UNITY_APPLY_FOG(i.fogCoord, c);
                return fixed4(c, 1);
            }
            ENDCG
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            Cull [_CullMode]
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcaster
            #include "UnityCG.cginc"
            struct v2f { V2F_SHADOW_CASTER; };
            v2f vert(appdata_base v)
            {
                v2f o;
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }
            float4 frag(v2f i) : SV_Target { SHADOW_CASTER_FRAGMENT(i) }
            ENDCG
        }
    }
    Fallback "Diffuse"
}
