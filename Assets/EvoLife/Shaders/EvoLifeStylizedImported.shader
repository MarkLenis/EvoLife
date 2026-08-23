Shader "EvoLife/StylizedImported"
{
    Properties { _Color ("Color", Color) = (1,1,1,1) }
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS:SV_POSITION; float3 normalWS:TEXCOORD0; float4 shadowCoord:TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            UNITY_INSTANCING_BUFFER_START(Props) UNITY_DEFINE_INSTANCED_PROP(float4,_Color) UNITY_INSTANCING_BUFFER_END(Props)
            Varyings Vert(Attributes input) { Varyings o; UNITY_SETUP_INSTANCE_ID(input); UNITY_TRANSFER_INSTANCE_ID(input,o); VertexPositionInputs p=GetVertexPositionInputs(input.positionOS.xyz); o.positionCS=p.positionCS; o.normalWS=TransformObjectToWorldNormal(input.normalOS); o.shadowCoord=GetShadowCoord(p); return o; }
            half4 Frag(Varyings input):SV_Target { UNITY_SETUP_INSTANCE_ID(input); half4 c=UNITY_ACCESS_INSTANCED_PROP(Props,_Color); Light l=GetMainLight(input.shadowCoord); half d=saturate(dot(normalize(input.normalWS),l.direction)); d=floor(d*3h)/3h; return half4(c.rgb*(0.56h+0.44h*d*l.color*l.shadowAttenuation),c.a); }
            ENDHLSL
        }
    }
    FallBack "EvoLife/StylizedColor"
}
