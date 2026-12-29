Shader "UI/Glow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _GlowColor ("Glow Color", Color) = (1, 0.8, 0.5, 1)
        _GlowIntensity ("Glow Intensity", Range(0, 3)) = 1.0
        _GlowSize ("Glow Size", Range(0, 30)) = 3.0

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255

        _ColorMask ("Color Mask", Float) = 15

        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        // First pass: render the glow (blurred, expanded version)
        Pass
        {
            Name "Glow"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _MainTex_ST;
            half _GlowIntensity;
            half4 _GlowColor;
            half _GlowSize;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                OUT.color = v.color * _Color;
                return OUT;
            }

            half4 frag(v2f IN) : SV_Target
            {
                float2 uv = IN.texcoord;
                float2 pixelSize = _MainTex_TexelSize.xy * max(_GlowSize, 0.001);

                // Fast 9-tap blur for UI glow. This keeps the effect while sharply lowering fragment cost.
                float alpha = 0.0;
                alpha += tex2D(_MainTex, uv).a * 0.25;
                alpha += tex2D(_MainTex, uv + float2( 1.0,  0.0) * pixelSize).a * 0.125;
                alpha += tex2D(_MainTex, uv + float2(-1.0,  0.0) * pixelSize).a * 0.125;
                alpha += tex2D(_MainTex, uv + float2( 0.0,  1.0) * pixelSize).a * 0.125;
                alpha += tex2D(_MainTex, uv + float2( 0.0, -1.0) * pixelSize).a * 0.125;
                alpha += tex2D(_MainTex, uv + float2( 1.0,  1.0) * pixelSize).a * 0.0625;
                alpha += tex2D(_MainTex, uv + float2(-1.0,  1.0) * pixelSize).a * 0.0625;
                alpha += tex2D(_MainTex, uv + float2( 1.0, -1.0) * pixelSize).a * 0.0625;
                alpha += tex2D(_MainTex, uv + float2(-1.0, -1.0) * pixelSize).a * 0.0625;
                
                // Apply solid glow color (not image color)
                float4 glow;
                glow.rgb = _GlowColor.rgb * _GlowIntensity;
                glow.a = alpha * _GlowIntensity * _GlowColor.a;
                
                // Add dithering to reduce banding
                float2 screenPos = IN.vertex.xy;
                float dither = frac(dot(screenPos, float2(0.366025404, 0.211324865))) - 0.5;
                glow.rgb += dither * (1.0 / 255.0) * 8.0;

                #ifdef UNITY_UI_CLIP_RECT
                glow.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                return glow;
            }
            ENDCG
        }

        // Second pass: render the original image on top
        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _MainTex_ST;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                OUT.color = v.color * _Color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                half4 color = (tex2D(_MainTex, IN.texcoord) + _TextureSampleAdd) * IN.color;

                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip (color.a - 0.001);
                #endif

                return color;
            }
            ENDCG
        }
    }
}

