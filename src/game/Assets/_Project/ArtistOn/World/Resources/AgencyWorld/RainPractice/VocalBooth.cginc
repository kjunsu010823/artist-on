sampler2D _MainTex, _StudioPlayers, _StudioViolin;
float4 _Vocal;
float4 _View, _Clock, _Engineer;
float _TakeAmount;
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
float softRect(float2 p,float4 bounds,float feather)
{
    float2 d=min(p-bounds.xy,bounds.zw-p);
    return smoothstep(0.,feather,min(d.x,d.y));
}

// 세 레벨 원화는 조명 위치와 창틀을 공유한다. 좌우의 가리지 않은 벽을 사용해 중앙 색조와 직물 질감을 복원하며 원화 배경을 유지한다.
half3 clearWall(float2 p)
{
    half3 left=tex2Dlod(_MainTex,float4(boothUV(float2(648.,p.y)),0.,1.65)).rgb;
    half3 right=tex2Dlod(_MainTex,float4(boothUV(float2(997.,p.y)),0.,1.65)).rgb;
    float t=saturate((p.x-648.)/349.);
    half3 base=lerp(left,right,t);
    float h=max(0.,p.y-127.);
    float width=77.+80.*(1.-exp2(-h*.012));
    float2 r=(float2(p.x,997.)-848.)/width;
    float2 falloff=exp2(-1.55*r*r);
    float core=saturate(falloff.x-lerp(falloff.y*.44,falloff.y,t));
    float distanceFade=exp2(-h*.0069);
    half3 light=half3(.84,.465,.105)*distanceFade;
    if(_View.z>2.5)
        light=half3(.49,.18,.049)*exp2(-h*.015)+half3(.088,.014,.01);
    float2 weave=float2(649.,344.)+abs(frac(p/float2(88.,206.))-.5)*float2(88.,206.);
    float2 uv=boothUV(weave);
    half3 fabric=tex2Dlod(_MainTex,float4(uv,0.,0.)).rgb-tex2Dlod(_MainTex,float4(uv,0.,2.7)).rgb;
    return saturate(base+light*core+fabric);
}

// 걸레받이와 바닥 높이는 레벨에 따라 다르다. 같은 행의 원목 무늬만 가로로 연장하고 원화의 신발과 스탠드는 피한다.
half3 clearFloor(float2 p,float2 dx,float2 dy)
{
    float u=abs(frac((p.x-740.)/132.)-.5)*132.;
    float v=abs(frac((p.x-918.)/88.)-.5)*88.;
    half3 left=tex2Dgrad(_MainTex,boothUV(float2(677.+u,p.y)),dx,dy).rgb;
    half3 right=tex2Dgrad(_MainTex,boothUV(float2(889.+v,p.y)),dx,dy).rgb;
    float underLamp=saturate(1.-abs(p.x-829.)/176.);
    return saturate(lerp(left,right,smoothstep(728.,906.,p.x))+half3(.072,.040,.009)*underLamp);
}

half3 boothSurface(float2 p,half3 col,float2 dx,float2 dy)
{
    float floorStart=_View.z<1.5?570.:(_View.z<2.5?578.:573.);
    float floorMask=smoothstep(floorStart-20.,floorStart-4.,p.y);
    if(p.y<floorStart)
    {
        float mask=softRect(p,float4(640.,109.,1002.,584.),12.)*smoothstep(109.,139.,p.y);
        col=lerp(col,clearWall(p),mask);
    }
    // 이음매 아래쪽의 밝은 테두리는 유리 프레임에 속한다.
    if(p.y>floorStart-20.)
    {
        float edge=smoothstep(700.,744.,p.x)*(1.-smoothstep(994.,1002.,p.x));
        edge*=1.-smoothstep(648.,653.,p.y);
        col=lerp(col,clearFloor(p,dx,dy),edge*floorMask);
    }
    return col;
}

float2 mixingDesk(float2 p)
{
    bool largeDesk=_View.z>2.5;
    // 두 콘솔의 가이드 레일은 조금 다르며 손끝과 슬라이더는 동일한 진행값을 공유한다.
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
    float head=softRect(p,float4(1080.,476.,1379.,756.),19.);
    float shoulders=softRect(p,float4(1068.,710.,1438.,840.),33.);
    float weight=max(head,shoulders);
    float2 d=p-float2(1234.,742.);
    float angle=.018*_Engineer.z+.008*_Engineer.y;
    float2 move=float2(-1.35*_Engineer.z,2.35*_Engineer.y+.86*_Engineer.z);
    move+=angle*float2(-d.y,d.x);
    float pivot=1.-.64*smoothstep(676.,800.,p.y);
    weight*=lerp(smoothstep(1108.,1124.,p.x),1.,smoothstep(675.,739.,p.y));
    // The right jamb is visible directly above the headphone band.
    float jamb=smoothstep(1271.,1298.,p.x);
    weight*=1.-jamb*(1.-smoothstep(533.,609.,p.y));
    move.x*=1.-smoothstep(1270.,1340.,p.x);
    return p-move*weight*pivot;
}

half3 deskLights(float2 p,half3 c)
{
    bool largeDesk=_View.z>2.5;
    float4 scope=largeDesk?float4(667.,699.,964.,778.):float4(692.,693.,924.,776.);
    if(_View.z<1.5)scope=float4(730.,733.,936.,836.);
    float monitor=softRect(p,scope,6.);
    float cursor=lerp(scope.x,scope.z,_Engineer.w);
    float mark=1.-smoothstep(.38,2.1,abs(p.x-cursor));
    float activity=_TakeAmount*(.36+.51*_Clock.y+.13*abs(_Engineer.y));
    c*=1.-.64*monitor*(1.-_Clock.z);
    c+=monitor*(half3(.12,.49,.40)*mark*_TakeAmount+half3(.0,.10,.08)*activity*saturate(c.g*3.));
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

// 부드러운 그림자는 신발 밑과 스탠드에 놓이며 인물 레이어와 함께 페이드인한다. 원화 좌표를 사용하고 투명 텍스처 해상도에는 영향을 받지 않는다.
float footprint(float2 d,float2 radius)
{
    float2 uv=d/radius;
    float w=saturate(1.-dot(uv,uv));
    return w*w;
}

half3 floorLight(float2 p,half3 col)
{
    float id=_Clock.w;
    float2 d=p-float2(796.,631.);
    float haze=footprint(d+float2(7.,9.),float2(id==3.?161.:232.,26.));
    float contact;
    if(id==3.)
    {
        contact=footprint(d+float2(60.,4.),float2(62.,11.))+
                footprint(d-float2(31.,-17.),float2(62.,11.));
    }
    else if(id==1.)
    {
        contact=footprint(d-float2(52.,-1.),float2(68.,10.))+
                footprint(d+float2(52.,11.),float2(115.,17.))+
                footprint(d-float2(144.,-4.),float2(47.,12.));
    }
    else
    {
        contact=footprint(d+float2(23.,5.),float2(81.,13.))+
                footprint(d+float2(128.,13.),float2(71.,15.))+
                footprint(d-float2(94.,-9.),float2(80.,16.));
    }
    float weight=(.41*haze+.57*contact)*_TakeAmount;
    return col*(1.-half3(.90,.98,.81)*min(weight,.87));
}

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

// 원화의 따뜻한 색조로 눈꺼풀과 입술선을 국소적으로 다시 그린다. 얼굴 바깥 배경은 샘플링하지 않는다.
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
    // 양쪽 머리카락이 눈을 가리므로 눈꺼풀이 머리카락 끝과 코끝을 넘어가면 안 된다.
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

#include "StudioPlayers.cginc"
#include "StudioViolin.cginc"

half3 recordingArtist(float2 p,half3 base)
{
    half4 c;
    if(_Clock.w>2.5)c=studioViolin(p);
    else
    {
        float2 q=(p-float2(796.,631.))/.91+float2(256.,494.);
        if(any(q<0.) || any(q>512.))return base;
        if(_Clock.w<1.5)c=studioSage(q);
        else c=studioPlum(q);
    }
    c.a*=smoothstep(.045,.12,c.a);
    float shade=smoothstep(316.,649.,p.y);
    c.rgb*=lerp(half3(1.,.93,.84),half3(.82,.74,.73),shade);
    return lerp(base,c.rgb,c.a*_TakeAmount);
}

half4 boothFragment(BoothVertex i):SV_Target
{
    float height=max(paper.y,paper.x/_View.x);
    float2 size=float2(_View.x*height,height);
    float2 p=(float2(i.uv.x,1.-i.uv.y)-.5)*size+paper*.5;
    float2 uv=boothUV(p);
    float2 dx=ddx(uv), dy=ddy(uv);
    if(any(p<0.) || any(p>paper))
    {
        half3 edge=tex2Dlod(_MainTex,float4(uv,0.,6.)).rgb;
        return half4(edge*.4+half3(.009,.003,.008),1.);
    }
    if(_View.z>=2.)
    {
        if(p.x>1065. && p.x<1446. && p.y>470. && p.y<843.)uv=boothUV(monitorPose(p));
        if(p.x>835. && p.x<1078. && p.y>834.)uv=boothUV(mixingDesk(p));
    }
    half3 current=tex2Dgrad(_MainTex,uv,dx,dy).rgb;
    if(p.x>530. && p.x<1062. && p.y>109. && p.y<653.)
    {
        bool centre=p.x>640. && p.x<1002.;
        if(_Clock.z>.5 && _Clock.w<.5)
        {
            // Vocalist and microphone are native to each level's painting.
            half3 vocal=current;
            if(p.x>648. && p.x<916. && p.y<518.)vocal=singing(p,dx,dy);
            if(centre && _TakeAmount<1.)vocal=lerp(boothSurface(p,current,dx,dy),vocal,_TakeAmount);
            current=vocal;
        }
        else
        {
            if(centre)current=boothSurface(p,current,dx,dy);
            if(_TakeAmount>0.)current=recordingArtist(p,floorLight(p,current));
        }
    }
    if(p.x>651. && p.x<970. && p.y>680. && p.y<840.)current=deskLights(p,current);
    if(_Clock.z<.5 && p.x>1360. && p.y<161.)
    {
        float glow=softRect(p,float4(1371.,0.,1607.,155.),52.);
        current=lerp(current,half3(.105,.051,.059)+.104*current,glow);
    }
    return half4(current,1.);
}
