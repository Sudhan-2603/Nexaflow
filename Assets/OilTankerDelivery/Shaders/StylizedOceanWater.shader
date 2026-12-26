Shader "OilTanker/StylizedOceanWater"
{
    Properties
    {
        _DeepColor      ("Deep Water Color", Color) = (0.025, 0.135, 0.245, 1)
        _ShallowColor   ("Shallow Water Color", Color) = (0.065, 0.340, 0.440, 1)
        _HorizonColor   ("Horizon Spec/Fresnel Color", Color) = (0.48, 0.72, 0.88, 1)
        _FoamColor      ("Foam Color", Color) = (0.90, 0.95, 0.98, 1)
        _Smoothness     ("Smoothness", Range(0.0, 1.0)) = 0.88
        _FoamDistance   ("Contact Foam Distance", Range(0.1, 6.0)) = 1.65
        _WaveHeight     ("Wave Height Scale", Range(0.0, 1.5)) = 0.38
        _WaveSpeed      ("Wave Speed", Range(0.0, 3.0)) = 1.05
        _WaveFreq       ("Wave Frequency", Range(0.02, 0.4)) = 0.11
        _Opacity        ("Water Opacity", Range(0.4, 1.0)) = 0.92
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        LOD 300
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _DeepColor;
                float4 _ShallowColor;
                float4 _HorizonColor;
                float4 _FoamColor;
                float _Smoothness;
                float _FoamDistance;
                float _WaveHeight;
                float _WaveSpeed;
                float _WaveFreq;
                float _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos  : TEXCOORD1;
                float  fogFactor  : TEXCOORD2;
                float  waveCrest  : TEXCOORD3;
            };

            // Must match WaterSurface.SampleHeight in C#
            float EvalWave(float2 xz, float t)
            {
                float f = _WaveFreq;
                float w1 = sin(dot(xz, float2( 0.85,  0.52)) * f + t * 1.15) * 0.50;
                float w2 = sin(dot(xz, float2(-0.42,  0.91)) * (f * 1.65) + t * 1.48) * 0.30;
                float w3 = sin(dot(xz, float2( 0.96, -0.28)) * (f * 2.40) + t * 1.92) * 0.14;
                float w4 = sin(dot(xz, float2(-0.78, -0.62)) * (f * 3.80) + t * 2.35) * 0.06;
                return (w1 + w2 + w3 + w4) * _WaveHeight;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1, 0));
                float c = Hash21(i + float2(0, 1));
                float d = Hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float RippleHeight(float2 xz, float t)
            {
                float r1 = sin(dot(xz, float2( 0.72,  0.69)) * 0.48 + t * 1.10) * 0.34;
                float r2 = sin(dot(xz, float2(-0.56,  0.83)) * 0.85 + t * 1.55) * 0.26;
                float r3 = sin(dot(xz, float2( 0.91, -0.41)) * 1.42 + t * 2.05) * 0.18;
                float r4 = sin(dot(xz, float2(-0.34, -0.94)) * 2.35 - t * 2.40) * 0.12;
                float r5 = sin(dot(xz, float2( 0.21,  0.98)) * 3.60 + t * 2.90) * 0.06;
                return (r1 + r2 + r3 + r4 + r5) * 0.5 + 0.5;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float t = _Time.y * _WaveSpeed;
                float h = EvalWave(posWS.xz, t);
                posWS.y += h;

                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.screenPos  = ComputeScreenPos(OUT.positionCS);
                OUT.fogFactor  = ComputeFogFactor(OUT.positionCS.z);
                OUT.waveCrest  = saturate((h / max(0.05, _WaveHeight)) * 0.5 + 0.5);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y * _WaveSpeed;
                float eps = 0.65;
                float hL = EvalWave(IN.positionWS.xz + float2(-eps, 0), t);
                float hR = EvalWave(IN.positionWS.xz + float2( eps, 0), t);
                float hD = EvalWave(IN.positionWS.xz + float2(0, -eps), t);
                float hU = EvalWave(IN.positionWS.xz + float2(0,  eps), t);

                // Micro normal ripples
                float reps = 0.28;
                float rL = RippleHeight(IN.positionWS.xz + float2(-reps, 0), t);
                float rR = RippleHeight(IN.positionWS.xz + float2( reps, 0), t);
                float rD = RippleHeight(IN.positionWS.xz + float2(0, -reps), t);
                float rU = RippleHeight(IN.positionWS.xz + float2(0,  reps), t);

                float3 nMacro = float3((hL - hR) / (2.0 * eps), 1.0, (hD - hU) / (2.0 * eps));
                float3 nMicro = float3((rL - rR) * 0.32, 0.0, (rD - rU) * 0.32);
                float3 N = normalize(nMacro + nMicro);

                float3 V = normalize(GetCameraPositionWS() - IN.positionWS);
                float fresnel = pow(saturate(1.0 - max(0.0, dot(N, V))), 3.5);

                // Depth-based contact foam around hulls, pilings, buoys, and shorelines
                float2 screenUV = IN.screenPos.xy / max(0.0001, IN.screenPos.w);
                float rawSceneDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawSceneDepth, _ZBufferParams);
                float waterEyeDepth = IN.screenPos.w;
                float depthDiff = max(0.0, sceneEyeDepth - waterEyeDepth);

                float foamNoise = ValueNoise(IN.positionWS.xz * 0.75 + float2(t * 0.2, -t * 0.15));
                float shoreMask = 1.0 - smoothstep(0.0, _FoamDistance, depthDiff);
                float contactFoam = smoothstep(0.28, 0.65, shoreMask + (foamNoise - 0.35) * 0.45 * shoreMask);
                // Delicate crest whitecaps
                float crestFoam = smoothstep(0.84, 0.98, IN.waveCrest) * smoothstep(0.50, 0.80, foamNoise) * 0.38;
                float foam = saturate(contactFoam * 0.88 + crestFoam);

                // Shallow depth tint near objects
                float shallowMix = saturate(1.0 - depthDiff / 8.0) * 0.65 + IN.waveCrest * 0.25;
                float3 waterCol = lerp(_DeepColor.rgb, _ShallowColor.rgb, saturate(shallowMix));
                waterCol = lerp(waterCol, _HorizonColor.rgb, fresnel * 0.78);

                // Main directional sunlight + crisp ocean glitter specular
                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);
                float ndl = saturate(dot(N, L) * 0.52 + 0.48);
                float3 H = normalize(L + V);
                float specTight = pow(saturate(dot(N, H)), lerp(48.0, 220.0, _Smoothness)) * 0.95;
                float specBroad = pow(saturate(dot(N, H)), 28.0) * 0.12;

                float3 col = waterCol * (0.42 + 0.58 * ndl) * mainLight.color;
                col += mainLight.color * (specTight + specBroad);
                col = lerp(col, _FoamColor.rgb * (0.7 + 0.3 * mainLight.color), foam);

                col = MixFog(col, IN.fogFactor);
                float alpha = saturate(lerp(_Opacity, 1.0, foam * 0.9 + fresnel * 0.25));
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
