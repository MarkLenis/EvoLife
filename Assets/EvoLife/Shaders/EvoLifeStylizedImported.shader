Shader "EvoLife/StylizedImported"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _WindStrength ("Foliage Wind", Range(0,0.4)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "ForwardLit" Tags { "LightMode"="UniversalForward" } Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float _WindStrength;
            // Presentation-only foliage sway. Amplitude scales with object-space height so
            // trunks and grass bases stay planted; phase comes from the instance origin so a
            // shared material still produces an uncorrelated field.
            float3 EvoLifeWindOffset(float3 positionOS)
            {
                if (_WindStrength <= 0.0) return positionOS;
                float3 origin = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
                float height = max(positionOS.y, 0.0);
                float phase = _Time.y * 1.15 + origin.x * 0.42 + origin.z * 0.33;
                float gust = 0.74 + 0.26 * sin(_Time.y * 0.29 + origin.x * 0.05 + origin.z * 0.041);
                float sway = (sin(phase) + 0.42 * sin(phase * 2.37 + 1.1)) * _WindStrength * height * gust;
                positionOS.x += sway;
                positionOS.z += sway * 0.62;
                positionOS.y -= abs(sway) * 0.12;
                return positionOS;
            }
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS:SV_POSITION; float3 normalWS:TEXCOORD0; float4 shadowCoord:TEXCOORD1; float3 positionWS:TEXCOORD2; half fogFactor:TEXCOORD3; UNITY_VERTEX_INPUT_INSTANCE_ID };
            UNITY_INSTANCING_BUFFER_START(Props) UNITY_DEFINE_INSTANCED_PROP(float4,_Color) UNITY_INSTANCING_BUFFER_END(Props)
            Varyings Vert(Attributes input) { Varyings o; UNITY_SETUP_INSTANCE_ID(input); UNITY_TRANSFER_INSTANCE_ID(input,o); VertexPositionInputs p=GetVertexPositionInputs(EvoLifeWindOffset(input.positionOS.xyz)); o.positionCS=p.positionCS; o.positionWS=p.positionWS; o.normalWS=TransformObjectToWorldNormal(input.normalOS); o.shadowCoord=GetShadowCoord(p); o.fogFactor=ComputeFogFactor(p.positionCS.z); return o; }
            half4 Frag(Varyings input):SV_Target { UNITY_SETUP_INSTANCE_ID(input); half4 c=UNITY_ACCESS_INSTANCED_PROP(Props,_Color); half3 n=normalize(input.normalWS); Light l=GetMainLight(input.shadowCoord); half diffuse=saturate(dot(n,l.direction)); half toon=floor(diffuse*3.0h+0.5h)/3.0h; half shadow=lerp(0.32h,1.0h,l.shadowAttenuation); half3 ambient=max(SampleSH(n),half3(0.065h,0.075h,0.06h)); half3 viewDir=GetWorldSpaceNormalizeViewDir(input.positionWS); half rim=pow(saturate(1.0h-dot(n,viewDir)),3.0h); half3 lit=c.rgb*(ambient*0.44h+l.color*(0.24h+toon*0.76h)*shadow*l.distanceAttenuation); lit+=c.rgb*rim*0.11h; lit=MixFog(lit,input.fogFactor); return half4(lit,c.a); }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode"="ShadowCaster" } Cull Off ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float _WindStrength;
            // Presentation-only foliage sway. Amplitude scales with object-space height so
            // trunks and grass bases stay planted; phase comes from the instance origin so a
            // shared material still produces an uncorrelated field.
            float3 EvoLifeWindOffset(float3 positionOS)
            {
                if (_WindStrength <= 0.0) return positionOS;
                float3 origin = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
                float height = max(positionOS.y, 0.0);
                float phase = _Time.y * 1.15 + origin.x * 0.42 + origin.z * 0.33;
                float gust = 0.74 + 0.26 * sin(_Time.y * 0.29 + origin.x * 0.05 + origin.z * 0.041);
                float sway = (sin(phase) + 0.42 * sin(phase * 2.37 + 1.1)) * _WindStrength * height * gust;
                positionOS.x += sway;
                positionOS.z += sway * 0.62;
                positionOS.y -= abs(sway) * 0.12;
                return positionOS;
            }
            struct ShadowAttributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct ShadowVaryings { float4 positionCS:SV_POSITION; };
            ShadowVaryings ShadowVert(ShadowAttributes input) { UNITY_SETUP_INSTANCE_ID(input); ShadowVaryings o; float3 p=TransformObjectToWorld(EvoLifeWindOffset(input.positionOS.xyz)); float3 n=TransformObjectToWorldNormal(input.normalOS); o.positionCS=ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p,n,_LightDirection))); return o; }
            half4 ShadowFrag(ShadowVaryings input):SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack "EvoLife/StylizedColor"
}
