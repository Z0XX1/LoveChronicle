Shader "LoveChronicle/UI/WeatherForeground"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Conditions ("Rain, Snow, Fog, Cloud", Vector) = (0,0,0,0)
        _Lighting ("Sun, Night, Storm, Wind", Vector) = (0,0,0,0)
        _PixelGrid ("Pixel Grid", Vector) = (180,390,0,0)
        _WeatherTime ("Time", Float) = 0
        _Celestial ("Sun Position", Vector) = (0.89,0.925,0,0)
        [HideInInspector] _SrcBlend ("Source Blend", Float) = 1
        [HideInInspector] _DstBlend ("Destination Blend", Float) = 10
        [HideInInspector] _RenderToTexture ("Render To Texture", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend [_SrcBlend] [_DstBlend]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct v2f { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            float4 _Conditions;
            float4 _Lighting;
            float4 _PixelGrid;
            float _WeatherTime;
            float4 _Celestial;
            float _RenderToTexture;

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = _RenderToTexture > 0.5 ? half4(1,1,1,1) : v.color;
                return o;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(0.1031, 0.11369));
                p += dot(p, p.yx + 19.19);
                return frac(p.x * p.y * 47.17);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1,0)), f.x),
                    lerp(Hash(cell + float2(0,1)), Hash(cell + float2(1,1)), f.x), f.y);
            }

            void Layer(inout half3 rgb, inout half alpha, half3 color, half opacity)
            {
                opacity = saturate(opacity);
                rgb = lerp(rgb, color, opacity);
                alpha += opacity * (1.0h - alpha);
            }

            half4 frag(v2f input) : SV_Target
            {
                float2 grid = max(_PixelGrid.xy, 1.0);
                float2 uv = (floor(input.uv * grid) + 0.5) / grid;
                float t = _WeatherTime;
                float sun = saturate(_Lighting.x);
                float night = saturate(_Lighting.y);
                float fog = saturate(_Conditions.z);
                float storm = saturate(_Lighting.z);
                float wind = _Lighting.w;
                float clouds = saturate(_Conditions.w);
                half3 rgb = 0;
                half alpha = 0;

                // The second lighting layer lightly shades the interface as well as the scenery.
                Layer(rgb, alpha, half3(0.045, 0.055, 0.09), night * 0.23);
                float sunlight = (0.07 + uv.y * 0.025) * sun;
                Layer(rgb, alpha, half3(0.20, 0.13, 0.065), sunlight);

                if (sun > 0.001)
                {
                    float2 delta = (input.uv - _Celestial.xy) * float2(1.0, grid.y / grid.x);
                    float distanceFromSun = length(delta);
                    float angle = atan2(-delta.x, -delta.y);
                    float drift = 0.08 * sin(t * 0.23);
                    float broadRay = pow(saturate(cos((angle + drift + 0.18) * 11.0)), 8.0);
                    float thinRay = pow(saturate(cos((angle - drift - 0.09) * 17.0)), 20.0);
                    float rayLength = 1.0 - smoothstep(0.15, 1.95, distanceFromSun);
                    float travel = 0.82 + 0.18 * sin(distanceFromSun * 9.0 - t * 1.35 + angle * 5.0);
                    float aperture = smoothstep(-0.28, 0.15, -delta.y);
                    float nearFade = smoothstep(0.075, 0.24, distanceFromSun);
                    float rays = (broadRay * 0.21 + thinRay * 0.10) * rayLength * travel * aperture * nearFade;
                    Layer(rgb, alpha, half3(1.0, 0.88, 0.60), rays * sun * (1.0 - clouds * 0.45));
                }

                if (clouds > 0.001)
                {
                    float2 flow = float2(uv.x * 2.4 - t * (0.026 + wind * 0.014), uv.y * 4.1);
                    float shadow = Noise(flow) * 0.7 + Noise(flow * 2.2 + 13.0) * 0.3;
                    float overcast = smoothstep(0.36, 0.83, shadow);
                    float density = clouds * (1.0 - sun * 0.75);
                    Layer(rgb, alpha, half3(0.32, 0.34, 0.37), density * (0.02 + overcast * 0.15));
                }

                if (fog > 0.001)
                {
                    float2 flow = float2(uv.x * 2.5 - t * (0.05 + wind * 0.028), uv.y * 7.4);
                    float broad = Noise(flow) * 0.64;
                    float fine = Noise(flow * float2(2.7, 1.45) + float2(t * 0.018, 21.0)) * 0.36;
                    float ribbons = sin(uv.y * 28.0 + Noise(float2(uv.x * 3.0 - t * 0.035, uv.y * 3.5)) * 5.0 + t * 0.12);
                    float banks = smoothstep(0.40, 0.79, broad + fine + ribbons * 0.11);
                    float thinnerBanks = smoothstep(0.52, 0.84, Noise(flow * float2(1.7, 1.15) - float2(t * 0.025, 11.0)));
                    float altitude = lerp(1.0, 0.55, uv.y);
                    float opacity = fog * (banks * 0.43 + thinnerBanks * 0.18) * altitude;
                    half3 tint = lerp(half3(0.83, 0.89, 0.92), half3(0.19, 0.27, 0.38), night);
                    Layer(rgb, alpha, tint, opacity);
                }

                if (storm > 0.001)
                {
                    float flashClock = frac((t + 1.7) / 7.6) * 7.6;
                    float bolt = smoothstep(0.0, 0.035, flashClock) * (1.0 - smoothstep(0.09, 0.25, flashClock));
                    float doubleFlash = smoothstep(0.28, 0.32, flashClock) * (1.0 - smoothstep(0.39, 0.56, flashClock));
                    Layer(rgb, alpha, half3(0.79, 0.86, 1.0), (bolt + doubleFlash * 0.55) * storm * 0.14);
                }

                return half4(rgb * input.color.rgb * input.color.a, alpha * input.color.a);
            }
            ENDCG
        }
    }
}
