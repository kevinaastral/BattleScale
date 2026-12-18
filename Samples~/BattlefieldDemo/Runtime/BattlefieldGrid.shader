Shader "BattleScale/BattlefieldGrid"
{
    Properties
    {
        _BaseColor ("Midnight Navy", Color) = (0.011765, 0.043137, 0.129412, 1)
        _MinorGridColor ("Minor Grid", Color) = (0.086275, 0.203922, 0.364706, 1)
        _MajorGridColor ("10m Grid", Color) = (0.145098, 0.313725, 0.501961, 1)
        _GridFadeStart ("Fade Start", Float) = 55
        _GridFadeEnd ("Fade End", Float) = 180
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "BattlefieldGrid"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            ZWrite On
            Blend One Zero

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _MinorGridColor;
                float4 _MajorGridColor;
                float _GridFadeStart;
                float _GridFadeEnd;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            float GridCoverage(float2 coordinate)
            {
                float2 cell = abs(frac(coordinate + 0.5) - 0.5);
                float2 pixelWidth = max(fwidth(coordinate), 0.0001);
                float lineDistance = min(cell.x / pixelWidth.x, cell.y / pixelWidth.y);
                return 1.0 - smoothstep(0.35, 1.0, lineDistance);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 worldXZ = input.positionWS.xz;
                if (input.normalWS.y < 0.9)
                    return half4(_BaseColor.rgb, 1.0);
                float minor = GridCoverage(worldXZ);
                float major = GridCoverage(worldXZ / 10.0);
                float distanceToCamera = distance(_WorldSpaceCameraPos, input.positionWS);
                float fade = 1.0 - smoothstep(_GridFadeStart, max(_GridFadeStart + 0.01, _GridFadeEnd), distanceToCamera);
                half3 color = lerp(_BaseColor.rgb, _MinorGridColor.rgb, minor * 0.23 * fade);
                color = lerp(color, _MajorGridColor.rgb, major * 0.55 * fade);
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
