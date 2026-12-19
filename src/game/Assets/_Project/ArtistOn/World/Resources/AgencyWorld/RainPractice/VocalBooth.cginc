sampler2D _MainTex;
float4 _View, _Clock;
static const float2 paper=float2(1672.,941.);

struct BoothVertex { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
BoothVertex boothVertex(appdata_img v)
{
    BoothVertex o;
    o.pos=UnityObjectToClipPos(v.vertex);
    o.uv=v.texcoord;
    return o;
}

float2 boothUV(float2 p) { return float2(p.x,paper.y-p.y)/paper; }

float4 _Vocal; // 音节开口、眼睑闭合、换气、节拍

float softRect(float2 p,float4 bounds,float feather)
{
    float2 d=min(p-bounds.xy,bounds.zw-p);
    return smoothstep(0.,feather,min(d.x,d.y));
}

// 固定手与耳机的接触，锁住腰线、麦克风和防喷罩。头围绕颈部转，外套在胸口轻轻起伏。
float2 singerUV(float2 p)
{
    float head=1.-smoothstep(312.,436.,p.y);
    float weight=softRect(p,float4(648,121,916,518),14.);
    float screen=smoothstep(244.,264.,p.y)*(1.-smoothstep(336.,363.,p.y));
    weight*=1.-screen*smoothstep(867.,878.,p.x);
    float2 delta=p-float2(802.,339.);
    float angle=.017*_Vocal.w-.009*_Vocal.z;
    float2 movement=head*(float2(2.3*_Vocal.z,1.5*_Vocal.w)+angle*float2(-delta.y,delta.x));
    movement+=float2(.009*delta.x*(1.-head),-2.35)*_Vocal.z;
    return p-weight*movement;
}

// 用原图的暖色调在局部重绘眼睑、唇线，不采样脸外的背景。
half3 boothInk(half3 rgb)
{
#ifdef UNITY_COLORSPACE_GAMMA
    return rgb;
#else
    return GammaToLinearSpace(rgb);
#endif
}

half3 lid(half3 col,float2 p,float blink,bool farEye)
{
    float2 d=p-(farEye?float2(856.4,254.6):float2(814.5,271.6));
    float2 q=float2(.94*d.x-.342*d.y,.342*d.x+.94*d.y);
    float radius=farEye?9.9:17.7;
    float x=q.x/radius;
    float arc=saturate(1.-x*x);
    float roof=farEye?-16.2+6.5*x*x:-16.6+8.5*x*x;
    float floorY=farEye?16.6-5.*x*x:17.2-4.2*x*x;
    float mask=softRect(float2(q.x,q.y),float4(-radius-2.,roof-2.3,radius+2.,floorY+2.),3.8);
    // 两侧发丝压住眼睛，眼睑不能越过发梢和鼻尖。
    mask*=farEye?1.-smoothstep(268.5,271.5,p.y):smoothstep(795.,802.,p.x);
    mask*=1.-smoothstep(14.9,16.48,abs(q.y));
    mask*=1.-smoothstep(radius+1.,farEye?12.15:19.45,abs(q.x));
    mask*=1.-smoothstep(285.,289.,p.y);
    float upper=lerp(roof-2.,3.9-4.4*x*x,blink);
    float lower=lerp(floorY+1.,upper,smoothstep(.48,1.,blink));
    float cover=1.-smoothstep(upper-1.,upper+.8,q.y)*smoothstep(-lower-1.,-lower+.8,-q.y);
    cover=lerp(cover,1.,smoothstep(.82,1.,blink));
    float cheek=saturate((q.y+4.)*.058);
    float shadow=smoothstep(.1,1.1,-x)*(farEye?.02:.11);
    half3 skin=lerp(half3(.983,.593,.355),half3(.995,.578,.33),cheek);
    skin+=_View.z<1.5?half3(0.,-.045,-.027):(_View.z<2.5?half3(0.,.008,.003):half3(0.,-.01,-.008));
    skin-=half3(.42,.8,.6)*(shadow+.06*(1.-smoothstep(roof,roof+6.,q.y)));
    float lash=(1.-smoothstep(.24,2.62,abs(q.y-upper)))*smoothstep(0.,.43,arc);
    float opacity=smoothstep(0.,.34,blink);
    col=lerp(col,boothInk(skin),opacity*mask*cover);
    return lerp(col,boothInk(half3(.24,.071,.036)),opacity*lash);
}

half3 vowel(half3 col,float2 p)
{
    float2 d=p-float2(848.,286.);
    float2 m=float2(.934*d.x-.357*d.y,.357*d.x+.934*d.y);
    float mask=softRect(m,float4(-19.,-5.3,17.,20.2),4.2);
    mask*=1.-smoothstep(866.,870.,p.x+max(0.,p.y-293.)*.74);
    mask*=1.-smoothstep(302.,308.,p.y);
    float open=_Vocal.x;
    float x=(m.x+.55)/(12.2+2.2*open);
    float arc=saturate(1.-x*x);
    float top=-.52+arc*(3.7-3.*open);
    float bottom=top+open*15.9*sqrt(arc);
    float inside=min(min(m.y-top,bottom-m.y),(1.-abs(x))*13.);
    float lips=(1.-smoothstep(.12,1.98,abs(m.y-top)))*smoothstep(0.,.31,arc);
    half3 skin=half3(.995,.64,.382)+half3(0,.017,.018)*saturate(m.x*.08+.5);
    skin+=_View.z<1.5?half3(0.,-.061,-.037):(_View.z<2.5?half3(0.,0.,-.006):half3(0.,-.032,-.019));
    half3 fill=half3(.49,.133,.064);
    float2 tongue=float2(x+.23,(m.y-bottom+1.)/7.);
    fill=lerp(fill,half3(.98,.398,.239),1.-smoothstep(.56,1.,dot(tongue,tongue)));
    float teeth=min((1.-abs(x))*6.,top+3.3*arc*open-m.y);
    fill=lerp(fill,half3(1.,.864,.671),smoothstep(-.48,1.45,teeth));
    half3 color=lerp(skin,half3(.53,.172,.085),max(smoothstep(-1.43,1.,inside),lips));
    color=lerp(color,fill,smoothstep(-.56,2.23,inside));
    float match=smoothstep(.58,.93,open);
    return lerp(col,boothInk(color),mask*(1.-match));
}

half3 singing(float2 p,float2 dx,float2 dy)
{
    float2 q=singerUV(p);
    half3 c=tex2Dgrad(_MainTex,boothUV(q),dx,dy).rgb;
    if(_Vocal.y>0. && q.x>787. && q.x<874. && q.y>231. && q.y<294.)
    {
        c=lid(c,q,_Vocal.y,false);
        c=lid(c,q,_Vocal.y,true);
    }
    if(q.x>822. && q.x<874. && q.y>272. && q.y<314.)c=vowel(c,q);
    return c;
}

#if defined(BOOTH_MIX)
float4 _Engineer; // 推子、点头、前倾、进度

float2 mixingDesk(float2 p)
{
    bool largeDesk=_View.z>2.5;
    // 两台调音台的导轨略有不同，指尖和滑块共用同一进度。
    float rail=largeDesk?911.:865.;
    float slope=largeDesk?.15:.09;
    float x=p.x-rail-(p.y-874.)*slope;
    float slider=softRect(float2(x,p.y),float4(largeDesk?-20.:-16.,846.,21.,largeDesk?906.:896.),12.);
    float palm=softRect(float2(x,p.y),float4(-11.,841.,111.,898.),15.);
    float forearm=softRect(float2(x,p.y),float4(40.,850.,160.,897.),19.);
    float wrist=1.-smoothstep(4.,149.,x);
    float amount=max(slider,max(palm,forearm)*wrist);
    amount*=smoothstep(845.,858.,p.y)*(1.-smoothstep(883.,largeDesk?908.:896.,p.y));
    return p-amount*_Engineer.x*float2(slope,1.);
}

float2 monitorPose(float2 p)
{
    // 颈部转动和肩部呼吸分开，玻璃框、调音台、椅背固定。
    float head=softRect(p,float4(1080.,476.,1379.,756.),19.);
    float shoulders=softRect(p,float4(1068.,710.,1438.,840.),33.);
    float weight=max(head,shoulders);
    float2 d=p-float2(1234.,742.);
    float angle=.018*_Engineer.z+.008*_Engineer.y;
    float2 move=float2(-1.35*_Engineer.z,2.35*_Engineer.y+.86*_Engineer.z);
    move+=angle*float2(-d.y,d.x);
    float pivot=1.-.64*smoothstep(676.,800.,p.y);
    weight*=lerp(smoothstep(1108.,1124.,p.x),1.,smoothstep(675.,739.,p.y));
    return p-move*weight*pivot;
}

half3 deskLights(float2 p,half3 c)
{
    bool largeDesk=_View.z>2.5;
    float4 scope=largeDesk?float4(667.,699.,964.,778.):float4(692.,693.,924.,776.);
    float window=softRect(p,scope,6.);
    float cursor=lerp(scope.x,scope.z,_Engineer.w);
    float mark=1.-smoothstep(.38,2.1,abs(p.x-cursor));
    float activity=.31+.54*_Clock.w+.15*_Clock.y;
    c+=window*(half3(.12,.49,.40)*mark+half3(.0,.10,.08)*activity*saturate(c.g*3.));
    if(largeDesk && p.x>658. && p.x<911. && p.y>804. && p.y<836.)
    {
        float2 needle=p-float2(688.+round((p.x-688.)/67.)*67.,832.);
        float swing=(activity-.57)*1.98;
        float edge=abs(needle.x+swing*needle.y);
        float mask=softRect(needle,float4(-17.,-22.,17.,-1.),3.);
        c*=1.-mask*(1.-smoothstep(.16,1.44,edge))*.74;
    }
    return c;
}

#endif

half4 boothFragment(BoothVertex i):SV_Target
{
    float height=max(paper.y,paper.x/_View.x);
    float2 size=float2(_View.x*height,height);
    float2 p=(float2(i.uv.x,1.-i.uv.y)-.5)*size+paper*.5;
    // 在进入任何像素分支前固定导数，避免分支边缘的 mip 色差。
    float2 uv=boothUV(p);
    float2 dx=ddx(uv), dy=ddy(uv);
    if(any(p<0.) || any(p>paper))
    {
        half3 edge=tex2Dlod(_MainTex,float4(boothUV(p),0.,6.)).rgb;
        return half4(edge*.4+half3(.009,.003,.008),1.);
    }
    if(p.x>632. && p.x<920. && p.y>118. && p.y<522.)
        return half4(singing(p,dx,dy),1.);
#if defined(BOOTH_MIX)
    if(p.x>1065. && p.x<1446. && p.y>470. && p.y<843.)uv=boothUV(monitorPose(p));
    if(p.x>835. && p.x<1078. && p.y>834.)uv=boothUV(mixingDesk(p));
    half3 current=tex2Dgrad(_MainTex,uv,dx,dy).rgb;
    if(p.x>651. && p.x<970. && p.y>680. && p.y<835.)current=deskLights(p,current);
    return half4(current,1.);
#else
    return half4(tex2Dgrad(_MainTex,uv,dx,dy).rgb,1.);
#endif
}
