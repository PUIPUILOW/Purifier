Shader "Purifier/FeverFluidFrame"
{
    // 全螢幕 UI 用：影片（黑白遮罩）決定「哪裡有框」，流體色彩決定「框是什麼顏色、怎麼流動」
    // 遮罩：白 = 顯示色彩，黑 = 透明（RawImage 的 Texture 放 VideoPlayer 的 Render Texture）
    Properties
    {
        [PerRendererData] _MainTex ("遮罩（RawImage 會自動帶入）", 2D) = "white" {}
        _ColorA ("顏色 A（暗部）", Color) = (0.55, 0.05, 0.45, 1)
        _ColorB ("顏色 B（中間）", Color) = (1.0, 0.25, 0.65, 1)
        _ColorC ("顏色 C（亮部）", Color) = (1.0, 0.85, 0.95, 1)
        _Speed ("流動速度", Float) = 0.25
        _Scale ("流體大小（越大越碎）", Float) = 2.5
        _Warp ("扭曲強度（越大越像液體）", Float) = 1.2
        _Steps ("色階數（0 = 平滑，3~5 = 賽璐璐塊面）", Float) = 0
        _HueShift ("色相偏移（0~1）", Float) = 0
        _HueSpeed ("色相自動轉速（0 = 不轉）", Float) = 0
        _MaskContrast ("遮罩對比（越大邊緣越銳利）", Float) = 1.5
        _Edge ("邊緣亮線強度", Range(0, 2)) = 0.8
        _EdgeColor ("邊緣亮線顏色", Color) = (1, 1, 1, 1)
        _Intensity ("整體強度", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            sampler2D _MainTex;
            fixed4 _ColorA, _ColorB, _ColorC, _EdgeColor;
            float _Speed, _Scale, _Warp, _Steps, _HueShift, _HueSpeed, _MaskContrast, _Edge, _Intensity;

            v2f vert(appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                o.color = v.color;
                return o;
            }

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float a = hash21(i);
                float b = hash21(i + float2(1, 0));
                float c = hash21(i + float2(0, 1));
                float d = hash21(i + float2(1, 1));
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                for (int i = 0; i < 4; i++)
                {
                    v += a * vnoise(p);
                    p = p * 2.03 + 17.1;
                    a *= 0.5;
                }
                return v;
            }

            float3 hueRotate(float3 c, float h)
            {
                float3 k = float3(0.57735, 0.57735, 0.57735);
                float ca = cos(h);
                float sa = sin(h);
                return c * ca + cross(k, c) * sa + k * dot(k, c) * (1.0 - ca);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // 遮罩：用紅色通道，並拉高對比，讓邊緣更銳利
                float m = tex2D(_MainTex, i.uv).r;
                m = saturate((m - 0.5) * _MaskContrast + 0.5);

                // 流體：雙層網域扭曲的 fBm，看起來像液體在流
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 p = (i.uv - 0.5) * float2(aspect, 1.0) * _Scale;
                float t = _Time.y * _Speed;

                float2 q = float2(fbm(p + float2(0.0, t)), fbm(p + float2(5.2, 1.3) - t));
                float2 r = float2(fbm(p + _Warp * q + float2(1.7, 9.2) + t * 0.6),
                                  fbm(p + _Warp * q + float2(8.3, 2.8) - t * 0.5));
                float f = fbm(p + _Warp * r);
                f = saturate(f * 1.7 - 0.35);

                // 色階化：塊面感（賽璐璐）
                if (_Steps > 0.5) f = floor(f * _Steps + 0.5) / _Steps;

                // 三色漸層
                float3 col = lerp(_ColorA.rgb, _ColorB.rgb, smoothstep(0.0, 0.5, f));
                col = lerp(col, _ColorC.rgb, smoothstep(0.5, 1.0, f));

                // 色相
                float h = (_HueShift + _Time.y * _HueSpeed) * 6.2831853;
                if (abs(h) > 0.0001) col = hueRotate(col, h);

                // 邊緣亮線：遮罩在 0.5 附近就是邊界
                float edge = 1.0 - abs(m * 2.0 - 1.0);
                col = lerp(col, _EdgeColor.rgb, pow(edge, 4.0) * _Edge);

                float alpha = m * _Intensity * i.color.a;
                return fixed4(col * i.color.rgb, alpha);
            }
            ENDCG
        }
    }
}
