Shader "EvoLife/StylizedWater"
{
    Properties
    {
        [MainColor] _Color("Deep Color", Color) = (0.04, 0.42, 0.64, 0.92)
        _EdgeColor("Shore Color", Color) = (0.34, 0.82, 0.82, 0.78)
        _WaveHeight("Ripple Height", Range(0, 0.08)) = 0.025
        _WaveSpeed("Ripple Speed", Range(0, 2)) = 0.7
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "WaterForward"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _EdgeColor;
                float _WaveHeight;
                float _WaveSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half wave : TEXCOORD0;
                half radial : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 position = input.positionOS.xyz;
                float wave = sin(_Time.y * _WaveSpeed + position.x * 5.1 + position.z * 3.7);
                position.y += wave * _WaveHeight;
                output.positionCS = TransformObjectToHClip(position);
                output.wave = wave * 0.5h + 0.5h;
                output.radial = saturate(length(position.xz) * 2.0h);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half shore = smoothstep(0.64h, 1.0h, input.radial);
                half4 color = lerp(_Color, _EdgeColor, shore);
                color.rgb += lerp(0.015h, 0.085h, input.wave);
                // A minimum blue-green floor prevents the old black-water failure even
                // when a platform supplies an unexpectedly dark material property.
                color.rgb = max(color.rgb, half3(0.035h, 0.20h, 0.27h));
                return color;
            }
            ENDHLSL
        }
    }
    FallBack "EvoLife/StylizedColor"
}
