// Komiksowy wygląd całej klatki: czarny kontur (z głębi i normalnych) + cieniowanie w progach.
// Używany przez SantaHeist.ComicLook (Scripts/Rendering). Parametry ustawia komponent.
Shader "Hidden/SantaHeist/ComicLook"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        Pass
        {
            Name "ComicLook"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float4 _OutlineColor;
            float _Thickness;
            float _DepthThreshold;
            float _NormalThreshold;
            float _FadeDistance;
            float _Bands;
            float _BandStrength;
            float _Saturation;

            float EyeDepth(float2 uv)
            {
                return LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
            }

            float3 ViewPos(float2 uv)
            {
                float d = EyeDepth(uv);
                float2 ndc = uv * 2.0 - 1.0;
                return float3(ndc.x / UNITY_MATRIX_P._m00 * d, ndc.y / UNITY_MATRIX_P._m11 * d, d);
            }

            // Normalna geometrii odtworzona z głębi (bez normal map z tekstur – one dawały czarny „szum”).
            float3 GeoNormal(float2 uv, float2 px)
            {
                float3 c = ViewPos(uv);
                float3 r = ViewPos(uv + float2(px.x, 0));
                float3 u = ViewPos(uv + float2(0, px.y));
                return normalize(cross(r - c, u - c));
            }

            float4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float4 col = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);

                // --- cieniowanie w progach (posteryzacja jasności, odcień bez zmian) ---
                // W ciemnych miejscach progi słabną, żeby nie robiły się czarne plamy.
                float lum = dot(col.rgb, float3(0.299, 0.587, 0.114));
                float perceptual = sqrt(max(lum, 0.0));
                float stepped = max(round(perceptual * _Bands), 1.0) / _Bands;
                float3 toon = col.rgb * (stepped * stepped / max(lum, 1e-4));
                float darkFade = smoothstep(0.04, 0.3, perceptual);
                col.rgb = lerp(col.rgb, toon, _BandStrength * darkFade);

                float gray = dot(col.rgb, float3(0.299, 0.587, 0.114));
                col.rgb = lerp(gray.xxx, col.rgb, _Saturation);

                // --- kontur: krzyż Robertsa na głębi i normalnych z geometrii ---
                float2 o = _Thickness / _ScaledScreenParams.xy;
                float2 uv0 = uv + float2(-o.x, -o.y);
                float2 uv1 = uv + float2( o.x,  o.y);
                float2 uv2 = uv + float2( o.x, -o.y);
                float2 uv3 = uv + float2(-o.x,  o.y);

                float dc = EyeDepth(uv);
                float d0 = EyeDepth(uv0), d1 = EyeDepth(uv1), d2 = EyeDepth(uv2), d3 = EyeDepth(uv3);
                float depthEdge = (abs(d0 - d1) + abs(d2 - d3)) / max(dc, 0.01);

                float2 px = 1.0 / _ScaledScreenParams.xy;
                float3 n0 = GeoNormal(uv0, px), n1 = GeoNormal(uv1, px);
                float3 n2 = GeoNormal(uv2, px), n3 = GeoNormal(uv3, px);
                float normalEdge = length(n0 - n1) + length(n2 - n3);

                float edge = max(step(_DepthThreshold, depthEdge), step(_NormalThreshold, normalEdge));
                edge *= 1.0 - saturate((dc - _FadeDistance) / _FadeDistance); // daleko kontur znika

                // w bardzo ciemnych miejscach kontur słabnie (czarne na czarnym zlewało się w plamy)
                edge *= lerp(0.35, 1.0, smoothstep(0.02, 0.15, perceptual));
                col.rgb = lerp(col.rgb, _OutlineColor.rgb, edge * _OutlineColor.a);
                return col;
            }
            ENDHLSL
        }
    }
}
