// 졸음 때 MainGame 오버레이 UI(미니게임 화면 위 목숨 하트)를 미니게임 화면과 같은 정도로 흐리고 출렁이게 하는 UI 셰이더.
// 하트는 미니게임 레트로 패스(청록 틴트) 밖의 Screen Space - Overlay 캔버스에 그려져 후처리를 받지 않으므로,
// PlayerDrowsiness가 이 머티리얼의 _Blur·_Wobble·_DrowsyTime을 RetroScreen 셰이더의 블러·출렁임과 같은 값으로 채운다.
// 기본 UI 셰이더(UI/Default)와 같은 스텐실·마스크·클리핑을 지원한다. 값이 0이면 UI/Default와 같은 결과다.
Shader "UI/GE/DrowsyBlur"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Blur ("Drowsy Blur", Range(0, 1)) = 0
        _Wobble ("Drowsy Wobble", Range(0, 1)) = 0
        _DrowsyTime ("Drowsy Time", Float) = 0
        _Vignette ("Drowsy Vignette", Range(0, 1)) = 0
        _VignetteSmoothness ("Vignette Smoothness", Range(0.01, 1)) = 0.6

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
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }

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

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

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
                float4 vertex        : SV_POSITION;
                fixed4 color         : COLOR;
                float2 texcoord      : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                float  edge          : TEXCOORD2;   // 미니게임 화면 기준 가장자리 블러 가중치
                float  shade         : TEXCOORD3;   // 미니게임 화면 졸음 비네트로 어두워지는 비율(1 = 그대로)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float _Blur;
            float _Wobble;
            float _DrowsyTime;
            float _Vignette;
            float _VignetteSmoothness;

            // 미니게임 화면(viewport 높이 약 0.7) 기준 값이라 화면 전체 좌표로 옮길 때 곱한다.
            static const float kViewportScale = 0.7;

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPosition = v.vertex;
                float4 clip = UnityObjectToClipPos(v.vertex);
                // RetroScreen과 같은 가장자리 블러 가중치. 미니게임 viewport(화면 중앙 70%) 기준 좌표로 바꿔 계산한다.
                float2 screenUv = clip.xy / clip.w * 0.5 + 0.5;
                float2 fromCenter = (screenUv - 0.5) / (0.5 * kViewportScale);
                o.edge = smoothstep(0.3, 0.95, length(fromCenter) * 0.7071);
                // RetroScreen의 비네트와 같은 공식으로 하트도 미니게임 화면 가장자리만큼 어둡게 한다.
                float vigRadius = dot(fromCenter, fromCenter) * 0.5;
                o.shade = 1.0 - _Vignette * smoothstep(1.0 - _VignetteSmoothness, 1.0, vigRadius);
                // RetroScreen 셰이더와 같은 물결 공식. 그쪽은 샘플 좌표를 밀어 내용이 반대로 움직이므로 여기서는 정점을 반대로 민다.
                if (_Wobble > 0.0)
                {
                    float2 uv = clip.xy / clip.w * 0.5 + 0.5;
                    float t = _DrowsyTime;
                    float2 offset = float2(sin(uv.y * 5.0 + t * 1.7), cos(uv.x * 4.0 + t * 1.3)) * (_Wobble * 0.012 * kViewportScale);
                    clip.xy -= offset * 2.0 * clip.w;
                }
                o.vertex = clip;
                o.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 uv = IN.texcoord;
                // RetroScreen과 같은 반경(화면 높이의 1.4% × 세기)을 텍스처 좌표로 바꾼다. 분기 밖에서 미분을 구한다.
                float2 perPixel = fwidth(uv) * 0.5;
                half4 color = tex2D(_MainTex, uv);
                if (_Blur > 0.0)
                {
                    float2 texel = perPixel * (_Blur * IN.edge * 0.02 * _ScreenParams.y * kViewportScale);
                    [unroll] for (int i = 0; i < 6; i++)
                    {
                        float a = i * 1.0471976;
                        color += tex2D(_MainTex, saturate(uv + float2(cos(a), sin(a)) * texel * 0.5));
                        color += tex2D(_MainTex, saturate(uv + float2(cos(a + 0.5236), sin(a + 0.5236)) * texel));
                    }
                    color /= 13.0;
                }
                color = (color + _TextureSampleAdd) * IN.color;
                color.rgb *= IN.shade;

                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a - 0.001);
                #endif
                return color;
            }
            ENDCG
        }
    }
}
