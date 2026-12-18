Shader "BattleScale/TeamLowPoly"
{
    Properties
    {
        _BaseColor ("Team Body", Color) = (0.086, 0.522, 1, 1)
        _AccentColor ("Team Highlight", Color) = (0.51, 0.792, 1, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "TeamLowPoly"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _AccentColor;
            CBUFFER_END

            UNITY_INSTANCING_BUFFER_START(Combat)
                UNITY_DEFINE_INSTANCED_PROP(float, _Strike)
            UNITY_INSTANCING_BUFFER_END(Combat)

            float2 RotateJoint(float2 v, float angle)
            {
                float s, c;
                sincos(angle, s, c);
                return float2(c * v.x - s * v.y, s * v.x + c * v.y);
            }

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 part : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float accent : TEXCOORD1;
                float flagMask : TEXCOORD2;
                float3 tint : TEXCOORD3;
                float partMode : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                float3 animatedPosition = input.positionOS.xyz;
                float strike = UNITY_ACCESS_INSTANCED_PROP(Combat, _Strike);
                float3 normal = input.normalOS;
                if (strike > 0)
                {
                    float joint = input.uv.y;
                    float2 shoulder = float2(0.86, 0.0);
                    float2 grip = float2(0.38, 0.09);
                    float arm = -1.52 * strike;
                    if (joint > 1.5)
                    {
                        float swing = (joint > 2.5 ? 1.92 : 1.48) * strike;
                        animatedPosition.yz = shoulder + RotateJoint(grip - shoulder, arm)
                            + RotateJoint(animatedPosition.yz - grip, swing);
                        normal.yz = RotateJoint(normal.yz, swing);
                        if (joint > 2.5)
                            animatedPosition.x -= max(0, input.positionOS.y - 0.48) * strike * 0.86;
                        else
                            animatedPosition.x -= max(0, input.positionOS.y - 0.38) * strike * 0.22;
                    }
                    else if (joint > 0.5)
                    {
                        animatedPosition.yz = shoulder + RotateJoint(animatedPosition.yz - shoulder, arm);
                        normal.yz = RotateJoint(normal.yz, arm);
                    }
                    animatedPosition.z += 0.19 * strike * saturate((animatedPosition.y - 0.22) * 1.5);
                }
                float flagWave = sin(_Time.y * 2.1 + input.positionOS.y * 2.4 + input.positionOS.x * 1.8);
                animatedPosition.z += flagWave * max(0.0, input.positionOS.x) * input.uv.x * 0.16;
                float crowdPhase = _Time.y * 5.4 + unity_ObjectToWorld._m03 * 0.7 + unity_ObjectToWorld._m23 * 0.37;
                animatedPosition.y += sin(crowdPhase) * input.color.g * 0.018;
                output.positionCS = TransformObjectToHClip(animatedPosition);
                output.normalWS = TransformObjectToWorldNormal(normal);
                output.accent = input.color.a;
                output.flagMask = input.uv.x;
                output.tint = dot(input.color.rgb, 1.0) > 0.001 ? input.color.rgb : 1.0;
                output.partMode = input.part.y;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half3 teamColor = lerp(_BaseColor.rgb, _AccentColor.rgb, saturate(input.accent));
                half3 steel = half3(0.54h, 0.69h, 0.86h) * (0.78h + 0.22h * input.tint);
                half3 joint = half3(0.035h, 0.075h, 0.15h) * input.tint;
                half3 albedo = input.partMode > 1.5h ? steel :
                    input.partMode > 0.5h ? joint : teamColor * input.tint;
                half3 normal = normalize(input.normalWS);
                half diffuse = saturate(dot(normal, normalize(half3(-0.42h, 0.78h, -0.46h))));
                half rim = pow(1.0h - saturate(dot(normal, normalize(half3(0.15h, 0.25h, 1.0h)))), 3.0h);
                half light = 0.24h + 0.76h * diffuse;
                albedo += (input.partMode > 1.5h ? half3(0.42h, 0.73h, 1.0h) : _AccentColor.rgb) * rim * 0.16h;
                return half4(albedo * light, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
