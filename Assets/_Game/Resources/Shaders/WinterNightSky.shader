Shader "SantaHeist/WinterNightSky"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.02, 0.045, 0.11, 1)
        _MidSkyColor ("Mid Sky Color", Color) = (0.055, 0.115, 0.25, 1)
        _HorizonColor ("Horizon Color", Color) = (0.12, 0.22, 0.39, 1)
        _GroundColor ("Below Horizon Color", Color) = (0.06, 0.11, 0.22, 1)
        _MoonDir ("Moon Direction", Vector) = (-0.52, 0.32, 0.79, 0)
        _MoonColor ("Moon Color", Color) = (0.98, 0.96, 0.88, 1)
        _AuroraStrength ("Aurora Strength", Range(0, 1.5)) = 0.72
        _StarStrength ("Star Strength", Range(0, 2)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Background"
            "RenderType" = "Background"
            "IgnoreProjector" = "True"
        }

        Cull Front
        ZWrite Off
        ZTest LEqual

        Pass
        {
            Name "WinterNightSky"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _MidSkyColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                float4 _MoonDir;
                half4 _MoonColor;
                float _AuroraStrength;
                float _StarStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 localDir : TEXCOORD0;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.localDir = IN.positionOS.xyz;
                return OUT;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(234.34, 435.345));
                p += dot(p, p + 34.23);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float Fbm(float2 p)
            {
                float v = 0.0;
                float amp = 0.5;
                for (int i = 0; i < 4; i++)
                {
                    v += amp * ValueNoise(p);
                    p = p * 2.07 + float2(13.1, 7.7);
                    amp *= 0.5;
                }
                return v;
            }

            // Procedural crisp star layer on spherical azimuth/elevation grid
            float StarLayer(float2 uv, float density, float timeVal, float seedOffset)
            {
                float2 gv = uv * density;
                float2 id = floor(gv);
                float2 f = frac(gv) - 0.5;

                float rnd = Hash21(id + seedOffset);
                if (rnd < 0.90) return 0.0;

                float2 jitter = float2(Hash21(id + seedOffset + 19.3), Hash21(id + seedOffset + 73.1)) - 0.5;
                float2 delta = f - jitter * 0.68;
                float dist = length(delta);

                float starSize = lerp(0.035, 0.095, frac(rnd * 37.3));
                float core = smoothstep(starSize, 0.0, dist);
                float twinkle = 0.68 + 0.32 * sin(timeVal * (1.8 + frac(rnd * 17.1) * 3.2) + rnd * 62.83);
                float brightness = lerp(0.5, 1.35, frac(rnd * 91.7));
                return core * core * twinkle * brightness;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float3 dir = normalize(IN.localDir);
                float y = dir.y;
                float timeVal = _Time.y;

                // 1. Deep winter twilight gradient
                float up01 = saturate(y);
                half3 sky = lerp(_HorizonColor.rgb, _MidSkyColor.rgb, smoothstep(0.0, 0.28, up01));
                sky = lerp(sky, _ZenithColor.rgb, smoothstep(0.22, 0.78, up01));

                // Subtle frosty glow band right along the horizon
                float horizonBand = exp(-abs(y) * 9.5);
                sky += half3(0.06, 0.11, 0.19) * horizonBand;

                // Below horizon blend into snowy night mist
                sky = lerp(_GroundColor.rgb, sky, smoothstep(-0.08, 0.02, y));

                // 2. Soft moonlit high winter clouds
                if (y > 0.01)
                {
                    float2 cloudUV = dir.xz / (y + 0.28) * 1.15 + float2(timeVal * 0.006, timeVal * 0.003);
                    float c = Fbm(cloudUV);
                    float cloudMask = smoothstep(0.52, 0.84, c) * smoothstep(0.02, 0.22, y) * smoothstep(0.85, 0.25, y);
                    sky += half3(0.07, 0.11, 0.19) * cloudMask;
                }

                // 3. Shimmering Aurora Borealis ribbons across the upper sky
                if (y > 0.04 && _AuroraStrength > 0.001)
                {
                    float az = atan2(dir.x, dir.z);
                    float wave1 = sin(az * 2.4 + timeVal * 0.16) * 0.07 + cos(az * 4.7 - timeVal * 0.11) * 0.035;
                    float band1 = exp(-pow((y - (0.29 + wave1)) * 9.0, 2.0));
                    float curtain1 = 0.55 + 0.45 * sin(az * 13.0 + wave1 * 18.0 + timeVal * 0.42);
                    float shimmer1 = Fbm(float2(az * 3.5 + timeVal * 0.08, y * 5.0 - timeVal * 0.05));

                    float wave2 = cos(az * 1.9 - timeVal * 0.13 + 1.4) * 0.085 + sin(az * 5.3 + timeVal * 0.09) * 0.03;
                    float band2 = exp(-pow((y - (0.41 + wave2)) * 7.5, 2.0));
                    float curtain2 = 0.5 + 0.5 * cos(az * 10.5 - timeVal * 0.35 + 2.1);

                    half3 auroraGreen = half3(0.14, 0.86, 0.62);
                    half3 auroraViolet = half3(0.38, 0.36, 0.92);
                    float heightMix = smoothstep(0.20, 0.52, y);

                    half3 aurora = auroraGreen * (band1 * curtain1 * (0.65 + 0.55 * shimmer1))
                                 + lerp(auroraGreen, auroraViolet, heightMix) * (band2 * curtain2 * 0.55);

                    // Fade aurora smoothly near horizon and zenith
                    float aurFade = smoothstep(0.06, 0.18, y) * smoothstep(0.82, 0.45, y);
                    sky += aurora * (aurFade * 0.36 * _AuroraStrength);
                }

                // 4. Twinkling starfield (2 scales)
                if (y > 0.03 && _StarStrength > 0.001)
                {
                    float2 starUV = float2(atan2(dir.x, dir.z) * 0.3183099, asin(clamp(y, -1.0, 1.0)) * 0.6366198);
                    float s1 = StarLayer(starUV, 52.0, timeVal, 1.7);
                    float s2 = StarLayer(starUV, 96.0, timeVal * 1.3, 41.2) * 0.7;
                    float starMask = smoothstep(0.04, 0.22, y);
                    half3 starTint = lerp(half3(0.82, 0.90, 1.0), half3(1.0, 0.96, 0.86), Hash21(floor(starUV * 52.0)));
                    sky += starTint * ((s1 + s2) * starMask * _StarStrength);
                }

                // 5. Full Moon + soft lunar corona
                float3 moonDir = normalize(_MoonDir.xyz);
                float mDot = dot(dir, moonDir);
                float moonDisc = smoothstep(0.9974, 0.9983, mDot);
                float innerHalo = pow(saturate(mDot), 90.0) * 0.55;
                float outerHalo = pow(saturate(mDot), 12.0) * 0.18;

                // Subtle craters on the moon face
                float crater = 0.86 + 0.14 * Fbm(dir.xy * 42.0 + dir.z * 19.0);
                sky += half3(0.55, 0.72, 0.98) * outerHalo;
                sky += _MoonColor.rgb * innerHalo;
                sky = lerp(sky, _MoonColor.rgb * crater * 1.25, moonDisc);

                return half4(sky, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
