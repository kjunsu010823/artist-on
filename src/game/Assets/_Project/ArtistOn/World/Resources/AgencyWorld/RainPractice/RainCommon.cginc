static const float2 canvas = float2(1672.,941.);
float2 paperUV(float2 p) { return float2(p.x,941.-p.y)/canvas; }
float hash(float v) { return frac(52.982 * frac(v * .06711056)); }

// 보행은 독립적인 전신 원화 두 프레임을 사용한다. 발바닥을 기준으로 전환하며 팔다리를 늘리지 않는다.
half3 walkLayer(half3 color,float2 p,float4 motion,float column,float occlusion,bool rehearsal,inout float rain)
{
    if (motion.z==0. || occlusion>=1.) return color;
    float2 q=(p-motion.xy)/abs(motion.z);
    float2 shadow=q/float2(110.,20.);
    color *= 1.-.38*saturate(1.-dot(shadow,shadow))*(1.-occlusion);
    float cx=column<.5?235.:column<1.5?597.:column<2.5?963.:1330.;
    float2 at=float2(cx+q.x*sign(motion.z),lerp(474.,1002.,motion.w)+q.y);
    if (abs(at.x-column*384.-192.)>190. || abs(at.y-motion.w*512.-256.)>252.)return color;
    half4 cel=tex2Dlod(_Steps,float4(at.x/1536.,1.-at.y/1024.,0.,.45));
    if (rehearsal)
    {
        // 반투명한 머리카락 끝도 하이라이트를 가려 밝은 빗방울이 실루엣 안에서 반짝이지 않게 한다.
        cel.a*=smoothstep(.045,.12,cel.a);
        rain*=1.-smoothstep(.025,.14,cel.a*(1.-occlusion));
    }
    return lerp(color,cel.rgb,cel.a*(1.-occlusion));
}

half3 walk(half3 color,float2 p,float4 motion,float column,float occlusion)
{
    float unused=1.;
    return walkLayer(color,p,motion,column,occlusion,false,unused);
}

float oval(float2 p,float2 origin,float2 extent)
{
    float2 d=(p-origin)/extent;
    return 1.-smoothstep(.94,1.,dot(d,d));
}

float box(float2 p, float4 bounds)
{
    float2 d=min(p-bounds.xy,bounds.zw-p);
    return smoothstep(0.,4.,min(d.x,d.y));
}

half3 weather(float2 p, half3 color, float2 mug)
{
    float time = _View.y;
    float2 w = p-float2(1236.,0.);
    if (w.x>0 && p.y < 292.+.356*w.x && p.y>5.+.23*w.x)
    {
        float divider = min(min(abs(w.x-65.),abs(w.x-124.)),min(abs(w.x-208.),abs(w.x-343.)));
        float row = min(abs(p.y-116.-w.x*.253),abs(p.y-221.-w.x*.301));
        float x = w.x*.145 + .0018*p.y;
        float seed = hash(floor(x));
        float y = frac(p.y*.012 - time*(1.7+seed*1.9)+seed*43.);
        float streak = (1.-smoothstep(.015,.125,abs(frac(x)-.5)))*smoothstep(.65,1.,y);
        color += half3(.18,.24,.35)*streak*smoothstep(6.,12.,min(row,divider));
        float2 d = (p-float2(1547,106))*.105;
        color.r += .28*saturate(1.-dot(d,d))*pow(.5+.5*cos(time*3.1),8.);
    }
    float h=(mug.y-p.y)*.014;
    if(h>0 && h<1 && abs(p.x-mug.x)<22.)
    {
        float d = p.x - mug.x - 9.*h*sin(h*8.-time*2.);
        color += half3(.11,.072,.04)*exp2(-.09*d*d)*sin(h*3.14159);
    }
    return color;
}
