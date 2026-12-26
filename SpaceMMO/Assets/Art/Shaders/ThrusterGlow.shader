Shader "SpaceMMO/ThrusterGlow"
{
    Properties
    {
        [MainColor] _Color ("Core Color", Color) = (0.55, 0.92, 1.0, 1.0)
        _OuterColor ("Outer Color", Color) = (0.12, 0.45, 1.0, 0.6)
        _Intensity ("Intensity", Range(0, 4)) = 2.0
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
        LOD 100
        Cull Off
        ZWrite Off
        Blend SrcAlpha One

        Pass
        {
            Name "ThrusterForward"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _OuterColor;
                half _Intensity;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.positionOS = input.positionOS.xyz;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // Затухание вдоль оси Z в локальных координатах (от 0 у сопла к -1 на хвосте).
                half tail = saturate(-input.positionOS.z);
                half coreMask = pow(1.0h - tail, 1.6h);
                half flicker = 0.92h + 0.08h * sin(_Time.y * 34.0h + input.positionOS.z * 18.0h);

                half3 rgb = lerp(_OuterColor.rgb, _Color.rgb, coreMask) * _Intensity * flicker;
                half alpha = smoothstep(1.0h, 0.05h, tail) * _Color.a;
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
