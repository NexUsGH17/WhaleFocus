// WO-021：全屏调色（内置管线，零依赖）。
// 由 CameraGrade 用 CommandBuffer 插在 BeforeForwardAlpha —— 只处理不透明场景，HUD（透明队列）不进后期。
// WO-038: bright extraction RT, four-tap bloom composite, split tone and film grain.
Shader "WhaleFocus/UiGrade"
{
    Properties
    {
        _MainTex ("Source", 2D) = "black" {}
        _Exposure ("Exposure", Float) = 1.0
        _Contrast ("Contrast", Float) = 1.15
        _Saturation ("Saturation", Float) = 1.15
        _ShadowTint ("Shadow Tint", Color) = (0.0863, 0.1961, 0.2902, 1)
        _HighlightTint ("Highlight Tint", Color) = (1.0, 0.851, 0.6275, 1)
        _WhiteCap ("Highlight Cap", Color) = (0.860, 0.840, 0.800, 1)   // WO-024：略降，白围裙留层次
        _BloomThreshold ("Bloom Threshold", Float) = 0.82
        _BloomStrength ("Bloom Strength", Float) = 0.245
        _BloomRadius ("Bloom Radius (px)", Float) = 2.5
        _Vignette ("Vignette", Float) = 0.4725
        _Lift ("Shadow Lift", Float) = 0.004
        _VignetteColor ("Vignette Color", Color) = (0.01, 0.02, 0.05, 1)
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment extract
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _BloomThreshold;
            float4 extract(v2f_img i) : SV_Target
            {
                float3 c = tex2D(_MainTex, i.uv).rgb;
                float peak = max(c.r, max(c.g, c.b));
                return float4(c * max(0, peak - _BloomThreshold) / max(peak, 0.001), 1);
            }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _WfBloomTex;
            float4 _MainTex_TexelSize;
            float _Exposure, _Contrast, _Saturation, _BloomThreshold, _BloomStrength, _BloomRadius, _Vignette, _Lift;
            float4 _ShadowTint, _HighlightTint, _WhiteCap, _VignetteColor;

            float4 frag(v2f_img i) : SV_Target
            {
                float2 uv = i.uv;
                float3 c = tex2D(_MainTex, uv).rgb * _Exposure;

                float2 o = abs(_MainTex_TexelSize.xy) * _BloomRadius * 0.7071;
                float3 bloom = tex2D(_WfBloomTex, uv + o).rgb
                    + tex2D(_WfBloomTex, uv - o).rgb
                    + tex2D(_WfBloomTex, uv + float2(o.x, -o.y)).rgb
                    + tex2D(_WfBloomTex, uv + float2(-o.x, o.y)).rgb;
                c += bloom * 0.25 * _BloomStrength;

                // 分离色调：暗部推向深蓝、亮部微暖
                float l = dot(c, float3(0.2126, 0.7152, 0.0722));
                c += _ShadowTint.rgb * (1 - saturate(l * 2.5)) * 0.10;
                c = lerp(c, c * _HighlightTint.rgb, saturate(l * 1.6 - 0.6) * 0.25);

                // 对比度（以 0.18 为支点），把灰雾压下去
                c = max(0, (c - 0.18) * _Contrast + 0.18);

                // 饱和度
                l = dot(c, float3(0.2126, 0.7152, 0.0722));
                c = max(0, lerp(l.xxx, c, _Saturation));

                // WO-024：暗部抬亮（lift），别死黑——只作用于暗部，高光不动
                c = c + _Lift * (1 - saturate(c * 3.0));

                // 软肩色调映射：0.5 以上逐渐压到 _WhiteCap（WO-024：肩部从 0.6 提前到 0.5，白布高光不再一片平）
                float3 knee = 0.5 * _WhiteCap.rgb / 0.88;
                float3 over = max(0, c - knee);
                float3 room = _WhiteCap.rgb - knee;
                c = min(c, knee) + room * (1 - exp(-over / max(1e-3, room)));

                // 暗角
                float2 d = (uv - 0.5) * float2(1.25, 1.0);
                float v = saturate(dot(d, d) * 2.2);
                c = lerp(c, _VignetteColor.rgb, v * v * _Vignette * 1.8);

                float grain = frac(sin(dot(floor(uv / abs(_MainTex_TexelSize.xy)),
                    float2(12.9898, 78.233)) + _Time.y) * 43758.5453);
                return float4(saturate(c + (grain * 2 - 1) * 0.008), 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
