Shader "MechVR/AnimeToonLit"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map (Albedo)", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)

        [Header(Surface Detail Maps)]
        [Normal] _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Strength", Range(0.0, 2.0)) = 1.0
        _MetallicGlossMap("Metallic (R) Smoothness (A)", 2D) = "black" {}
        _MetallicStrength("Metallic Strength", Range(0.0, 1.2)) = 0.85
        _SmoothnessScale("Smoothness Scale", Range(0.0, 1.2)) = 0.85

        [Header(Anime Cel Shading)]
        _ShadowTint("Shadow Tint", Color) = (0.52, 0.52, 0.68, 1)
        _ShadowThreshold("Shadow Threshold", Range(-0.5, 0.8)) = 0.20
        _ShadowSmoothness("Shadow Edge Smoothness", Range(0.005, 0.35)) = 0.14
        _AmbientLift("Ambient Brightness Lift", Range(0.0, 0.6)) = 0.18

        [Header(Anime Color Vibrancy)]
        _Saturation("Color Saturation", Range(0.5, 2.0)) = 1.24
        _Brightness("Color Brightness", Range(0.5, 1.8)) = 1.08

        [Header(Anime Specular Band)]
        _SpecColor("Specular Color", Color) = (1.0, 0.96, 1.0, 1)
        _SpecThreshold("Specular Threshold", Range(0.5, 0.99)) = 0.88
        _SpecStrength("Specular Strength", Range(0.0, 1.5)) = 0.35

        [Header(Evangelion Rim Light)]
        _RimColor("Rim Color", Color) = (0.45, 0.88, 1.0, 1)
        _RimPower("Rim Power", Range(1.0, 8.0)) = 3.2
        _RimStrength("Rim Strength", Range(0.0, 1.5)) = 0.45

        [Header(Neon Emission)]
        _EmissionMap("Emission Map", 2D) = "black" {}
        [HDR] _EmissionColor("Emission Color", Color) = (1.6, 1.6, 1.6, 1)
        [HDR] _HitFlashColor("Hit Flash Color", Color) = (0, 0, 0, 1)

        [Header(Anime Ink Outline)]
        _OutlineColor("Outline Color", Color) = (0.04, 0.03, 0.08, 1)
        _OutlineWidth("Outline Width", Range(0.0, 0.03)) = 0.0045
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        // ============================================================
        // PASS 1: FORWARD ANIME CEL-SHADED LIT PASS (VR STEREO READY)
        // ============================================================
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 positionWS  : TEXCOORD1;
                float3 normalWS    : TEXCOORD2;
                float4 tangentWS   : TEXCOORD3;
                float  fogFactor   : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MetallicGlossMap);
            SAMPLER(sampler_MetallicGlossMap);
            TEXTURE2D(_EmissionMap);
            SAMPLER(sampler_EmissionMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half   _BumpScale;
                half   _MetallicStrength;
                half   _SmoothnessScale;
                half4  _ShadowTint;
                half   _ShadowThreshold;
                half   _ShadowSmoothness;
                half   _AmbientLift;
                half   _Saturation;
                half   _Brightness;
                half4  _SpecColor;
                half   _SpecThreshold;
                half   _SpecStrength;
                half4  _RimColor;
                half   _RimPower;
                half   _RimStrength;
                half4  _EmissionColor;
                half4  _HitFlashColor;
                half4  _OutlineColor;
                float  _OutlineWidth;
            CBUFFER_END

            half3 AdjustVibrancy(half3 col, half sat, half bright)
            {
                half lum = dot(col, half3(0.299h, 0.587h, 0.114h));
                col = lerp(half3(lum, lum, lum), col, sat);
                return saturate(col * bright);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = NormalizeNormalPerVertex(normInputs.normalWS);
                real sign = IN.tangentOS.w * GetOddNegativeScale();
                OUT.tangentWS = float4(NormalizeNormalPerVertex(normInputs.tangentWS), sign);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;
                half3 albedo = AdjustVibrancy(baseSample.rgb, _Saturation, _Brightness);

                // Tangent-space normal map for crisp armor seams, bevels, and surface detail
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);
                float3 geomN = normalize(IN.normalWS);
                float3 T = normalize(IN.tangentWS.xyz);
                float3 B = normalize(cross(geomN, T) * IN.tangentWS.w);
                float3 N = normalize(normalTS.x * T + normalTS.y * B + normalTS.z * geomN);

                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));

                // Metallic (R) & Smoothness (A) surface detail
                half4 metGloss = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, IN.uv);
                half metallic = saturate(metGloss.r * _MetallicStrength);
                half smoothness = saturate(metGloss.a * _SmoothnessScale);

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);

                // Sculpted semi-stylized lighting: preserves normal-map micro-relief + crisp shadows
                half ndotl = dot(N, mainLight.direction);
                half lightAtten = mainLight.distanceAttenuation * mainLight.shadowAttenuation;
                half celNdotL = smoothstep(_ShadowThreshold - _ShadowSmoothness, _ShadowThreshold + _ShadowSmoothness, ndotl);
                half softLambert = saturate(ndotl * 0.65h + 0.35h);
                half litTerm = lerp(celNdotL, softLambert, 0.42h);
                half celShadow = smoothstep(0.20h, 0.60h, lightAtten);
                half litBand = litTerm * celShadow;

                // Sky/ground hemisphere ambient so shaded panels stay detailed and readable
                half3 shAmbient = SampleSH(N) * 0.55h + _ShadowTint.rgb * 0.45h;
                half3 diffuseAlbedo = albedo * (1.0h - metallic * 0.45h);
                half3 shadowColor = diffuseAlbedo * (shAmbient + _AmbientLift);
                half3 litColor = diffuseAlbedo * (mainLight.color * 1.12h + half3(0.10h, 0.10h, 0.13h));
                half3 color = lerp(shadowColor, litColor, litBand);

                // Detail-aware metallic & gloss specular highlight (Blinn-Phong + subtle anime band)
                float3 H = normalize(mainLight.direction + V);
                half ndoth = saturate(dot(N, H));
                half specExp = lerp(18.0h, 110.0h, smoothness);
                half pbrSpec = pow(ndoth, specExp) * lerp(0.18h, 1.15h, smoothness) * litBand;
                half animeSpec = smoothstep(_SpecThreshold - 0.03h, _SpecThreshold + 0.03h, ndoth) * litBand * (0.25h + 0.75h * smoothness);
                half3 specTint = lerp(_SpecColor.rgb, albedo, metallic * 0.75h);
                color += specTint * ((pbrSpec * 0.75h + animeSpec * _SpecStrength) * (0.45h + 0.85h * metallic));

                // Environment cubemap reflection on glossy/metallic armor plates
                float3 R = reflect(-V, N);
                half perceptualRoughness = 1.0h - smoothness;
                half3 envReflect = GlossyEnvironmentReflection(R, perceptualRoughness, 1.0h);
                half fresnelEnv = pow(1.0h - saturate(dot(N, V)), 4.0h);
                half3 F0 = lerp(half3(0.04h, 0.04h, 0.04h), albedo, metallic);
                color += envReflect * lerp(F0, half3(1.0h, 1.0h, 1.0h), fresnelEnv) * (smoothness * (0.28h + 0.65h * metallic));

                // Clean silhouette rim light (stronger on lit edge)
                half fresnel = pow(1.0h - saturate(dot(N, V)), _RimPower);
                half rimBand = smoothstep(0.30h, 0.62h, fresnel);
                color += _RimColor.rgb * (rimBand * _RimStrength * (0.35h + 0.65h * litBand));

                // Additional point/spot lights
                #ifdef _ADDITIONAL_LIGHTS
                uint pixelLightCount = GetAdditionalLightsCount();
                for (uint i = 0u; i < pixelLightCount; ++i)
                {
                    Light addLight = GetAdditionalLight(i, IN.positionWS);
                    half addNdotL = saturate(dot(N, addLight.direction));
                    half addAtten = saturate(addLight.distanceAttenuation * addLight.shadowAttenuation);
                    color += diffuseAlbedo * addLight.color * (addNdotL * addAtten * 0.65h);
                }
                #endif

                // Selective neon emission + hit-flash override
                half3 emissive = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, IN.uv).rgb * _EmissionColor.rgb;
                color += emissive + _HitFlashColor.rgb;

                color = MixFog(color, IN.fogFactor);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        // ============================================================
        // PASS 2: SUBTLE ANIME INK OUTLINE (INVERTED HULL, DISTANCE-CLAMPED)
        // ============================================================
        Pass
        {
            Name "AnimeOutline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vertOutline
            #pragma fragment fragOutline
            #pragma multi_compile_fog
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
                float  fogFactor  : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half   _BumpScale;
                half   _MetallicStrength;
                half   _SmoothnessScale;
                half4  _ShadowTint;
                half   _ShadowThreshold;
                half   _ShadowSmoothness;
                half   _AmbientLift;
                half   _Saturation;
                half   _Brightness;
                half4  _SpecColor;
                half   _SpecThreshold;
                half   _SpecStrength;
                half4  _RimColor;
                half   _RimPower;
                half   _RimStrength;
                half4  _EmissionColor;
                half4  _HitFlashColor;
                half4  _OutlineColor;
                float  _OutlineWidth;
            CBUFFER_END

            Varyings vertOutline(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                float camDist = distance(_WorldSpaceCameraPos, posWS);
                // Keep outline crisp & subtle at both close weapon range and distant giant-kaiju range
                float worldExpand = _OutlineWidth * clamp(camDist * 0.14, 0.35, 4.5);
                posWS += normWS * worldExpand;

                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 fragOutline(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                half3 col = MixFog(_OutlineColor.rgb, IN.fogFactor);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }

        // ============================================================
        // PASS 3: SHADOW CASTER (CRISP REAL-TIME SHADOWS!)
        // ============================================================
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings ShadowPassVertex(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(IN.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirWS = normalize(_LightPosition - posWS);
                #else
                    float3 lightDirWS = _LightDirection;
                #endif
                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, lightDirWS));
                #if UNITY_REVERSED_Z
                    posCS.z = min(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    posCS.z = max(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                OUT.positionCS = posCS;
                return OUT;
            }

            half4 ShadowPassFragment(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                return 0;
            }
            ENDHLSL
        }

        // ============================================================
        // PASS 4: DEPTH ONLY
        // ============================================================
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthOnlyVertex(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half4 DepthOnlyFragment(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                return 0;
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
