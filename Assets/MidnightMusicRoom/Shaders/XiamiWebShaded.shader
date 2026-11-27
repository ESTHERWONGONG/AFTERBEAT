Shader "MidnightMusicRoom/Xiami Web Shaded"
{
 Properties { [MainTexture] _BaseMap("Official Shaded Texture", 2D)="white" {} [MainColor] _BaseColor("Tint", Color)=(1,1,1,1) [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float)=2 [HideInInspector] _SrcBlend("Src Blend",Float)=1 [HideInInspector] _DstBlend("Dst Blend",Float)=0 [HideInInspector] _ZWrite("Z Write",Float)=1 [HideInInspector] _Surface("Surface",Float)=0 [HideInInspector] _SrcBlendAlpha("Src Alpha Blend",Float)=1 [HideInInspector] _DstBlendAlpha("Dst Alpha Blend",Float)=0 }
 SubShader
 {
  Tags {"RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry"}
  Cull [_Cull]
  HLSLINCLUDE
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
  CBUFFER_START(UnityPerMaterial)
   float4 _BaseMap_ST;
   half4 _BaseColor;
  CBUFFER_END
  ENDHLSL
  Pass
  {
   Name "WebShadedForward" Tags {"LightMode"="UniversalForwardOnly"}
   Blend [_SrcBlend] [_DstBlend], [_SrcBlendAlpha] [_DstBlendAlpha]
   ZWrite [_ZWrite] ZTest LEqual
   HLSLPROGRAM
   #pragma target 3.0
   #pragma vertex ForwardVertex
   #pragma fragment ForwardFragment
   #pragma multi_compile_fog
   #pragma multi_compile_instancing
   struct FAttributes {float4 positionOS:POSITION;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct FVaryings {float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;half fog:TEXCOORD1;UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO};
   FVaryings ForwardVertex(FAttributes input){FVaryings o;UNITY_SETUP_INSTANCE_ID(input);UNITY_TRANSFER_INSTANCE_ID(input,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.positionCS=TransformObjectToHClip(input.positionOS.xyz);o.uv=TRANSFORM_TEX(input.uv,_BaseMap);o.fog=ComputeFogFactor(o.positionCS.z);return o;}
   half4 ForwardFragment(FVaryings input):SV_Target{UNITY_SETUP_INSTANCE_ID(input);UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);half4 color=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,input.uv)*_BaseColor;color.rgb=MixFog(color.rgb,input.fog);return half4(color.rgb,_BaseColor.a);}
   ENDHLSL
  }
  Pass
  {
   Name "ShadowCaster" Tags {"LightMode"="ShadowCaster"}
   ZWrite On ZTest LEqual ColorMask 0
   HLSLPROGRAM
   #pragma target 3.0
   #pragma vertex ShadowPassVertex
   #pragma fragment ShadowPassFragment
   #pragma multi_compile_instancing
   #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
   #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
   ENDHLSL
  }
  Pass
  {
   Name "DepthOnly" Tags {"LightMode"="DepthOnly"}
   ZWrite On ColorMask 0
   HLSLPROGRAM
   #pragma target 3.0
   #pragma vertex DepthVertex
   #pragma fragment DepthFragment
   #pragma multi_compile_instancing
   struct DAttributes {float4 positionOS:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct DVaryings {float4 positionCS:SV_POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO};
   DVaryings DepthVertex(DAttributes input){DVaryings o;UNITY_SETUP_INSTANCE_ID(input);UNITY_TRANSFER_INSTANCE_ID(input,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.positionCS=TransformObjectToHClip(input.positionOS.xyz);return o;}
   half4 DepthFragment(DVaryings input):SV_Target{return 0;}
   ENDHLSL
  }
 }
 FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
