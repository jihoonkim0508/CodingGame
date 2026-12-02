// 시안 only (2026-12-02, the map build drawn as a hologram): the CC0 Basic Hologram with a height it is built up to
// (_BuildTop, world y): nothing above it, a solid line just under it. In an Editor folder, so in no build.
Shader "Hidden/CodingGame/Mockup/MapBuildHologramScan"
{
    Properties
    {
        [Header(PBR Properties)] [Space(10)]
        [HDR] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        _BaseTexture("Base Texture", 2D) = "white" {}
        
        [NoScaleOffset] [Normal] _NormalTexture("Normal Texture", 2D) = "bump" {}
        _NormalStrength("Normal Strength", Range(0.0, 2.0)) = 1.0

        [NoScaleOffset] _MetallicMap("Metallic Map", 2D) = "white" {}
        _Metallic("Metallic", Range(0.0, 1.0)) = 0.0

        [NoScaleOffset] _SmoothnessMap("Smoothness Map", 2D) = "white" {}
        _Smoothness("Smoothness", Range(0.0, 1.0)) = 0.5
        [ToggleUI] _ConvertRoughToSmooth("Convert Rough to Smooth", Int) = 0
        
        [NoScaleOffset] _OcclusionMap("Occlusion Map", 2D) = "white" {}
        _OcclusionStrength("Occlusion Strength", Range(0.0, 1.0)) = 1.0
        
        [Header(Hologram)] [Space(10)]
        _FresnelPower("Fresnel Power", Range(0.0, 20.0)) = 1.0
        _ScanlineWidth("Scanline Width", Range(0.0, 1.0)) = 0.5
        _ScanlineDensity("Scanline Density", Range(0.0, 1000.0)) = 200.0
        _ScanlineScrollSpeed("Scanline Scroll Speed", Range(0.0, 0.2)) = 0.01
        _ScanlineStrength("Scanline Strength", Range(0.0, 1.0)) = 0.5
        [ToggleUI] _UseScreenPosition("Use Screen Position", Int) = 0
        _BuildTop("Built up to (world y)", Float) = 1000
        // CodingGame (2026-11-30): Always on the placement hologram, so no desk prop hides the robot being placed.
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest("Depth Test", Float) = 4
    }
    SubShader
    {
        HLSLINCLUDE
        
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4 _BaseTexture_ST;
            float _NormalStrength;
            float _Metallic;
            float3 _SpecularColor;
            float _Smoothness;
            bool _ConvertRoughToSmooth;
            float _HeightMapStrength;
            float _OcclusionStrength;
            float _FresnelPower;
            float _ScanlineWidth;
            float _ScanlineDensity;
            float _ScanlineScrollSpeed;
            float _ScanlineStrength;
            bool _UseScreenPosition;
            float _BuildTop;
        CBUFFER_END
        
        ENDHLSL

        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
        }

        Pass
        {
            Tags
            {
                "LightMode" = "UniversalForward"
            }
            
            Blend SrcAlpha OneMinusSrcAlpha
            ZTest [_ZTest]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
			#pragma multi_compile _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DYNAMICLIGHTMAP_ON
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_BaseTexture);
            SAMPLER(sampler_BaseTexture);
            
            TEXTURE2D(_NormalTexture);
            SAMPLER(sampler_NormalTexture);
            
            TEXTURE2D(_MetallicMap);
            SAMPLER(sampler_MetallicMap);

            TEXTURE2D(_SmoothnessMap);
            SAMPLER(sampler_SmoothnessMap);
            
            TEXTURE2D(_OcclusionMap);
            SAMPLER(sampler_OcclusionMap);

            struct appdata
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                float2 staticLightmapUV   : TEXCOORD1;
                float2 dynamicLightmapUV : TEXCOORD2;
            };

            struct v2f
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float4 positionSS : TEXCOORD3;
                float3 viewWS : TEXCOORD4;
                float4 tangentWS : TEXCOORD5;
                float fogFactor : TEXCOORD6;
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 7);
#ifdef DYNAMICLIGHTMAP_ON
                float2 dynamicLightmapUV : TEXCOORD8;
#endif
                
            };

            v2f vert(appdata v)
            {
                v2f o = (v2f)0;

                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = TRANSFORM_TEX(v.uv, _BaseTexture);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionSS = ComputeScreenPos(o.positionCS);
                o.viewWS = GetWorldSpaceViewDir(o.positionWS);
                o.tangentWS = float4(TransformObjectToWorldDir(v.tangentOS.xyz), v.tangentOS.w);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                
                OUTPUT_LIGHTMAP_UV(v.staticLightmapUV, unity_LightmapST, o.staticLightmapUV);
                
#ifdef DYNAMICLIGHTMAP_ON
                o.dynamicLightmapUV = v.dynamicLightmapUV.xy * unity_DynamicLightmapST.xy + unity_DynamicLightmapST.zw;
#endif

                return o;
            }
            
            void InitializeBakedGIData(v2f input, inout InputData inputData)
            {
                #if defined(DYNAMICLIGHTMAP_ON)
                inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.dynamicLightmapUV, input.vertexSH, inputData.normalWS);
                inputData.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
                #elif !defined(LIGHTMAP_ON) && (defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2))
                inputData.bakedGI = SAMPLE_GI(input.vertexSH,
                    GetAbsolutePositionWS(inputData.positionWS),
                    inputData.normalWS,
                    inputData.viewDirectionWS,
                    input.positionCS.xy,
                    input.probeOcclusion,
                    inputData.shadowMask);
                #else
                inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.vertexSH, inputData.normalWS);
                inputData.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
                #endif
            }

            float4 frag(v2f i, float facing: VFACE) : SV_TARGET
            {
                // Normalize vectors.
                float3 normalWS = NormalizeNormalPerVertex(facing > 0 ? i.normalWS : -i.normalWS);
                float3 tangentWS = NormalizeNormalPerVertex(facing > 0 ? i.tangentWS.xyz : -i.tangentWS.xyz);
                float3 viewDirWS = normalize(i.viewWS);
                
                // Set up surface data.
                SurfaceData surfaceData = (SurfaceData)0;
                
                float4 baseColor = SAMPLE_TEXTURE2D(_BaseTexture, sampler_BaseTexture, i.uv) * _BaseColor;
                surfaceData.albedo = 0.0f;

                surfaceData.metallic = SAMPLE_TEXTURE2D(_MetallicMap, sampler_MetallicMap, i.uv).r * _Metallic;
                surfaceData.specular = 0.0f;

                float smoothness = SAMPLE_TEXTURE2D(_SmoothnessMap, sampler_SmoothnessMap, i.uv).r;
                surfaceData.smoothness = (_ConvertRoughToSmooth ? (1.0f - smoothness) : smoothness) * _Smoothness;
                
                surfaceData.occlusion = lerp(1.0f, SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, i.uv).r, _OcclusionStrength);
                float3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalTexture, sampler_NormalTexture, i.uv), _NormalStrength);
                surfaceData.normalTS = normalize(normalTS);
                
                float fresnel = pow((1.0f - saturate(dot(normalWS, viewDirWS))), _FresnelPower);
                float height = _UseScreenPosition ? i.positionSS.y / i.positionSS.w : i.positionWS.y;
                height = (height + _ScanlineScrollSpeed * _Time.y) * _ScanlineDensity;
                float scanline = smoothstep(_ScanlineWidth, _ScanlineWidth * 1.5f, (sin(height) * 0.5f + 0.5f));
                scanline = (1.0f - scanline) * _ScanlineStrength;
                
                clip(_BuildTop - i.positionWS.y);
                scanline = max(scanline, step(_BuildTop - i.positionWS.y, 0.03f));
                surfaceData.alpha = saturate(fresnel + scanline) * baseColor.a;
                surfaceData.emission = baseColor.rgb;
                
                // Set up input data.
                InputData inputData = (InputData)0;
                
                inputData.positionCS = i.positionCS;
                inputData.positionWS = i.positionWS;
                
                float3 bitangent = cross(normalWS.xyz, tangentWS) * i.tangentWS.w * unity_WorldTransformParams.w;
                inputData.tangentToWorld = float3x3(tangentWS, bitangent.xyz, normalWS.xyz);
                
                inputData.normalWS = TransformTangentToWorld(surfaceData.normalTS, inputData.tangentToWorld);
                inputData.viewDirectionWS = viewDirWS;
                inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.fogCoord = InitializeInputDataFog(float4(i.positionWS, 1.0), i.fogFactor);
                
                InitializeBakedGIData(i, inputData);
                
                // Calculate final PBR-lit color.
                float4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                
                return color;
            }

            ENDHLSL
        }
    }
}
