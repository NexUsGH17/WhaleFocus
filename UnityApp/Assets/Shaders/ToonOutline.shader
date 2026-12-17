// WO-024：角色反向外壳描边。Cull Front + 顶点沿法线外扩（屏幕空间像素宽，随距离不变粗细）。
// 由 SceneFactory 给角色每个 SkinnedMeshRenderer 生成一份同 mesh / 同骨骼的副本使用。
Shader "WhaleFocus/ToonOutline"
{
    Properties
    {
        _OutlineColor ("Outline Color", Color) = (0.043, 0.055, 0.094, 1)   // #0B0E18
        _OutlineWidth ("Outline Width (px)", Float) = 1.8
        _ZBias ("View Depth Push (m)", Float) = 0.02
        _MainTex ("Alpha Source", 2D) = "white" {}
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.5
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+10" }
        Pass
        {
            Name "OUTLINE"
            Tags { "LightMode"="Always" }
            Cull Front
            ZWrite On
            ZTest LEqual
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _OutlineColor;
            float _OutlineWidth, _ZBias, _Cutoff;
            sampler2D _MainTex;
            float4 _MainTex_ST;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                // 先在视空间往后推 _ZBias 米：外壳只从轮廓边缘露出来，不会和双面发片/叠层衣服抢深度
                // 只推深度、不动屏幕位置（否则离画面中心越远，外壳越往中心偏，线和轮廓错开）
                float3 vp = UnityObjectToViewPos(v.vertex.xyz);
                float4 cp = mul(UNITY_MATRIX_P, float4(vp, 1));
                float4 cb = mul(UNITY_MATRIX_P, float4(vp.xy, vp.z - _ZBias, 1));
                cp.z = cb.z / cb.w * cp.w;
                float3 vn = mul((float3x3)UNITY_MATRIX_IT_MV, v.normal);
                float2 dir = TransformViewToProjection(vn.xy);
                float len = length(dir);
                dir = len > 1e-5 ? dir / len : float2(0, 0);
                // 像素 → NDC：2/屏宽；乘 w 抵消透视除法 → 屏幕上恒定像素宽
                cp.xy += dir * (_OutlineWidth * 2.0 / _ScreenParams.xy) * cp.w;
                o.pos = cp;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                clip(tex2D(_MainTex, i.uv).a - _Cutoff);   // 发片/镂空蕾丝：透明处不出描边
                return _OutlineColor;
            }
            ENDCG
        }
    }
    Fallback Off
}
