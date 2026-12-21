Shader "SpaceMMO/StarCorona"
{
    Properties
    {
        [MainColor] _Color ("Core Color", Color) = (1.0, 0.94, 0.78, 1)
        _CoronaColor ("Corona Color", Color) = (1.0, 0.56, 0.16, 1)
        _PulseSpeed ("Pulse Speed", Range(0, 4)) = 1.2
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
            Name "StarCoronaForward"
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
                half4 _CoronaColor;
                half _PulseSpeed;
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
                float n000 = hash31(i);
                float n100 = hash31(i + float3(1, 0, 0));
                float n010 = hash31(i + float3(0, 1, 0));
                float n110 = hash31(i + float3(1, 1, 0));
                float n001 = hash31(i + float3(0, 0, 1));
                float n101 = hash31(i + float3(1, 0, 1));
                float n011 = hash31(i + float3(0, 1, 1));
                float n111 = hash31(i + float3(1, 1, 1));
                return lerp(
                    lerp(lerp(n000, n100, f.x), lerp(n010, n110, f.x), f.y),
                    lerp(lerp(n001, n101, f.x), lerp(n011, n111, f.x), f.y),
                    f.z);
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

                float t = _Time.y * _PulseSpeed;
                float plasma = noise3(input.positionOS * 9.0 + float3(t * 0.35, -t * 0.25, t * 0.2));

                half core = smoothstep(0.42h, 0.85h, ndotv);
                half corona = pow(ndotv, 1.5h) * (0.75h + 0.35h * plasma);
                half edgeFade = smoothstep(0.0h, 0.32h, ndotv);

                half3 rgb = lerp(_CoronaColor.rgb * 1.4h, _Color.rgb * 1.8h, core);
                half alpha = saturate((corona * 0.85h + core * 0.65h) * edgeFade) * _Color.a;
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
