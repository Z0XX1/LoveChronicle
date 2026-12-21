Shader "LoveChronicle/UI/MainWeather"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Conditions ("Rain, Snow, Fog, Cloud", Vector) = (0,0,0,0)
        _Lighting ("Sun, Night, Storm, Wind", Vector) = (1,0,0,0)
        _PixelGrid ("Pixel Grid", Vector) = (180,390,0,0)
        _WeatherTime ("Time", Float) = 0
        _Celestial ("Sun and Moon Position", Vector) = (0.89,0.925,0,0)
        _CelestialSize ("Sun and Moon Size", Vector) = (0.102,0.117,0,0)
        [HideInInspector] _SrcBlend ("Source Blend", Float) = 1
        [HideInInspector] _DstBlend ("Destination Blend", Float) = 10
        [HideInInspector] _RenderToTexture ("Render To Texture", Float) = 0
        [HideInInspector] _SkyTexture ("Background Sprite", 2D) = "white" {}
        [HideInInspector] _SkyUvRect ("Background Sprite UV", Vector) = (0,0,1,1)
        [HideInInspector] _SkyUvTransform ("Background UV Transform", Vector) = (1,1,0,0)
        [HideInInspector] _HasSkySource ("Has Background", Float) = 0
        [HideInInspector] _SecondarySkyTexture ("Fading Background", 2D) = "white" {}
        [HideInInspector] _SecondarySkyUvRect ("Fading Background Sprite UV", Vector) = (0,0,1,1)
        [HideInInspector] _SecondarySkyUvTransform ("Fading Background UV Transform", Vector) = (1,1,0,0)
        [HideInInspector] _HasSecondarySkySource ("Has Fading Background", Float) = 0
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
            float4 _CelestialSize;
            float _RenderToTexture;
            sampler2D _SkyTexture;
            float4 _SkyUvRect;
            float4 _SkyUvTransform;
            float _HasSkySource;
            sampler2D _SecondarySkyTexture;
            float4 _SecondarySkyUvRect;
            float4 _SecondarySkyUvTransform;
            float _HasSecondarySkySource;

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

            float3 BackgroundColor(float2 uv, sampler2D background, float4 uvRect)
            {
                float2 atlasUv = lerp(uvRect.xy, uvRect.zw, saturate(uv));
                return tex2Dlod(background, float4(atlasUv, 0, 0)).rgb;
            }

            float IsSky(float2 overlayUv, float3 skyColor, sampler2D background, float4 uvRect, float4 uvTransform)
            {
                float2 uv = overlayUv * uvTransform.xy + uvTransform.zw;
                float3 difference = abs(BackgroundColor(uv, background, uvRect) - skyColor);
                return step(max(difference.r, max(difference.g, difference.b)), 0.045);
            }

            float StarSkyMaskForBackground(float2 center, float2 pixelUv, float2 grid, sampler2D background, float4 uvRect, float4 uvTransform)
            {
                float3 skyColor = BackgroundColor(float2(0.5, 0.98), background, uvRect);
                float2 margin = 2.6 / grid;
                float mask = IsSky(pixelUv, skyColor, background, uvRect, uvTransform);
                [unroll] for (int x = -1; x <= 1; x++)
                    [unroll] for (int y = -1; y <= 1; y++)
                        mask *= IsSky(center + float2(x, y) * margin, skyColor, background, uvRect, uvTransform);
                return mask;
            }

            float StarSkyMask(float2 center, float2 pixelUv, float2 grid)
            {
                if (_HasSkySource < 0.5)
                    return step(0.74, center.y);

                float mask = StarSkyMaskForBackground(center, pixelUv, grid, _SkyTexture, _SkyUvRect, _SkyUvTransform);
                if (_HasSecondarySkySource > 0.5 && mask > 0.5)
                {
                    mask *= StarSkyMaskForBackground(center, pixelUv, grid, _SecondarySkyTexture,
                        _SecondarySkyUvRect, _SecondarySkyUvTransform);
                }
                return mask;
            }

            float StarVisibility(float2 p, float2 grid, float t)
            {
                const float cellSize = 12.0;
                float2 cell = floor(p / cellSize);
                float lifetime = lerp(5.5, 11.0, Hash(cell + 9.4));
                float phase = t / lifetime + Hash(cell + 15.0);
                float generation = floor(phase);
                float age = frac(phase);
                float2 seed = cell + float2(generation * 7.31, generation * 13.73);
                float2 offset = floor(float2(Hash(seed + 3.2), Hash(seed + 5.6)) * 8.0) + 2.5;
                float2 center = cell * cellSize + offset;
                float2 delta = abs(p - center);
                float bright = step(0.83, Hash(seed + 9.0));
                float star = step(delta.x + delta.y, 0.6 + bright * 0.65) * step(0.38, Hash(seed));
                if (star < 0.5)
                    return 0.0;

                float fade = smoothstep(0.0, 0.23, age) * (1.0 - smoothstep(0.66, 1.0, age));
                return star * fade * StarSkyMask(center / grid, p / grid, grid);
            }

            void Layer(inout half3 rgb, inout half alpha, half3 color, half opacity)
            {
                opacity = saturate(opacity);
                rgb = lerp(rgb, color, opacity);
                alpha = alpha + opacity * (1.0h - alpha);
            }

            float RainLayer(float2 p, float t, float wind, float strength, float cellSize, float speed, float seed)
            {
                float slope = -0.12 - wind * 0.48;
                float2 q = float2(p.x - p.y * slope, p.y);
                q.y += t * speed;
                q.x -= t * wind * 12.0;
                float2 cell = floor(q / float2(cellSize, 32.0));
                float2 phase = frac(q / float2(cellSize, 32.0));
                float random = Hash(cell + seed);
                float center = 0.15 + Hash(cell + 7.51 + seed) * 0.7;
                float top = Hash(cell + 31.2 + seed) * 0.52;
                float length = lerp(0.12, 0.31, strength);
                float streak = step(abs(phase.x - center), 0.58 / cellSize);
                streak *= step(top, phase.y) * step(phase.y, top + length);
                return streak * smoothstep(1.0 - strength * 0.75, 1.03 - strength * 0.75, random);
            }

            float Ellipse(float2 p, float2 center, float2 size)
            {
                return length((p - center) / size);
            }

            float CloudShape(float2 p)
            {
                float body = Ellipse(p, float2(0.50, 0.38), float2(0.47, 0.32));
                body = min(body, Ellipse(p, float2(0.27, 0.52), float2(0.24, 0.33)));
                body = min(body, Ellipse(p, float2(0.49, 0.68), float2(0.24, 0.42)));
                body = min(body, Ellipse(p, float2(0.72, 0.54), float2(0.26, 0.34)));
                return min(body, Ellipse(p, float2(0.86, 0.35), float2(0.17, 0.25)));
            }

            void CloudLayer(inout half3 rgb, inout half alpha, float2 uv, float t, float wind,
                float cover, float night, float storm, float index)
            {
                float drift = (0.011 + wind * 0.012) * t;
                float x = frac(index * 0.427 + drift + 0.5) * 1.55 - 0.275;
                float y = 0.69 + Hash(float2(index, 7.0)) * 0.23;
                float width = lerp(0.37, 0.74, Hash(float2(index, 2.7)));
                float height = width * 0.20;
                float2 local = (uv - float2(x, y)) / float2(width, height) + 0.5;
                float shape = CloudShape(local) + (Noise(local * 16.0 + index) - 0.5) * 0.07;
                float mask = 1.0 - smoothstep(0.93, 1.015, shape);
                float rim = 1.0 - smoothstep(0.60, 0.96, shape);
                float light = saturate(local.y * 1.15 + rim * 0.23);
                light = floor(light * 5.0) / 5.0;
                half3 shadow = lerp(half3(0.28, 0.38, 0.48), half3(0.11, 0.15, 0.25), storm);
                half3 highlight = lerp(half3(0.91, 0.94, 0.96), half3(0.46, 0.53, 0.65), storm);
                half3 tint = lerp(shadow, highlight, light) * lerp(1.0, 0.48, night);
                float cloudPresence = saturate(cover * 2.0 - index * 0.24 + 0.2);
                Layer(rgb, alpha, tint, mask * cloudPresence * lerp(0.52, 0.87, cover));
            }

            float2 BoltPoint(float x, float seed, float i)
            {
                float offset = i == 0.0 ? 0.0 : (Hash(float2(seed, i)) - 0.5) * 0.10;
                return float2(x + offset + i * 0.008, 0.90 - i * 0.046);
            }

            float SegmentDistance(float2 p, float2 a, float2 b)
            {
                float2 delta = b - a;
                return length(p - a - delta * saturate(dot(p - a, delta) / max(dot(delta, delta), 0.00001)));
            }

            float BoltDistance(float2 uv, float seed, float aspect)
            {
                float x = lerp(0.56, 0.88, Hash(float2(seed, 18.0)));
                float2 stretch = float2(1.0, aspect);
                float2 p = uv * stretch;
                float distanceToBolt = 1.0;
                [unroll] for (int j = 0; j < 6; j++)
                {
                    distanceToBolt = min(distanceToBolt, SegmentDistance(p, BoltPoint(x, seed, j) * stretch,
                        BoltPoint(x, seed, j + 1) * stretch));
                }
                float2 branch = BoltPoint(x, seed, 3.0);
                float direction = Hash(float2(seed, 7.0)) > 0.5 ? 1.0 : -1.0;
                float2 bend = branch + float2(direction * 0.075, -0.048);
                float2 end = bend + float2(direction * 0.045, -0.055);
                distanceToBolt = min(distanceToBolt, SegmentDistance(p, branch * stretch, bend * stretch));
                return min(distanceToBolt, SegmentDistance(p, bend * stretch, end * stretch));
            }

            half4 frag(v2f i) : SV_Target
            {
                float2 grid = max(_PixelGrid.xy, 1.0);
                float2 p = floor(i.uv * grid) + 0.5;
                float2 uv = p / grid;
                float t = _WeatherTime;
                float rain = saturate(_Conditions.x);
                float snow = saturate(_Conditions.y);
                float fog = saturate(_Conditions.z);
                float clouds = saturate(_Conditions.w);
                float sun = saturate(_Lighting.x);
                float night = saturate(_Lighting.y);
                float storm = saturate(_Lighting.z);
                float wind = _Lighting.w;
                half3 rgb = 0;
                half alpha = 0;

                if (sun > 0.001)
                {
                    float2 delta = (i.uv - _Celestial.xy) * float2(1.0, grid.y / grid.x);
                    float radius = max(0.025, _CelestialSize.x * 0.5);
                    float distanceToSun = length(delta);
                    float glow = 1.0 - smoothstep(radius * 0.3, radius * 6.0, distanceToSun);
                    float innerGlow = 1.0 - smoothstep(radius * 0.25, radius * 2.7, distanceToSun);
                    float whiteCore = 1.0 - smoothstep(radius * 0.56, radius * 1.34, distanceToSun);
                    Layer(rgb, alpha, half3(1.0, 0.80, 0.39), sun * (0.045 + glow * glow * 0.60));
                    Layer(rgb, alpha, half3(1.0, 0.94, 0.70), sun * innerGlow * innerGlow * 0.88);
                    Layer(rgb, alpha, half3(1.0, 0.995, 0.93), sun * whiteCore * 0.99);
                }

                if (clouds > 0.001)
                {
                    float2 flow = float2(uv.x * 3.1 - t * (0.031 + wind * 0.016), uv.y * 3.8);
                    float shade = Noise(flow) * 0.67 + Noise(flow * 2.3 + 8.0) * 0.33;
                    float coverage = smoothstep(0.25, 0.77, shade);
                    Layer(rgb, alpha, half3(0.27, 0.29, 0.32), clouds * (0.12 + coverage * 0.24));
                }
                Layer(rgb, alpha, half3(0.23, 0.32, 0.40), rain * 0.09 + storm * 0.09);

                if (night > 0.001)
                {
                    Layer(rgb, alpha, half3(0.014, 0.026, 0.085), night * 0.76);
                    if (uv.y > 0.48 && clouds < 0.99)
                    {
                        float star = StarVisibility(p, grid, t);
                        Layer(rgb, alpha, half3(0.87, 0.94, 1.0), star * night * (1.0 - clouds));
                    }

                    float2 delta = (uv - _Celestial.xy) * float2(1.0, grid.y / grid.x);
                    float radius = max(0.025, _CelestialSize.y * 0.5);
                    float glow = 1.0 - smoothstep(radius * 0.35, radius * 3.9, length(delta));
                    Layer(rgb, alpha, half3(0.43, 0.62, 0.95), night * saturate(1.0 - clouds * 1.25) * glow * glow * 0.52);
                }

                if (clouds > 0.001 && uv.y > 0.52)
                {
                    [unroll] for (int j = 0; j < 4; j++)
                    {
                        CloudLayer(rgb, alpha, uv, t, wind, clouds, night, saturate(rain + storm), j);
                    }
                }

                if (fog > 0.001)
                {
                    float2 stream = float2(uv.x * 2.7 - t * (0.045 + wind * 0.025), uv.y * 7.0);
                    float haze = Noise(stream) * 0.65 + Noise(stream * float2(2.4, 1.7) + 17.0) * 0.35;
                    float lowFog = (1.0 - uv.y) * 0.55 + 0.45;
                    float wisps = smoothstep(0.32, 0.78, haze);
                    Layer(rgb, alpha, lerp(half3(0.70, 0.79, 0.84), half3(0.10, 0.16, 0.25), night), fog * (0.08 + lowFog * wisps * 0.38));
                }

                if (rain > 0.001)
                {
                    float rainBack = RainLayer(p, t, wind, rain, 11.0, 122.0, 4.0);
                    float rainFront = RainLayer(p + 9.0, t, wind, rain, 16.0, 185.0, 12.0);
                    Layer(rgb, alpha, half3(0.65, 0.79, 0.93), rainBack * rain * 0.38);
                    Layer(rgb, alpha, half3(0.76, 0.87, 0.96), rainFront * rain * 0.59);
                }

                if (snow > 0.001)
                {
                    Layer(rgb, alpha, half3(0.74, 0.85, 0.92), snow * 0.065);
                }

                if (storm > 0.001)
                {
                    float stormTime = t + 1.7;
                    float eventIndex = floor(stormTime / 7.6);
                    float flashClock = frac(stormTime / 7.6) * 7.6;
                    float bolt = smoothstep(0.0, 0.035, flashClock) * (1.0 - smoothstep(0.09, 0.25, flashClock));
                    float doubleFlash = smoothstep(0.28, 0.32, flashClock) * (1.0 - smoothstep(0.39, 0.56, flashClock));
                    float flash = (bolt + doubleFlash * 0.55) * storm;
                    if (flash > 0.001)
                    {
                        float distanceToBolt = BoltDistance(uv, eventIndex, grid.y / grid.x);
                        float core = 1.0 - smoothstep(0.003, 0.009, distanceToBolt);
                        float glow = 1.0 - smoothstep(0.005, 0.036, distanceToBolt);
                        float sky = smoothstep(0.60, 0.67, uv.y) * (1.0 - smoothstep(0.87, 0.92, uv.y));
                        Layer(rgb, alpha, half3(0.66, 0.77, 1.0), flash * sky * glow * 0.62);
                        Layer(rgb, alpha, half3(0.95, 0.97, 1.0), flash * sky * core * 0.94);
                        Layer(rgb, alpha, half3(0.75, 0.82, 1.0), flash * 0.29);
                    }
                }

                return half4(rgb * i.color.rgb * i.color.a, alpha * i.color.a);
            }
            ENDCG
        }
    }
}
