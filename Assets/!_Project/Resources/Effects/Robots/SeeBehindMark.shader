// A robot part drawn by another shader (the utility robot's URP Lit body, the robots' bases) marked in stencil bit 4, as
// Character Surface's _SeeMark does (DefenseSeeBehind, 2026-11-30): an extra material slot on the part, drawn right after the
// opaques (Geometry+1) where the part's depth still stands, and before the desk props (Geometry+10), which skip those pixels.
Shader "Hidden/CodingGame/See Behind Mark"
{
 SubShader
 {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+1"}
  Pass
  {
   Tags {"LightMode"="UniversalForwardOnly"}
   ColorMask 0 ZWrite Off ZTest LEqual Offset -1,-1
   Stencil {Ref 4 WriteMask 4 Comp Always Pass Replace}
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   float4 Vert(float4 p:POSITION):SV_POSITION{return GetVertexPositionInputs(p.xyz).positionCS;}
   half4 Frag():SV_Target{return 0;}
   ENDHLSL
  }
 }
}
