Shader "LoveChronicle/UI/BackgroundBlur"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _BlurRadius ("Blur Radius", Range(0, 6)) = 3.5
        [HideInInspector] _BakedBlur ("Precomputed Background", 2D) = "white" {}
        [HideInInspector] _BlurBlend ("Precomputed Blur Blend", Range(0, 1)) = 0
        [HideInInspector] _RenderToTexture ("Render To Texture", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "False"
        }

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
            #pragma multi_compile_local _ BAKED_BACKGROUND_BLUR STATIC_BAKED_BACKGROUND
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _BlurRadius;
            sampler2D _BakedBlur;
            half _BlurBlend;
            float _RenderToTexture;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            v2f vert(appdata input)
            {
                v2f output;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                output.color = _RenderToTexture > 0.5 ? half4(1,1,1,1) : input.color;
                return output;
            }

            half4 SampleRow(float2 uv, float horizontalStep)
            {
                return tex2D(_MainTex, uv + float2(-3.0 * horizontalStep, 0.0)) * 0.14h
                     + tex2D(_MainTex, uv + float2(-horizontalStep, 0.0)) * 0.36h
                     + tex2D(_MainTex, uv + float2(horizontalStep, 0.0)) * 0.36h
                     + tex2D(_MainTex, uv + float2(3.0 * horizontalStep, 0.0)) * 0.14h;
            }

            half4 frag(v2f input) : SV_Target
            {
                #if defined(STATIC_BAKED_BACKGROUND)
                return tex2D(_BakedBlur, input.uv) * input.color;
                #elif defined(BAKED_BACKGROUND_BLUR)
                half4 color = lerp(tex2D(_MainTex, input.uv), tex2D(_BakedBlur, input.uv), _BlurBlend);
                return color * input.color;
                #else
                float2 spacing = _MainTex_TexelSize.xy * (_BlurRadius / 3.0);
                half4 color = SampleRow(input.uv + float2(0.0, -3.0 * spacing.y), spacing.x) * 0.14h;
                color += SampleRow(input.uv + float2(0.0, -spacing.y), spacing.x) * 0.36h;
                color += SampleRow(input.uv + float2(0.0, spacing.y), spacing.x) * 0.36h;
                color += SampleRow(input.uv + float2(0.0, 3.0 * spacing.y), spacing.x) * 0.14h;
                return color * input.color;
                #endif
            }
            ENDCG
        }
    }
}
