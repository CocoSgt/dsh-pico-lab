// The sky of the lesson: "the corpus at night". Four things, all dark and low-contrast (ART.md §6):
//   1. a three-stop vertical gradient (nadir / horizon / zenith) that gives the space an up and a down;
//   2. a band of haze — the "river of text" seen from very far away — read from a small baked cubemap
//      (R = cool haze, G = warm cores, B = fine grain), one sample per pixel;
//   3. far points that breathe slowly (one hashed cell per pixel, no loop);
//   4. a little dither so the dark gradients do not band on an 8-bit headset panel.
// The haze and the points turn together around the vertical axis, a fraction of a degree per second.
Shader "PicoWorld/Sky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.008, 0.012, 0.028, 1)
        _Horizon ("Horizon", Color) = (0.028, 0.04, 0.072, 1)
        _Nadir ("Nadir", Color) = (0.012, 0.014, 0.024, 1)
        _Exponent ("Falloff", Range(0.2, 3)) = 0.55
        [NoScaleOffset] _Haze ("Haze cubemap (R cool, G warm, B grain)", Cube) = "black" {}
        _Cool ("Cool haze", Color) = (0.10, 0.15, 0.27, 1)
        _Warm ("Warm cores", Color) = (0.20, 0.13, 0.07, 1)
        _HazeAmount ("Haze amount", Range(0, 2)) = 1
        _StarAmount ("Far points amount", Range(0, 2)) = 1
        _Turn ("Turn (radians per second)", Float) = 0.0035
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURECUBE(_Haze);
            SAMPLER(sampler_Haze);

            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith;
                half4 _Horizon;
                half4 _Nadir;
                half _Exponent;
                half4 _Cool;
                half4 _Warm;
                half _HazeAmount;
                half _StarAmount;
                float _Turn;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir : TEXCOORD0;
                float2 turn : TEXCOORD1;   // sin, cos of the slow rotation (computed per vertex)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                float a = _Time.y * _Turn;
                o.turn = float2(sin(a), cos(a));
                return o;
            }

            float3 hash33(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                half t = pow(saturate(abs(d.y)), _Exponent);
                half3 c = lerp(_Horizon.rgb, d.y > 0 ? _Zenith.rgb : _Nadir.rgb, t);

                // everything far away turns slowly around the vertical axis
                float3 r = float3(d.x * i.turn.y - d.z * i.turn.x, d.y, d.x * i.turn.x + d.z * i.turn.y);

                half3 haze = SAMPLE_TEXTURECUBE(_Haze, sampler_Haze, r).rgb;
                c += (haze.r * _Cool.rgb + haze.g * _Warm.rgb) * (0.8 + 0.4 * haze.b) * _HazeAmount;

                // far points: at most one per cell, soft-edged, each breathing at its own slow pace
                float3 p = r * 46.0;
                float3 cell = floor(p);
                float3 h = hash33(cell);
                float3 off = (hash33(cell + 17.0) - 0.5) * 0.6;
                float dist = length(frac(p) - 0.5 - off);
                half star = smoothstep(0.11, 0.0, dist) * step(0.4, h.x);
                half breath = 0.55 + 0.45 * sin(_Time.y * (0.25 + h.y * 0.9) + h.z * 40.0);
                half3 tint = lerp(half3(0.55, 0.68, 1.0), half3(1.0, 0.86, 0.66), step(0.8, h.z));
                c += star * breath * (0.10 + 0.45 * h.y * h.y) * tint * (0.45 + 1.3 * haze.r) * _StarAmount;

                float n = frac(52.9829189 * frac(dot(i.positionCS.xy, float2(0.06711056, 0.00583715))));
                c += (n - 0.5) / 255.0;
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
