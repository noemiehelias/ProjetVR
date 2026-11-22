Shader "AHProxy URP/PlanetRingShader"
{
    Properties
    {
        _MainTex ("TextureMap", 2D) = "white" {}
        _TextureColor ("TextureColor", Color) = (0.5019608,0.5019608,0.5019608,1)
        _Specularity ("Specularity", Range(0, 1)) = 0
        _RingLighten ("RingLighten", Range(0, 10)) = 0
        [HideInInspector]_Cutoff ("Alpha cutoff", Range(0,1)) = 0.5
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent"
               "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

        // -------- ForwardLit (transparent) --------
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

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

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _TextureColor;
                float  _Specularity;
                float  _RingLighten;
                float  _Cutoff;
            CBUFFER_END

            #define PI 3.14159265358979
            inline float Pow5(float x) { return x*x * x*x * x; }
            inline float SpecularStrength(float3 s) { return max(s.r, max(s.g, s.b)); }
            inline float3 EnergyConservationBetweenDiffuseAndSpecular(float3 a, float3 s, out float oneMinus)
            {
                oneMinus = 1.0 - SpecularStrength(s);
                return a * oneMinus;
            }
            inline float3 FresnelTerm(float3 F0, float cosA)
            {
                float t = Pow5(1.0 - cosA);
                return F0 + (1.0 - F0) * t;
            }
            inline float SmithJointGGXVisibilityTerm(float NdotL, float NdotV, float roughness)
            {
                float a2 = roughness * roughness;
                float lambdaV = NdotL * sqrt((-NdotV * a2 + NdotV) * NdotV + a2);
                float lambdaL = NdotV * sqrt((-NdotL * a2 + NdotL) * NdotL + a2);
                return 0.5 / (lambdaV + lambdaL + 1e-5);
            }
            inline float GGXTerm(float NdotH, float roughness)
            {
                float a2 = roughness * roughness;
                float d = (NdotH * a2 - NdotH) * NdotH + 1.0;
                return (1.0 / PI) * a2 / (d * d + 1e-7);
            }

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
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                VertexPositionInputs posIn = GetVertexPositionInputs(v.positionOS.xyz);
                VertexNormalInputs   nrmIn = GetVertexNormalInputs(v.normalOS);

                o.positionCS  = posIn.positionCS;
                o.positionWS  = posIn.positionWS;
                o.normalWS    = nrmIn.normalWS;
                o.uv          = v.uv;
                o.fogFactor   = ComputeFogFactor(posIn.positionCS.z);
                return o;
            }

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

                float visTerm  = SmithJointGGXVisibilityTerm(NdotL, NdotV, rough);
                float normTerm = GGXTerm(NdotH, rough);
                float specPBL  = (visTerm * normTerm) * PI;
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

                float3 normalWS  = normalize(i.normalWS);
                float3 viewDirWS = normalize(GetWorldSpaceViewDir(i.positionWS));

                float4 mainTexVar = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, TRANSFORM_TEX(i.uv, _MainTex));
                clip(mainTexVar.a - _Cutoff);

                const float gloss = 0.5;
                float3 specularColor = float3(_Specularity, _Specularity, _Specularity);

                float3 diffuseColor = mainTexVar.rgb * _TextureColor.rgb;
                float specMonochrome;
                diffuseColor = EnergyConservationBetweenDiffuseAndSpecular(diffuseColor, specularColor, specMonochrome);
                specMonochrome = 1.0 - specMonochrome;
                diffuseColor *= 1.0 - specMonochrome;

                // Main + additional lights
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float3 lit = ComputeLightContribution(mainLight, normalWS, viewDirWS, diffuseColor, specularColor, gloss);

                #ifdef _ADDITIONAL_LIGHTS
                uint addCount = GetAdditionalLightsCount();
                for (uint li = 0; li < addCount; li++)
                {
                    Light addLight = GetAdditionalLight(li, i.positionWS);
                    lit += ComputeLightContribution(addLight, normalWS, viewDirWS, diffuseColor, specularColor, gloss);
                }
                #endif

                // RingLighten ambient contribution (matches original node chain)
                float3 indirectDiffuse = mainTexVar.rgb * _RingLighten;
                lit += indirectDiffuse * diffuseColor;

                lit = MixFog(lit, i.fogFactor);

                // Ring uses texture alpha for blending, not fixed 1.0
                return half4(lit, mainTexVar.a);
            }
            ENDHLSL
        }

        // -------- ShadowCaster --------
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

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _TextureColor;
                float  _Specularity;
                float  _RingLighten;
                float  _Cutoff;
            CBUFFER_END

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
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 normalWS   = TransformObjectToWorldNormal(v.normalOS);
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));

                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #endif

                o.positionCS = positionCS;
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, TRANSFORM_TEX(i.uv, _MainTex));
                clip(t.a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}