Shader "MidnightMusicRoom/Xiami Soft Lit"
{
    Properties
    {
        [MainTexture] _BaseMap("Neutral albedo (sRGB, not shaded preview)", 2D) = "white" {}
        [MainColor] _BaseColor("Albedo tint / camera-fade alpha", Color) = (1,1,1,1)
        [Normal] _BumpMap("Original tangent-space normal", 2D) = "bump" {}
        _BumpScale("Normal strength", Range(0,1.5)) = 0.6
        _RoughnessMap("Original roughness R (linear)", 2D) = "gray" {}
        _RoughnessInfluence("Roughness texture influence", Range(0,1)) = 0.35
        _MetallicMap("Original metallic R (linear)", 2D) = "black" {}
        _MetallicScale("Metallic scale", Range(0,1)) = 1
        _OcclusionMap("Optional ambient occlusion R (linear)", 2D) = "white" {}
        _OcclusionStrength("Ambient occlusion strength", Range(0,1)) = 0.45
        _MaterialMask("Linear RGBA: skin / hair / leather / eye; remainder cloth", 2D) = "black" {}
        [Enum(Texture,0,VertexColor,1)] _MaskSource("Region source", Float) = 0
        [Toggle] _DebugMaterialMask("DEBUG region colors (runtime QA only)", Float) = 0
        _RegionRoughness("Roughness: skin / hair / leather / eye", Vector) = (0.62,0.50,0.52,0.24)
        _ClothRoughness("Cloth roughness", Range(0.25,1)) = 0.78
        _RegionSpecular("Specular: skin / hair / leather / eye", Vector) = (0.25,0.38,0.48,0.80)
        _ClothSpecular("Cloth specular weight", Range(0,1)) = 0.10
        _RegionNormal("Normal: skin / hair / leather / eye", Vector) = (0.35,0.60,0.80,0.20)
        _ClothNormal("Cloth normal weight", Range(0,1)) = 0.85
        _RegionWrap("Diffuse wrap: skin / hair / leather / eye", Vector) = (0.36,0.20,0.10,0.06)
        _ClothWrap("Cloth diffuse wrap", Range(0,0.5)) = 0.12
        _DiffuseSoftness("Terminator softness", Range(0,1)) = 0.35
        _SpecularGain("Direct specular gain", Range(0,2)) = 0.80
        _SkinScatter("Small skin back-light contribution", Range(0,0.3)) = 0.08
        _SkinScatterColor("Skin scatter color", Color) = (1,0.65,0.45,1)
        _AmbientGain("World ambient gain", Range(0,8)) = 1.25
        _AmbientResponse("Ambient response: 1 linear / lower lifts dark environment", Range(0.45,1)) = 1
        _AmbientColorSaturation("Ambient color saturation", Range(0,1)) = 1
        _AmbientFloor("Optional bounded ambient floor (0 = scene only)", Range(0,0.08)) = 0
        _TrilightBlend("Environment source: 0 SH / 1 scene trilight", Range(0,1)) = 0.65
        _EnvironmentReflection("Reflection probe contribution", Range(0,1)) = 0.45
        _ReceiveShadowStrength("Received shadow contrast (PCF still applies)", Range(0,1)) = 0.88
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
        [Toggle] _AlphaClip("Alpha clip", Float) = 0
        _Cutoff("Alpha cutoff", Range(0,1)) = 0.5
        [HideInInspector] _Surface("Surface", Float) = 0
        [HideInInspector] _SrcBlend("Src Blend", Float) = 1
        [HideInInspector] _DstBlend("Dst Blend", Float) = 0
        [HideInInspector] _SrcBlendAlpha("Src Alpha Blend", Float) = 1
        [HideInInspector] _DstBlendAlpha("Dst Alpha Blend", Float) = 0
        [HideInInspector] _ZWrite("Z Write", Float) = 1
        [HideInInspector] _QueueOffset("Queue offset", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        LOD 300
        Cull [_Cull]
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        TEXTURE2D(_RoughnessMap); SAMPLER(sampler_RoughnessMap);
        TEXTURE2D(_MetallicMap); SAMPLER(sampler_MetallicMap);
        TEXTURE2D(_OcclusionMap); SAMPLER(sampler_OcclusionMap);
        TEXTURE2D(_MaterialMask); SAMPLER(sampler_MaterialMask);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _RegionRoughness, _RegionSpecular, _RegionNormal, _RegionWrap;
            half4 _SkinScatterColor;
            half _BumpScale, _RoughnessInfluence, _MetallicScale, _OcclusionStrength;
            half _MaskSource, _DebugMaterialMask, _ClothRoughness, _ClothSpecular, _ClothNormal, _ClothWrap;
            half _DiffuseSoftness, _SpecularGain, _SkinScatter, _AmbientGain, _AmbientFloor, _TrilightBlend;
            half _AmbientResponse, _AmbientColorSaturation;
            half _EnvironmentReflection, _ReceiveShadowStrength;
            half _AlphaClip, _Cutoff, _Surface, _Cull;
            half _SrcBlend, _DstBlend, _SrcBlendAlpha, _DstBlendAlpha, _ZWrite, _QueueOffset;
        CBUFFER_END

        struct XiamiAttributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 tangentOS : TANGENT;
            float2 uv : TEXCOORD0;
            half4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct XiamiVaryings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
            float3 positionWS : TEXCOORD1;
            half3 normalWS : TEXCOORD2;
            half4 tangentWS : TEXCOORD3;
            half4 regionColor : TEXCOORD4;
            half fogFactor : TEXCOORD5;
            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };
        XiamiVaryings XiamiVertex(XiamiAttributes input)
        {
            XiamiVaryings output = (XiamiVaryings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
            output.positionCS = position.positionCS;
            output.positionWS = position.positionWS;
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            float3 tangent = TransformObjectToWorldDir(input.tangentOS.xyz, false);
            // Normal mapping still requires correct imported/recalculated tangents. This branch
            // only prevents NaNs on an accidentally tangent-less diagnostic mesh.
            if (dot(tangent, tangent) < 0.000001)
            {
                float3 axis = abs(output.normalWS.y) < 0.99 ? float3(0,1,0) : float3(1,0,0);
                tangent = cross(axis, output.normalWS);
            }
            tangent = SafeNormalize(tangent - output.normalWS * dot(tangent, output.normalWS));
            half tangentSign = (input.tangentOS.w < 0 ? -1 : 1) * GetOddNegativeScale();
            output.tangentWS = half4(tangent, tangentSign);
            output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
            output.regionColor = input.color;
            output.fogFactor = ComputeFogFactor(position.positionCS.z);
            return output;
        }
        half4 XiamiRegion(float2 uv, half4 vertexColor, out half cloth)
        {
            half4 weights = saturate(_MaskSource > 0.5 ? vertexColor : SAMPLE_TEXTURE2D(_MaterialMask, sampler_MaterialMask, uv));
            half total = dot(weights, half4(1,1,1,1));
            weights /= max(1.0h, total);
            cloth = saturate(1.0h - total);
            return weights;
        }
        half3 XiamiNormal(XiamiVaryings input, half4 regions, half cloth)
        {
            half strength = _BumpScale * (dot(regions, _RegionNormal) + cloth * _ClothNormal);
            half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), strength);
            half3 baseNormal = SafeNormalize(input.normalWS);
            half3 tangent = SafeNormalize(input.tangentWS.xyz);
            half3 bitangent = input.tangentWS.w * cross(baseNormal, tangent);
            return NormalizeNormalPerPixel(TransformTangentToWorld(normalTS, half3x3(tangent, bitangent, baseNormal)));
        }
        void XiamiClip(half alpha)
        {
            if (_AlphaClip > 0.5) clip(alpha - _Cutoff);
        }
        half3 XiamiAmbient(half3 normalWS)
        {
            half3 probe = max(0, SampleSH(normalWS));
            // These are scene RenderSettings colors, not an emissive material floor or a camera light.
            half vertical = saturate(abs(normalWS.y));
            half3 pole = normalWS.y >= 0 ? unity_AmbientSky.rgb : unity_AmbientGround.rgb;
            half3 trilight = lerp(unity_AmbientEquator.rgb, pole, vertical);
            half3 environment = max(0, lerp(probe, trilight, _TrilightBlend));
            half luminance = dot(environment, half3(0.2126h, 0.7152h, 0.0722h));
            environment = lerp(luminance.xxx, environment, saturate(_AmbientColorSaturation));
            // An explicitly artistic, material-local dark-response curve. It is not an sRGB
            // conversion, does not alter scene exposure, and preserves exactly black ambient.
            half response = clamp(_AmbientResponse, 0.45h, 1.0h);
            half3 ambient = pow(abs(environment), response) * clamp(_AmbientGain, 0.0h, 8.0h);
            // Optional non-physical readability floor is separate, bounded, and OFF by default.
            return max(ambient, min(_AmbientFloor, 0.08h));
        }
        half3 XiamiDirect(Light light, half3 normalWS, half3 viewWS, half3 albedo,
                          half metallic, half roughness, half specularWeight, half wrap, half skin)
        {
            half nl = dot(normalWS, light.direction);
            half diffuse = saturate((nl + wrap) / (1.0h + wrap));
            diffuse = lerp(diffuse, smoothstep(0.0h, 1.0h, diffuse), _DiffuseSoftness);
            half shadow = lerp(1.0h, light.shadowAttenuation, _ReceiveShadowStrength);
            #if defined(_RECEIVE_SHADOWS_OFF)
                shadow = 1;
            #endif
            float attenuation = light.distanceAttenuation * shadow;
            half3 halfVector = SafeNormalize(light.direction + viewWS);
            half nh = saturate(dot(normalWS, halfVector));
            // A roughness-driven wide lobe, intentionally bounded for a soft BJD finish.
            half exponent = exp2(1.0h + 9.0h * (1.0h - roughness));
            half lobe = pow(nh, exponent) * (exponent + 2.0h) * 0.125h;
            half3 f0 = lerp(half3(0.04h,0.04h,0.04h), albedo, metallic);
            half3 specular = f0 * lobe * specularWeight * _SpecularGain;
            specular /= 1.0h + specular * 0.5h;
            specular *= saturate(nl);
            half backScatter = pow(saturate(-nl), 2.0h) * skin * _SkinScatter;
            half3 diffuseColor = albedo * ((1.0h - metallic) * diffuse + _SkinScatterColor.rgb * backScatter);
            return (diffuseColor + specular) * light.color * attenuation;
        }
        half4 XiamiFragment(XiamiVaryings input) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
            XiamiClip(baseSample.a);
            half cloth;
            half4 regions = XiamiRegion(input.uv, input.regionColor, cloth);
            if (_DebugMaterialMask > 0.5)
                return half4(regions.rgb + regions.a * half3(0,1,1) + cloth * half3(0.16h,0.16h,0.16h), baseSample.a);
            half3 normalWS = XiamiNormal(input, regions, cloth);
            half3 viewWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
            half profileRoughness = dot(regions, _RegionRoughness) + cloth * _ClothRoughness;
            half roughTexture = SAMPLE_TEXTURE2D(_RoughnessMap, sampler_RoughnessMap, input.uv).r;
            half roughness = clamp(lerp(profileRoughness, roughTexture, _RoughnessInfluence * (1.0h - regions.a * 0.75h)), 0.18h, 0.95h);
            half metallic = saturate(SAMPLE_TEXTURE2D(_MetallicMap, sampler_MetallicMap, input.uv).r * _MetallicScale);
            half ao = lerp(1.0h, SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, input.uv).r, _OcclusionStrength);
            half specularWeight = dot(regions, _RegionSpecular) + cloth * _ClothSpecular;
            half wrap = dot(regions, _RegionWrap) + cloth * _ClothWrap;
            InputData inputData = (InputData)0;
            inputData.positionWS = input.positionWS;
            inputData.normalWS = normalWS;
            inputData.viewDirectionWS = viewWS;
            inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
            #if defined(_MAIN_LIGHT_SHADOWS_SCREEN) && !defined(_SURFACE_TYPE_TRANSPARENT)
                inputData.shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.positionWS));
            #else
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
            #endif
            half4 shadowMask = unity_ProbesOcclusion;
            half3 color = baseSample.rgb * (1.0h - metallic) * XiamiAmbient(normalWS) * ao;
            Light mainLight = GetMainLight(inputData.shadowCoord, input.positionWS, shadowMask);
            uint meshRenderingLayers = GetMeshRenderingLayer();
            #if defined(_LIGHT_LAYERS)
                if (IsMatchingLightLayer(mainLight.layerMask, meshRenderingLayers))
            #endif
            color += XiamiDirect(mainLight, normalWS, viewWS, baseSample.rgb, metallic, roughness, specularWeight, wrap, regions.r);
            #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
                uint pixelLightCount = GetAdditionalLightsCount();
                #if USE_CLUSTER_LIGHT_LOOP
                    [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); ++lightIndex)
                    {
                        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
                        Light light = GetAdditionalLight(lightIndex, input.positionWS, shadowMask);
                        #if defined(_LIGHT_LAYERS)
                            if (IsMatchingLightLayer(light.layerMask, meshRenderingLayers))
                        #endif
                        color += XiamiDirect(light, normalWS, viewWS, baseSample.rgb, metallic, roughness, specularWeight, wrap, regions.r);
                    }
                #endif
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light light = GetAdditionalLight(lightIndex, input.positionWS, shadowMask);
                    #if defined(_LIGHT_LAYERS)
                        if (IsMatchingLightLayer(light.layerMask, meshRenderingLayers))
                    #endif
                    color += XiamiDirect(light, normalWS, viewWS, baseSample.rgb, metallic, roughness, specularWeight, wrap, regions.r);
                LIGHT_LOOP_END
            #endif
            half3 reflectWS = reflect(-viewWS, normalWS);
            half3 reflection = GlossyEnvironmentReflection(reflectWS, input.positionWS, roughness, ao, inputData.normalizedScreenSpaceUV);
            half fresnel = pow(1.0h - saturate(dot(normalWS, viewWS)), 5.0h);
            half3 reflectance = lerp(half3(0.04h,0.04h,0.04h), baseSample.rgb, metallic);
            reflectance = lerp(reflectance, half3(0.3h,0.3h,0.3h), fresnel);
            color += reflection * reflectance * specularWeight * _EnvironmentReflection;
            color = MixFog(color, input.fogFactor);
            return half4(color, baseSample.a);
        }
        half4 XiamiDepthFragment(XiamiVaryings input) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            XiamiClip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * _BaseColor.a);
            return 0;
        }
        void XiamiDepthNormalsFragment(XiamiVaryings input, out half4 normalOutput : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint renderingLayers : SV_Target1
            #endif
        )
        {
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            XiamiClip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * _BaseColor.a);
            half cloth;
            half4 regions = XiamiRegion(input.uv, input.regionColor, cloth);
            float3 normalWS = XiamiNormal(input, regions, cloth);
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 oct = PackNormalOctQuadEncode(normalWS);
                normalOutput = half4(PackFloat2To888(saturate(oct * 0.5 + 0.5)), 0);
            #else
                normalOutput = half4(normalWS, 0);
            #endif
            #ifdef _WRITE_RENDERING_LAYERS
                renderingLayers = EncodeMeshRenderingLayer();
            #endif
        }
        float3 _LightDirection;
        float3 _LightPosition;
        XiamiVaryings XiamiShadowVertex(XiamiAttributes input)
        {
            XiamiVaryings output = (XiamiVaryings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
            float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 directionWS = normalize(_LightPosition - positionWS);
            #else
                float3 directionWS = _LightDirection;
            #endif
            output.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, directionWS)));
            output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
            return output;
        }
        ENDHLSL

        Pass
        {
            Name "XiamiSoftForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend [_SrcBlend] [_DstBlend], [_SrcBlendAlpha] [_DstBlendAlpha]
            ZWrite [_ZWrite]
            ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex XiamiVertex
            #pragma fragment XiamiFragment
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ REFLECTION_PROBE_ROTATION
            // Near-camera fading enables this variant at runtime; retain it in Player builds.
            #pragma multi_compile_local_fragment _ _SURFACE_TYPE_TRANSPARENT
            #pragma shader_feature_local_fragment _RECEIVE_SHADOWS_OFF
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex XiamiShadowVertex
            #pragma fragment XiamiDepthFragment
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ZTest LEqual ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex XiamiVertex
            #pragma fragment XiamiDepthFragment
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode"="DepthNormalsOnly" }
            ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex XiamiVertex
            #pragma fragment XiamiDepthNormalsFragment
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
