// For things painted ON the sky, like the moon and its glow.
//
// The trick (the same one Unity's skybox uses): every pixel's depth is pushed to the far plane, so
// the object counts as "infinitely far away". Mountains, trees and window frames are always in front
// of it and hide it naturally, and it can never poke out in front of a mountainside.
// It also ignores fog, which would otherwise wash out something that far away.
//
// Glow mode (_Glow = 1) draws a soft, additive round glow on a flat quad instead of a solid color.
Shader "Arcane/SkyObject"
{
    Properties
    {
        [MainColor] _BaseColor ("Color", Color) = (1, 0.97, 0.85, 1)
        [Toggle] _Glow ("Soft Glow (use on a quad)", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 0
    }

    SubShader
    {
        // Drawn after the skybox (which renders between opaque and transparent objects)
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-450" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "SkyObject"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Cull Back
            Blend [_SrcBlend] [_DstBlend]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing   // also needed for single-pass stereo in VR
            #pragma shader_feature_local _GLOW_ON

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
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
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                // Push to the far plane ("infinitely far away")
                #if UNITY_REVERSED_Z
                    o.positionCS.z = o.positionCS.w * 1e-6;
                #else
                    o.positionCS.z = o.positionCS.w * (1.0 - 1e-6);
                #endif
                o.uv = input.uv;
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                #if _GLOW_ON
                    // Round glow: bright in the middle, fading smoothly to nothing at the edge
                    float d = length(input.uv - 0.5) * 2.0;
                    float glow = saturate(1.0 - d);
                    glow *= glow;
                    return half4(_BaseColor.rgb * glow * _BaseColor.a, 1);
                #else
                    return half4(_BaseColor.rgb, 1);
                #endif
            }
            ENDHLSL
        }
    }
}
