Shader "Custom/PitClearDepth"
{
    SubShader
    {
        Tags { 
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "PitClearDepth"
            Tags { "LightMode" = "UniversalForward" }

            ColorMask 0
            ZTest Always
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half4 frag(Varyings IN, out float outDepth : SV_Depth) : SV_Target
            {
                outDepth = UNITY_RAW_FAR_CLIP_VALUE;
                return 0;
            }
            ENDHLSL
        }
    }
}
