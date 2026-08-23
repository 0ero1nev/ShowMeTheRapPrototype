Shader "Hidden/RapOrDie/TitleMotion"
{
    Properties
    {
        _MainTex ("Title Artwork", 2D) = "white" {}
        _MotionTime ("Motion Time", Float) = 0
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
            float _MotionTime;

            float RectangleMask(float2 uvPoint, float2 minCorner,
                float2 maxCorner, float feather)
            {
                float2 lower = smoothstep(minCorner,
                    minCorner + feather, uvPoint);
                float2 upper = 1.0 - smoothstep(maxCorner - feather,
                    maxCorner, uvPoint);
                return lower.x * lower.y * upper.x * upper.y;
            }

            float RandomBand(float value)
            {
                return frac(sin(value * 18.731 + 4.17) * 43758.5453);
            }

            float2 PulseSpeaker(float2 uv, float2 center, float2 radius,
                float phase)
            {
                float2 local = (uv - center) / radius;
                float distanceFromCenter = length(local);
                float mask = 1.0 - smoothstep(.78, .98,
                    distanceFromCenter);
                float pulse = sin(_MotionTime * 5.2 + phase) * .5 + .5;
                // Sampling closer to the cone center expands its original
                // pixels outward; this is movement, not an added glow layer.
                float scale = 1.0 - pulse * .052;
                float2 moved = center + local * radius * scale;
                return lerp(uv, moved, mask);
            }

            fixed4 frag(v2f_img input) : SV_Target
            {
                float2 sourceUv = input.uv;
                float top = 1.0 - sourceUv.y;

                // The logo is cut into narrow horizontal pixel bands. They
                // drift independently, then occasionally kick harder like a
                // real CRT sync error.
                float logoMask = RectangleMask(float2(sourceUv.x, top),
                    float2(.190, .030), float2(.810, .305), .012);
                float logoBand = floor(top * 46.0);
                float idleSlice = sin(_MotionTime * 1.65 + logoBand * 2.17)
                    * .0015;
                float glitchCycle = frac(_MotionTime / 4.6);
                float glitchGate = 1.0 - smoothstep(.025, .085,
                    glitchCycle);
                float glitchSlice = (RandomBand(logoBand) * 2.0 - 1.0)
                    * .019 * glitchGate;
                sourceUv.x += (idleSlice + glitchSlice) * logoMask;

                // Four speaker cones breathe with the bass. Their original
                // rings and highlights physically expand and contract.
                sourceUv = PulseSpeaker(sourceUv, float2(.106, .609),
                    float2(.016, .040), 0.0);
                sourceUv = PulseSpeaker(sourceUv, float2(.106, .428),
                    float2(.031, .065), .25);
                sourceUv = PulseSpeaker(sourceUv, float2(.915, .609),
                    float2(.016, .040), .55);
                sourceUv = PulseSpeaker(sourceUv, float2(.915, .428),
                    float2(.031, .065), .80);

                fixed4 color = tex2D(_MainTex, saturate(sourceUv));

                // FL-style Playlist playback: the track headers, grid and
                // clips stay fixed while a single playhead traverses the
                // timeline. Nothing is wrapped or duplicated at the edges.
                float2 monitorPosition = float2(input.uv.x,
                    1.0 - input.uv.y);
                float playlistMask = RectangleMask(monitorPosition,
                    float2(.344, .350), float2(.694, .667), .003);
                float playheadTrackMask = RectangleMask(monitorPosition,
                    float2(.344, .350), float2(.694, .667), .0015);
                float playlistStart = .346;
                float playlistEnd = .694;
                float playheadPosition = lerp(playlistStart, playlistEnd,
                    frac(_MotionTime / 5.8));
                float playheadDistance = abs(input.uv.x -
                    playheadPosition);
                float playhead = (1.0 - smoothstep(.0010, .0022,
                    playheadDistance)) * playheadTrackMask;
                float clipStrength = smoothstep(.18, .42,
                    max(color.r, color.b));
                float clipTouch = (1.0 - smoothstep(.002, .012,
                    playheadDistance)) * playlistMask * clipStrength;
                color.rgb *= 1.0 + clipTouch * .16;
                color.rgb = lerp(color.rgb, float3(.32, .94, 1.0),
                    playhead * .78);

                // The sampler is a perspective 5x4 pad grid: its upper row
                // is narrower than its lower row, and every row has a
                // different height. Map the light to the photographed key
                // faces instead of dividing one axis-aligned rectangle.
                float padRow0 = smoothstep(.760, .766,
                    monitorPosition.y) * (1.0 - smoothstep(.797, .803,
                    monitorPosition.y));
                float padRow1 = smoothstep(.804, .810,
                    monitorPosition.y) * (1.0 - smoothstep(.844, .850,
                    monitorPosition.y));
                float padRow2 = smoothstep(.851, .857,
                    monitorPosition.y) * (1.0 - smoothstep(.893, .899,
                    monitorPosition.y));
                float padRow3 = smoothstep(.902, .908,
                    monitorPosition.y) * (1.0 - smoothstep(.952, .958,
                    monitorPosition.y));
                float padRowMask = saturate(padRow0 + padRow1 + padRow2 +
                    padRow3);
                float padRowIndex = padRow1 + padRow2 * 2.0 +
                    padRow3 * 3.0;
                float padRowProgress = padRowIndex / 3.0;
                float padLeft = lerp(.405, .390, padRowProgress);
                float padRight = lerp(.570, .584, padRowProgress);
                float padAcross = (monitorPosition.x - padLeft) /
                    (padRight - padLeft);
                float padGroupMask = smoothstep(0.0, .018, padAcross) *
                    (1.0 - smoothstep(.982, 1.0, padAcross));
                float padColumnPosition = saturate(padAcross) * 5.0;
                float padColumnIndex = min(floor(padColumnPosition), 4.0);
                float padColumnCell = frac(padColumnPosition);
                float padColumnInterior = smoothstep(.08, .16,
                    padColumnCell) * (1.0 - smoothstep(.84, .92,
                    padColumnCell));
                float padOrder = padColumnIndex + padRowIndex * 5.0;
                float activePad = pow(saturate(sin(_MotionTime * 4.8 -
                    padOrder * .72) * .5 + .5), 7.0);
                float padPulse = padRowMask * padGroupMask *
                    padColumnInterior * activePad;
                color.rgb *= 1.0 + padPulse * .32;
                color.rgb += padPulse * float3(.025, .010, .045);

                // Existing neon pixels breathe in brightness. No new object
                // is composited; only the photographed tubes are modulated.
                float2 tubePosition = float2(input.uv.x,
                    1.0 - input.uv.y);
                float leftTube = RectangleMask(tubePosition,
                    float2(0.0, .065), float2(.110, .235), .012);
                float rightTube = RectangleMask(tubePosition,
                    float2(.885, .065), float2(1.0, .235), .012);
                float topTube = RectangleMask(tubePosition,
                    float2(.345, 0.0), float2(.655, .035), .008);
                float hotNeonPixel = smoothstep(.45, .88, color.r) *
                    smoothstep(.08, .35, color.b);
                float neonMask = saturate(leftTube + rightTube + topTube) *
                    hotNeonPixel;
                float neonPulse = .10 + .16 *
                    (sin(_MotionTime * 2.35) * .5 + .5);
                color.rgb *= 1.0 + neonMask * neonPulse;

                // A spinning record is almost rotationally symmetric in the
                // source art. Rotate its reflected groove light around the
                // true spindle instead of rotating the rectangular pixels
                // that also contain the tonearm, deck and headphones.
                float2 recordLocal = (input.uv - float2(.809, .195)) /
                    float2(.102, .079);
                float recordDistance = length(recordLocal);
                float recordMask = 1.0 - smoothstep(.78, .96,
                    recordDistance);
                float recordAngle = atan2(recordLocal.y, recordLocal.x);
                float grooveReflection = pow(saturate(cos(recordAngle -
                    _MotionTime * 1.9) * .5 + .5), 16.0);
                grooveReflection *= recordMask *
                    smoothstep(.20, .48, recordDistance);
                color.rgb += grooveReflection *
                    float3(.038, .004, .050);

                return color;
            }
            ENDCG
        }
    }

    Fallback Off
}
