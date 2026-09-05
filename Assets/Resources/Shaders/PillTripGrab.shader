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
                float grain = hash(floor(uv * _ScreenParams.xy) + floor(_Time.y * 23.0));
                color += (grain - 0.5) * _NoiseAmount;
                return fixed4(saturate(color), 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
