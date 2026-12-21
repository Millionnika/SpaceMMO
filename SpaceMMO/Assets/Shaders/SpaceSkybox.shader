Shader "SpaceMMO/SpaceSkybox"
{
    Properties
    {
        _BaseColor ("Base Space Color", Color) = (0.03, 0.06, 0.14, 1)
        _NebulaPrimary ("Primary Nebula (Teal/Cyan)", Color) = (0.08, 0.42, 0.58, 1)
        _NebulaSecondary ("Secondary Nebula (Amber/Gold)", Color) = (0.68, 0.34, 0.15, 1)
        _NebulaAccent ("Accent Nebula (Violet)", Color) = (0.38, 0.15, 0.48, 1)
        _NebulaIntensity ("Nebula Brightness", Range(0, 2)) = 1.15
        _StarDensity ("Star Density", Range(20, 140)) = 68
        _StarBrightness ("Star Brightness", Range(0, 3)) = 1.4
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dirOS : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _NebulaPrimary;
                half4 _NebulaSecondary;
                half4 _NebulaAccent;
                half _NebulaIntensity;
                half _StarDensity;
                half _StarBrightness;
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

                float nxy0 = lerp(nx00, nx10, f.y);
                float nxy1 = lerp(nx01, nx11, f.y);
                return lerp(nxy0, nxy1, f.z);
            }

            float fbm(float3 p)
            {
                float v = 0.0;
                float a = 0.5;
                for (int i = 0; i < 4; i++)
                {
                    v += a * noise3(p);
                    p = p * 2.07 + float3(13.1, 7.7, 5.3);
                    a *= 0.5;
                }
                return v;
            }

            float stars(float3 dir, float scale, float threshold)
            {
                float3 grid = dir * scale;
                float3 id = floor(grid);
                float3 f = frac(grid) - 0.5;
                float rnd = hash31(id);
                if (rnd < threshold) return 0.0;
                float3 jitter = float3(hash31(id + 1.1), hash31(id + 2.3), hash31(id + 3.7)) - 0.5;
                float d = length(f - jitter * 0.55);
                float core = smoothstep(0.18, 0.0, d);
                return core * ((rnd - threshold) / (1.0 - threshold));
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.dirOS = input.positionOS.xyz;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.dirOS);

                // Диагональная полоса галактики в духе EVE Online.
                float band = exp(-abs(dir.y * 0.72 + dir.x * 0.38 - 0.12) * 3.1);
                float n1 = fbm(dir * 2.4 + float3(1.2, 0.4, 2.1));
                float n2 = fbm(dir * 4.2 + float3(5.3, 2.8, 1.7) + n1 * 0.8);
                float n3 = fbm(dir * 6.5 - float3(2.4, 4.1, 3.6));

                half3 col = _BaseColor.rgb;
                col += _NebulaPrimary.rgb * smoothstep(0.32, 0.82, n1) * (0.45 + 0.75 * band) * _NebulaIntensity;
                col += _NebulaSecondary.rgb * smoothstep(0.46, 0.86, n2) * (0.35 + 0.85 * band) * _NebulaIntensity;
                col += _NebulaAccent.rgb * smoothstep(0.48, 0.88, n3) * 0.75 * _NebulaIntensity;

                // Тёплый лёгкий пылевой хребет внутри туманности.
                float dust = smoothstep(0.55, 0.90, n1 * n2 * 1.9);
                col += half3(0.35, 0.48, 0.62) * dust * band * 0.45 * _NebulaIntensity;

                // Два слоя звёзд: мелкие частые и редкие яркие.
                float sSmall = stars(dir, _StarDensity, 0.84);
                float sLarge = stars(dir + 0.37, _StarDensity * 0.48, 0.92);
                col += half3(0.85, 0.92, 1.0) * sSmall * _StarBrightness;
                col += half3(1.0, 0.90, 0.76) * sLarge * _StarBrightness * 1.4;

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
