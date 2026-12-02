// The sky of the lesson: "the corpus at night". Four things, all dark and low-contrast (ART.md §6):
//   1. a three-stop vertical gradient (nadir / horizon / zenith) that gives the space an up and a down;
//   2. a band of haze — the "river of text" seen from very far away — read from a small baked cubemap
//      (R = cool haze, G = warm cores, B = fine grain), one sample per pixel;
//   3. far points that breathe slowly (one hashed cell per pixel, no loop);
//   4. a little dither so the dark gradients do not band on an 8-bit headset panel.
// The haze and the points turn together around the vertical axis, a fraction of a degree per second.
// Per theme (Core/Theme.cs, ART.md §6) one motif keyword adds a fifth thing, never more than one:
//   _MOTIF_RIDGE   dusk: a low warm glow and two ranges of hills on the horizon (Nature);
//   _MOTIF_GRID    a fine drawing grid on the dome, every 5° and stronger every 15°, plus the horizon (Blueprint);
//   _MOTIF_SHAFTS  a slow shimmer of the surface overhead and broad rays fading downwards (Ocean).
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
        [KeywordEnum(None, Ridge, Grid, Shafts)] _Motif ("Motif", Float) = 0
        _MotifA ("Motif colour A", Color) = (0, 0, 0, 1)
        _MotifB ("Motif colour B", Color) = (0, 0, 0, 1)
        _MotifAmount ("Motif amount", Range(0, 2)) = 1
        _SunDir ("Ridge: low glow direction", Vector) = (0, 0.03, 1, 0)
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
            #pragma shader_feature_local_fragment _MOTIF_NONE _MOTIF_RIDGE _MOTIF_GRID _MOTIF_SHAFTS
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
                half _Motif;
                half4 _MotifA;
                half4 _MotifB;
                half _MotifAmount;
                float4 _SunDir;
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
                half starMask = 1;
            #if defined(_MOTIF_RIDGE)
                starMask = smoothstep(0.08, 0.45, d.y);   // a few early stars, high up only
            #endif
                c += star * breath * (0.10 + 0.45 * h.y * h.y) * tint * (0.45 + 1.3 * haze.r) * _StarAmount * starMask;

            #if defined(_MOTIF_RIDGE)
                {
                    // the last of the light, low in one direction, then two ranges in front of it (they do not turn)
                    half sun = saturate(dot(d, normalize(_SunDir.xyz)));
                    c += _Warm.rgb * (pow(sun, 5.0) * 0.9 + pow(sun, 60.0) * 0.8) * _MotifAmount;
                    float az = atan2(d.x, d.z);
                    float h1 = 0.055 + 0.045 * (sin(az * 3.0 + 1.3) * 0.5 + sin(az * 7.0 + 0.4) * 0.3 + sin(az * 17.0 + 2.1) * 0.14 + sin(az * 41.0 + 0.7) * 0.06);
                    float h2 = 0.020 + 0.020 * (sin(az * 5.0 + 2.2) * 0.5 + sin(az * 11.0 + 5.1) * 0.3 + sin(az * 23.0 + 1.7) * 0.14 + sin(az * 59.0 + 3.3) * 0.06);
                    float aa = fwidth(d.y) * 0.8 + 1e-5;
                    c = lerp(c, _MotifA.rgb, smoothstep(h1 + aa, h1 - aa, d.y));
                    half3 ground = lerp(_MotifB.rgb, _Nadir.rgb, saturate(-d.y * 2.5));
                    c = lerp(c, ground, smoothstep(h2 + aa, h2 - aa, d.y));
                }
            #elif defined(_MOTIF_GRID)
                {
                    // degrees on the dome; the second azimuth is the first turned half a turn, so its derivative has
                    // no jump where the first one wraps
                    float el = asin(clamp(d.y, -1.0, 1.0)) * 57.29578;
                    float az = atan2(d.x, d.z) * 57.29578;
                    float az2 = atan2(-d.x, -d.z) * 57.29578;
                    float wEl = fwidth(el) * 1.3 + 1e-4;
                    float wAz = min(fwidth(az), fwidth(az2)) * 1.3 + 1e-4;
                    float cosEl = sqrt(saturate(1.0 - d.y * d.y));
                    half azFade = smoothstep(0.12, 0.45, cosEl);   // meridians thin out towards the poles instead of bunching
                    float e5 = abs(frac(el / 5.0 + 0.5) - 0.5) * 5.0, e15 = abs(frac(el / 15.0 + 0.5) - 0.5) * 15.0;
                    float a5 = abs(frac(az / 5.0 + 0.5) - 0.5) * 5.0, a15 = abs(frac(az / 15.0 + 0.5) - 0.5) * 15.0;
                    half minor = max(1.0 - smoothstep(0.0, wEl, e5), (1.0 - smoothstep(0.0, wAz, a5)) * azFade);
                    half major = max(1.0 - smoothstep(0.0, wEl * 1.6, e15), (1.0 - smoothstep(0.0, wAz * 1.6, a15)) * azFade);
                    half horizon = 1.0 - smoothstep(0.0, wEl * 2.2, abs(el));
                    half3 toLine = _MotifA.rgb - c;
                    c += toLine * saturate(minor * 0.35 + major * 0.8) * _MotifAmount;
                    c = lerp(c, _MotifB.rgb, horizon * _MotifAmount);
                }
            #elif defined(_MOTIF_SHAFTS)
                {
                    // the surface far overhead: a slow, soft shimmer
                    float2 q = d.xz / max(d.y, 0.2) * 2.2;
                    float tm = _Time.y;
                    half rip = sin(q.x * 3.0 + tm * 0.35 + sin(q.y * 2.3 + tm * 0.27)) * sin(q.y * 3.4 - tm * 0.31 + sin(q.x * 1.7));
                    c += _MotifA.rgb * (0.55 + 0.45 * rip) * smoothstep(0.45, 0.95, d.y) * _MotifAmount;
                    // broad rays slanting down from it, swaying very slowly, gone before the horizon
                    float az = atan2(d.x, d.z);
                    half ray = sin(az * 9.0 + sin(az * 4.0 + tm * 0.05) * 1.5 + tm * 0.02) * 0.5 + 0.5;
                    ray = pow(ray, 6.0) * (sin(az * 5.0 - 1.3) * 0.35 + 0.65);
                    c += _MotifB.rgb * ray * smoothstep(-0.20, 0.40, d.y) * (1.0 - smoothstep(0.80, 1.0, d.y)) * _MotifAmount;
                }
            #endif

                float n = frac(52.9829189 * frac(dot(i.positionCS.xy, float2(0.06711056, 0.00583715))));
                c += (n - 0.5) / 255.0;
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
