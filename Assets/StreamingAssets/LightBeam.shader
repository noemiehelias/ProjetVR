Shader "Custom/LightBeam"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (1, 0.9, 0.5, 1)
        _Intensity ("Intensity", Range(0, 3)) = 1
        _EdgePower ("Edge softness", Range(0.5, 6)) = 2.5
        _TopFade ("Top fade start", Range(0.1, 0.9)) = 0.35
        _BottomFade ("Bottom fade", Range(0.01, 0.3)) = 0.08
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }

        Pass
        {
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Intensity;
                float _EdgePower;
                float _TopFade;
                float _BottomFade;
            CBUFFER_END

            struct Attributes
            {
                float4 posOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 posCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
                float t : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                float3 posWS = TransformObjectToWorld(IN.posOS.xyz);
                OUT.posCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceViewDir(posWS);
                OUT.t = IN.posOS.y * 0.5 + 0.5; // 0 = bas, 1 = haut (cylindre Unity)
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewDirWS);

                // Bords transparents, centre lumineux
                float edge = pow(saturate(abs(dot(n, v))), _EdgePower);

                // Fondu en haut (long) et en bas (court, pour éviter une ligne dure au sol)
                float top = 1.0 - smoothstep(_TopFade, 1.0, IN.t);
                float bottom = smoothstep(0.0, _BottomFade, IN.t);

                float alpha = _Color.a * edge * top * bottom;
                return half4(_Color.rgb * _Intensity, alpha);
            }
            ENDHLSL
        }
    }
}