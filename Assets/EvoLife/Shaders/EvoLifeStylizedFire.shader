Shader "EvoLife/StylizedFire"
{
    Properties
    {
        _Color ("Core", Color) = (1, 0.32, 0.04, 1)
        _TipColor ("Tip", Color) = (1, 0.82, 0.28, 1)
        _Flicker ("Flicker", Range(0, 2)) = 1.25
        _Shape ("Shape", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Fire"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _TipColor;
                float _Flicker;
                float _Shape;
            CBUFFER_END

            struct Attributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS:SV_POSITION;
                float2 uv:TEXCOORD0;
                float3 worldPos:TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 p = input.positionOS.xyz;
                float height = saturate(input.uv.y);
                float3 world = TransformObjectToWorld(p);
                float lick = sin(_Time.y * (8.5 + _Flicker * 3.4) + world.x * 1.8 + world.z * 1.4);
                float tongue = 1.0 - saturate(_Shape);
                p.x += lick * height * 0.22 * tongue;
                p.y += abs(lick) * height * 0.10 * tongue;
                o.worldPos = TransformObjectToWorld(p);
                o.positionCS = TransformObjectToHClip(p);
                o.uv = input.uv;
                return o;
            }

            half Tongue(float2 uv, float3 worldPos)
            {
                float tip = saturate(uv.y);
                float wobble = 0.78 + 0.22 * sin(_Time.y * 13.0 + worldPos.x * 3.1 + uv.y * 9.0);
                float halfWidth = 0.46 * pow(saturate(1.0 - tip * 0.96), 1.35) * wobble;
                float dist = abs(uv.x - 0.5 - sin(_Time.y * 7.5 + worldPos.z) * 0.04 * tip);
                half mask = saturate(1.0h - dist / max(halfWidth, 0.018));
                mask = pow(mask, 1.55h);
                mask *= saturate((1.0h - tip) * 1.08h);
                mask *= saturate(uv.y * 5.5h);
                half wisp = saturate(1.0h - abs(uv.x - 0.38h - sin(_Time.y * 5.2 + worldPos.x) * 0.05) / 0.16h);
                wisp *= pow(saturate(uv.y * 1.3h), 1.6h) * (1.0h - tip);
                return saturate(mask + wisp * 0.28h);
            }

            half Bloom(float2 uv, float3 worldPos)
            {
                float2 centered = uv - 0.5;
                centered.x *= 1.05;
                float pulse = 0.92 + 0.08 * sin(_Time.y * 11.0 + worldPos.x + worldPos.z);
                half radial = saturate(1.0h - length(centered) * 2.15h / pulse);
                return pow(radial, 2.4h);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half envelope = lerp(
                    Tongue(input.uv, input.worldPos),
                    Bloom(input.uv, input.worldPos),
                    saturate(_Shape));
                half flicker = 0.78h + 0.22h * sin(_Time.y * 16.0 + input.worldPos.x * 4.0);
                half tipBlend = pow(saturate(input.uv.y), 1.65h);
                half3 rgb = lerp(_Color.rgb, _TipColor.rgb, tipBlend);
                rgb *= 1.12h + 0.38h * flicker;
                half alpha = envelope * (0.62h + 0.38h * flicker);
                return half4(rgb, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
