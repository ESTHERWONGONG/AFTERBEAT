Shader "MidnightMusicRoom/ContactLetteringGlow"
{
    Properties
    {
        [MainTexture] _MainTex("Transparent lettering",2D)="white"{}
        [HDR] [MainColor] _Tint("Lettering tint",Color)=(1,1,1,1)
        _Emission("Luminous ink",Range(0,3))=1.25
        _Pulse("DSP beat pulse",Range(0,1))=0
        _Sweep("DSP highlight travel",Range(0,1))=1
        _GhostStrength("Afterimage softness",Range(0,1))=0
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest("Depth comparison",Float)=4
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
        Tags {"Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" "PreviewType"="Plane"}
        Stencil {Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask]}
        Cull Off ZWrite Off ZTest [_ZTest]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            Name "ContactLettering"
            Tags {"LightMode"="SRPDefaultUnlit"}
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
            sampler2D _MainTex;
            float4 _MainTex_TexelSize,_Tint,_ClipRect;
            float _Emission,_Pulse,_Sweep,_GhostStrength;
            v2f vert(appdata v)
            {
                v2f o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.local=v.vertex;o.vertex=UnityObjectToClipPos(v.vertex);o.color=v.color*_Tint;o.uv=v.uv;return o;
            }
            float4 frag(v2f i):SV_Target
            {
                float4 ink=tex2D(_MainTex,i.uv);
                // The source contains luminous RGB even where alpha is zero. Premultiply once,
                // after coverage, so neither a navy rectangle nor an orange fog plate can appear.
                float2 edge=min(i.uv,1-i.uv)/max(_MainTex_TexelSize.xy,float2(.00001,.00001));
                float coverage=ink.a*i.color.a*smoothstep(0,2,min(edge.x,edge.y));
                #ifdef UNITY_UI_CLIP_RECT
                    coverage*=UnityGet2DClipping(i.local.xy,_ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                    clip(coverage-.001);
                #endif
                float center=lerp(-.18,1.18,saturate(_Sweep));
                float streak=exp(-pow((i.uv.x+i.uv.y*.10-center)/.085,2));
                float core=smoothstep(.16,.72,ink.a);
                float gain=_Emission*(1+.38*saturate(_Pulse)+.36*streak*core);
                gain*=lerp(1,.70,saturate(_GhostStrength));
                return float4(ink.rgb*i.color.rgb*gain*coverage,coverage);
            }
            ENDCG
        }
    }
}
