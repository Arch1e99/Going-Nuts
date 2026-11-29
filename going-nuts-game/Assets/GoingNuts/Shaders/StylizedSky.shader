// Going Nuts: simple cartoon sky — vertical gradient, warm horizon glow and a soft sun.
Shader "GoingNuts/StylizedSky"
{
    Properties
    {
        _TopColor ("Top", Color) = (0.20, 0.47, 0.90, 1)
        _MidColor ("Middle", Color) = (0.48, 0.75, 0.98, 1)
        _HorizonColor ("Horizon", Color) = (1.00, 0.88, 0.70, 1)
        _BottomColor ("Below horizon", Color) = (0.70, 0.84, 0.97, 1)
        _HorizonSharpness ("Horizon sharpness", Range(1, 30)) = 9
        _HorizonStrength ("Horizon strength", Range(0, 1)) = 0.75
        _SunDir ("Sun direction (to the sun)", Vector) = (0.3, 0.6, -0.7, 0)
        _SunColor ("Sun color", Color) = (1.0, 0.93, 0.75, 1)
        _SunSize ("Sun size", Range(0.0005, 0.05)) = 0.006
        _SunGlow ("Sun glow", Range(0, 2)) = 0.7
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _TopColor, _MidColor, _HorizonColor, _BottomColor, _SunColor;
            float _HorizonSharpness, _HorizonStrength, _SunSize, _SunGlow;
            float4 _SunDir;

            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float y = d.y;

                float3 col = lerp(_MidColor.rgb, _TopColor.rgb, pow(saturate(y), 0.55));
                col = lerp(col, _BottomColor.rgb, saturate(-y * 4.0));

                float h = pow(saturate(1.0 - abs(y)), _HorizonSharpness);
                col = lerp(col, _HorizonColor.rgb, h * _HorizonStrength);

                float3 s = normalize(_SunDir.xyz);
                float sd = saturate(dot(d, s));
                float disc = smoothstep(1.0 - _SunSize, 1.0 - _SunSize * 0.6, sd);
                float glow = pow(sd, 48.0) * _SunGlow + pow(sd, 6.0) * _SunGlow * 0.2;
                col += _SunColor.rgb * (disc * 1.5 + glow);

                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
