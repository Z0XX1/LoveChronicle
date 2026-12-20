Shader "LoveChronicle/UI/BookNightBackground"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Night ("Night Lighting", Range(0,1)) = 0
        _AlreadyNight ("Night Artwork", Float) = 0
        _SkyUvRect ("Sprite UV", Vector) = (0,0,1,1)
        _Conditions ("Rain, Snow, Fog, Cloud", Vector) = (0,0,0,0)
        _Lighting ("Sun, Night, Storm, Wind", Vector) = (0,0,0,0)
        _PixelGrid ("Pixel Grid", Vector) = (180,390,0,0)
        _WeatherTime ("Time", Float) = 0
        _Celestial ("Sun Position", Vector) = (0.89,0.925,0,0)
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            sampler2D _MainTex;
            float4 _SkyUvRect;
            float _Night;
            float _AlreadyNight;
            float4 _ClipRect;
            float4 _Conditions;
            float4 _Lighting;
            float4 _PixelGrid;
            float _WeatherTime;
            float4 _Celestial;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct v2f { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; float2 local : TEXCOORD1; };

            v2f vert(appdata input)
            {
                v2f output;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                output.color = input.color;
                output.local = input.vertex.xy;
                return output;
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

            half3 ApplySceneryWeather(half3 color, float2 uv)
            {
                float rain = saturate(_Conditions.x);
                float snow = saturate(_Conditions.y);
                float fog = saturate(_Conditions.z);
                float clouds = saturate(_Conditions.w);
                float sun = saturate(_Lighting.x);
                float night = saturate(_Night);
                float storm = saturate(_Lighting.z);
                float wind = _Lighting.w;
                float t = _WeatherTime;
                float2 grid = max(_PixelGrid.xy, 1.0);

                if (night > 0.001 && _AlreadyNight < 0.5)
                {
                    half3 factor = uv.y > 0.5 ? half3(0.1998, 0.1992, 0.2545) : half3(0.2528, 0.2543, 0.3058);
                    #ifdef UNITY_COLORSPACE_GAMMA
                    factor = uv.y > 0.5 ? half3(0.470, 0.480, 0.541) : half3(0.519, 0.529, 0.583);
                    #endif
                    color = lerp(color, color * factor, night);
                }

                if (sun > 0.001)
                {
                    float2 delta = (uv - _Celestial.xy) * float2(1.0, grid.y / grid.x);
                    float distanceFromSun = length(delta);
                    float glow = 1.0 - smoothstep(0.025, 0.35, distanceFromSun);
                    color = lerp(color, half3(1.0, 0.80, 0.39), sun * (0.11 + glow * glow * 0.48));
                    float angle = atan2(-delta.x, -delta.y);
                    float drift = 0.08 * sin(t * 0.23);
                    float ray = pow(saturate(cos((angle + drift + 0.18) * 11.0)), 8.0);
                    ray *= (1.0 - smoothstep(0.15, 1.95, distanceFromSun)) * smoothstep(0.075, 0.24, distanceFromSun);
                    ray *= smoothstep(-0.28, 0.15, -delta.y) * (0.82 + 0.18 * sin(distanceFromSun * 9.0 - t * 1.35 + angle * 5.0));
                    color = lerp(color, half3(1.0, 0.88, 0.60), ray * sun * 0.21 * (1.0 - clouds * 0.45));
                }

                if (clouds > 0.001)
                {
                    float2 flow = float2(uv.x * 3.1 - t * (0.031 + wind * 0.016), uv.y * 3.8);
                    float shade = Noise(flow) * 0.67 + Noise(flow * 2.3 + 8.0) * 0.33;
                    float coverage = smoothstep(0.25, 0.77, shade);
                    half3 cloudTint = lerp(half3(0.27, 0.29, 0.32), half3(0.055, 0.07, 0.11), night);
                    color = lerp(color, cloudTint, clouds * (0.20 + coverage * 0.28));
                }

                if (rain > 0.001)
                {
                    color = lerp(color, lerp(half3(0.24, 0.33, 0.43), half3(0.045, 0.085, 0.15), night), rain * 0.21);
                }
                if (snow > 0.001)
                {
                    color = lerp(color, lerp(half3(0.74, 0.85, 0.92), half3(0.16, 0.24, 0.37), night), snow * 0.25);
                }
                if (fog > 0.001)
                {
                    float2 stream = float2(uv.x * 2.7 - t * (0.045 + wind * 0.025), uv.y * 7.0);
                    float haze = Noise(stream) * 0.65 + Noise(stream * float2(2.4, 1.7) + 17.0) * 0.35;
                    float wisps = smoothstep(0.32, 0.78, haze);
                    half3 tint = lerp(half3(0.76, 0.82, 0.87), half3(0.14, 0.20, 0.30), night);
                    color = lerp(color, tint, fog * (0.16 + wisps * 0.48));
                }
                if (storm > 0.001)
                {
                    color = lerp(color, half3(0.11, 0.15, 0.23), storm * 0.20);
                    float flashClock = frac((t + 1.7) / 7.6) * 7.6;
                    float bolt = smoothstep(0.0, 0.035, flashClock) * (1.0 - smoothstep(0.09, 0.25, flashClock));
                    float doubleFlash = smoothstep(0.28, 0.32, flashClock) * (1.0 - smoothstep(0.39, 0.56, flashClock));
                    color = lerp(color, half3(0.79, 0.86, 1.0), (bolt + doubleFlash * 0.55) * storm * 0.38);
                }
                return color;
            }

            half4 frag(v2f input) : SV_Target
            {
                half4 pixel = tex2D(_MainTex, input.uv);
                float2 uv = (input.uv - _SkyUvRect.xy) / max(_SkyUvRect.zw - _SkyUvRect.xy, 0.00001);
                float edge = 1.0 - step(0.018, min(uv.y, 1.0 - uv.y));
                if (edge > 0.5)
                {
                    float2 sampleUv = float2(uv.y > 0.5 ? 0.004 : 0.996, uv.y > 0.5 ? 0.996 : 0.004);
                    half3 scenery = tex2D(_MainTex, lerp(_SkyUvRect.xy, _SkyUvRect.zw, sampleUv)).rgb;
                    half3 diff = abs(pixel.rgb - scenery);
                    float match = step(max(diff.r, max(diff.g, diff.b)), 0.025);
                    if (match > 0.5)
                    {
                        pixel.rgb = ApplySceneryWeather(pixel.rgb, uv);
                    }
                }

                #ifdef UNITY_UI_CLIP_RECT
                pixel.a *= UnityGet2DClipping(input.local, _ClipRect);
                #endif
                return pixel * input.color;
            }
            ENDCG
        }
    }
}
