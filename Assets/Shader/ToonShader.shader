Shader "Purifier/ToonCharacterV2"
{
    Properties
    {
        [Header(Base)]
        _BaseMap("Base Map", 2D) = "white" {}
        _BaseColor("Base Color", Color) = (1,1,1,1)
        [Toggle(_ALPHATEST_ON)] _AlphaClip("Alpha Clip（睫毛、头发边缘）", Float) = 0
        _Cutoff("Alpha Cutoff", Range(0,1)) = 0.5
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull（双面填 Off）", Float) = 2

        [Header(Normal and Mask)]
        [Toggle(_NORMALMAP)] _UseNormalMap("使用法线贴图", Float) = 0
        [Normal] _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("法线强度", Range(0,2)) = 1
        [NoScaleOffset] _MaskMap("Mask（R=AO  G=金属遮罩  B=高光遮罩）", 2D) = "white" {}
        _AOStrength("AO 强度", Range(0,1)) = 1

        [Header(Shading)]
        [Toggle(_USE_RAMP)] _UseRamp("使用 Ramp 渐层贴图", Float) = 0
        [NoScaleOffset] _RampMap("Ramp（左=暗 右=亮）", 2D) = "white" {}
        _ShadowColor("暗部颜色（没用 Ramp 时）", Color) = (0.78,0.62,0.70,1)
        _ShadowThreshold("明暗分界", Range(0,1)) = 0.5
        _ShadowSoftness("分界柔化（越大越软）", Range(0.001,0.6)) = 0.2
        [Toggle] _ReceiveShadow("接收场景投影", Float) = 1
        _AmbientStrength("环境光补亮", Range(0,1)) = 0.1
        _ShadowDepth("暗部再压暗（Ramp 不够暗时加这个）", Range(0,1)) = 0.35
        _LightClamp("光色上限（防止白色爆掉）", Range(0.3,1.5)) = 1.0
        _ShadowPower("暗部曲线（>1 = 半暗的地方也变深，亮部不变）", Range(1,8)) = 3
        [IntRange] _DebugView("除错视图 0=关 1=明暗遮罩 2=N·L 3=法线", Range(0,3)) = 0

        [Header(Skin Glow at terminator)]
        _SSSColor("明暗交界的暖色（皮肤用）", Color) = (1,0.45,0.40,1)
        _SSSStrength("暖色强度", Range(0,1)) = 0

        [Header(Rim)]
        [HDR] _RimColor("边缘光颜色", Color) = (1,0.9,0.9,0.5)
        _RimWidth("边缘光宽度", Range(0,1)) = 0.35
        _RimSoftness("边缘光柔化", Range(0.001,0.6)) = 0.2
        _RimOnLitOnly("只出现在亮面", Range(0,1)) = 1

        [Header(Specular non hair)]
        [HDR] _SpecColor("高光颜色", Color) = (1,1,1,0)
        _SpecSize("高光大小", Range(0,0.5)) = 0.05
        _SpecSoftness("高光柔化", Range(0.001,0.2)) = 0.04

        [Header(MatCap metal)]
        [Toggle(_MATCAP)] _UseMatcap("使用 MatCap", Float) = 0
        [NoScaleOffset] _MatCap("MatCap", 2D) = "black" {}
        _MatCapStrength("MatCap 强度", Range(0,2)) = 1
        _MatCapReplace("0=叠加  1=取代底色", Range(0,1)) = 0

        [Header(Hair)]
        [Toggle(_HAIR)] _HairMode("头发模式", Float) = 0
        _HairRootTint("发根颜色（乘）", Color) = (0.75,0.6,0.7,1)
        _HairTipTint("发尾颜色（乘）", Color) = (1.05,1,1.05,1)
        _HairGradStart("渐层起点（UV.y）", Range(0,1)) = 0
        _HairGradEnd("渐层终点（UV.y）", Range(0,1)) = 1
        [Toggle] _HairUseBitangent("发丝方向改用副切线", Float) = 0
        [NoScaleOffset] _HairNoiseMap("发丝噪点贴图", 2D) = "gray" {}
        _HairNoiseTiling("噪点平铺", Float) = 4
        _HairShift("高光位置偏移", Range(-1,1)) = 0
        _HairShiftNoise("高光噪点扰动", Range(0,1)) = 0.4
        _HairSpecPower("高光集中度", Range(1,200)) = 60
        _HairSpecThreshold("高光门槛", Range(0,1)) = 0.5
        _HairSpecSoftness("高光柔化", Range(0.001,0.5)) = 0.15
        [HDR] _HairSpecColor("发丝高光颜色", Color) = (1,0.95,0.95,0.7)
        _HairRingHeight("天使环高度", Range(-1,1)) = 0.35
        _HairRingWidth("天使环宽度", Range(0.01,1)) = 0.18
        [HDR] _HairRingColor("天使环颜色", Color) = (1,0.95,0.95,0)

        [Header(Emission)]
        [NoScaleOffset] _EmissionMap("Emission Map", 2D) = "black" {}
        [HDR] _EmissionColor("Emission Color", Color) = (0,0,0,1)
        _EmissionLitOnly("自发光只在亮部（1=暗部完全不发光）", Range(0,1)) = 1

        [Header(Outline)]
        _OutlineColor("描边颜色", Color) = (0.45,0.3,0.35,1)
        _OutlineTint("描边吃底色（0=纯描边色 1=底色×描边色）", Range(0,1)) = 1
        _OutlineWidth("描边粗细", Range(0,5)) = 0.7
        _OutlineRefDistance("参考距离（镜头约多远）", Float) = 6
        [Toggle] _UseVertexMask("用顶点色 R 控制描边粗细", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);      SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);      SAMPLER(sampler_BumpMap);
        TEXTURE2D(_MaskMap);      SAMPLER(sampler_MaskMap);
        TEXTURE2D(_RampMap);      SAMPLER(sampler_RampLinearClamp);
        TEXTURE2D(_MatCap);       SAMPLER(sampler_MatCapLinearClamp);
        TEXTURE2D(_EmissionMap);  SAMPLER(sampler_EmissionMap);
        TEXTURE2D(_HairNoiseMap); SAMPLER(sampler_HairNoiseMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4  _BaseColor;
            half   _AlphaClip, _Cutoff, _Cull;
            half   _UseNormalMap, _BumpScale, _AOStrength;
            half   _UseRamp, _ShadowDepth, _LightClamp, _DebugView, _ShadowPower;
            half4  _ShadowColor;
            half   _ShadowThreshold, _ShadowSoftness, _ReceiveShadow, _AmbientStrength;
            half4  _SSSColor;
            half   _SSSStrength;
            half4  _RimColor;
            half   _RimWidth, _RimSoftness, _RimOnLitOnly;
            half4  _SpecColor;
            half   _SpecSize, _SpecSoftness;
            half   _UseMatcap, _MatCapStrength, _MatCapReplace;
            half   _HairMode;
            half4  _HairRootTint, _HairTipTint;
            half   _HairGradStart, _HairGradEnd, _HairUseBitangent, _HairNoiseTiling;
            half   _HairShift, _HairShiftNoise, _HairSpecPower, _HairSpecThreshold, _HairSpecSoftness;
            half4  _HairSpecColor;
            half   _HairRingHeight, _HairRingWidth;
            half4  _HairRingColor;
            half4  _EmissionColor;
            half   _EmissionLitOnly;
            half4  _OutlineColor;
            half   _OutlineTint, _OutlineWidth, _OutlineRefDistance, _UseVertexMask;
        CBUFFER_END
        ENDHLSL

        // ===== Pass 1：Toon 着色 =====
        Pass
        {
            Name "ToonForward"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local _USE_RAMP
            #pragma shader_feature_local _MATCAP
            #pragma shader_feature_local _HAIR
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float4 tangentWS   : TEXCOORD2;
                float3 positionWS  : TEXCOORD3;
                float4 shadowCoord : TEXCOORD4;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs vi = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs   ni = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
                OUT.positionCS  = vi.positionCS;
                OUT.positionWS  = vi.positionWS;
                OUT.normalWS    = ni.normalWS;
                OUT.tangentWS   = float4(ni.tangentWS, IN.tangentOS.w * GetOddNegativeScale());
                OUT.uv          = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.shadowCoord = GetShadowCoord(vi);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 baseTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;
                #if defined(_ALPHATEST_ON)
                    clip(baseTex.a - _Cutoff);
                #endif
                half3 albedo = baseTex.rgb;
                half4 mask   = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, IN.uv);   // R=AO G=金属 B=高光

                // ---- 法线 ----
                float3 nWS = normalize(IN.normalWS);
                float3 tWS = normalize(IN.tangentWS.xyz);
                float3 bWS = cross(nWS, tWS) * IN.tangentWS.w;
                float3 N = nWS;
                #if defined(_NORMALMAP)
                    half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);
                    N = normalize(TransformTangentToWorld(nTS, float3x3(tWS, bWS, nWS)));
                #endif

                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                Light  L = GetMainLight(IN.shadowCoord);

                // ---- 明暗 ----
                float ndl = dot(N, L.direction) * 0.5 + 0.5;
                float s   = max(_ShadowSoftness, 0.001);
                float t   = saturate((ndl - _ShadowThreshold) / (2.0 * s) + 0.5);
                float shadowAtten = lerp(1.0, L.shadowAttenuation, _ReceiveShadow);
                float litSoft = (t * t * (3.0 - 2.0 * t)) * shadowAtten;   // 0 暗 ~ 1 亮
                float litShaped = pow(max(litSoft, 1e-4), _ShadowPower);   // 半暗的地方压得更深，亮部不变

                half3 col;
                #if defined(_USE_RAMP)
                    half3 ramp = SAMPLE_TEXTURE2D(_RampMap, sampler_RampLinearClamp, float2(pow(saturate(t * shadowAtten), _ShadowPower), 0.5)).rgb;
                    col = albedo * ramp;
                #else
                    col = lerp(albedo * _ShadowColor.rgb, albedo, litShaped);
                #endif

                col *= lerp(1.0, mask.r, _AOStrength);                       // AO
                col *= lerp(1.0, 1.0 - _ShadowDepth, 1.0 - litShaped);      // 暗部再压暗
                col *= min(L.color, _LightClamp);                           // 光太亮也不爆白
                col += albedo * SampleSH(N) * _AmbientStrength;             // 环境补亮

                // ---- 明暗交界处的暖色（皮肤透光感）----
                float term = 1.0 - abs(litSoft * 2.0 - 1.0);
                col += albedo * _SSSColor.rgb * term * _SSSStrength;

                // ---- 头发 / 一般高光 ----
                #if defined(_HAIR)
                    float g = saturate((IN.uv.y - _HairGradStart) / max(_HairGradEnd - _HairGradStart, 0.001));
                    col *= lerp(_HairRootTint.rgb, _HairTipTint.rgb, g);

                    float noise = SAMPLE_TEXTURE2D(_HairNoiseMap, sampler_HairNoiseMap, IN.uv * _HairNoiseTiling).r;
                    float3 Tdir = lerp(tWS, bWS, _HairUseBitangent);
                    float shiftV = _HairShift + (noise - 0.5) * _HairShiftNoise;
                    float3 T2 = normalize(Tdir + N * shiftV);
                    float3 H  = normalize(L.direction + V);
                    float dotTH = dot(T2, H);
                    float sinTH = sqrt(saturate(1.0 - dotTH * dotTH));
                    float kk = pow(sinTH, _HairSpecPower);
                    kk = smoothstep(_HairSpecThreshold, _HairSpecThreshold + _HairSpecSoftness, kk);
                    kk *= litSoft;
                    col += kk * _HairSpecColor.rgb * _HairSpecColor.a * mask.b;

                    float3 nVSh = TransformWorldToViewDir(N, true);
                    float ring = 1.0 - smoothstep(0.0, _HairRingWidth, abs(nVSh.y - _HairRingHeight));
                    col += ring * _HairRingColor.rgb * _HairRingColor.a * mask.b;
                #else
                    float3 H  = normalize(L.direction + V);
                    float ndh = saturate(dot(N, H));
                    float spec = smoothstep(1.0 - _SpecSize, 1.0 - _SpecSize + max(_SpecSoftness, 0.001), ndh) * litSoft;
                    col += spec * _SpecColor.rgb * _SpecColor.a * mask.b;
                #endif

                // ---- MatCap（金属、丝绸）----
                #if defined(_MATCAP)
                    float3 nVS = TransformWorldToViewDir(N, true);
                    half3 mc = SAMPLE_TEXTURE2D(_MatCap, sampler_MatCapLinearClamp, nVS.xy * 0.5 + 0.5).rgb;
                    half mm = saturate(_MatCapStrength * mask.g);
                    half3 addCol = col + mc * _MatCapStrength * mask.g;
                    half3 repCol = lerp(col, mc, mm);
                    col = lerp(addCol, repCol, _MatCapReplace);
                #endif

                // ---- 边缘光 ----
                float fres = 1.0 - saturate(dot(N, V));
                float rim  = smoothstep(1.0 - _RimWidth, 1.0 - _RimWidth + max(_RimSoftness, 0.001), fres);
                rim *= lerp(1.0, saturate(litSoft), _RimOnLitOnly);
                col += rim * _RimColor.rgb * _RimColor.a;

                // ---- 自发光 ----
                col += SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, IN.uv).rgb * _EmissionColor.rgb
                       * lerp(1.0, litShaped, _EmissionLitOnly);

                // ---- 除错视图 ----
                if (_DebugView > 0.5 && _DebugView < 1.5) return half4(litShaped.xxx, 1);   // 黑=暗部 白=亮部（已套用暗部曲线）
                if (_DebugView > 1.5 && _DebugView < 2.5) return half4(ndl.xxx, 1);       // 半兰伯特前的 N·L
                if (_DebugView > 2.5)                     return half4(N * 0.5 + 0.5, 1); // 法线

                return half4(col, 1);
            }
            ENDHLSL
        }

        // ===== Pass 2：描边（反向外壳）=====
        Pass
        {
            Name "Outline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _ALPHATEST_ON

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 nWS   = TransformObjectToWorldNormal(IN.normalOS);

                float d     = distance(_WorldSpaceCameraPos, posWS);
                float scale = clamp(d / max(_OutlineRefDistance, 0.01), 0.5, 3.0);
                float mask  = lerp(1.0, IN.color.r, _UseVertexMask);

                posWS += nWS * (_OutlineWidth * 0.01 * scale * mask);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 baseTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;
                #if defined(_ALPHATEST_ON)
                    clip(baseTex.a - _Cutoff);
                #endif
                half3 col = lerp(_OutlineColor.rgb, baseTex.rgb * _OutlineColor.rgb, _OutlineTint);
                return half4(col, 1);
            }
            ENDHLSL
        }

        // ===== 投影、深度：借用 URP Lit =====
        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
        UsePass "Universal Render Pipeline/Lit/DEPTHNORMALS"
    }
}