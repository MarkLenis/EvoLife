Shader "EvoLife/ProceduralSky"
{
    Properties
    {
        _TopColor ("Zenith", Color) = (0.22,0.48,0.82,1)
        _HorizonColor ("Horizon", Color) = (0.68,0.78,0.82,1)
        _GroundColor ("Below Horizon", Color) = (0.16,0.20,0.17,1)
        _SunColor ("Sun", Color) = (1,0.88,0.58,1)
        _SunDirection ("Sun Direction", Vector) = (0,0.7,0.7,0)
        _SunStrength ("Sun Disc Strength", Range(0,1)) = 1
        _MoonColor ("Moon", Color) = (0.80,0.86,1,1)
        _MoonDirection ("Moon Direction", Vector) = (0,-1,0,0)
        _MoonStrength ("Moon Strength", Range(0,1)) = 0
        _CloudColor ("Clouds", Color) = (0.9,0.94,0.96,1)
        _CloudShadowColor ("Cloud Underside", Color) = (0.62,0.68,0.78,1)
        _CloudStrength ("Cloud Strength", Range(0,1)) = 0.45
        _HorizonGlow ("Horizon Glow", Range(0,1)) = 0.3
        _StarStrength ("Star Strength", Range(0,1)) = 0
        _Exposure ("Exposure", Range(0,2)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Sky"
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half4 _SunColor;
                float4 _SunDirection;
                half _SunStrength;
                half4 _MoonColor;
                float4 _MoonDirection;
                half _MoonStrength;
                half4 _CloudColor;
                half4 _CloudShadowColor;
                half _CloudStrength;
                half _HorizonGlow;
                half _StarStrength;
                half _Exposure;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;
                return output;
            }

            half Hash31(float3 value)
            {
                return frac(sin(dot(value, float3(12.9898, 78.233, 37.719))) * 43758.5453);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.direction);
                half above = smoothstep(-0.08h, 0.18h, direction.y);
                half zenith = smoothstep(0.0h, 0.58h, saturate(direction.y));
                half3 sky = lerp(_HorizonColor.rgb, _TopColor.rgb, zenith);
                sky = lerp(_GroundColor.rgb, sky, above);

                float3 sunDirection = normalize(_SunDirection.xyz);

                // Warm band hugging the skyline, strongest toward the sun's bearing. It must
                // tint toward the sun, not back toward the horizon colour the sky already is
                // down there, or the whole gradient collapses to one flat grey.
                half horizonBand = 1.0h - smoothstep(0.0h, 0.30h, abs(direction.y));
                half sunBearing = saturate(dot(normalize(float3(direction.x, 0, direction.z)),
                                               normalize(float3(sunDirection.x, 0, sunDirection.z))));
                half3 glow = lerp(_HorizonColor.rgb, _SunColor.rgb, 0.5h);
                sky = lerp(sky, glow, horizonBand * _HorizonGlow * sunBearing * sunBearing);

                // Cumulus-ish clouds: three octaves of drifting domain-warped sine noise,
                // projected onto a virtual cloud plane so they foreshorten toward the horizon.
                half cloudBand = smoothstep(0.03h, 0.13h, direction.y)
                    * (1.0h - smoothstep(0.62h, 0.95h, direction.y));
                float2 plane = direction.xz / max(direction.y, 0.06);
                float2 drift = plane * 0.055 + float2(_Time.y * 0.0075, _Time.y * 0.0042);
                half warp = sin(drift.x * 2.7 + drift.y * 1.9) * 0.35h;
                half cloudSignal =
                      sin(drift.x * 1.7 + warp) * 0.55h
                    + sin(drift.y * 2.3 - warp * 0.8) * 0.42h
                    + sin((drift.x + drift.y) * 4.1 + 1.7) * 0.26h
                    + sin((drift.x - drift.y) * 8.3 - 0.9) * 0.14h;
                half coverage = smoothstep(0.10h, 0.62h, cloudSignal);
                half clouds = coverage * cloudBand * _CloudStrength;
                // Lit tops, cooler undersides: the ramp edge reads as volume, not a flat decal.
                half3 cloudTone = lerp(_CloudShadowColor.rgb, _CloudColor.rgb,
                                       smoothstep(0.12h, 0.70h, cloudSignal));
                sky = lerp(sky, cloudTone, clouds);

                half sunDot = saturate(dot(direction, sunDirection));
                half sunCore = smoothstep(0.99915h, 0.99972h, sunDot);
                half sunHalo = pow(sunDot, 96.0h) * 0.34h;
                half sunBloom = pow(sunDot, 8.0h) * 0.10h;
                // Clouds occlude the disc but silver at their edges. _SunStrength retires the
                // disc once the sun is down so night reads as moonlit, not as a dimmed day.
                sky += _SunColor.rgb * ((sunCore + sunHalo) * (1.0h - clouds * 0.8h) + sunBloom) * _SunStrength;
                sky += _SunColor.rgb * clouds * pow(sunDot, 24.0h) * 0.45h * _SunStrength;

                // Moon disc. Slightly wider than the sun's so it still reads at a glance from a
                // tracking camera, with low-frequency maria so it is not a flat white dot.
                if (_MoonStrength > 0.002h)
                {
                    float3 moonDirection = normalize(_MoonDirection.xyz);
                    half moonDot = saturate(dot(direction, moonDirection));
                    half moonCore = smoothstep(0.99880h, 0.99942h, moonDot);
                    float3 discCoord = (direction - moonDirection) * 320.0;
                    half maria = 0.5h + 0.5h * sin(discCoord.x * 2.3h + discCoord.z * 1.7h)
                                            * sin(discCoord.y * 1.9h - discCoord.x * 1.1h);
                    half3 moonSurface = _MoonColor.rgb * lerp(0.74h, 1.0h, maria);
                    half moonHalo = pow(moonDot, 380.0h) * 0.30h + pow(moonDot, 44.0h) * 0.11h;
                    sky += (moonSurface * moonCore * (1.0h - clouds * 0.7h)
                            + _MoonColor.rgb * moonHalo) * _MoonStrength;
                }

                float3 starCell = floor(direction * 210.0);
                half starSeed = Hash31(starCell);
                half stars = step(0.9965h, starSeed) * smoothstep(0.02h, 0.32h, direction.y) * _StarStrength;
                sky += half3(stars, stars, stars * 1.08h);
                return half4(sky * _Exposure, 1.0h);
            }
            ENDHLSL
        }
    }
}
