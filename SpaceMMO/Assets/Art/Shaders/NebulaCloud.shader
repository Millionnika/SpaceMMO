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
        LOD 150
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
                half3 positionOS : TEXCOORD0;
                half3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _EdgeColor;
                half _NoiseScale;
                half _Softness;
                half _DriftSpeed;
            CBUFFER_END

            // Быстрый однослойный аналитический шум вместо дорогого 3-октавного 3D-FBM (критично для FPS с мостика).
            half fastCloud(half3 p)
            {
                half a = sin(p.x * 1.7h + cos(p.y * 1.3h + p.z * 1.1h)) * 0.5h + 0.5h;
                half b = cos(p.z * 2.1h - sin(p.x * 1.4h - p.y * 1.6h)) * 0.5h + 0.5h;
                return a * 0.62h + b * 0.38h;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionHCS = posInputs.positionCS;
                output.positionOS = (half3)input.positionOS.xyz;
                output.positionWS = (half3)posInputs.positionWS;
                output.normalWS = (half3)TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half3 n = normalize(input.normalWS);
                half3 v = (half3)GetWorldSpaceNormalizeViewDir(input.positionWS);
                half ndotv = saturate(dot(n, v));

                half radial = pow(ndotv, _Softness);
                half3 p = input.positionOS * _NoiseScale + half3(_Time.y * _DriftSpeed, _Time.y * _DriftSpeed * 0.4h, 0.0h);
                half cloud = fastCloud(p);

                half density = saturate(cloud * 1.25h - 0.15h) * radial;
                half3 col = lerp(_EdgeColor.rgb, _Color.rgb, saturate(cloud * 1.1h));
                half alpha = density * _Color.a;
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
