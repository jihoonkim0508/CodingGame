// PlayRecorder's batchmode frame: the overlay UI, drawn once over black and once over white, laid over the world as the Game
// view would draw it. Over black it is what the UI adds; white minus black is how much of the world shows through it, for any
// blending the UI's shaders use.
Shader "Hidden/PlayRecorderOver"
{
    Properties
    {
        _MainTex ("World", 2D) = "black" {}
        _OverBlack ("UI over black", 2D) = "black" {}
        _OverWhite ("UI over white", 2D) = "white" {}
    }
    SubShader
    {
        ZTest Always Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _OverBlack, _OverWhite;
            float4 frag(v2f_img i) : SV_Target
            {
                float2 at = float2(i.uv.x, 1 - i.uv.y); // the frame is read back bottom-up: drawn upside down, it comes out upright
                float3 black = tex2D(_OverBlack, at).rgb, white = tex2D(_OverWhite, at).rgb;
                return float4(black + (white - black) * tex2D(_MainTex, at).rgb, 1);
            }
            ENDCG
        }
    }
}
