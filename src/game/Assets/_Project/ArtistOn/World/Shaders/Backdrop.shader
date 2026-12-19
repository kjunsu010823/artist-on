Shader "ARTIST ON/Backdrop"
{
    Properties
    {
        _MainTex ("Original hub artwork", 2D) = "white" {}
        _Frame ("Camera centre and span", Vector) = (0, 7, 32, 18)
        _Roof ("Roof centre and width", Vector) = (0, 14.7, 29.8, 0)
    }
    SubShader
    {
        Tags { "Queue"="Geometry+490" }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual
            CGPROGRAM
            #include "UnityCG.cginc"
            #pragma vertex vert
            #pragma fragment frag
            sampler2D _MainTex;
            float4 _Frame, _Roof;

            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_base v)
            {
                v2f o;
                #if defined(UNITY_REVERSED_Z)
                    o.pos = float4(v.vertex.xy * 2, 0, 1);
                #else
                    o.pos = float4(v.vertex.xy * 2, 1, 1);
                #endif
                o.uv = v.texcoord.xy;
                if (_ProjectionParams.x < 0) o.uv.y = 1 - o.uv.y;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                // Align the skyline and pavement from Hub/AgencyBuilding with
                // the 3D floors. Never sample the painted rooms in between.
                float2 p = _Frame.xy + (i.uv - .5) * _Frame.zw;
                float w = _Roof.z + 1.4;
                float x = (p.x - _Roof.x) / w + .5;
                float u = 1 - abs(frac(x * .5) * 2 - 1);
                float ledge = _Roof.y > 5 ? _Roof.y - 5.06 : _Roof.y;
                float sky = .837 + (p.y - ledge) / (w * 1.5);
                float road = .16 + (p.y + .58) / (w * 1.5);
                float v = p.y < -.58 ? clamp(road, .001, .16) : clamp(sky, .809, .999);
                half3 surface = tex2D(_MainTex, float2(u,v)).rgb;
                half3 midnight = half3(.055, .07, .155);
                half3 skyHue = lerp(half3(.18, .30, .67), midnight, smoothstep(1, 1.35, sky));
                // Keep low-contrast windows visible to either side of the
                // building in wide layouts, behind the foreground rooms.
                float2 block = float2(p.x*.46,(p.y+.2)*.41);
                float2 glass = abs(frac(block) - .5);
                float lit = frac(dot(floor(block),float2(.765,.418)));
                float window = step(glass.x,.27)*step(glass.y,.29)*step(.016,glass.x)*step(.013,glass.y);
                half3 walls = half3(.11,.12,.22);
                half3 inside = lerp(half3(.085,.09,.17), half3(.434,.277,.257),smoothstep(.71,.98,lit));
                walls = lerp(walls,inside,window * smoothstep(-.05,1.45,p.y));
                half3 city = lerp(walls, surface * .85, smoothstep(.787,.823,sky));
                city = lerp(city, skyHue, smoothstep(.994,1.004,sky));
                // Small stars remain attached to the skyline while zooming.
                float2 tile = floor(p * 1.9);
                float3 h = frac(tile.xyx * float3(.1031,.1030,.0973));
                h += dot(h,h.yzx+33.33);
                float3 seed = frac((h.xxy+h.yzz)*h.zyx);
                float2 d = frac(p*1.9) - .12 - seed.xy*.76;
                float star = saturate(1 - dot(d,d) * 94) * step(.91,seed.z);
                city += star * smoothstep(.985,1.07,sky) * half3(.45,.45,.54);

                // Vertical screens reveal the wet street below the original
                // artwork. Reflect a narrow, rippled band of the city lights.
                half3 street = surface * .77;
                if (road < .06)
                {
                    float depth = .06 - road;
                    float row = floor(depth * 580);
                    float ripple = frac(row*.152) * frac(row*.731) - .25;
                    float2 reflection = float2(u + ripple*(.032 + depth*.21), .816 + depth*.60);
                    half3 light = tex2D(_MainTex, reflection).rgb;
                    float fade = 1 - smoothstep(.095,.39,depth);
                    half3 puddle = midnight*.76 + light * (.094 + light*.53) * fade;
                    float glow = saturate(1 - abs(abs(u-.5)-.278) * (9+ripple*7));
                    puddle += half3(.28,.125,.044) * glow*glow * (1-ripple) * fade*fade;
                    street = lerp(street, puddle, smoothstep(0,.095,depth));
                }
                half3 c = p.y < -.58 ? street : city;
                float2 q = (i.uv - .5) * 1.35;
                return half4(c * (1 - .37 * dot(q,q)), 1);
            }
            ENDCG
        }
    }
}
