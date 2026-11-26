Shader "Suixingtan/LakeVolume"
{
    Properties
    {
        _Tint ("Tint", Color) = (1,1,1,1)
        _Water ("Water", Float) = 0
        _Cliff ("Cliff", Float) = 0
        _Ice ("Ice", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite On
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            float _Water;
            float _Cliff, _Ice;
            CBUFFER_END

            struct Attributes { float3 position : POSITION; half4 color : COLOR; };
            struct Varyings { float4 position : SV_POSITION; half4 color : COLOR; float2 map : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.position = TransformObjectToHClip(input.position);
                output.map = TransformObjectToWorld(input.position).xy;
                output.color = input.color * _Tint;
                return output;
            }

            float Grain(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 color = input.color;
                float2 p = input.map;
                if (_Water > .5)
                {
                    float bend = sin(p.x * .43 + p.y * .19) + sin(p.x * 1.23 - _Time.y * .52) * .43;
                    float wave = sin(p.y * 5.3 + bend * 1.7 - _Time.y * 1.6);
                    float ribbon = sin(p.x * 1.15 + p.y * .54 - _Time.y)
                        + sin(p.x * 2.3 - p.y * .47) * .47;
                    float crest = smoothstep(.89, 1, wave) * smoothstep(.42, 1.28, ribbon);
                    color.rgb *= .96 + wave * .044;
                    color.rgb += half3(.085, .14, .15) * crest;
                }
                if (_Cliff > .5)
                {
                    float strata = sin(p.y * 5.6 + p.x * .74 + sin(p.x * .82) * 1.2);
                    float grit = Grain(floor(p * float2(5, 13))) - .5;
                    color.rgb *= 1 + strata * .024 + grit * .09;
                }
                if (_Ice > .5)
                {
                    float2 cell = floor(p * float2(3, 5));
                    float frost = Grain(cell);
                    float frostLine = smoothstep(.68, .97, sin(p.y * 8 + sin(p.x * .75) * 1.4)) * frost;
                    color.rgb = lerp(color.rgb, half3(.94, .99, 1), frostLine * .15);
                    color.rgb *= .985 + frost * .033;
                }
                #ifndef UNITY_COLORSPACE_GAMMA
                color.rgb = SRGBToLinear(color.rgb);
                #endif
                return color;
            }
            ENDHLSL
        }
    }
}
