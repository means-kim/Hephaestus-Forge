Shader "HephaestusForge/UI/SH08ImpactLight"
{
    Properties
    {
        [PerRendererData] _MainTex ("Linear mask", 2D) = "black" {}
        _ShapeTex ("Object", 2D) = "black" {}
        _ShapeUV ("Sprite UV bounds", Vector) = (0,0,1,1)
        [HideInInspector] _StencilComp ("Stencil comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil write", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil read", Float) = 255
        [HideInInspector] _ColorMask ("Color mask", Float) = 14
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha One
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            sampler2D _MainTex;
            sampler2D _ShapeTex;
            float4 _ShapeUV;
            float4 _ClipRect;

            struct Interpolators
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 local : TEXCOORD1;
                fixed4 color : COLOR;
            };

            Interpolators vert(appdata_full input)
            {
                Interpolators output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.local = input.vertex.xy;
                output.uv = input.texcoord.xy;
                output.color = input.color;
                return output;
            }

            fixed4 frag(Interpolators input) : SV_Target
            {
                fixed4 mask = tex2D(_MainTex, input.uv);
                float2 uv = lerp(_ShapeUV.xy, _ShapeUV.zw, input.uv);
                fixed4 light = input.color;
                light.a *= mask.r * mask.a * tex2D(_ShapeTex, uv).a;
                #ifdef UNITY_UI_CLIP_RECT
                light.a *= UnityGet2DClipping(input.local, _ClipRect);
                #endif
                return light;
            }
            ENDCG
        }
    }
}
