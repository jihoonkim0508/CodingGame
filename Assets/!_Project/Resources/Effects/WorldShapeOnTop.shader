// The world bars and tags (DefenseWorldBar's WorldShape, 2026-11-30): Sprites/Default's look (vertex colours, premultiplied
// blend) with the depth test off, so no desk prop ever hides a robot's bar or tag. They still sort back to front among
// themselves (Transparent queue), so a nearer unit's bar stays over a farther one's.
Shader "Hidden/CodingGame/World Shape On Top"
{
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
   struct A {float4 p:POSITION;half4 c:COLOR;};
   struct V {float4 p:SV_POSITION;half4 c:COLOR;};
   V Vert(A i){V o;o.p=TransformObjectToHClip(i.p.xyz);o.c=i.c;return o;}
   half4 Frag(V i):SV_Target{return half4(i.c.rgb*i.c.a,i.c.a);}
   ENDHLSL
  }
 }
}
