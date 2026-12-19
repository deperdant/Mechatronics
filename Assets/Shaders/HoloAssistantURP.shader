Shader "NeoTokyo/HoloAssistantURP"
{
    Properties
    {
        _BaseColor      ("Core Color", Color) = (0.32, 0.78, 0.96, 0.86)
        _RimColor       ("Rim Glow Color", Color) = (0.72, 0.98, 1.0, 1.0)
        _RimPower       ("Fresnel Power", Range(0.5, 6.0)) = 2.2
        _RimIntensity   ("Rim Intensity", Range(0.0, 6.0)) = 2.4
        _CoreEmit       ("Core Emission", Range(0.0, 4.0)) = 0.45
        _ScanFreq       ("Scanline Frequency", Range(10.0, 400.0)) = 120.0
        _ScanSpeed      ("Scanline Speed", Range(-10.0, 10.0)) = 2.2
        _ScanStrength   ("Scanline Contrast", Range(0.0, 0.6)) = 0.22
        _GlitchStrength ("Micro Glitch", Range(0.0, 0.05)) = 0.004
        _Alpha          ("Overall Alpha", Range(0.05, 1.0)) = 0.88
        _AlertColor     ("Alert Override Color", Color) = (1.0, 0.16, 0.24, 1.0)
        _AlertBlend     ("Alert Blend", Range(0.0, 1.0)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "HoloForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 viewDirWS  : TEXCOORD2;
                float  localY     : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _RimColor;
                half  _RimPower;
                half  _RimIntensity;
                half  _CoreEmit;
                half  _ScanFreq;
                half  _ScanSpeed;
                half  _ScanStrength;
                half  _GlitchStrength;
                half  _Alpha;
                half4 _AlertColor;
                half  _AlertBlend;
            CBUFFER_END

            float hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                float3 posOS = IN.positionOS.xyz;

                // Subtle periodic Spider-Verse hologram horizontal glitch jitter!
                float tBucket = floor(_Time.y * 8.0);
                float glitchGate = step(0.88, hash11(tBucket));
                float band = step(0.75, sin(posOS.y * 28.0 + _Time.y * 22.0));
                float jitter = (hash11(tBucket + floor(posOS.y * 12.0)) - 0.5) * 2.0;
                posOS.x += jitter * band * glitchGate * _GlitchStrength * (1.0 + _AlertBlend * 2.0);

                VertexPositionInputs posInputs = GetVertexPositionInputs(posOS);
                VertexNormalInputs normInputs  = GetVertexNormalInputs(IN.normalOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS   = normInputs.normalWS;
                OUT.viewDirWS  = GetWorldSpaceNormalizeViewDir(posInputs.positionWS);
                OUT.localY     = IN.positionOS.y;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(IN.viewDirWS);

                // Crisp stylized key lighting + Fresnel holographic rim
                float3 keyDir = normalize(float3(0.4, 0.75, -0.55));
                float ndotl = saturate(dot(N, keyDir) * 0.55 + 0.45);
                float ndotv = saturate(abs(dot(N, V)));
                float fresnel = pow(1.0 - ndotv, _RimPower);

                // Smooth animated hologram scanlines
                float scanWave = sin(IN.positionWS.y * _ScanFreq - _Time.y * _ScanSpeed) * 0.5 + 0.5;
                float scanFactor = lerp(1.0 - _ScanStrength, 1.0 + _ScanStrength * 0.6, scanWave);

                // Subtle holographic flicker
                float flicker = 0.96 + 0.04 * sin(_Time.y * 37.0 + IN.positionWS.y * 10.0);

                // Blend smoothly into crimson-orange pulsing alert tint when enemies attack!
                float alertPulse = 0.75 + 0.25 * sin(_Time.y * 9.0);
                half3 coreCol = lerp(_BaseColor.rgb, _AlertColor.rgb * 0.75, _AlertBlend * 0.78);
                half3 rimCol  = lerp(_RimColor.rgb,  _AlertColor.rgb * 1.35 * alertPulse, _AlertBlend * 0.90);

                half3 shadedCore = coreCol * (ndotl * 0.75 + _CoreEmit);
                half3 finalRGB   = (shadedCore + rimCol * fresnel * _RimIntensity) * scanFactor * flicker;
                half  finalAlpha = saturate(_Alpha * _BaseColor.a * (0.78 + 0.35 * fresnel) * (0.90 + 0.10 * scanWave));

                return half4(finalRGB, finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Unlit"
}
