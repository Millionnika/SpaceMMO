Shader "SpaceMMO/Atmosphere"
{
    Properties
    {
        [MainColor] _Color ("Atmosphere Color", Color) = (0.3, 0.6, 1, 0.55)
        _RimPower ("Rim Power", Range(0.5, 6)) = 1.8
        _InnerGlow ("Inner Glow", Range(0, 1)) = 0.42
        _EdgeSoftness ("Edge Softness", Range(0.02, 0.5)) = 0.24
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
            Name "AtmosphereForward"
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
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _RimPower;
                half _InnerGlow;
                half _EdgeSoftness;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionHCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half3 n = normalize(input.normalWS);
                // GetWorldSpaceNormalizeViewDir корректно работает и в ортографической, и в перспективной камере.
                half3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half ndotv = saturate(dot(n, v));

                // Плотный рассеянный свет на лимбе + мягкая дымка в центре (не пустая в середине).
                half limb = pow(1.0h - ndotv, _RimPower);
                half density = lerp(_InnerGlow, 1.0h, limb);

                // Плавное растворение внешнего края атмосферы в космосе.
                half edgeFade = smoothstep(0.0h, _EdgeSoftness, ndotv);

                // Лёгкий 3D-градиент сверху и едва заметное мерцание для объёма с изометрической камеры.
                half topLight = 0.85h + 0.15h * saturate(n.y);
                half shimmer = 0.95h + 0.05h * sin(_Time.y * 1.4h + input.positionWS.x * 0.25h + input.positionWS.z * 0.25h);

                half alpha = saturate(density * edgeFade) * _Color.a;
                half3 rgb = _Color.rgb * (topLight * shimmer * (1.0h + 0.35h * limb));
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
