Shader "DesktopWindowPrototype/Premultiplied Transparent"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Depth test", Float) = 4
    }
    SubShader
    {
        // No RenderPipeline tag: this small unlit shader supports Built-in and URP.
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
        Cull Off
        ZWrite Off
        // Object material uses LEqual; the small overlay Canvas material explicitly uses Always.
        ZTest [_ZTest]
        // Source RGB is premultiplied in the fragment shader. The same source-over equation
        // preserves alpha: Aout = Asrc + Adst * (1 - Asrc), unlike SrcAlpha alpha blending.
        Blend One OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct Output { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            sampler2D _MainTex;
            fixed4 _Color;
            // CanvasRenderer supplies this addition for Alpha8 font atlases; zero for sprites/particles.
            fixed4 _TextureSampleAdd;
            Output Vert(Input input)
            {
                Output output;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                output.color = input.color * _Color;
                return output;
            }
            fixed4 Frag(Output input) : SV_Target
            {
                fixed4 color = (tex2D(_MainTex, input.uv) + _TextureSampleAdd) * input.color;
                color.rgb *= color.a;
                return color;
            }
            ENDCG
        }
    }
    Fallback Off
}
