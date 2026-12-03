// A knocked-down robot's repair icon (DefenseActorView.ShowRepair, 2026-12-03): a texture drawn as the robots' bars and tags
// are (WorldShapeOnTop: premultiplied blend, depth test off, so no desk prop hides it).
Shader "Hidden/CodingGame/World Icon On Top"
{
 Properties { _MainTex("Icon", 2D) = "white" {} }
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
  Pass
  {
   Tags {"LightMode"="SRPDefaultUnlit"}
   ZWrite Off ZTest Always Cull Off Blend One OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
   struct A {float4 p:POSITION;float2 uv:TEXCOORD0;};
   struct V {float4 p:SV_POSITION;float2 uv:TEXCOORD0;};
   V Vert(A i){V o;o.p=TransformObjectToHClip(i.p.xyz);o.uv=i.uv;return o;}
   half4 Frag(V i):SV_Target{half4 c=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);return half4(c.rgb*c.a,c.a);}
   ENDHLSL
  }
 }
}
