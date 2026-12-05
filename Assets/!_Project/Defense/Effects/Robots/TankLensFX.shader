// The tank's lens, livelier (draft for 시안/2026-12-05/탱커 보호막 화려하게): unlit see-through glass with a fresnel edge,
// optional hex or triangle lines, an energy rim, a sweep and flash as it comes up and ripples where it is hit. Everything is
// worked out per pixel from the cap's UV (the rim at radius .5 from the middle), no textures. TankLensFX.cs sets the clock,
// the hits and the ground's height per renderer.
Shader "CodingGame/TankLensFX"
{
    Properties
    {
        _GlassColor("Glass (rgb tint, a opacity)", Color) = (0.55, 0.88, 1, 0.12)
        [HDR] _FresnelColor("Fresnel", Color) = (0.45, 1.5, 2.2, 1)
        _FresnelPower("Fresnel Power", Range(0.5, 8)) = 3
        [HDR] _LineColor("Lines and ripples", Color) = (0.5, 1.6, 2.4, 1)
        _Pattern("Pattern (0 none, 1 hex, 2 triangles)", Float) = 0
        _Cells("Cells across the lens", Float) = 9
        _LineWidth("Line width (cell units)", Range(0.005, 0.2)) = 0.04
        _LinePulse("Lines brighten in a wave from the middle", Range(0, 1)) = 0.5
        _CellFlicker("Cells blinking", Range(0, 1)) = 0
        _FacetShade("Facets shaded apart", Range(0, 1)) = 0
        [HDR] _RimColor("Rim", Color) = (0.6, 1.8, 2.6, 1)
        _RimWidth("Rim band (of the radius; 0 none)", Range(0, 0.3)) = 0.05
        _RimFlow("Rim: bright heads running round (count)", Float) = 0
        _RimSpeed("Rim: turns a second", Float) = 0.5
        _RimCrackle("Rim: electric crackle", Range(0, 1)) = 0
        _ScanStrength("Scan band", Range(0, 1)) = 0
        _ScanSpeed("Scan band: sweeps a second", Float) = 0.5
        _EdgeSoft("Glass fades out over this much of the radius", Range(0.01, 1)) = 0.25
        _RippleSpeed("Ripple speed (radius a second)", Float) = 1.6
        _RippleWidth("Ripple width", Float) = 0.12
        _RippleLife("Ripple life (s)", Float) = 0.7
        _HitGlow("Glow at the impact", Float) = 1
        _Displace("Ripple dent (object units)", Float) = 0
        _ShowSweep("Coming up: sweep seconds", Float) = 0.35
        _GroundFade("Fades out this high over the ground", Float) = 0.2
        _Fade("Fade", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Lens"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha // premultiplied: the lines add light, the glass dims what is behind a little
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _GlassColor, _FresnelColor, _LineColor, _RimColor;
                float _FresnelPower, _Pattern, _Cells, _LineWidth, _LinePulse, _CellFlicker, _FacetShade;
                float _RimWidth, _RimFlow, _RimSpeed, _RimCrackle, _ScanStrength, _ScanSpeed, _EdgeSoft;
                float _RippleSpeed, _RippleWidth, _RippleLife, _HitGlow, _Displace, _ShowSweep, _GroundFade, _Fade;
            CBUFFER_END
            // Per renderer (MaterialPropertyBlock): the game clock, when it came up, the last three hits (xy where on the lens,
            // -1..1 across; z when; w how hard), the ground's height.
            float _Now, _ShowTime, _GroundY;
            float4 _Hit0, _Hit1, _Hit2;

            struct appdata { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct v2f { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 positionWS : TEXCOORD2; };

            float Square(float x) { return x * x; }
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            // A ring running out from a hit and a glow where it landed; 0 once it has died out.
            float Ripple(float2 p, float4 hit, out float glow)
            {
                float t = _Now - hit.z;
                float alive = step(0, t) * step(t, _RippleLife) * hit.w;
                float d = distance(p, hit.xy);
                float life = 1 - saturate(t / _RippleLife);
                glow = exp(-d * 4) * exp(-max(t, 0) * 7) * alive;
                return exp(-Square((d - t * _RippleSpeed) / _RippleWidth)) * life * life * alive;
            }
            float Ripples(float2 p, out float glow)
            {
                float g0, g1, g2;
                float r = Ripple(p, _Hit0, g0) + Ripple(p, _Hit1, g1) + Ripple(p, _Hit2, g2);
                glow = g0 + g1 + g2;
                return r;
            }

            // Hexagons one unit across (flat sides): the distance to the cell's edge (0 on it) and the cell's middle.
            float Hex(float2 q, out float2 centre)
            {
                const float2 s = float2(1, 1.7320508);
                float2 a = q - s * floor(q / s) - s * 0.5;
                float2 b = (q - s * 0.5) - s * floor((q - s * 0.5) / s) - s * 0.5;
                float2 g = dot(a, a) < dot(b, b) ? a : b;
                centre = q - g;
                float2 m = abs(g);
                return 0.5 - max(dot(m, float2(0.5, 0.8660254)), m.x);
            }
            // Triangles: three families of lines 60 degrees apart, one unit apart: the distance to the nearest line and the cell.
            float Tri(float2 q, out float3 cell)
            {
                float3 k = float3(q.y, dot(q, float2(0.8660254, 0.5)), dot(q, float2(0.8660254, -0.5)));
                float3 f = frac(k);
                cell = floor(k);
                float3 e = min(f, 1 - f);
                return min(e.x, min(e.y, e.z));
            }

            v2f vert(appdata v)
            {
                v2f o;
                float glow;
                float dent = _Displace > 0 ? Ripples((v.uv - 0.5) * 2, glow) * _Displace : 0;
                float3 position = v.positionOS.xyz - v.normalOS * dent;
                o.positionWS = TransformObjectToWorld(position);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float2 p = (i.uv - 0.5) * 2;
                float r = length(p);
                float shown = _Now - _ShowTime;

                // the glass, lit toward its curve (both faces)
                float3 view = normalize(GetWorldSpaceViewDir(i.positionWS));
                float fresnel = pow(1 - abs(dot(normalize(i.normalWS), view)), _FresnelPower);

                // coming up: a front runs from the middle to the rim, everything inside it on, and the whole lens flashes
                float front = shown / max(_ShowSweep, 0.001) * 1.15;
                float revealed = saturate((front - r) * 10);
                float frontLine = exp(-Square((r - front) * 9)) * saturate(1.4 - front);
                float flash = exp(-max(shown, 0) * 6) * revealed;

                // the pattern
                float edge = 1, shade = 0, blink = 0;
                float2 at = p; // where the ripples are measured: hex cells light up whole
                float2 q = p * _Cells * 0.5;
                if (_Pattern > 1.5)
                {
                    float3 cell; edge = Tri(q, cell);
                    float h = Hash(cell.xy + cell.z * 7.31);
                    shade = (h - 0.5) * _FacetShade;
                    blink = _CellFlicker * saturate(sin(_Now * (1.1 + h * 2.3) + h * 37) * 6 - 5);
                }
                else if (_Pattern > 0.5)
                {
                    float2 centre; edge = Hex(q, centre);
                    float h = Hash(centre * 1.37);
                    at = centre / (_Cells * 0.5);
                    shade = (h - 0.5) * _FacetShade;
                    blink = _CellFlicker * saturate(sin(_Now * (1.1 + h * 2.3) + h * 37) * 6 - 5);
                }
                float aa = fwidth(edge);
                float lines = _Pattern > 0.5 ? 1 - smoothstep(_LineWidth - aa, _LineWidth + aa, edge) : 0;
                float wave = lerp(1, 0.35 + 0.65 * saturate(0.5 + 0.5 * sin(r * 7 - _Now * 3.4)), _LinePulse);

                float glow;
                float ripple = Ripples(at, glow);

                // the rim: a band just inside the edge, bright heads running round it, crackling
                float angle = atan2(p.y, p.x);
                float crack = _RimCrackle * step(0.72, Hash(float2(floor((angle + 3.1416) * 4.5), floor(_Now * 14))));
                float rimAt = 1 - _RimWidth + (crack > 0 ? (Hash(float2(floor(angle * 40), floor(_Now * 30))) - 0.5) * _RimWidth : 0);
                float rim = _RimWidth > 0 ? exp(-Square((r - rimAt) / (_RimWidth * 0.45))) : 0;
                float heads = _RimFlow > 0 ? pow(frac(angle / 6.2831853 * _RimFlow + _Now * _RimSpeed), 10) : 0;

                // a band sweeping down across the glass
                float scanY = 1.2 - frac(_Now * _ScanSpeed) * 2.4;
                float scan = _ScanStrength * (exp(-Square((p.y - scanY) / 0.06)) + 0.35 * exp(-Square((p.y - scanY - 0.15) / 0.18)));

                float inside = saturate((1 - r) / _EdgeSoft) * revealed;
                float rimShown = saturate((front - 0.95) * 5) * saturate((1.02 - r) * 40);
                float3 colour = _GlassColor.rgb * _GlassColor.a * (1 + shade) * inside
                    + _FresnelColor.rgb * fresnel * inside
                    + _LineColor.rgb * ((lines * wave + blink * 0.3 + scan) * inside + ripple * (_Pattern > 0.5 ? 0.55 + lines : 0.9) * inside)
                    + lerp(_LineColor.rgb, 1, 0.5) * glow * _HitGlow * inside
                    + _RimColor.rgb * rim * (0.8 + heads * 3 + crack * 2.5) * rimShown
                    + _RimColor.rgb * frontLine * 1.5
                    + lerp(_LineColor.rgb, 1, 0.4) * flash * 0.7;
                float alpha = (_GlassColor.a + fresnel * 0.4 + (lines * wave + ripple * 0.5 + scan) * 0.7) * inside
                    + rim * 0.7 * rimShown + flash * 0.25;
                float ground = saturate((i.positionWS.y - _GroundY) / max(_GroundFade, 0.001));
                return float4(colour, saturate(alpha)) * ground * _Fade;
            }
            ENDHLSL
        }
    }
}
