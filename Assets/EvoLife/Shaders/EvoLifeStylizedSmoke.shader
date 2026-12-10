Shader "EvoLife/StylizedSmoke"
{
    Properties
    {
        _Color ("Color", Color) = (0.22, 0.19, 0.16, 0.55)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Smoke"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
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
                float3 world = TransformObjectToWorld(p);
                float drift = sin(_Time.y * 0.55 + world.x * 0.18) * 0.16;
                p.x += drift;
                p.y += sin(_Time.y * 0.4 + world.z * 0.12) * 0.08;
                o.worldPos = TransformObjectToWorld(p);
                o.positionCS = TransformObjectToHClip(p);
                o.uv = input.uv;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float2 centered = uv - 0.5;
                float n = sin(uv.x * 11.0 + _Time.y * 0.7 + input.worldPos.x)
                    * sin(uv.y * 8.0 - _Time.y * 0.45 + input.worldPos.z);
                centered += n * 0.07;
                centered.y *= 0.82;
                half radial = saturate(1.0h - length(centered) * 2.02h);
                half fade = pow(radial, 1.45h) * _Color.a;
                half3 rgb = lerp(_Color.rgb, _Color.rgb * 1.25h, saturate(uv.y));
                return half4(rgb, fade);
            }
            ENDHLSL
        }
    }
}
