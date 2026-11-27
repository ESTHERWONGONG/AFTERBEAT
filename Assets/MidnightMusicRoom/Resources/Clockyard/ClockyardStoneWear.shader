Shader "Midnight/ClockyardStoneWear"
{
 Properties { _MainTex("Existing Metallic Smoothness",2D)="white"{} }
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" }
  Pass
  {
   ZWrite Off ZTest Always Cull Off
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
   struct Attributes{float4 positionOS:POSITION;float2 uv:TEXCOORD0;};
   struct Varyings{float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;};
   Varyings Vert(Attributes v){Varyings o;o.positionCS=TransformObjectToHClip(v.positionOS.xyz);o.uv=v.uv;return o;}
   half4 Frag(Varyings i):SV_Target
   {
    half4 authored=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);
    // Periodic patches preserve the authored RGB metal channel and original alpha relief.
    // Only roughen some patches; never turn the paving into a uniform mirror or repaint albedo.
    float2 p=i.uv*6.2831853;
    float broad=.5+.5*sin(p.x*3+sin(p.y*2)) * cos(p.y*4+.35*sin(p.x*5));
    float fine=.5+.5*sin(p.x*19+p.y*13)*cos(p.y*17-p.x*7);
    float worn=smoothstep(.22,.78,lerp(broad,fine,.16));
    authored.a*=lerp(.66,.96,worn);
    return authored;
   }
   ENDHLSL
  }
 }
 Fallback Off
}
