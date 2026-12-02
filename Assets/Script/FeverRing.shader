Shader "Fever/RingScreen"
{
    Properties
    {
        _TextTex ("Text Strip (alpha)", 2D) = "white" {}
        _TextAspect ("Strip Aspect (w/h)", Float) = 4.5

        // ---- Mesh 模式（用你自己的環）----
        _MeshMode ("Mesh Mode (0 panel / 1 mesh UV)", Float) = 0
        _UVSwap ("UV Swap", Float) = 0
        _FlipU ("Flip U", Float) = 0
        _FlipV ("Flip V", Float) = 0
        _TextRepeat ("Text Repeat (mesh)", Float) = 8
        _BandBottom ("Text Band Bottom (mesh v)", Range(0,1)) = 0.4
        _BandTop ("Text Band Top (mesh v)", Range(0,1)) = 0.6
        _LineWidth ("Edge Line Width (mesh v)", Float) = 0.012

        // ---- 面板模式（程式生成的傾斜帶子）----
        _Aspect ("Screen Aspect", Float) = 1.7778
        _Size ("Quad Size (view heights)", Vector) = (1.8,1,0,0)
        _Tilt ("Tilt (degrees)", Float) = -10
        _Bend ("Bend", Float) = 0.25
        _CenterX ("Center X (view heights)", Float) = 0
        _CenterY ("Center Y (view heights)", Float) = 0.2
        _BandHalf ("Band Half Thickness (ends)", Float) = 0.18
        _Waist ("Waist Ratio", Range(0.1,1)) = 0.55
        _WaistPow ("Waist Sharpness", Range(0.5,4)) = 1.6
        _WaistSpan ("Waist Span", Float) = 0.9
        _TextFill ("Text Fill", Range(0.2,1)) = 0.62

        // ---- 共用 ----
        _Scroll ("Scroll (strips/sec)", Float) = 0.12
        _Reveal ("Reveal 0..1", Range(0,1)) = 1
        _Fill ("Timer Fill 0..1", Range(0,1)) = 1
        _Warn ("Warn 0..1", Range(0,1)) = 0
        _Alpha ("Band Alpha", Range(0,1)) = 0.28
        _TextAlpha ("Text Alpha", Range(0,1)) = 0.85
        _Glow ("Glow (HDR)", Range(0,4)) = 1.5
        _Sat ("Pastel Saturation", Range(0,1)) = 0.38
        _Val ("Brightness", Range(0,1)) = 1
        _HueScale ("Hue Scale", Float) = 0.6
        _HueSpeed ("Hue Speed", Float) = 0.08
        _Tint ("Tint", Color) = (1,1,1,1)
        _TintAmount ("Tint Amount", Range(0,1)) = 0.2
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }

        Pass
        {
            Name "Ring"
            Tags { "LightMode"="UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_TextTex);
            SAMPLER(sampler_TextTex);

            CBUFFER_START(UnityPerMaterial)
                float _TextAspect;
                float _MeshMode, _UVSwap, _FlipU, _FlipV, _TextRepeat, _BandBottom, _BandTop, _LineWidth;
                float _Aspect, _Tilt, _Bend, _CenterX, _CenterY;
                float4 _Size;
                float _BandHalf, _Waist, _WaistPow, _WaistSpan, _TextFill;
                float _Scroll;
                float _Reveal, _Fill, _Warn;
                float _Alpha, _TextAlpha, _Glow;
                float _Sat, _Val, _HueScale, _HueSpeed;
                float4 _Tint;
                float _TintAmount;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv = i.uv;
                return o;
            }

            float3 hsv2rgb(float3 c)
            {
                float3 p = abs(frac(c.xxx + float3(0.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0);
                return c.z * lerp(float3(1, 1, 1), saturate(p - 1.0), c.y);
            }

            // ======================= Mesh 模式：用你自己的環（吃 mesh 的 UV）=======================
            half4 fragMesh(Varyings i)
            {
                float2 uv = i.uv;
                if (_UVSwap > 0.5) uv = uv.yx;
                float uu = lerp(uv.x, 1.0 - uv.x, _FlipU);     // 沿著環的方向
                float vv = lerp(uv.y, 1.0 - uv.y, _FlipV);     // 往上的方向

                // 召喚：從下往上長，前緣有亮線
                float edge = _Reveal * 1.15;
                float mask = 1.0 - smoothstep(edge - 0.08, edge, vv);
                float front = saturate(1.0 - abs(vv - (edge - 0.04)) / 0.05) * (1.0 - smoothstep(0.85, 1.0, _Reveal));

                // 斑斕粉彩色
                float hue = frac(uu * _HueScale + _Time.y * _HueSpeed + vv * 0.25);
                float3 rainbow = hsv2rgb(float3(hue, _Sat, _Val));
                float3 baseCol = lerp(rainbow, _Tint.rgb, _TintAmount);
                float pulse = 0.65 + 0.35 * sin(_Time.y * 14.0);
                baseCol = lerp(baseCol, float3(1.0, 0.25, 0.2), _Warn * 0.35 * pulse);

                // 本體：半透明，底部淡出，帶一點流動的明暗
                float bottomFade = smoothstep(0.0, 0.08, vv);
                float wave = 0.85 + 0.15 * sin(uu * 40.0 + _Time.y * 0.8);
                float body = _Alpha * bottomFade * wave;

                // FEVER 字帶
                float inBand = step(_BandBottom, vv) * step(vv, _BandTop);
                float bandV = saturate((vv - _BandBottom) / max(_BandTop - _BandBottom, 1e-4));
                float2 tuv = float2(uu * _TextRepeat + _Time.y * _Scroll, bandV);
                float txt = SAMPLE_TEXTURE2D_LOD(_TextTex, sampler_TextTex, tuv, 0).a * inBand;
                float3 txtCol = lerp(baseCol, float3(1, 1, 1), 0.55) * _Glow;

                // 上緣亮邊 = 計時條（亮的長度 = 剩餘時間），下緣一條靜態亮邊
                float lw = max(_LineWidth, 0.001);
                float lineTop = saturate(1.0 - abs(vv - (1.0 - lw)) / lw);
                float lineBot = saturate(1.0 - abs(vv - lw) / lw);
                float timerOn = step(uu, _Fill);
                float lineI = max(lineBot * 0.6, lineTop * lerp(0.2, 1.0, timerOn) * lerp(1.0, pulse, _Warn));
                float3 lineCol = lerp(float3(1, 1, 1), float3(1.0, 0.3, 0.25), _Warn) * _Glow;

                float3 col = baseCol;
                col = lerp(col, txtCol, saturate(txt));
                col = lerp(col, lineCol, saturate(lineI));
                col = lerp(col, float3(1, 1, 1) * _Glow, front);

                float a = max(body, max(_TextAlpha * txt, lineI * 0.9));
                a = max(a * mask, front * 0.8);
                return half4(col, a);
            }

            // ======================= 面板模式：程式生成的傾斜帶子 =======================
            half4 fragPanel(Varyings i)
            {
                float2 p = (i.uv - 0.5) * _Size.xy;
                p -= float2(_CenterX, _CenterY);

                float th = radians(_Tilt);
                float cs = cos(th), sn = sin(th);
                float bx = cs * p.x + sn * p.y;
                float by = -sn * p.x + cs * p.y;
                by += _Bend * bx * bx;

                float s = saturate(abs(bx) / max(_WaistSpan, 0.01));
                float half_ = max(_BandHalf * lerp(_Waist, 1.0, pow(s, _WaistPow)), 0.001);
                float inside = 1.0 - smoothstep(half_ - 0.008, half_, abs(by));

                float halfLen = _Aspect * 0.52;
                float t = saturate(bx / (2.0 * halfLen) + 0.5);

                float revealT = _Reveal * 1.1;
                float mask = 1.0 - smoothstep(revealT - 0.1, revealT, t);
                float front = saturate(1.0 - abs(t - (revealT - 0.05)) / 0.03)
                              * (1.0 - smoothstep(0.9, 1.0, _Reveal))
                              * step(abs(by), half_ * 1.15);

                float hue = frac(bx * _HueScale + _Time.y * _HueSpeed + by * 1.5);
                float3 rainbow = hsv2rgb(float3(hue, _Sat, _Val));
                float3 baseCol = lerp(rainbow, _Tint.rgb, _TintAmount);
                float pulse = 0.65 + 0.35 * sin(_Time.y * 14.0);
                baseCol = lerp(baseCol, float3(1.0, 0.25, 0.2), _Warn * 0.35 * pulse);

                float body = _Alpha * inside * (0.85 + 0.15 * sin(bx * 9.0 + _Time.y * 0.8));

                float textHalf = max(_BandHalf * _Waist, 0.001) * _TextFill;
                float inText = step(abs(by), textHalf);
                float v = by / (2.0 * textHalf) + 0.5;
                float tile = (2.0 * textHalf) * max(_TextAspect, 0.01);
                float u = bx / tile + _Time.y * _Scroll;
                float txt = SAMPLE_TEXTURE2D_LOD(_TextTex, sampler_TextTex, float2(u, v), 0).a * inText;
                float3 txtCol = lerp(baseCol, float3(1, 1, 1), 0.55) * _Glow;

                float lw = 0.0035;
                float lineTop = saturate(1.0 - abs(by - half_ * 0.94) / lw);
                float lineBot = saturate(1.0 - abs(by + half_ * 0.94) / lw);
                float timerOn = step(t, _Fill);
                float lineI = max(lineTop * 0.7, lineBot * lerp(0.2, 1.0, timerOn) * lerp(1.0, pulse, _Warn));
                float3 lineCol = lerp(float3(1, 1, 1), float3(1.0, 0.3, 0.25), _Warn) * _Glow;

                float3 col = baseCol;
                col = lerp(col, txtCol, saturate(txt));
                col = lerp(col, lineCol, saturate(lineI));
                col = lerp(col, float3(1, 1, 1) * _Glow, front);

                float a = max(body, max(_TextAlpha * txt, lineI * 0.9));
                a = max(a * mask, front * 0.8);
                return half4(col, a);
            }

            half4 frag(Varyings i) : SV_Target
            {
                if (_MeshMode > 0.5) return fragMesh(i);
                return fragPanel(i);
            }
            ENDHLSL
        }
    }
}