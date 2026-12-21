Shader "ARTIST ON/Backdrop"
{
    Properties
    {
        _MainTex ("Original hub artwork", 2D) = "white" {}
        _Frame ("Camera centre and span", Vector) = (0, 7, 32, 18)
        _Roof ("Roof centre and width", Vector) = (0, 14.7, 25, 0)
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
            float4 _Frame, _Roof, _Climate, _SkyTime;

            float hash21(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031,.1030,.0973));
                q += dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }

            // 월드 좌표에서 빗줄기와 눈송이를 스크롤한다. 방이 기록한 깊이값이 실내 영역을 가린다.
            float flakes(float2 p,float t,float scale)
            {
                p = p*scale + float2(.13*t,t*1.02);
                float2 cell = floor(p);
                float id = hash21(cell);
                float2 local = frac(p)-.5;
                local.x += sin(t*1.54+id*41)*.18+(id-.5)*.43;
                local.y += frac(id*41)*.61-.3;
                float r = lerp(.025,.065,frac(id*27));
                return step(.43,id)*(1-smoothstep(r*.32,r,length(local)));
            }

            float showers(float2 p,float t)
            {
                float2 rain=float2(p.x-.23*p.y,p.y+11*t)*float2(1.57,.94);
                float id=hash21(floor(rain));
                float2 d=frac(rain)-.5;
                d.x+=(id-.5)*.84;
                d.y+=(frac(id*53)-.5)*.22;
                return smoothstep(.36,.84,id)*(1-smoothstep(.008,.04,abs(d.x)))*(1-smoothstep(.04,.34,abs(d.y)));
            }

            float cloudbank(float2 p,float t)
            {
                float2 q=floor((p+float2(.23*t,0))*12)/12;
                q.x*=.28;
                q.x += 3.9*hash21(float2(floor(q.y/3.5),.43));
                float2 tile=floor(q/float2(4,3.5));
                float2 offset=frac(q/float2(4,3.5))*float2(4,3.5)-float2(2,1.75);
                float seed=hash21(tile);
                offset.y+=(frac(seed*7.33)-.5)*1.68;
                offset.x/= .49+.66*frac(seed*31.12);
                offset.y/= .57+.64*frac(seed*17.5);
                float a=length(offset-float2(-.39,0))-.61;
                float b=length(offset-float2(.26,-.16))-.48;
                float c=length(offset-float2(-1,-.27))-.35;
                return step(.42,seed)*step(-.39,offset.y)*(1-step(.0,min(a,min(b,c))));
            }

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
                float sun=_Climate.x, twilight=_Climate.y, rain=_Climate.z, snow=_Climate.w;
                float wet=rain+snow, t=_SkyTime.y;
                float2 pixel = floor(p*16)/16;
                float altitude = saturate((sky-.91)*2.28);
                half3 horizon = lerp(half3(.23,.33,.63),half3(.7,.88,.98),sun);
                half3 zenith = lerp(half3(.048,.06,.17),half3(.24,.60,.9),sun);
                half3 air = lerp(horizon,zenith,smoothstep(0,.87,altitude));
                half3 amber = lerp(half3(1,.59,.34),half3(.43,.28,.6),smoothstep(0,.69,altitude));
                air = lerp(air,amber,twilight*.92);
                air = lerp(air,lerp(half3(.15,.2,.36),half3(.45,.55,.65),sun),wet*.78);
                float skyline = smoothstep(.949,1.004,sky);
                float relief = smoothstep(.834,.963,sky) * saturate((surface.b-surface.r)*5);
                float skyMask = max(skyline,relief*.89);
                half3 scene = c*(1+sun*.42)+sun*half3(.145,.158,.169);
                scene += twilight*half3(.137,.046,.008);
                scene = lerp(scene,scene*half3(.66,.78,.98)+half3(.038,.063,.115),wet*.84);
                if(p.y>-.58)
                {
                    float night=1-saturate(sun+twilight);
                    float clouds=cloudbank(pixel,t)*(.04+sun*.34+twilight*.2)*(1-wet*.75);
                    air=lerp(air,half3(1,.917,.83),clouds);
                    float2 lamp = float2(_Roof.x+(.18+.17*saturate((_SkyTime.x-6)/13))*w,
                        ledge+w*(.138+.091*sun));
                    float2 dLamp = pixel-lamp;
                    float radial = length(dLamp);
                    float disc = (1-smoothstep(.63,.70,radial));
                    float crescent=disc*smoothstep(.61,.68,length(dLamp-float2(.29,.21)));
                    float glow = saturate(1-radial*.195);
                    half3 rays = lerp(half3(.39,.56,.82),half3(1,.69,.24),max(sun,twilight));
                    air = lerp(air,rays,glow*glow*.64*(1-wet));
                    air = lerp(air,half3(1,.99,.85),lerp(disc,crescent,night)*(1-wet));
                    air += night*star*(1-wet)*.69;
                    scene = lerp(scene,air,skyMask);
                    scene += twilight*relief*half3(.11,.038,.02);
                }
                else
                {
                    scene += max(0,1-abs(p.x/w-.26)*4)*half3(.14,.077,.035)*(sun+twilight);
                    if (rain>.001)
                    {
                        float2 path=float2(p.x*.96,p.y*1.65);
                        float seed2=hash21(floor(path));
                        float age=frac(t*1.65+seed2*73);
                        float2 rippleUV=(frac(path)-.5)*float2(1,2.2);
                        float circle=1-smoothstep(.017,.058,abs(length(rippleUV)-.38*age));
                        scene += half3(.32,.52,.7)*rain*step(.67,seed2)*circle*(1-age);
                    }
                }
                if (rain>.001)
                    scene+=rain*half3(.37,.54,.64)*(showers(p,t)*.65+showers(p*1.61+7.41,t*1.21)*.32);
                if (snow>.001)
                    scene+=snow*half3(.92,.96,1)*(flakes(p,t,.78)+flakes(p*1.31+8.3,t*.75,.92)*.63);
                c=scene;
                float2 q = (i.uv - .5) * 1.35;
                return half4(c * (1 - .37 * dot(q,q)), 1);
            }
            ENDCG
        }
    }
}
