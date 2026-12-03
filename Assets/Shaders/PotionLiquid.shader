// Sloshing potion liquid for URP.
//
// The trick: the liquid mesh fills the WHOLE inside of the bottle. This shader throws away every
// pixel above a "surface plane" (_FillPoint + _FillNormal, in world space). LiquidWobble.cs keeps
// that plane level with the world and makes it sway when the bottle moves.
//
// Once the top is cut off you can see into the mesh, i.e. its inside (back) faces. Those are drawn
// in a lighter flat color, so from above they read as the liquid's surface.
Shader "Arcane/PotionLiquid"
{
    Properties
    {
        [MainColor] _BaseColor ("Color", Color) = (1, 0, 0, 1)
        [HDR] _EmissionColor ("Glow", Color) = (0, 0, 0, 0)
        _SurfaceBrightness ("Surface Brightness", Range(0.5, 2)) = 1.35
        _FillPoint ("Surface Point (world, set by script)", Vector) = (0, -1000, 0, 0)
        _FillNormal ("Surface Normal (world, set by script)", Vector) = (0, 1, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off // draw inside faces too: they become the liquid's top surface

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing   // also needed for single-pass stereo rendering in VR
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _EmissionColor;
                float _SurfaceBrightness;
                float4 _FillPoint;
                float4 _FillNormal;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fogFactor : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO // which eye (VR)
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            half4 frag(Varyings input, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                // Above the surface plane? Then this pixel is "air": discard it.
                float height = dot(input.positionWS - _FillPoint.xyz, _FillNormal.xyz);
                clip(-height);

                half3 color;
                if (isFrontFace)
                {
                    // The liquid seen through the glass: lit by the room's light probes (which already
                    // contain the candle lighting) plus its own glow
                    half3 n = normalize(input.normalWS);
                    color = _BaseColor.rgb * SampleSH(n) + _EmissionColor.rgb;
                }
                else
                {
                    // Inside faces = the top surface: one flat, slightly brighter color
                    color = _BaseColor.rgb * _SurfaceBrightness * (SampleSH(half3(0, 1, 0)) + 0.15)
                          + _EmissionColor.rgb * 1.25;
                }

                color = MixFog(color, input.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
