Shader "Hidden/ShowMeTheRap/PillTripGrab"
{
    Properties
    {
        _MainTex ("Fallback", 2D) = "white" {}
        _DistortionStrength ("Distortion", Float) = 0.002
        _RGBSplitStrength ("RGB Split", Float) = 0.001
        _NoiseAmount ("Noise", Float) = 0.05
        _GlitchAmount ("Glitch", Float) = 0
        _GlitchOffset ("Glitch Offset", Float) = 0
        _GlitchBandY ("Glitch Band Y", Float) = 0.5
        _GhostAmount ("Ghost", Float) = 0
        _Coffee ("Coffee", Float) = 0
        _Sedative ("Sedative", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Overlay+100" "RenderType"="Transparent" }
        GrabPass { "_PillScreenTexture" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend One Zero
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _PillScreenTexture;
            float4 _PillScreenTexture_TexelSize;
            float _DistortionStrength;
            float _RGBSplitStrength;
            float _NoiseAmount;
            float _GlitchAmount;
            float _GlitchOffset;
            float _GlitchBandY;
            float _GhostAmount;
            float _Coffee;
            float _Sedative;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; float4 grab : TEXCOORD0; float2 uv : TEXCOORD1; };

            v2f vert(appdata input)
            {
                v2f output;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.grab = ComputeGrabScreenPos(output.vertex);
                output.uv = input.uv;
                return output;
            }

            float hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            fixed4 frag(v2f input) : SV_Target
            {
                float2 uv = input.grab.xy / input.grab.w;
                float2 warped = uv;
                float2 centered = uv - 0.5;
                float radius = dot(centered, centered);
                warped += float2(sin(_Time.y * 37.0), cos(_Time.y * 43.0)) *
                    (0.0008 * _Coffee);
                warped = (warped - 0.5) *
                    (1.0 - 0.008 * _Coffee * sin(_Time.y * 7.0)) + 0.5;
                warped.y += 0.0025 * _Sedative * sin(_Time.y * 0.8);
                warped.x += sin(uv.y * 35.0 + _Time.y * 1.6) * _DistortionStrength;
                warped.y += cos(uv.x * 27.0 + _Time.y * 1.25) * _DistortionStrength * 0.55;
                float bandDistance = abs(uv.y - _GlitchBandY);
                float band = 1.0 - step(0.018 + _GlitchAmount * 0.035, bandDistance);
                warped.x += band * _GlitchOffset * _GlitchAmount;
                warped = clamp(warped, 0.001, 0.999);
                float splitPulse = _RGBSplitStrength * (1.0 + _GlitchAmount * 3.0);
                float2 split = float2(splitPulse, splitPulse * 0.25);
                fixed r = tex2D(_PillScreenTexture, warped + split).r;
                fixed g = tex2D(_PillScreenTexture, warped).g;
                fixed b = tex2D(_PillScreenTexture, warped - split).b;
                fixed3 color = fixed3(r, g, b);
                fixed3 ghost = tex2D(_PillScreenTexture,
                    warped + float2(_PillScreenTexture_TexelSize.x * 3.0, 0)).rgb;
                color = lerp(color, ghost, _GhostAmount);
                float2 texel = _PillScreenTexture_TexelSize.xy;
                fixed3 nearby = (
                    tex2D(_PillScreenTexture, warped + float2(texel.x * 2.0, 0)).rgb +
                    tex2D(_PillScreenTexture, warped - float2(texel.x * 2.0, 0)).rgb +
                    tex2D(_PillScreenTexture, warped + float2(0, texel.y * 2.0)).rgb +
                    tex2D(_PillScreenTexture, warped - float2(0, texel.y * 2.0)).rgb) * 0.25;
                color = lerp(color, nearby, _Sedative * 0.42);
                color = lerp(color,
                    tex2D(_PillScreenTexture, warped + float2(0.005, 0.003)).rgb,
                    _Sedative * 0.22);
                color += (color - nearby) * (_Coffee * 0.28);

                float edge = smoothstep(0.10, 0.49, radius);
                color *= 1.0 - edge * _Sedative * 0.34;

                // A short, occasional full blink. Both lids move toward the
                // middle of the screen, overlap briefly, then reopen. The
                // curved boundary keeps it feeling like eyelids rather than
                // two flat black UI panels.
                float blinkPhase = frac(_Time.y * 0.12);
                float blinkClose = smoothstep(0.76, 0.83, blinkPhase);
                float blinkOpen = 1.0 - smoothstep(0.90, 0.98, blinkPhase);
                float blinkAmount = blinkClose * blinkOpen * _Sedative;
                float lidCurve = pow(abs(uv.x - 0.5) * 2.0, 2.0) * 0.10;
                float topBoundary = lerp(-0.06,
                    0.53 + lidCurve, blinkAmount);
                float bottomBoundary = lerp(1.06,
                    0.47 - lidCurve, blinkAmount);
                float topLid = 1.0 - smoothstep(topBoundary - 0.025,
                    topBoundary + 0.025, uv.y);
                float bottomLid = smoothstep(bottomBoundary - 0.025,
                    bottomBoundary + 0.025, uv.y);
                float eyelid = max(topLid, bottomLid);
                color *= 1.0 - eyelid * 0.96;

                float grain = hash(floor(uv * _ScreenParams.xy) + floor(_Time.y * 23.0));
                color += (grain - 0.5) * _NoiseAmount;
                return fixed4(saturate(color), 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
