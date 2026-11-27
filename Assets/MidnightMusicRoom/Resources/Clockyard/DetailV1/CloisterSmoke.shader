Shader "Midnight/CloisterSoftSmoke"
{
    Properties { _BaseColor("Tint",Color)=(0.45,0.49,0.54,0.30) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            CBUFFER_END
            struct Attributes{float4 positionOS:POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;};
            struct Varyings{float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;};
            Varyings vert(Attributes i){Varyings o;o.positionCS=TransformObjectToHClip(i.positionOS.xyz);o.uv=i.uv;o.color=i.color*_BaseColor;return o;}
            half4 frag(Varyings i):SV_Target
            {
                float2 p=i.uv*2-1;float d=dot(p,p);
                float wisps=.72+.18*sin(p.x*8+p.y*5)+.10*sin(p.y*14-p.x*3);
                float alpha=saturate(exp(-d*3.8)-.023)*saturate(wisps);
                return half4(i.color.rgb,i.color.a*alpha);
            }
            ENDHLSL
        }
    }
}
