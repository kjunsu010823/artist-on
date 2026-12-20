// Navy's drawing uses its own 1024 x 1536 registration. All bow landmarks
// below are in the shoulder's coordinate system before the body leans.
float4 _StudioBow; // draw, stopping hand, sway, nod

half4 rosin(half4 col,half3 pigment,float mask)
{
    float a=mask+col.a*(1.-mask);
    return half4(lerp(col.rgb,boothInk(pigment),mask/max(.0001,a)),a);
}

half4 studioBow(half4 c,float along,float across)
{
    // Occlude the grip under the curled fingers. The ferrule and screw extend
    // past the palm, while the horsehair meets the bridge on a fixed line.
    float visible=smoothstep(18.,31.,abs(along));
    float f=saturate((along+29.)/511.);
    float arch=17.-6.*(4.*f*(1.-f));
    float endCap=1.-smoothstep(466.,481.,along);
    float span=smoothstep(-64.,-56.,along)*endCap;
    float tip=smoothstep(455.,476.,along);
    float frog=1.-smoothstep(-30.,-18.,along);
    float rib=across+arch-10.*tip;
    float band=1.-smoothstep(2.,6.,abs(across));
    float wood=1.-smoothstep(3.,7.,abs(rib));
    float ferrule=frog*(1.-smoothstep(8.,12.,abs(rib-5.)));
    float hair=smoothstep(-44.,-33.,along)*band;
    float ink=max(max(wood,hair),ferrule);
    half3 stick=lerp(half3(.23,.089,.047),half3(.81,.364,.12),1.-smoothstep(.1,4.,abs(rib+1.4)));
    half3 ivory=lerp(half3(.70,.424,.209),half3(1.,.862,.55),1.-smoothstep(1.,4.,abs(across+1.)));
    half3 color=lerp(ivory,stick,wood);
    color=lerp(color,half3(.164,.080,.082),ferrule);
    float gold=max(1.-smoothstep(1.,4.,abs(along+53.)),tip)*ink;
    return rosin(c,lerp(color,half3(.96,.72,.37),gold),visible*span*ink);
}

half3 violinEyes(half3 c,float2 p,float blink,bool farEye)
{
    float2 offset=p-(farEye?float2(527.,271.):float2(472.,294.));
    float2 d=float2(dot(offset,float2(.908,-.419)),dot(offset,float2(.419,.908)));
    float radius=farEye?12.:31.;
    float w=d.x/radius;
    float mid=5.-6.*w*w;
    float mask=1.-smoothstep(.91,1.15,abs(w));
    mask*=1.-smoothstep(15.,22.,abs(d.y));
    float y=lerp(-17.,mid,blink);
    float lidMask=(1.-smoothstep(y-2.,y+1.5,d.y));
    lidMask=lerp(lidMask,1.,smoothstep(.6,.95,blink));
    float lash=(1.-smoothstep(1.,4.,abs(d.y-y)))*smoothstep(0.,.32,1.-w*w);
    half3 skin=lerp(half3(.974,.58,.34),half3(1.,.712,.453),saturate((d.y+20.)/31.));
    c=lerp(c,boothInk(skin),mask*lidMask*smoothstep(.02,.33,blink));
    return lerp(c,boothInk(half3(.186,.073,.034)),lash*blink);
}

// The sleeve and hand pass in front of the pocket. Keep the buttons on
// the jacket and restore the thin strip of cloth uncovered by the stroke.
float cuffMask(float2 v)
{
    float x=v.x;
    float top=545.+.23*(x-330.)-25.*smoothstep(414.,471.,x)
              +30.*smoothstep(490.,525.,x);
    float bottom=655.-46.*smoothstep(362.,403.,x)
                +5.*smoothstep(404.,423.,x)+26.*smoothstep(446.,474.,x)
                -35.*smoothstep(491.,522.,x);
    return smoothstep(-2.4,2.4,min(min(v.y-top,bottom-v.y),522.-x));
}

half4 navyPaint(float2 p)
{
    float2 uv=float2(p.x/1024.,1.-p.y/1536.);
    float2 pixel=(_View.w/.396)/float2(1024.,1536.);
    return tex2Dgrad(_StudioViolin,uv,float2(pixel.x,0.),float2(0.,pixel.y));
}

half4 studioViolin(float2 paperPoint)
{
    // Fit the standing figure between the pool of light and the window sill.
    float2 q=(paperPoint-float2(793.,139.))/.396+float2(472.,0.);
    q.y+=clamp(q.y-850.,0.,422.)*.65;
    if(q.x<0. || q.x>1024. || q.y< -56. || q.y>1536.)return 0.;
    float draw=1.-2.*_StudioBow.x;
    float note=_StudioBow.y;
    float sway=_StudioBow.z;
    float bob=_StudioBow.w;

    float2 trunk=spNod(q,float2(440.,850.),.026*sway+.008*bob,float2(0.,3.6*bob));
    q=lerp(trunk,q,smoothstep(814.,1228.,q.y));
    // Set up the bow in the same space as the instrument. Shift along its
    // axis through a constant point between the bridge and fingerboard.
    float2 bridge=float2(630.,370.);
    float2 rest=float2(478.,593.);
    float2 axis=normalize(bridge-rest+float2(5.*note,0.));
    float2 grip=bridge-axis*(length(bridge-rest)-62.*draw);
    float2 rel=q-grip;
    float along=dot(rel,axis);
    float across=dot(rel,float2(-axis.y,axis.x));
    float2 p=q;
    float2 wrist=q;
    // Forearm and wrist rotate around the elbow. Only the small elbow
    // displacement reaches the shoulder. The grip keeps its own local pose.
    if(q.x<660. && q.y>450. && q.y<812.)
    {
        float2 elbow=float2(233.,579.);
        float2 joint=elbow+float2(11.*draw-3.*sway,-14.*draw);
        float2 arm=grip-joint;
        float2 bind=rest-elbow;
        float a=(arm.y*bind.x-arm.x*bind.y)/dot(bind,bind);
        float2 hand=spNod(q,rest,.53*a,grip-rest);
        float2 sleeve=spNod(q,elbow,a,joint-elbow);
        float fraction=dot(q-joint,arm)/dot(arm,arm);
        float2 forearm=lerp(sleeve,hand,smoothstep(.05,.71,fraction));
        wrist=forearm;
        float y=lerp(579.,grip.y,saturate(fraction));
        float edge=smoothstep(max(455.,y-128.),y-48.,q.y)*(1.-smoothstep(y+55.,799.,q.y));
        edge*=1.-smoothstep(grip.x+53.,grip.x+142.,q.x);
        p=lerp(q,forearm,edge*(1.-smoothstep(304.,361.,q.x)));
    }
    // Finger pressure, vibrato, tilt at the chin rest. The bridge, scroll
    // and instrument body remain rigid beneath the fingertips.
    float fingers=softRect(q,float4(739.,331.,877.,480.),27.);
    p.x-=(5.5*note+1.6*sin(29.*_View.y))*fingers;
    p.y-=1.8*note*fingers;
    float2 head=spNod(q,float2(471.,366.),.024*bob-.009*sway,float2(0.,1.8*bob));
    head=lerp(float2(471.,366.),head,.88);
    float neck=1.-smoothstep(348.,412.,q.y+max(q.x-505.,0.)*.76);
    p=lerp(p,head,neck);

    half4 c=navyPaint(p);
    if(q.x>291. && q.x<591. && q.y>473. && q.y<735.)
    {
        float area=smoothstep(291.,329.,q.x);
        float2 cloth=q;
        cloth.y=665.+abs(q.y-648.)*.128;
        cloth.x+=.058*(q.y-648.);
        float top=533.+18.*smoothstep(318.,391.,p.x)-12.*smoothstep(412.,465.,p.x);
        float bottom=667.-36.*smoothstep(372.,412.,p.x)+25.*smoothstep(432.,464.,p.x);
        float jacket=softRect(p,float4(276.,top,545.,bottom),12.);
        half4 under=lerp(c,navyPaint(cloth),jacket*area);
        float cuff=cuffMask(wrist);
        c=lerp(under,navyPaint(wrist),cuff*area);
    }
    float close=spBlink(_View.y+1.37,3.13);
    if(close>0. && p.y>221. && p.y<346. && p.x>410. && p.x<560.)
    {
        c.rgb=violinEyes(c.rgb,p,close,false);
        c.rgb=violinEyes(c.rgb,p,close,true);
    }
    if(abs(across)<35. && along>-67. && along<483.)c=studioBow(c,along,across);
    return c;
}
