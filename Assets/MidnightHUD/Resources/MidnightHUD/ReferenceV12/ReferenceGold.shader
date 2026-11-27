Shader "MidnightHUD/ReferenceGold"
{
 Properties {
  [PerRendererData] _MainTex("Original reference pixels",2D)="white"{}
  _Color("Tint",Color)=(1,1,1,1)
  _CutRect("Exclude baked pips: UV bounds",Vector)=(-1,-1,-1,-1)
  _StencilComp("Stencil Comparison",Float)=8
  _Stencil("Stencil ID",Float)=0
  _StencilOp("Stencil Operation",Float)=0
  _StencilWriteMask("Stencil Write Mask",Float)=255
  _StencilReadMask("Stencil Read Mask",Float)=255
  _ColorMask("Color Mask",Float)=15
  [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip("Alpha clipping",Float)=0
 }
 SubShader {
  Tags {"Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="False"}
  Stencil {Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask]}
  Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
  Blend One OneMinusSrcAlpha
  ColorMask [_ColorMask]
  Pass {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 2.0
   #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
   #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
   #include "UnityCG.cginc"
   #include "UnityUI.cginc"
   struct appdata {float4 vertex:POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct v2f {float4 vertex:SV_POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;float4 local:TEXCOORD1;UNITY_VERTEX_OUTPUT_STEREO};
   sampler2D _MainTex; float4 _Color,_ClipRect,_CutRect;
   v2f vert(appdata v) {v2f o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.local=v.vertex;o.vertex=UnityObjectToClipPos(v.vertex);o.color=v.color*_Color;o.uv=v.uv;return o;}
   float4 frag(v2f i):SV_Target {
    float4 s=tex2D(_MainTex,i.uv);
    float3 ink=s.rgb;
    #ifndef UNITY_COLORSPACE_GAMMA
     ink=LinearToGammaSpace(ink);
    #endif
    // Recover only the warm original ink. Dark blue plate pixels become transparent;
    // no ring is reconstructed, and all curls and fine glow come from the source art.
    float3 bg=float3(18.0/255,21.0/255,29.0/255);
    #ifndef UNITY_COLORSPACE_GAMMA
     bg=GammaToLinearSpace(bg);
    #endif
    float3 pure=saturate((s.rgb-bg)/(1-bg));
    float a=max(pure.r,max(pure.g,pure.b));
    float gate=max(smoothstep(-5.5/255,5.0/255,ink.r-ink.b),smoothstep(92.0/255,172.0/255,min(ink.r,min(ink.g,ink.b))));
    float3 premul=max(s.rgb-bg*(1-a),0);
    float cut=step(_CutRect.x,i.uv.x)*step(_CutRect.y,i.uv.y)*step(i.uv.x,_CutRect.z)*step(i.uv.y,_CutRect.w);
    float coverage=s.a*i.color.a*gate*(1-cut);
    #ifdef UNITY_UI_CLIP_RECT
     coverage*=UnityGet2DClipping(i.local.xy,_ClipRect);
    #endif
    #ifdef UNITY_UI_ALPHACLIP
     clip(a*coverage-.001);
    #endif
    return float4(premul*i.color.rgb*coverage,a*coverage);
   }
   ENDCG
  }
 }
}
