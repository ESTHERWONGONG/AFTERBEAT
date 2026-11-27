Shader "Midnight/ClockyardAirMotes"
{
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+8" }
  Pass
  {
   Tags { "LightMode"="SRPDefaultUnlit" }
   Blend SrcAlpha One
   ZWrite Off
   ZTest LEqual
   Cull Off
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile_fog
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct Attributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
   struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; half fog:TEXCOORD1; };
   Varyings Vert(Attributes v)
   { Varyings o; o.positionCS=TransformObjectToHClip(v.positionOS.xyz); o.uv=v.uv; o.color=v.color; o.fog=ComputeFogFactor(o.positionCS.z); return o; }
   half4 Frag(Varyings i):SV_Target
   {
    float2 p=i.uv*2-1; half falloff=pow(saturate(1-dot(p,p)),2.5);
    return half4(MixFogColor(i.color.rgb,half3(0,0,0),i.fog),i.color.a*falloff);
   }
   ENDHLSL
  }
 }
 Fallback Off
}
