Shader "BeyondStars/SpaceBackground"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        _TopColor ("Top Color", Color) = (0.012, 0.018, 0.06, 1)
        _BottomColor ("Bottom Color", Color) = (0.02, 0.006, 0.045, 1)
        _NebulaColorA ("Nebula Color A", Color) = (0.32, 0.09, 0.48, 1)
        _NebulaColorB ("Nebula Color B", Color) = (0.03, 0.24, 0.46, 1)
        _NebulaIntensity ("Nebula Intensity", Range(0, 1)) = 0.45
        _StarBrightness ("Star Brightness", Range(0, 3)) = 1.0
        _Parallax ("Parallax", Range(0, 1)) = 0.4
        _TwinkleSpeed ("Twinkle Speed", Range(0, 6)) = 2.0
        [HideInInspector] _CamPos ("Camera Position", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest LEqual
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _TopColor;
                float4 _BottomColor;
                float4 _NebulaColorA;
                float4 _NebulaColorB;
                float _NebulaIntensity;
                float _StarBrightness;
                float _Parallax;
                float _TwinkleSpeed;
                float4 _CamPos;
            CBUFFER_END

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float2 hash22(float2 p)
            {
                float n = hash21(p);
                return float2(n, hash21(p + n));
            }

            float valueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0;
                float amp = 0.5;
                for (int i = 0; i < 4; i++)
                {
                    v += amp * valueNoise(p);
                    p *= 2.02;
                    amp *= 0.5;
                }
                return v;
            }

            float starLayer(float2 uv, float aspect, float scale, float parallax, float drift, float density, float seed)
            {
                float2 p = float2(uv.x * aspect, uv.y) * scale
                         + _CamPos.xy * (_Parallax * parallax)
                         + float2(_Time.y * drift, 0.0)
                         + seed;

                float2 cell = floor(p);
                float2 f = frac(p) - 0.5;
                float rnd = hash21(cell + seed * 13.7);
                if (rnd > density) return 0.0;

                float2 off = (hash22(cell + seed) - 0.5) * 0.8;
                float2 d = f - off;
                float size = (0.008 + 0.020 * rnd * rnd) * (scale / 9.0);
                float core = smoothstep(size, 0.0, length(d));
                float tw = 0.55 + 0.45 * sin(_Time.y * _TwinkleSpeed + rnd * 51.0);
                return core * tw;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;
                float aspect = _ScreenParams.x / _ScreenParams.y;

                float3 col = lerp(_BottomColor.rgb, _TopColor.rgb, saturate(uv.y));

                float2 np = (uv - 0.5) * float2(aspect, 1.0) * 2.5 + _CamPos.xy * 0.015;
                float n1 = fbm(np + float2(_Time.y * 0.015, -_Time.y * 0.010));
                float n2 = fbm(np * 1.7 + float2(-_Time.y * 0.012, _Time.y * 0.008) + 12.3);
                float cloud = smoothstep(0.45, 0.85, n1 * 0.7 + n2 * 0.5);
                float3 neb = lerp(_NebulaColorA.rgb, _NebulaColorB.rgb, saturate(n2 * 1.2));
                col += neb * cloud * _NebulaIntensity;

                float stars = 0.0;
                stars += starLayer(uv, aspect, 9.0, 0.05, 0.006, 0.34, 1.0) * 0.55;
                stars += starLayer(uv, aspect, 18.0, 0.10, 0.010, 0.30, 37.0) * 0.8;
                stars += starLayer(uv, aspect, 34.0, 0.20, 0.016, 0.26, 71.0) * 1.0;
                col += stars * _StarBrightness;

                float vignette = smoothstep(1.15, 0.35, length((uv - 0.5) * float2(aspect, 1.0)));
                col *= lerp(0.78, 1.0, vignette);

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
