Shader "SpaceMMO/EnergyShield"
{
    Properties
    {
        [MainColor] _Color ("Shield Color", Color) = (0.22, 0.82, 1.0, 1.0)
        _HitColor ("Hit Ripple Color", Color) = (0.75, 0.96, 1.0, 1.0)
        _RimPower ("Fresnel Rim Power", Range(1.0, 6.0)) = 2.6
        _IdleAlpha ("Idle Alpha", Range(0.0, 0.5)) = 0.08
        _HexScale ("Hex Scale", Range(2.0, 30.0)) = 10.0
        _ShieldFraction ("Shield Fraction", Range(0.0, 1.0)) = 1.0
        _BreakFlash ("Break Flash", Range(0.0, 1.0)) = 0.0
        _HitDir0 ("Hit Dir 0", Vector) = (0, 0, 1, 0)
        _HitData0 ("Hit Data 0 (age, strength)", Vector) = (1, 0, 0, 0)
        _HitDir1 ("Hit Dir 1", Vector) = (0, 0, -1, 0)
        _HitData1 ("Hit Data 1 (age, strength)", Vector) = (1, 0, 0, 0)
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
        Blend SrcAlpha One

        Pass
        {
            Name "EnergyShieldForward"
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
                half4 _HitColor;
                half _RimPower;
                half _IdleAlpha;
                half _HexScale;
                half _ShieldFraction;
                half _BreakFlash;
                half4 _HitDir0;
                half4 _HitData0;
                half4 _HitDir1;
                half4 _HitData1;
            CBUFFER_END

            // Быстрая шестиугольная сетка в пространстве объекта для стиля EVE.
            half HexGrid(half2 p)
            {
                const half2 s = half2(1.0h, 1.73205h);
                half2 a = fmod(abs(p), s) - s * 0.5h;
                half2 b = fmod(abs(p + s * 0.5h), s) - s * 0.5h;
                half2 gv = dot(a, a) < dot(b, b) ? a : b;
                half edge = max(abs(gv.x), dot(abs(gv), normalize(s)));
                return smoothstep(0.41h, 0.495h, edge);
            }

            half TriHex(half3 dirOS, half scale)
            {
                half3 w = abs(dirOS);
                w = pow(w, 3.0h);
                w /= max(dot(w, half3(1, 1, 1)), 0.001h);
                half hx = HexGrid(dirOS.yz * scale);
                half hy = HexGrid(dirOS.xz * scale);
                half hz = HexGrid(dirOS.xy * scale);
                return hx * w.x + hy * w.y + hz * w.z;
            }

            half EvalImpact(half3 dirOS, half3 hitDir, half age, half strength)
            {
                if (strength <= 0.001h || age >= 1.0h) return 0.0h;
                half cosAng = dot(dirOS, normalize(hitDir));
                half arcDist = saturate((1.0h - cosAng) * 0.5h);
                half radius = age * 0.88h;
                half ring = exp(-pow((arcDist - radius) * 11.5h, 2.0h));
                half spot = exp(-arcDist * 14.0h) * saturate(1.0h - age * 2.2h);
                half fade = (1.0h - age) * (1.0h - age);
                return (ring * 1.15h + spot * 0.9h) * fade * strength;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionHCS = posInputs.positionCS;
                output.positionOS = normalize(input.positionOS.xyz);
                output.positionWS = posInputs.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half3 n = normalize(input.normalWS);
                half3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half ndotv = saturate(dot(n, v));
                half fresnel = pow(1.0h - ndotv, _RimPower);

                half3 dirOS = normalize(input.positionOS);
                half hex = TriHex(dirOS, _HexScale);

                half wave = 0.85h + 0.15h * sin(_Time.y * 2.4h + dirOS.y * 5.0h + dirOS.x * 3.0h);
                half impact = EvalImpact(dirOS, _HitDir0.xyz, _HitData0.x, _HitData0.y)
                            + EvalImpact(dirOS, _HitDir1.xyz, _HitData1.x, _HitData1.y);
                impact = saturate(impact);

                half idle = _IdleAlpha * (0.28h + 0.72h * fresnel) * (0.45h + 0.75h * hex) * wave * saturate(0.25h + 0.75h * _ShieldFraction);
                half hitBoost = impact * (0.55h + 1.15h * hex + 0.35h * fresnel);
                half breakBoost = _BreakFlash * (0.5h + 0.9h * fresnel + 0.7h * hex);

                half alpha = saturate(idle + hitBoost + breakBoost);
                half3 col = lerp(_Color.rgb, _HitColor.rgb, saturate(impact * 0.85h + _BreakFlash * 0.65h));
                col *= (1.0h + impact * 1.4h + _BreakFlash * 1.2h);
                return half4(col, alpha * _Color.a);
            }
            ENDHLSL
        }
    }
}
