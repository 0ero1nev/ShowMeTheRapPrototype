Shader "Hidden/RapOrDie/InternetStudioMusicMotion"
{
    Properties
    {
        _MainTex ("Studio Artwork", 2D) = "white" {}
        _WaveTex ("Live Waveform", 2D) = "black" {}
        _MotionTime ("Motion Time", Float) = 0
        _MusicEnergy ("Music Energy", Range(0, 1)) = 0
        _MusicPlaying ("Music Playing", Range(0, 1)) = 0
        _BassEnergy ("Bass Energy", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Background" }
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _WaveTex;
            float _MotionTime;
            float _MusicEnergy;
            float _MusicPlaying;
            float _BassEnergy;

            float RectangleMask(float2 uvPoint, float2 minCorner,
                float2 maxCorner, float feather)
            {
                float2 lower = smoothstep(minCorner,
                    minCorner + feather, uvPoint);
                float2 upper = 1.0 - smoothstep(maxCorner - feather,
                    maxCorner, uvPoint);
                return lower.x * lower.y * upper.x * upper.y;
            }

            fixed4 frag(v2f_img input) : SV_Target
            {
                float2 uv = input.uv;
                float2 topUv = float2(uv.x, 1.0 - uv.y);
                fixed4 color = tex2D(_MainTex, uv);

                // Keep the photographed monitor grain and grid. Only its
                // saturated baked waveform ink is replaced.
                const float2 waveMin = float2(.4464, .2744);
                const float2 waveMax = float2(.5935, .4430);
                float wavePanel = RectangleMask(topUv, waveMin, waveMax,
                    .0008);
                float cyanInk = smoothstep(.15, .46, color.b) *
                    smoothstep(.025, .16, color.g - color.r * .38);
                float pinkInk = smoothstep(.14, .42, color.r) *
                    smoothstep(.015, .13, color.b - color.g * .42);
                float oldWaveInk = saturate(max(cyanInk, pinkInk)) *
                    wavePanel;

                fixed4 above = tex2D(_MainTex,
                    saturate(uv + float2(0.0, .0185)));
                fixed4 below = tex2D(_MainTex,
                    saturate(uv - float2(0.0, .0185)));
                fixed4 cleanPixel = dot(above.rgb, float3(.299, .587, .114)) <
                                    dot(below.rgb, float3(.299, .587, .114))
                    ? above : below;
                color.rgb = lerp(color.rgb, cleanPixel.rgb,
                    oldWaveInk * .96);

                // One live waveform is illuminated inside the existing DAW.
                // There is deliberately no rectangular background layer.
                float2 waveLocal = (topUv - waveMin) / (waveMax - waveMin);
                float livePeak = tex2D(_WaveTex,
                    float2(saturate(waveLocal.x), .5)).r;
                // Strong peaks reach roughly one third of the whole monitor.
                // Keep the floor very low so the columns still read as one
                // changing waveform instead of an equal-height cyan block.
                float shapedPeak = sqrt(saturate(livePeak));
                float liveAmplitude = lerp(.010, .220, shapedPeak) *
                    step(.5, _MusicPlaying);
                float distanceToCenter = abs(waveLocal.y - .52);
                float liveWave = (1.0 - smoothstep(liveAmplitude,
                    liveAmplitude + .012, distanceToCenter)) * wavePanel;
                float barGate = step(.32, frac(waveLocal.x * 72.0));
                liveWave *= barGate;
                float3 waveColor = float3(.025, .72, .91) *
                    (1.0 + _MusicEnergy * .38);
                color.rgb = lerp(color.rgb,
                    max(color.rgb, waveColor), liveWave * .92);

                // The two photographed cyan tubes flicker from bass energy.
                // Color gating confines the effect to their existing pixels.
                float leftLamp = RectangleMask(topUv,
                    float2(.357, .181), float2(.526, .226), .012);
                float rightLamp = RectangleMask(topUv,
                    float2(.588, .181), float2(.729, .226), .012);
                float cyanLampPixel = smoothstep(.10, .56, color.b) *
                    smoothstep(.025, .22, color.g - color.r * .30);
                float beatFlicker = pow(saturate(
                    sin(_MotionTime * 7.4) * .5 + .5), 7.0);
                float lampStrength = saturate((.20 + _BassEnergy * .80) *
                    (.24 + beatFlicker * .76));
                float lampMask = saturate(leftLamp + rightLamp) *
                    cyanLampPixel;
                color.rgb *= 1.0 + lampMask *
                    (lampStrength * 1.02 - .15);
                color.rgb += lampMask * lampStrength *
                    float3(.00, .055, .105);

                return color;
            }
            ENDCG
        }
    }

    Fallback Off
}
