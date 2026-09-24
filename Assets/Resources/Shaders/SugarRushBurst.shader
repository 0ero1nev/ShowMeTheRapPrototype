Shader "Hidden/ShowMeTheRap/SugarRushBurst"
{
    Properties
    {
        _MainTex ("Fallback", 2D) = "white" {}
        _BurstProgress ("Burst Progress", Range(0, 1)) = 0
        _BurstCenter ("Burst Center", Vector) = (0.5, 0.5, 0, 0)
        _BurstSeed ("Burst Seed", Float) = 1
        _ParticleCount ("Particle Count", Range(1, 64)) = 64
        _ParticleSpeed ("Particle Speed", Range(0.25, 2.5)) = 1.18
        _BurstRadius ("Burst Radius In Pixels", Range(30, 300)) = 205
        _ParticleSize ("Particle Size In Pixels", Range(0.5, 8)) = 4.2
        _TrailLength ("Trail Length In Pixels", Range(0, 30)) = 16
        _Opacity ("Particle Opacity", Range(0, 1)) = 0.92
        _DistortionPulseStrength ("Distortion Pulse", Range(0, 0.025)) = 0.012
    }
    SubShader
    {
        Tags { "Queue"="Overlay+102" "RenderType"="Transparent" }
        GrabPass { "_SugarScreenTexture" }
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
            sampler2D _SugarScreenTexture;
            float _BurstProgress;
            float2 _BurstCenter;
            float _BurstSeed;
            float _ParticleCount;
            float _ParticleSpeed;
            float _BurstRadius;
            float _ParticleSize;
            float _TrailLength;
            float _Opacity;
            float _DistortionPulseStrength;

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
                float2 fromCenter = viewUV - _BurstCenter;
                float centerDistance = length(fromCenter *
                    float2(_ScreenParams.x / _ScreenParams.y, 1.0));
                float impact = 1.0 - smoothstep(0.0, 0.18, progress);
                float impactArea = 1.0 - smoothstep(0.025, 0.30,
                    centerDistance);
                float2 radial = fromCenter /
                    max(length(fromCenter), 0.001);
                float2 pulseOffset = radial * impact * impactArea *
                    _DistortionPulseStrength;
                pulseOffset += fromCenter * (-impact * impactArea * 0.012);
                float2 sampleUV = uv + float2(pulseOffset.x,
                    pulseOffset.y * verticalSign);
                sampleUV = clamp(sampleUV, 0.001, 0.999);

                float chroma = impact * impactArea * 0.0032;
                fixed3 scene;
                scene.r = tex2D(_SugarScreenTexture,
                    clamp(sampleUV + float2(chroma, 0), 0.001, 0.999)).r;
                scene.g = tex2D(_SugarScreenTexture, sampleUV).g;
                scene.b = tex2D(_SugarScreenTexture,
                    clamp(sampleUV - float2(chroma, 0), 0.001, 0.999)).b;

                float2 pixel = viewUV * _ScreenParams.xy;
                float2 centerPixel = _BurstCenter * _ScreenParams.xy;
                float3 particleLight = 0;
                [loop]
                for (int i = 0; i < 64; i++)
                {
                    if (i >= _ParticleCount) break;
                    float2 seed = float2(i * 19.31 + _BurstSeed * 3.17,
                        i * 71.73 + _BurstSeed * 11.09);
                    float angle = hash(seed) * 6.2831853;
                    float2 direction = float2(cos(angle), sin(angle));
                    float velocity = lerp(0.48, 1.35, hash(seed + 4.6)) *
                        _ParticleSpeed;
                    float delayedStart = hash(seed + 15.2) * 0.10;
                    float particleProgress = saturate((progress - delayedStart) /
                        max(0.9, 1.0 - delayedStart));
                    float travel = 1.0 - pow(1.0 - particleProgress, 2.2);
                    float curl = sin(particleProgress * 4.0 + hash(seed + 7.8) *
                        6.2831853) * _BurstRadius * 0.035;
                    float2 perpendicular = float2(-direction.y, direction.x);
                    float2 particlePosition = centerPixel + direction *
                        (_BurstRadius * velocity * travel) +
                        perpendicular * curl;
                    float size = _ParticleSize *
                        lerp(0.55, 1.65, hash(seed + 21.4));
                    float life = smoothstep(0.0, 0.045, particleProgress) *
                        (1.0 - smoothstep(0.66, 1.0, particleProgress));
                    float type = hash(seed + 32.8);
                    float dotShape = 1.0 - smoothstep(size * 0.18,
                        size, length(pixel - particlePosition));
                    float trail = _TrailLength *
                        lerp(0.45, 1.35, hash(seed + 44.1)) *
                        (1.0 - particleProgress);
                    float streakShape = 1.0 - smoothstep(size * 0.20,
                        max(0.75, size * 0.55), segmentDistance(pixel,
                            particlePosition,
                            particlePosition - direction * trail));
                    float fragmentAngle = angle + hash(seed + 53.2) * 2.0;
                    float2 fragmentDelta = pixel - particlePosition;
                    float2 fragmentLocal = float2(
                        fragmentDelta.x * cos(fragmentAngle) -
                            fragmentDelta.y * sin(fragmentAngle),
                        fragmentDelta.x * sin(fragmentAngle) +
                            fragmentDelta.y * cos(fragmentAngle));
                    float fragmentShape = 1.0 - smoothstep(0.65, 1.0,
                        max(abs(fragmentLocal.x) / max(1.0, size * 1.5),
                            abs(fragmentLocal.y) / max(0.8, size * 0.55)));
                    float shape = type < 0.52 ? dotShape :
                        type < 0.82 ? streakShape : fragmentShape;
                    float colorMix = hash(seed + 62.7);
                    float3 particleColor = lerp(
                        float3(0.56, 0.74, 1.0),
                        float3(0.96, 0.62, 0.88), colorMix);
                    particleColor = lerp(particleColor, 0.92.xxx,
                        hash(seed + 81.3) * 0.42);
                    float glow = 1.0 - smoothstep(size * 0.55,
                        size * 3.2, length(pixel - particlePosition));
                    particleLight += particleColor *
                        (shape * 1.32 + glow * 0.24) * life;
                }

                float sensoryPop = impact * impactArea * 0.055;
                scene += particleLight * _Opacity +
                    float3(0.34, 0.20, 0.42) * sensoryPop;
                return fixed4(saturate(scene), 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
