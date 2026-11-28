Shader "MidnightMusicRoom/ArchRingSpriteGlow"
{
    Properties
    {
        [PerRendererData] _MainTex("Existing rhythm atlas",2D)="white"{}
        _Tint("Sprite tint",Color)=(1,1,1,1)
        _Glow("Emission",Float)=1
        _StencilComp("Stencil comparison",Float)=8
        _Stencil("Stencil ID",Float)=0
        _StencilOp("Stencil operation",Float)=0
        _StencilWriteMask("Stencil write mask",Float)=255
        _StencilReadMask("Stencil read mask",Float)=255
        _ColorMask("Color mask",Float)=15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip("Alpha clipping",Float)=0
    }
    SubShader
    {
        Tags {"Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" "PreviewType"="Plane"}
        Stencil {Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask]}
        Cull Off ZWrite Off ZTest LEqual
        Blend SrcAlpha One
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            struct appdata {float4 vertex:POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct v2f {float4 vertex:SV_POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;float4 local:TEXCOORD1;UNITY_VERTEX_OUTPUT_STEREO};
            sampler2D _MainTex;float4 _ClipRect;float4 _Tint;float _Glow;
            v2f vert(appdata v){v2f o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.local=v.vertex;o.vertex=UnityObjectToClipPos(v.vertex);o.color=v.color;o.uv=v.uv;return o;}
            float4 frag(v2f i):SV_Target
            {
                float4 ink=tex2D(_MainTex,i.uv);
                // User PNGs contain faint dark extraction residue: luminous ink adds light,
                // while dark remnants never paint a rectangle over the stone.
                float brightness=max(ink.r,max(ink.g,ink.b));
                float coverage=ink.a*i.color.a*_Tint.a*smoothstep(.08,.36,brightness);
                #ifdef UNITY_UI_CLIP_RECT
                    coverage*=UnityGet2DClipping(i.local.xy,_ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                    clip(coverage-.001);
                #endif
                return float4(ink.rgb*i.color.rgb*_Tint.rgb*_Glow,coverage);
            }
            ENDCG
        }
    }
}
