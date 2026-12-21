Shader "SpaceMMO/NebulaCloud"
{
    Properties
    {
        [MainColor] _Color ("Core Color", Color) = (0.18, 0.68, 0.88, 0.42)
        _EdgeColor ("Edge Color", Color) = (0.42, 0.22, 0.68, 1)
        _NoiseScale ("Noise Scale", Range(0.5, 6)) = 2.2
        _Softness ("Edge Softness", Range(0.5, 4)) = 1.65
        _DriftSpeed ("Drift Speed", Range(0, 0.3)) = 0.04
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
        LOD 200
        Cull Back
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "NebulaForward"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _EdgeColor;
                half _NoiseScale;
                half _Softness;
                half _DriftSpeed;
            CBUFFER_END

            float hash31(float3 p)
            {
                p = frac(p * float3(443.897, 441.423, 437.195));
                p += dot(p, p.yzx + 19.19);
                return frac((p.x + p.y) * p.z);
            }

            float noise3(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float n000 = hash31(i + float3(0, 0, 0));
                float n100 = hash31(i + float3(1, 0, 0));
                float n010 = hash31(i + float3(0, 1, 0));
                float n110 = hash31(i + float3(1, 1, 0));
                float n001 = hash31(i + float3(0, 0, 1));
                float n101 = hash31(i + float3(1, 0, 1));
                float n011 = hash31(i + float3(0, 1, 1));
                float n111 = hash31(i + float3(1, 1, 1));

                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);

                return lerp(lerp(nx00, nx10, f.y), lerp(nx01, nx11, f.y), f.z);
            }

            float fbm(float3 p)
            {
                float v = 0.0;
                float a = 0.5;
                for (int i = 0; i < 4; i++)
                {
                    v += a * noise3(p);
                    p = p * 2.05 + float3(4.7, 9.1, 2.3);
                    a *= 0.5;
                }
                return v;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionHCS = posInputs.positionCS;
                output.positionOS = input.positionOS.xyz;
                output.positionWS = posInputs.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half3 n = normalize(input.normalWS);
                half3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half ndotv = saturate(dot(n, v));

                float3 drift = float3(_Time.y * _DriftSpeed, _Time.y * _DriftSpeed * 0.6, 0.0);
                float cloud = fbm(input.positionOS * _NoiseScale * 3.0 + drift);
                float wisp = fbm(input.positionOS * _NoiseScale * 6.0 - drift * 1.4);

                half radial = pow(ndotv, _Softness);
                half density = saturate(smoothstep(0.24, 0.78, cloud * 0.72 + wisp * 0.38)) * radial;

                half3 rgb = lerp(_EdgeColor.rgb, _Color.rgb, smoothstep(0.35, 0.80, cloud));
                rgb *= 1.0h + 0.35h * smoothstep(0.55, 0.90, wisp);

                return half4(rgb, density * _Color.a);
            }
            ENDHLSL
        }
    }
}
