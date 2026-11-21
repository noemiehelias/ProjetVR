Shader "AHProxy URP/PlanetShaderHi"
{
    Properties
    {
        _MainTex ("TextureMap", 2D) = "white" {}
        _TextureColor ("TextureColor", Color) = (1,1,1,1)
        _CityLightMap ("CityLightMap", 2D) = "black" {}
        _CityLightColor ("CityLightColor", Color) = (1,1,1,1)
        _CityLightIntensity ("CityLightIntensity", Range(0, 2)) = 0
        _CloudMap ("CloudMap", 2D) = "black" {}
        _CloudColor ("CloudColor", Color) = (1,1,1,1)
        _CloudMapSpecularity ("CloudMapSpecularity", Range(-1, 1)) = 0
        _CloudPanSpeed ("CloudPanSpeed", Range(-1, 1)) = 0
        _SpecularMap ("SpecularMap", 2D) = "black" {}
        _SpecularMapIntensity ("SpecularMapIntensity", Range(0, 1)) = 0.4
        _Smoothness ("Smoothness", Range(0, 1)) = 0
        _BumpMap ("NormalMap", 2D) = "bump" {}
        _NormalMapIntensity ("NormalMapIntensity", Float) = 1
        _HeightMap ("HeightMap", 2D) = "black" {}
        _HeightmapIntensity ("HeightmapIntensity", Range(0, 5)) = 5
        _AtmosphereColor ("AtmosphereColor", Color) = (0.4411765,0.6300204,1,1)
        _AtmosphereDensity ("AtmosphereDensity", Range(0, 8)) = 0
        _LightStretch ("LightStretch", Range(0, 0.5)) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_MainTex);     SAMPLER(sampler_MainTex);
        TEXTURE2D(_CityLightMap);SAMPLER(sampler_CityLightMap);
        TEXTURE2D(_CloudMap);    SAMPLER(sampler_CloudMap);
        TEXTURE2D(_SpecularMap); SAMPLER(sampler_SpecularMap);
        TEXTURE2D(_BumpMap);     SAMPLER(sampler_BumpMap);
        TEXTURE2D(_HeightMap);   SAMPLER(sampler_HeightMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            float4 _TextureColor;
            float4 _CityLightMap_ST;
            float4 _CityLightColor;
            float  _CityLightIntensity;
            float4 _CloudMap_ST;
            float4 _CloudColor;
            float  _CloudMapSpecularity;
            float  _CloudPanSpeed;
            float4 _SpecularMap_ST;
            float  _SpecularMapIntensity;
            float  _Smoothness;
            float4 _BumpMap_ST;
            float  _NormalMapIntensity;
            float4 _HeightMap_ST;
            float  _HeightmapIntensity;
            float4 _AtmosphereColor;
            float  _AtmosphereDensity;
            float  _LightStretch;
        CBUFFER_END

        #define PI 3.14159265358979

        inline float Pow5(float x) { return x*x * x*x * x; }
        inline float SpecularStrength(float3 s) { return max(s.r, max(s.g, s.b)); }

        inline float3 EnergyConservationBetweenDiffuseAndSpecular(float3 albedo, float3 specColor, out float oneMinusReflectivity)
        {
            oneMinusReflectivity = 1.0 - SpecularStrength(specColor);
            return albedo * oneMinusReflectivity;
        }
        inline float3 FresnelTerm(float3 F0, float cosA)
        {
            float t = Pow5(1.0 - cosA);
            return F0 + (1.0 - F0) * t;
        }
        inline float SmithJointGGXVisibilityTerm(float NdotL, float NdotV, float roughness)
        {
            float a = roughness;
            float a2 = a * a;
            float lambdaV = NdotL * sqrt((-NdotV * a2 + NdotV) * NdotV + a2);
            float lambdaL = NdotV * sqrt((-NdotL * a2 + NdotL) * NdotL + a2);
            return 0.5 / (lambdaV + lambdaL + 1e-5);
        }
        inline float GGXTerm(float NdotH, float roughness)
        {
            float a = roughness;
            float a2 = a * a;
            float d = (NdotH * a2 - NdotH) * NdotH + 1.0;
            return (1.0 / PI) * a2 / (d * d + 1e-7);
        }
        ENDHLSL

        // ---------------- ForwardLit ----------------
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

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
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float3 tangentWS  : TEXCOORD3;
                float3 bitangentWS: TEXCOORD4;
                float  fogFactor  : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                // Vertex height displacement (same as original)
                float4 heightVar = SAMPLE_TEXTURE2D_LOD(_HeightMap, sampler_HeightMap,
                                        TRANSFORM_TEX(v.uv, _HeightMap), 0);
                v.positionOS.xyz += ((0.01 * _HeightmapIntensity) * heightVar.rgb) * v.normalOS;

                VertexPositionInputs posIn = GetVertexPositionInputs(v.positionOS.xyz);
                VertexNormalInputs   nrmIn = GetVertexNormalInputs(v.normalOS, v.tangentOS);

                o.positionCS   = posIn.positionCS;
                o.positionWS   = posIn.positionWS;
                o.normalWS     = nrmIn.normalWS;
                o.tangentWS    = nrmIn.tangentWS;
                o.bitangentWS  = nrmIn.bitangentWS;
                o.uv           = v.uv;
                o.fogFactor    = ComputeFogFactor(posIn.positionCS.z);
                return o;
            }

            // Forward-lighting calculation for one light (mirrors original PBS math)
            float3 ComputeLightContribution(Light lt, float3 normalDir, float3 viewDir,
                                            float3 diffuseColor, float3 specularColor, float gloss)
            {
                float3 lightDir   = lt.direction;
                float3 lightColor = lt.color * lt.distanceAttenuation * lt.shadowAttenuation;
                float3 halfDir    = normalize(viewDir + lightDir);

                float pRough = 1.0 - gloss;
                float rough  = pRough * pRough;

                float NdotL = saturate(dot(normalDir, lightDir));
                float NdotV = abs(dot(normalDir, viewDir));
                float NdotH = saturate(dot(normalDir, halfDir));
                float LdotH = saturate(dot(lightDir, halfDir));

                float visTerm = SmithJointGGXVisibilityTerm(NdotL, NdotV, rough);
                float normTerm = GGXTerm(NdotH, rough);
                float specPBL = (visTerm * normTerm) * PI;
                specPBL = max(0, specPBL * NdotL);
                specPBL *= any(specularColor) ? 1.0 : 0.0;

                float3 directSpecular = lightColor * specPBL * FresnelTerm(specularColor, LdotH);

                NdotL = max(0.0, dot(normalDir, lightDir));
                float fd90   = 0.5 + 2 * LdotH * LdotH * (1 - gloss);
                float nlPow5 = Pow5(1 - NdotL);
                float nvPow5 = Pow5(1 - NdotV);
                float3 directDiffuse = ((1 + (fd90 - 1) * nlPow5) *
                                        (1 + (fd90 - 1) * nvPow5) *
                                        NdotL) * lightColor;

                return directDiffuse * diffuseColor + directSpecular;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float3 normalWS_orig = normalize(i.normalWS);
                float3x3 tbn = float3x3(normalize(i.tangentWS), normalize(i.bitangentWS), normalWS_orig);
                float3 viewDirWS = normalize(GetWorldSpaceViewDir(i.positionWS));

                // Normal map (original uses only .rg with a hardcoded +1 Z)
                float3 bumpNormal  = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap,
                                                                  TRANSFORM_TEX(i.uv, _BumpMap)));
                float3 normalLocal = float3(bumpNormal.rg * _NormalMapIntensity, 1.0);
                float3 normalDir   = normalize(mul(normalLocal, tbn));

                // Main light first so we can build city-lights off it
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS));

                // Sample everything
                float4 mainTexVar   = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, TRANSFORM_TEX(i.uv, _MainTex));
                float4 specMapVar   = SAMPLE_TEXTURE2D(_SpecularMap, sampler_SpecularMap, TRANSFORM_TEX(i.uv, _SpecularMap));
                float2 cloudUV      = i.uv + (_Time.y * _CloudPanSpeed) * float2(0.05, 0);
                float4 cloudMapVar  = SAMPLE_TEXTURE2D(_CloudMap, sampler_CloudMap, TRANSFORM_TEX(cloudUV, _CloudMap));
                float3 cloudRGB     = cloudMapVar.rgb * _CloudColor.rgb;
                float4 cityLightVar = SAMPLE_TEXTURE2D(_CityLightMap, sampler_CityLightMap, TRANSFORM_TEX(i.uv, _CityLightMap));

                // City lights (uses UNPERTURBED normal in the original, kept as-is)
                float3 cityContrib = ((dot(normalWS_orig, mainLight.direction) - 0.5) * -1.0)
                                    * (cityLightVar.rgb * (_CityLightColor.rgb * _CityLightIntensity));

                float3 specularColor = ((specMapVar.rgb * _SpecularMapIntensity)
                                       - (cloudRGB * _CloudMapSpecularity)) * _Smoothness;

                float3 diffuseColor = cloudRGB + (cityContrib + (mainTexVar.rgb * _TextureColor.rgb));

                float specMonochrome;
                diffuseColor = EnergyConservationBetweenDiffuseAndSpecular(diffuseColor, specularColor, specMonochrome);
                specMonochrome = 1.0 - specMonochrome;
                diffuseColor *= 1.0 - specMonochrome;

                // Lighting
                const float gloss = 0.5;
                float3 lit = ComputeLightContribution(mainLight, normalDir, viewDirWS, diffuseColor, specularColor, gloss);

                #ifdef _ADDITIONAL_LIGHTS
                uint addCount = GetAdditionalLightsCount();
                for (uint li = 0; li < addCount; li++)
                {
                    Light addLight = GetAdditionalLight(li, i.positionWS);
                    lit += ComputeLightContribution(addLight, normalDir, viewDirWS, diffuseColor, specularColor, gloss);
                }
                #endif

                // Ambient (replaces the built-in GI probe feed — sun dominates in space anyway)
                lit += SampleSH(normalDir) * diffuseColor;

                // Emissive — same expression as original (desat dot trick preserved)
                float3 emissive = saturate((dot(cityContrib, float3(0.3, 0.59, 0.11)) - cloudRGB))
                                + ((pow(1.0 - max(0, dot(normalDir, viewDirWS)), (8.0 - _AtmosphereDensity))
                                    * _AtmosphereColor.rgb)
                                   * saturate(dot(normalWS_orig, mainLight.direction) + _LightStretch));

                float3 finalColor = lit + emissive;
                finalColor = MixFog(finalColor, i.fogFactor);

                return half4(finalColor, 1.0);
            }
            ENDHLSL
        }

        // ---------------- ShadowCaster ----------------
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float4 heightVar = SAMPLE_TEXTURE2D_LOD(_HeightMap, sampler_HeightMap,
                                        TRANSFORM_TEX(v.uv, _HeightMap), 0);
                v.positionOS.xyz += ((0.01 * _HeightmapIntensity) * heightVar.rgb) * v.normalOS;

                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 normalWS   = TransformObjectToWorldNormal(v.normalOS);
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));

                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #endif

                o.positionCS = positionCS;
                return o;
            }

            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }

        // ---------------- DepthOnly (VR post-processing safe) ----------------
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }

            ZWrite On
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float4 heightVar = SAMPLE_TEXTURE2D_LOD(_HeightMap, sampler_HeightMap,
                                        TRANSFORM_TEX(v.uv, _HeightMap), 0);
                v.positionOS.xyz += ((0.01 * _HeightmapIntensity) * heightVar.rgb) * v.normalOS;

                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }

            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}