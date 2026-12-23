// SH05: MK05가 고른 검신 띠를 왼쪽 아래에서 오른쪽 위로 흘린다. 장비 알파 밖은 그리지 않는다.
Shader "HephaestusForge/EnergyFlow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Equipment", 2D) = "white" {}
        _MaskTex ("MK05", 2D) = "black" {}
        [PerRendererData] _FlowColor ("Color", Color) = (0, 0, 0, 0)
        [PerRendererData] _FlowOffset ("Mask Offset (UV) / Phase", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha One

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            sampler2D _MaskTex;
            float4 _FlowColor;
            float4 _FlowOffset;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata input)
            {
                v2f output;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                return output;
            }

            float4 frag(v2f input) : SV_Target
            {
                float weapon = tex2D(_MainTex, input.uv).a;
                float mask = tex2D(_MaskTex, input.uv - _FlowOffset.xy).r;
                // 도트 한 칸 안에서는 밝기가 달라지지 않게 한다.
                float2 cell = floor(input.uv * _MainTex_TexelSize.zw) * _MainTex_TexelSize.xy;
                float wave = frac((cell.x + cell.y) * 1.5 - _FlowOffset.z);
                float light = 0.25 + 0.75 * smoothstep(0.55, 1, wave);
                return float4(_FlowColor.rgb, _FlowColor.a * weapon * mask * light);
            }
            ENDCG
        }
    }
}
