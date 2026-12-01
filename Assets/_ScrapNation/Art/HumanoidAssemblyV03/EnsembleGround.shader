Shader "Scrap Nation/Ensemble ground"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        [HideInInspector] _RendererColor ("Renderer color", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        _Color ("Color", Color) = (1,1,1,1)
        _Intensity ("Muted environment", Range(0,1)) = 0.5
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off Lighting Off ZWrite Off Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex SpriteVert
            #pragma fragment Ground
            #include "UnitySprites.cginc"
            float _Intensity;
            fixed4 Ground(v2f input) : SV_Target
            {
                fixed4 pixel = SampleSpriteTexture(input.texcoord) * input.color;
                float value = dot(pixel.rgb, float3(.2126,.7152,.0722));
                float3 muted = lerp(float3(.15,.18,.20), lerp(value.xxx, pixel.rgb, .52), .57);
                pixel.rgb = lerp(pixel.rgb, muted, saturate(_Intensity));
                pixel.rgb *= pixel.a;
                return pixel;
            }
            ENDCG
        }
    }
}
