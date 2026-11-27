Shader "MidnightMusicRoom/HeavyKickGroundRing"
{
    Properties
    {
        _Charge("Filled quarters, gained quarter, gain flash, release",Vector)=(0,-1,0,0)
        _Rhythm("Beat pulse, winding, powered, phase",Vector)=(0,0,0,0)
    }
    SubShader
    {
        Tags {"RenderType"="Transparent" "Queue"="Transparent+1" "RenderPipeline"="UniversalPipeline"}
        Pass
        {
            Name "FourFineGoldArcs"
            Tags {"LightMode"="SRPDefaultUnlit"}
            ZWrite Off ZTest LEqual Cull Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes {float4 positionOS:POSITION;float2 uv:TEXCOORD0;};
            struct Varyings {float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;};
            CBUFFER_START(UnityPerMaterial)
                float4 _Charge;
                float4 _Rhythm;
            CBUFFER_END
            Varyings Vert(Attributes i){Varyings o;o.positionCS=TransformObjectToHClip(i.positionOS.xyz);o.uv=i.uv;return o;}
            // Integrate a narrow luminous ink stroke across the footprint of a perspective pixel.
            float filament(float d,float width,float pixel)
            {
                float blur=sqrt(width*width+pixel*pixel*.27);
                return exp(-d*d/(blur*blur))*width/blur;
            }
            float hash(float n){return frac(sin(n*78.27+19.41)*28463.71);}
            half4 Frag(Varyings i):SV_Target
            {
                float2 p=(i.uv-.5)*2;
                float r=length(p), aa=clamp(fwidth(r),.0015,.06);
                float angle=frac(atan2(p.x,p.y)/TWO_PI+1);
                float q=angle*4, count=clamp(_Charge.x,0,4);
                float filled=count>=3.99 ? 1 : 1-smoothstep(count-.009,count+.009,q);
                if (count<.01) filled=0;
                float newArc=(1-step(.5,abs(floor(q)-_Charge.y)))*_Charge.z;
                float fine=filament(r-.843,.0065,aa);
                float inner=filament(r-.811,.0042,aa);
                float spread=exp(-abs(r-.837)*58)*(.14+.04*_Rhythm.x);
                float glint=exp(-pow((frac(angle-.73*_Rhythm.y+.5)-.5)*14,2));
                float beat=.83+.12*_Rhythm.x+.12*_Rhythm.y+.10*glint+.17*newArc+.15*_Charge.w;
                float cardinal=floor(q+.5);
                float aligned=cardinal*PI*.5;
                float s,c;sincos(aligned,s,c);
                float2 axis=float2(s,c);
                float2 local=float2(dot(p,float2(axis.y,-axis.x)),dot(p,axis)-.828);
                float2 st=abs(local);
                float ray=(filament(st.x,.008,aa)*saturate(1-st.y/.080)
                         +filament(st.y,.007,aa)*saturate(1-st.x/.068));
                float star=saturate(ray+filament(length(local),.013,aa));
                float litStar=step(.5,count)*max(1-step(.5,min(cardinal,4-cardinal)),step(cardinal-.01,count));
                // Very sparse motes sit just beyond the active thread, separate from the transparent centre.
                float id=floor(angle*43);
                float ax=(frac(angle*43)-hash(id))*.125;
                float ay=r-(.867+.062*hash(id+37));
                float mote=filament(length(float2(ax,ay)),.0037,aa)*step(.68,hash(id+75))*filled;
                float dim=(fine*.40+inner*.22+star*.32)*(1-filled);
                float core=(fine*1.43+inner*.69)*filled*beat;
                float node=star*(.22+1.26*litStar);
                float halo=filled*spread+star*.065*litStar;
                float alpha=saturate(dim*.58+core*.83+node*.88+halo+.60*mote);
                half3 rgb=half3(.49,.34,.19)*dim+half3(1.62,1.06,.51)*(core+.67*mote)+
                    half3(2.05,1.65,.95)*node+half3(.93,.55,.22)*halo;
                return half4(rgb,alpha);
            }
            ENDHLSL
        }
    }
}
