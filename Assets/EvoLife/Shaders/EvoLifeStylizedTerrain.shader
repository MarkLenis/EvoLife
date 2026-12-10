Shader "EvoLife/StylizedTerrain"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _AmbientBoost ("Ambient Boost", Range(0,1.5)) = 0.46
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "ForwardLit" Tags { "LightMode"="UniversalForward" } Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _AmbientBoost;
            CBUFFER_END

            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; half4 color:COLOR; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 normalWS:TEXCOORD0; float4 shadowCoord:TEXCOORD1; float3 positionWS:TEXCOORD2; half fogFactor:TEXCOORD3; half4 vertexColor:TEXCOORD4; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.shadowCoord = GetShadowCoord(p);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                o.vertexColor = input.color;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // The mesh carries the authored grass / scree / rock ramp in vertex color.
                half4 c = _Color * input.vertexColor;
                half3 n = normalize(input.normalWS);
                Light l = GetMainLight(input.shadowCoord);
                half diffuse = saturate(dot(n, l.direction));
                // Mostly smooth: hard quantisation draws visible contour rings across a
                // slope this large. A trace of stepping keeps it in family with the props.
                half toon = floor(diffuse * 4.0h + 0.5h) / 4.0h;
                toon = lerp(diffuse, toon, 0.22h);
                half shadow = lerp(0.42h, 1.0h, l.shadowAttenuation);
                half3 ambient = max(SampleSH(n), half3(0.08h, 0.09h, 0.075h));
                half3 lit = c.rgb * (ambient * _AmbientBoost + l.color * (0.24h + toon * 0.76h) * shadow);
                lit = MixFog(lit, input.fogFactor);
                return half4(lit, c.a);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode"="ShadowCaster" } Cull Off ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct ShadowAttributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; };
            struct ShadowVaryings { float4 positionCS:SV_POSITION; };
            ShadowVaryings ShadowVert(ShadowAttributes input)
            {
                ShadowVaryings o;
                float3 p = TransformObjectToWorld(input.positionOS.xyz);
                float3 n = TransformObjectToWorldNormal(input.normalOS);
                o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p, n, _LightDirection)));
                return o;
            }
            half4 ShadowFrag(ShadowVaryings input):SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack "EvoLife/StylizedColor"
}
