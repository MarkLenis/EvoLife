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
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _EdgeColor;
                float _WaveHeight;
                float _WaveSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half wave : TEXCOORD0;
                half radial : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                half3 normalWS : TEXCOORD3;
                float4 shadowCoord : TEXCOORD4;
                half fogFactor : TEXCOORD5;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 position = input.positionOS.xyz;
                float wave = sin(_Time.y * _WaveSpeed + position.x * 5.1 + position.z * 3.7);
                position.y += wave * _WaveHeight;
                VertexPositionInputs vertex = GetVertexPositionInputs(position);
                output.positionCS = vertex.positionCS;
                output.positionWS = vertex.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.shadowCoord = GetShadowCoord(vertex);
                output.fogFactor = ComputeFogFactor(vertex.positionCS.z);
                output.wave = wave * 0.5h + 0.5h;
                output.radial = saturate(length(position.xz) * 2.0h);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half shore = smoothstep(0.64h, 1.0h, input.radial);
                half4 color = lerp(_Color, _EdgeColor, shore);
                color.rgb += lerp(0.015h, 0.085h, input.wave);
                half3 normal = normalize(input.normalWS);
                Light mainLight = GetMainLight(input.shadowCoord);
                half diffuse = saturate(dot(normal, mainLight.direction));
                half shadow = lerp(0.72h, 1.0h, mainLight.shadowAttenuation);
                half3 viewDirection = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half fresnel = pow(saturate(1.0h - dot(normal, viewDirection)), 3.0h);
                color.rgb *= (0.84h + diffuse * 0.16h) * shadow;
                color.rgb += _EdgeColor.rgb * fresnel * 0.12h;
                // A minimum blue-green floor prevents the old black-water failure even
                // when a platform supplies an unexpectedly dark material property.
                color.rgb = max(color.rgb, half3(0.035h, 0.20h, 0.27h));
                color.rgb = MixFog(color.rgb, input.fogFactor);
                return color;
            }
            ENDHLSL
        }
    }
    FallBack "EvoLife/StylizedColor"
}
