// The tutorial shade in Shape mode: a full-screen UI image whose darkness is cut where the shape mask is lit. The mask
// is sampled in screen space; _Spread widens it by a few texels and _Softness fades its edge.
Shader "Hidden/UnityArchitect/Tutorial/ShapeShade"
{
    Properties
    {
        [PerRendererData] _MainTex ("Mask", 2D) = "black" {}
        _Color ("Shade", Color) = (0, 0, 0, 0.7)
        _Spread ("Spread (texels)", Float) = 2
        _Softness ("Softness", Range(0.01, 1)) = 0.35
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "CanUseSpriteAtlas" = "False" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            float _Spread;
            float _Softness;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            v2f vert(appdata input)
            {
                v2f output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            fixed4 frag(v2f input) : SV_Target
            {
                float2 step = _MainTex_TexelSize.xy * _Spread;
                fixed lit = tex2D(_MainTex, input.uv).a;
                lit = max(lit, tex2D(_MainTex, input.uv + float2(step.x, 0)).a);
                lit = max(lit, tex2D(_MainTex, input.uv - float2(step.x, 0)).a);
                lit = max(lit, tex2D(_MainTex, input.uv + float2(0, step.y)).a);
                lit = max(lit, tex2D(_MainTex, input.uv - float2(0, step.y)).a);
                lit = max(lit, tex2D(_MainTex, input.uv + step).a);
                lit = max(lit, tex2D(_MainTex, input.uv - step).a);
                lit = max(lit, tex2D(_MainTex, input.uv + float2(step.x, -step.y)).a);
                lit = max(lit, tex2D(_MainTex, input.uv + float2(-step.x, step.y)).a);
                fixed cut = smoothstep(0, _Softness, lit);
                fixed4 color = _Color * input.color;
                color.a *= 1 - cut;
                return color;
            }
            ENDCG
        }
    }
}
