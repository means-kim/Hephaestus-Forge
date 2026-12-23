Shader "Hephaestus/ForgeHeat"
{
    Properties
    {
        [PerRendererData] _MainTex ("Background", 2D) = "white" {}
        _FurnaceMask ("Furnace", 2D) = "black" {}
        _HeatMask ("Heat", 2D) = "black" {}
        _Phase ("Phase", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex, _FurnaceMask, _HeatMask;
            float _Phase;
            struct Vertex
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };
            Vertex vert(appdata_full input)
            {
                Vertex output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.uv = input.texcoord.xy;
                output.color = input.color;
                return output;
            }
            fixed4 frag(Vertex input) : SV_Target
            {
                // BG05의 화덕 입구 기준. 마스크 바깥은 텍스처 반복 설정과 관계없이 제외한다.
                float2 uv = input.uv;
                float2 local = (uv - float2(0.132, 0.39)) / float2(0.133, 0.236) + 0.5;
                float2 maskUV = saturate(local);
                fixed4 furnace = tex2D(_FurnaceMask, maskUV);
                fixed4 heat = tex2D(_HeatMask, maskUV);
                float inside = all(local == maskUV) ? furnace.r * furnace.a : 0;
                float wave = sin(42 * local.y - 5 * _Phase);
                float distortion = wave * heat.r * heat.a * inside;
                uv.x += 0.0025 * distortion;
                fixed4 color = tex2D(_MainTex, uv);
                float glow = saturate(1 - local.y + 0.08 * distortion) * (0.58 + 0.09 * sin(4 * _Phase));
                color.rgb += fixed3(1, 0.29, 0.025) * glow * inside;
                return color * input.color;
            }
            ENDCG
        }
    }
}
