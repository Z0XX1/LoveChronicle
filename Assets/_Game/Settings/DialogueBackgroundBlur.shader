Shader "LoveChronicle/UI/BackgroundBlur"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _BlurRadius ("Blur Radius", Range(0, 6)) = 3.5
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
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _BlurRadius;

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
                output.color = input.color;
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
                float2 spacing = _MainTex_TexelSize.xy * (_BlurRadius / 3.0);
                half4 color = SampleRow(input.uv + float2(0.0, -3.0 * spacing.y), spacing.x) * 0.14h;
                color += SampleRow(input.uv + float2(0.0, -spacing.y), spacing.x) * 0.36h;
                color += SampleRow(input.uv + float2(0.0, spacing.y), spacing.x) * 0.36h;
                color += SampleRow(input.uv + float2(0.0, 3.0 * spacing.y), spacing.x) * 0.14h;
                return color * input.color;
            }
            ENDCG
        }
    }
}
