Shader "OilTanker/TransparentCutawayPipe"
{
    Properties
    {
        _GlassColor     ("Glass Pipe Tint", Color) = (0.76, 0.90, 0.98, 1)
        _GlassAlpha     ("Glass Wall Opacity", Range(0.05, 0.5)) = 0.20
        _RimColor       ("Glass Fresnel Rim", Color) = (0.94, 0.98, 1.0, 1)
        _OilColor       ("Primary Fluid Color", Color) = (0.92, 0.42, 0.06, 1)
        _OilDarkColor   ("Deep Fluid Color", Color) = (0.14, 0.07, 0.02, 1)
        _FluidType      ("Fluid Type (0=Crude,1=Petrol,2=Fuel)", Float) = 0.0
        _FlowSpeed      ("Fluid Flow Speed", Float) = 2.6
        _PulseCount     ("Stream Repeats", Float) = 4.0
        _FlowActive     ("Flow Factor (0..1)", Range(0, 1)) = 1.0
        _Smoothness     ("Glass Smoothness", Range(0.1, 1.0)) = 0.94
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+10" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back

        Pass
        {
            Name "GlassCutawayPipe"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _GlassColor;
                float _GlassAlpha;
                float4 _RimColor;
                float4 _OilColor;
                float4 _OilDarkColor;
                float _FluidType;
                float _FlowSpeed;
                float _PulseCount;
                float _FlowActive;
                float _Smoothness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(234.34, 435.345));
                p += dot(p, p + 34.23);
                return frac(p.x * p.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.normalWS   = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.uv         = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(GetCameraPositionWS() - IN.positionWS);
                float ndv = saturate(abs(dot(N, V)));
                float fresnel = pow(1.0 - ndv, 2.3);

                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);
                float glassSpec = pow(saturate(dot(N, H)), lerp(32.0, 220.0, _Smoothness)) * 1.6;

                // Use world-space flowing coordinate so pipe UV orientation never breaks stream continuity!
                float flowAxis = dot(IN.positionWS, float3(0.75, 0.0, 0.66)) * 0.45 + IN.uv.y * _PulseCount;
                float tFlow = _Time.y * _FlowSpeed;

                float liquidAlpha = 0.0;
                float3 liquidCol = _OilColor.rgb;
                float activeCore = smoothstep(0.14, 0.62, ndv);

                if (_FluidType < 0.5)
                {
                    // 0 = CRUDE OIL: thick, viscous dark obsidian-brown surging slugs + amber highlight sheen!
                    float slugWave = sin((flowAxis * 1.2 - tFlow * 1.6) * 6.28318) * 0.5 + 0.5;
                    float microRipple = sin((flowAxis * 4.5 - tFlow * 3.1 + IN.uv.x * 3.0) * 6.28318) * 0.5 + 0.5;
                    float visc = smoothstep(0.15, 0.85, slugWave * 0.72 + microRipple * 0.28);
                    float3 crudeDeep = float3(0.06, 0.035, 0.015);
                    float3 crudeAmber = lerp(float3(0.38, 0.16, 0.04), _OilColor.rgb, 0.55);
                    liquidCol = lerp(crudeDeep, crudeAmber, visc * 0.88) + mainLight.color * (glassSpec * 0.42 * visc);
                    liquidAlpha = lerp(0.55, 0.90, visc) * activeCore;
                }
                else if (_FluidType < 1.5)
                {
                    // 1 = PETROL / GASOLINE: bright translucent golden-straw shimmering laminar stream + fine bubbles!
                    float stream = sin((flowAxis * 2.2 - tFlow * 3.4) * 6.28318) * 0.5 + 0.5;
                    float shimmer = sin((flowAxis * 6.0 - tFlow * 5.2 + IN.uv.x * 5.0) * 6.28318) * 0.5 + 0.5;
                    float2 bUV = float2(floor(IN.uv.x * 10.0), floor((flowAxis * 2.5 - tFlow * 2.8) * 6.0));
                    float bubble = smoothstep(0.86, 0.96, Hash21(bUV));
                    float3 petrolBase = float3(0.92, 0.68, 0.08);
                    float3 petrolGlow = float3(1.0, 0.90, 0.34);
                    liquidCol = lerp(petrolBase, petrolGlow, stream * 0.65 + shimmer * 0.35) + float3(1.0, 0.98, 0.85) * bubble * 0.55;
                    liquidAlpha = lerp(0.38, 0.76, stream * 0.7 + bubble * 0.3) * activeCore;
                }
                else
                {
                    // 2 = MARINE FUEL / DIESEL: sleek translucent cyan-blue / emerald-teal laminar flow!
                    float lam = sin((flowAxis * 1.8 - tFlow * 2.4) * 6.28318) * 0.5 + 0.5;
                    float chevron = sin((flowAxis * 3.8 - tFlow * 3.2 - abs(ndv - 0.5) * 4.0) * 6.28318) * 0.5 + 0.5;
                    float3 dieselDeep = float3(0.05, 0.32, 0.48);
                    float3 dieselBright = lerp(float3(0.14, 0.78, 0.96), _OilColor.rgb, 0.45);
                    liquidCol = lerp(dieselDeep, dieselBright, lam * 0.6 + chevron * 0.4);
                    liquidAlpha = lerp(0.42, 0.80, lam * 0.65 + chevron * 0.35) * activeCore;
                }

                // Scale opacity by live flow factor (closed valve stops liquid surge cleanly!)
                float flowPresence = lerp(0.18, 1.0, _FlowActive);
                liquidAlpha *= flowPresence;

                // Subtle directional shimmer chevron along outer glass wall when actively flowing
                float dirStreak = smoothstep(0.72, 0.96, sin((flowAxis * 1.6 - tFlow * 2.0) * 6.28318)) * 0.25 * _FlowActive;

                float3 glassCol = lerp(_GlassColor.rgb, _RimColor.rgb, fresnel) + mainLight.color * glassSpec;
                float3 col = lerp(glassCol, liquidCol, saturate(liquidAlpha * 1.2));
                col += _OilColor.rgb * dirStreak * 0.55;

                float alpha = saturate(_GlassAlpha + fresnel * 0.58 + liquidAlpha * 0.78 + glassSpec * 0.28 + dirStreak * 0.25);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
