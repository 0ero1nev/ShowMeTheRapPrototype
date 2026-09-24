Shader "Hidden/ShowMeTheRap/ColaFizz"
{
    Properties
    {
        _MainTex ("Fallback", 2D) = "white" {}
        _BubbleCount ("Visible Bubble Density", Range(0, 64)) = 64
        _BubbleSize ("Bubble Size Multiplier", Range(0.5, 2)) = 1
        _BubbleOpacity ("Bubble Opacity", Range(0, 0.4)) = 0.22
        _BubbleSpeed ("Rise Cycles Per Second", Range(0.02, 0.14)) = 0.065
        _DriftPixels ("Side Drift In Pixels", Range(0, 12)) = 4
        _LensPixels ("Medium Bubble Refraction In Pixels", Range(0, 4)) = 1.3
        _MediumBubbleCount ("Medium Bubbles", Range(0, 2)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Overlay+101" "RenderType"="Transparent" }
        GrabPass { "_ColaScreenTexture" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend One Zero
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _ColaScreenTexture;
            float _BubbleCount;
            float _BubbleSize;
            float _BubbleOpacity;
            float _BubbleSpeed;
            float _DriftPixels;
            float _LensPixels;
            float _MediumBubbleCount;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; float4 grab : TEXCOORD0; };

            v2f vert(appdata input)
            {
                v2f output;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.grab = ComputeGrabScreenPos(output.vertex);
                return output;
            }

            float hash(float2 coordinate)
            {
                return frac(sin(dot(coordinate, float2(127.1, 311.7))) *
                    43758.5453);
            }

            fixed4 frag(v2f input) : SV_Target
            {
                float2 uv = input.grab.xy / input.grab.w;
                float2 bubbleUV = uv;
                #if UNITY_UV_STARTS_AT_TOP
                bubbleUV.y = 1.0 - bubbleUV.y;
                #endif
                float2 lensOffset = 0;
                float3 fizzLight = 0;

                // Each stable seed has its own birth time, horizontal position,
                // rise speed, and size. It fades at both ends of its journey.
                [loop]
                for (int i = 0; i < 64; i++)
                {
                    if (i >= _BubbleCount) break;
                    float2 seed = float2(i * 17.13 + 1.0, i * 91.7 + 3.0);
                    float phase = hash(seed);
                    float speed = _BubbleSpeed *
                        lerp(0.75, 1.25, hash(seed + 8.3));
                    float life = frac(_Time.y * speed + phase);
                    float2 center = float2(
                        lerp(0.04, 0.96, hash(seed + 2.7)) +
                            sin(life * 8.0 + phase * 12.0) *
                            _DriftPixels / _ScreenParams.x,
                        -0.04 + life * 1.11);
                    float sizeRandom = hash(seed + 5.9);
                    float medium = i < _MediumBubbleCount ? 1.0 : 0.0;
                    float small = i >= _MediumBubbleCount && i < 15
                        ? 1.0 : 0.0;
                    float radius = lerp(4.5, 6.5, sizeRandom);
                    radius = lerp(radius, lerp(7.0, 9.0, sizeRandom), small);
                    radius = lerp(radius, lerp(11.0, 14.0, sizeRandom), medium);
                    radius *= _BubbleSize;

                    float popChance = step(0.72, hash(seed + 12.5));
                    float pop = popChance * smoothstep(0.935, 0.945, life) *
                        (1.0 - smoothstep(0.955, 0.968, life));
                    radius *= 1.0 + pop * 0.16;
                    float fade = smoothstep(0.01, 0.08, life) *
                        (1.0 - smoothstep(0.89, 0.99, life));
                    float2 delta = (bubbleUV - center) * _ScreenParams.xy;
                    float distancePixels = length(delta);
                    float body = 1.0 - smoothstep(radius * 0.2,
                        radius * 1.15, distancePixels);
                    float glint = 1.0 - smoothstep(0.0,
                        max(1.0, radius * 0.5),
                        length(delta - float2(-radius * 0.25,
                            radius * 0.25)));
                    fizzLight += fade * _BubbleOpacity *
                        (body * 0.72 + glint * 0.48) *
                        float3(0.63, 0.83, 1.0);

                    // Only one or two medium bubbles bend the background.
                    // Their rim stays faint; the interior remains the scene.
                    if (medium > 0.5)
                    {
                        float inside = 1.0 - smoothstep(radius * 0.55,
                            radius, distancePixels);
                        lensOffset += delta / max(radius, 1.0) * inside *
                            (_LensPixels / _ScreenParams.xy) * fade;
                        float rim = smoothstep(radius * 0.65,
                            radius * 0.90, distancePixels) *
                            (1.0 - smoothstep(radius * 0.90,
                                radius * 1.15, distancePixels));
                        fizzLight += rim * fade * _BubbleOpacity *
                            float3(0.35, 0.60, 0.78);
                    }

                    // A short soft point when a bubble pops, not a star icon.
                    float sparkle = popChance *
                        smoothstep(0.944, 0.948, life) *
                        (1.0 - smoothstep(0.953, 0.958, life)) *
                        (1.0 - smoothstep(0.0, 1.2, distancePixels));
                    fizzLight += sparkle * _BubbleOpacity * 0.65;
                }

                #if UNITY_UV_STARTS_AT_TOP
                lensOffset.y = -lensOffset.y;
                #endif
                float3 scene = tex2D(_ColaScreenTexture,
                    clamp(uv + lensOffset, 0.001, 0.999)).rgb;
                return fixed4(saturate(scene + fizzLight), 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
