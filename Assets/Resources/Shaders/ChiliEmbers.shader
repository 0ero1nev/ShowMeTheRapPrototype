Shader "Hidden/ShowMeTheRap/ChiliEmbers"
{
    Properties
    {
        _MainTex ("Fallback", 2D) = "white" {}
        _BurstActive ("Burst Active", Float) = 0
        _BurstProgress ("Burst Progress", Range(0, 1)) = 0
        _BurstCenter ("Burst Center", Vector) = (0.5, 0.5, 0, 0)
        _BurstSeed ("Burst Seed", Float) = 1
        _StrongBurst ("Strong Burst", Float) = 0
        _CentralSpawnRadius ("Central Spawn Radius", Range(5, 120)) = 54
        _SparkCount ("Spark Count", Range(1, 48)) = 44
        _EmberCount ("Ember Count", Range(0, 24)) = 18
        _SparkSpeed ("Spark Speed", Range(0.25, 2.5)) = 1.35
        _UpwardDrift ("Upward Drift", Range(0, 120)) = 58
        _TrailLength ("Trail Length", Range(0, 35)) = 20
        _Opacity ("Opacity", Range(0, 1)) = 0.92
        _HeatDistortionStrength ("Heat Distortion", Range(0, 0.015)) = 0.005
        _PulseStrength ("Warm Pulse", Range(0, 0.5)) = 0.24
        _FlameCount ("Flame Count", Range(0, 8)) = 7
        _FlameHeight ("Flame Height", Range(20, 560)) = 420
        _FlameWidth ("Flame Width", Range(8, 140)) = 90
        _FlameOpacity ("Flame Opacity", Range(0, 1)) = 0.46
    }
    SubShader
    {
        Tags { "Queue"="Overlay+102" "RenderType"="Transparent" }
        GrabPass { "_ChiliScreenTexture" }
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
            sampler2D _ChiliScreenTexture;
            float _BurstActive;
            float _BurstProgress;
            float2 _BurstCenter;
            float _BurstSeed;
            float _StrongBurst;
            float _CentralSpawnRadius;
            float _SparkCount;
            float _EmberCount;
            float _SparkSpeed;
            float _UpwardDrift;
            float _TrailLength;
            float _Opacity;
            float _HeatDistortionStrength;
            float _PulseStrength;
            float _FlameCount;
            float _FlameHeight;
            float _FlameWidth;
            float _FlameOpacity;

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

            float segmentDistance(float2 pointValue, float2 startValue,
                float2 endValue)
            {
                float2 pointDelta = pointValue - startValue;
                float2 segment = endValue - startValue;
                float amount = saturate(dot(pointDelta, segment) /
                    max(dot(segment, segment), 0.0001));
                return length(pointDelta - segment * amount);
            }

            fixed4 frag(v2f input) : SV_Target
            {
                float2 uv = input.grab.xy / input.grab.w;
                float2 viewUV = uv;
                float verticalSign = 1.0;
                #if UNITY_UV_STARTS_AT_TOP
                viewUV.y = 1.0 - viewUV.y;
                verticalSign = -1.0;
                #endif

                float progress = saturate(_BurstProgress);
                float crackle = _BurstActive *
                    smoothstep(0.10, 0.18, progress) *
                    (1.0 - smoothstep(0.26, 0.42, progress));
                float2 fromCenter = viewUV - _BurstCenter;
                float centerDistance = length(fromCenter *
                    float2(_ScreenParams.x / _ScreenParams.y, 1.0));
                float heatArea = 1.0 - smoothstep(0.04, 0.27,
                    centerDistance);
                float heatWave = sin(viewUV.y * 74.0 + _Time.y * 5.2) *
                    cos(viewUV.x * 39.0 - _Time.y * 3.4);
                float heatStrength = _HeatDistortionStrength * heatArea *
                    (0.42 + crackle * (0.85 + _StrongBurst * 0.65));
                float2 heatOffset = float2(heatWave * heatStrength,
                    sin(viewUV.x * 63.0 + _Time.y * 4.1) *
                        heatStrength * 0.45);
                heatOffset.y *= verticalSign;
                fixed3 scene = tex2D(_ChiliScreenTexture,
                    clamp(uv + heatOffset, 0.001, 0.999)).rgb;
                float warmPulse = crackle * _PulseStrength *
                    lerp(0.65, 1.0, _StrongBurst) * heatArea;
                scene = lerp(scene,
                    scene * float3(1.18, 0.66, 0.42), warmPulse);

                float2 pixel = viewUV * _ScreenParams.xy;
                float2 centerPixel = _BurstCenter * _ScreenParams.xy;
                float3 emberLight = 0;

                // Small procedural flame tongues make Chili read as burning
                // without turning it into a full-screen fire overlay.
                [loop]
                for (int flameIndex = 0; flameIndex < 8; flameIndex++)
                {
                    if (flameIndex >= _FlameCount) break;
                    float2 seed = float2(flameIndex * 43.7 + 9.0,
                        flameIndex * 91.3 + 27.0);
                    float phase = hash(seed) * 6.2831853;
                    float cycle = frac(_Time.y *
                        lerp(0.62, 1.05, hash(seed + 4.2)) + hash(seed + 8.1));
                    float flameFade = smoothstep(0.0, 0.12, cycle) *
                        (1.0 - smoothstep(0.72, 1.0, cycle));
                    float baseOffset = (hash(seed + 12.4) * 2.0 - 1.0) *
                        (_CentralSpawnRadius + _FlameWidth * 0.42);
                    // Anchor every flame tongue to the bottom edge. Keep the
                    // horizontal cluster centered in the player's view while
                    // allowing a few pixels of vertical variation at the base.
                    float2 flameBase = float2(centerPixel.x + baseOffset,
                        lerp(-5.0, 7.0, hash(seed + 17.8)));
                    float height = _FlameHeight *
                        lerp(0.55, 1.08, hash(seed + 22.6)) *
                        lerp(0.82, 1.18, crackle);
                    float width = _FlameWidth *
                        lerp(0.55, 1.0, hash(seed + 29.1));
                    float2 local = pixel - flameBase;
                    float normalizedHeight = local.y / max(height, 1.0);
                    float bend = sin(normalizedHeight * 5.6 +
                        _Time.y * lerp(5.0, 8.0, hash(seed + 34.7)) + phase) *
                        width * (0.18 + normalizedHeight * 0.34);
                    bend += sin(normalizedHeight * 10.0 - _Time.y * 3.4 +
                        phase * 1.7) * width * 0.10;
                    float taper = saturate(1.0 - normalizedHeight);
                    float halfWidth = max(0.8, width * taper *
                        lerp(0.62, 0.92, hash(seed + 41.3)));
                    float sideDistance = abs(local.x - bend);
                    float verticalMask = step(0.0, local.y) *
                        step(normalizedHeight, 1.0);
                    float flameBody = (1.0 - smoothstep(
                        halfWidth * 0.28, halfWidth, sideDistance)) *
                        verticalMask;
                    float tipSoftness = 1.0 - smoothstep(0.62, 1.0,
                        normalizedHeight);
                    flameBody *= tipSoftness * flameFade;
                    float innerWidth = max(0.55, halfWidth * 0.38);
                    float flameCore = (1.0 - smoothstep(innerWidth * 0.15,
                        innerWidth, sideDistance)) * verticalMask *
                        (1.0 - smoothstep(0.35, 0.82, normalizedHeight)) *
                        flameFade;
                    float3 flameColor = lerp(float3(1.0, 0.07, 0.008),
                        float3(1.0, 0.38, 0.025), saturate(normalizedHeight));
                    emberLight += flameColor * flameBody * _FlameOpacity +
                        float3(1.0, 0.76, 0.18) * flameCore *
                        _FlameOpacity * 0.72;
                }

                // Low, continuous embers keep Chili alive between crackles.
                [loop]
                for (int emberIndex = 0; emberIndex < 24; emberIndex++)
                {
                    if (emberIndex >= _EmberCount) break;
                    float2 seed = float2(emberIndex * 31.7 + 4.0,
                        emberIndex * 83.1 + 17.0);
                    float life = frac(_Time.y *
                        lerp(0.13, 0.24, hash(seed + 2.5)) + hash(seed));
                    float angle = hash(seed + 8.8) * 6.2831853;
                    float radius = sqrt(hash(seed + 14.3)) *
                        _CentralSpawnRadius;
                    float2 emberPosition = centerPixel +
                        float2(cos(angle), sin(angle)) * radius;
                    emberPosition.x += sin(life * 7.0 + angle) * 5.0;
                    emberPosition.y += life * _UpwardDrift * 0.55;
                    float size = lerp(1.5, 3.0, hash(seed + 21.2));
                    float fade = smoothstep(0.0, 0.15, life) *
                        (1.0 - smoothstep(0.62, 1.0, life));
                    float shape = 1.0 - smoothstep(size * 0.15,
                        size, length(pixel - emberPosition));
                    float emberGlow = 1.0 - smoothstep(size * 0.65,
                        size * 3.2, length(pixel - emberPosition));
                    emberLight += float3(1.0, 0.20, 0.045) *
                        (shape * 0.92 + emberGlow * 0.16) * fade;
                }

                // Crackle sparks launch sharply from a jittered central area.
                [loop]
                for (int sparkIndex = 0; sparkIndex < 48; sparkIndex++)
                {
                    if (sparkIndex >= _SparkCount) break;
                    float2 seed = float2(
                        sparkIndex * 23.17 + _BurstSeed * 5.31,
                        sparkIndex * 79.43 + _BurstSeed * 13.07);
                    float delayedStart = hash(seed + 3.8) * 0.16;
                    float sparkProgress = saturate((progress - delayedStart) /
                        max(0.84, 1.0 - delayedStart));
                    float launch = _BurstActive *
                        smoothstep(0.03, 0.12, sparkProgress);
                    float fade = 1.0 - smoothstep(0.42, 1.0,
                        sparkProgress);
                    float angle = hash(seed + 9.1) * 6.2831853;
                    float2 direction = normalize(float2(cos(angle),
                        sin(angle) * 0.78 + 0.18));
                    float spawnAngle = hash(seed + 15.6) * 6.2831853;
                    float spawnRadius = sqrt(hash(seed + 22.4)) *
                        _CentralSpawnRadius;
                    float2 startPosition = centerPixel + float2(
                        cos(spawnAngle), sin(spawnAngle)) * spawnRadius;
                    float speed = lerp(0.55, 1.45,
                        hash(seed + 29.5)) * _SparkSpeed;
                    float travel = 1.0 - pow(1.0 - sparkProgress, 2.0);
                    float chaos = sin(sparkProgress * 8.0 +
                        hash(seed + 36.2) * 6.2831853) * 7.0;
                    float2 perpendicular = float2(-direction.y, direction.x);
                    float2 sparkPosition = startPosition + direction *
                        (125.0 * speed * travel) + perpendicular * chaos;
                    sparkPosition.y += _UpwardDrift *
                        sparkProgress * sparkProgress;
                    float bright = step(0.87, hash(seed + 42.7));
                    float size = lerp(1.4, 3.2,
                        hash(seed + 49.4)) * lerp(1.0, 1.55, bright);
                    float particleLife = launch * fade;
                    float dotShape = 1.0 - smoothstep(size * 0.12,
                        size, length(pixel - sparkPosition));
                    float speedTrail = _TrailLength * speed *
                        lerp(0.55, 1.25, hash(seed + 56.9)) *
                        (1.0 - sparkProgress);
                    float streakShape = 1.0 - smoothstep(size * 0.16,
                        max(0.65, size * 0.46), segmentDistance(pixel,
                            sparkPosition,
                            sparkPosition - direction * speedTrail));
                    float useStreak = step(0.72, speed);
                    float shape = lerp(dotShape, streakShape, useStreak);
                    float3 sparkColor = lerp(
                        float3(1.0, 0.10, 0.015),
                        float3(1.0, 0.48, 0.055),
                        hash(seed + 64.2));
                    sparkColor = lerp(sparkColor,
                        float3(1.0, 0.82, 0.42), bright);
                    float sparkGlow = 1.0 - smoothstep(size * 0.55,
                        size * 3.5, length(pixel - sparkPosition));
                    emberLight += sparkColor *
                        (shape * 1.22 + sparkGlow * 0.22) * particleLife *
                        lerp(0.86, 1.35, bright);
                }

                scene += emberLight * _Opacity;
                return fixed4(saturate(scene), 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
