Shader "OilTanker/OilFlowPipe"
{
    Properties
    {
        _BaseColor   ("Pipe Base Color", Color) = (0.14, 0.10, 0.08, 1)
        _FlowColor   ("Oil Flow Pulse Color", Color) = (1.0, 0.62, 0.12, 1)
        _FlowSpeed   ("Flow Speed", Float) = 2.4
        _PulseCount  ("Pulse Repeats", Float) = 6.0
        _FlowActive  ("Flow Active (0..1)", Range(0, 1)) = 1.0
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back

        Pass
        {
            Name "OilFlowPass"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _FlowColor;
                float _FlowSpeed;
                float _PulseCount;
                float _FlowActive;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float scroll = frac(IN.uv.y * _PulseCount - _Time.y * _FlowSpeed);
                float pulse = smoothstep(0.0, 0.25, scroll) * (1.0 - smoothstep(0.45, 0.90, scroll));
                float3 col = lerp(_BaseColor.rgb, _FlowColor.rgb * 1.9, pulse * _FlowActive);
                float alpha = lerp(0.18, 0.92, pulse * _FlowActive) * saturate(_FlowActive * 1.2 + 0.05);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
