// Flat rounded card: fill + hairline border, antialiased in the shader. One quad, no texture.
// Used for the subtitle plate, the transition veil, label chips and panels (see Art.Plate).
Shader "PicoWorld/Plate"
{
    Properties
    {
        _Color ("Fill", Color) = (0.035, 0.05, 0.085, 0.9)
        _BorderColor ("Border", Color) = (0.3, 0.36, 0.48, 1)
        _Size ("Size in metres (xy)", Vector) = (0.2, 0.1, 0, 0)
        _Radius ("Corner radius (m)", Float) = 0.01
        _Border ("Border width (m)", Float) = 0.001
        _Alpha ("Alpha", Range(0, 1)) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
        [Toggle] _ZWrite ("ZWrite", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Plate"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite [_ZWrite]
            ZTest [_ZTest]
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _BorderColor;
                float4 _Size;
                float _Radius;
                float _Border;
                half _Alpha;
                float _ZTest;
                float _ZWrite;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 p : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.p = (v.uv - 0.5) * _Size.xy;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 h = _Size.xy * 0.5;
                float r = min(_Radius, min(h.x, h.y));
                float2 q = abs(i.p) - (h - r);
                float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;   // signed distance, < 0 inside
                float aa = max(fwidth(d), 1e-6);
                float shape = saturate(0.5 - d / aa);
                float band = saturate(0.5 - (abs(d + _Border * 0.5) - _Border * 0.5) / aa) * step(1e-6, _Border);
                half3 rgb = lerp(_Color.rgb, _BorderColor.rgb, band * _BorderColor.a);
                half a = lerp(_Color.a, max(_Color.a, _BorderColor.a), band) * shape * _Alpha;
                clip(a - 0.004);
                return half4(rgb, a);
            }
            ENDHLSL
        }
    }
}
