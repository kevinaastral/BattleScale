Shader "BattleScale/MountainRidge"
{
    Properties { _BaseColor ("Distant blue light", Color) = (0.035, 0.16, 0.42, 1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial) float4 _BaseColor; CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 tint : TEXCOORD2; };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS); o.tint = input.color.rgb;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half diffuse = 0.30h + 0.70h * saturate(dot(normalize(i.normalWS), normalize(half3(-0.42h, 0.82h, -0.36h))));
                half heightGlow = saturate((i.positionWS.y + 1.5h) / 40.0h);
                half cameraDistance = distance(_WorldSpaceCameraPos, i.positionWS);
                half haze = smoothstep(115.0h, 310.0h, cameraDistance);
                half3 base = lerp(_BaseColor.rgb * 0.38h, _BaseColor.rgb * (0.85h + 0.7h * heightGlow), saturate(i.tint.b));
                half3 color = lerp(base * diffuse, half3(0.025h, 0.12h, 0.29h), haze * 0.48h);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
