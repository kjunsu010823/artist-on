// 1인 악기 녹음 장면은 같은 빈 배경판을 재사용한다. 윗줄은 완전한 기본 자세이고 눈꺼풀과 연주 영역만 아랫줄에서 가져온다.
half3 soloInstrument(float2 p,half3 col,int id)
{
    float2 q=(p-float2(1268.,790.))/.94+float2(256.,498.);
    if(any(q<1.) || any(q>511.))return col;
    float eyes,hands;
    if(id==1)
    {
        eyes=box(q,float4(269,132,310,168));
        hands=max(strokeMask(q,float2(269,270),float2(342,276),20.),
                  strokeMask(q,float2(316,248),float2(366,258),19.));
    }
    else if(id==2)
    {
        eyes=max(box(q,float4(167,113,211,149)),box(q,float4(219,109,245,140)));
        float sticks=max(strokeMask(q,float2(265,229),float2(323,165),5.),
                         strokeMask(q,float2(265,219),float2(329,180),5.));
        hands=max(sticks,strokeMask(q,float2(239,217),float2(272,214),23.));
        hands=max(hands,strokeMask(q,float2(185,262),float2(217,261),19.));
        hands=max(hands,strokeMask(q,float2(212,264),float2(272,277),6.));
    }
    else
    {
        eyes=max(box(q,float4(175,100,209,139)),box(q,float4(211,109,257,148)));
        hands=max(strokeMask(q,float2(134,244),float2(179,260),23.),
                  strokeMask(q,float2(309,259),float2(338,230),21.));
    }
    float pose=max(eyes*_Blink[id],hands*_Gesture[id]);
    float2 at=float2((q.x+512.*(id-1))/1536.,1.-q.y/1024.);
    half4 cel=tex2Dlod(_Players,float4(at,0.,0.));
    if(pose>0.)cel=lerp(cel,tex2Dlod(_Players,float4(at-float2(0.,.5),0.,0.)),pose);
    float2 shade=(q-float2(256.,479.))/float2(213.,29.);
    col*=1.-.43*saturate(1.-dot(shade,shade));
    return lerp(col,cel.rgb,smoothstep(.07,.94,cel.a));
}

half3 recording(float2 p,half3 vacant,half3 band,half3 beat,half3 decor)
{
    int take=(int)_SoloTake-1;
    bool solo=take>0;
    float visible,pose;
    if(p.x<383.)
    {
        visible=_Cast.x;
        float lid=max(box(p,float4(208,302,242,338)),box(p,float4(246,295,273,325)));
        float hand=strokeMask(p,float2(165,342),float2(170,379),17.);
        pose=max(_Blink.x*lid,_Gesture.x*max(hand,box(p,float4(242,328,265,351))));
    }
    else if(p.x<960.)
    {
        visible=_Cast.y;
        float fingers=max(strokeMask(p,float2(615,607),float2(674,597),19.),
                          strokeMask(p,float2(635,544),float2(689,525),17.));
        pose=max(_Blink.y*box(p,float4(578,436,627,476)),_Gesture.y*fingers);
    }
    else if(p.x<1245.)
    {
        visible=_Cast.z;
        float lid=max(box(p,float4(1042,336,1083,372)),box(p,float4(1091,336,1116,365)));
        float fist=strokeMask(p,float2(1045,458),float2(1071,433),26.);
        pose=max(_Blink.z*lid,_Gesture.z*max(fist,box(p,float4(1078,372,1106,389))));
    }
    else
    {
        visible=_Cast.w;
        float phones=strokeMask(p,float2(1508,443),float2(1507,498),24.);
        float thumb=strokeMask(p,float2(1348,545),float2(1352,575),15.);
        pose=max(_Blink.w*box(p,float4(1408,402,1450,443)),_Gesture.w*max(phones,thumb));
    }
    if(solo || (_Cast.z+_Cast.w==0. && p.x>960.))
    {
        float weight=smoothstep(962.,1008.,p.x)*smoothstep(302.,358.,p.y);
        vacant=lerp(vacant,tex2Dlod(_Clean,float4(paperUV(p),0.,.25)).rgb,weight);
    }
    if(solo) visible=0.;
    half3 col=lerp(vacant,lerp(band,beat,pose),visible*box(p,float4(117,196,1562,830)));
    if(_Staff.z>0.)
    {
        float4 uv=float4(paperUV(p),0.,.45);
        float behind=box(p,float4(562,245,751,424));
        if(_Cast.y>0. && !solo)
        {
            // 엔지니어의 머리카락은 전경에 두어 지휘 레이어가 눈 깜박임을 가리지 않게 한다.
            behind*=1.-box(p,float4(549,386,631,442));
            col=lerp(col,tex2Dlod(_Producer,uv).rgb,behind);
        }
        else
        {
            behind=max(behind,box(p,float4(563,413,668,493)));
            behind=max(behind,box(p,float4(575,479,629,536)));
            col=lerp(col,tex2Dlod(_ProducerAlone,uv).rgb,behind);
        }
    }
    float mask=0.;
    if(_View.z>=2.)
    {
        if(dot(_Cast,float4(1.,1.,1.,1.))>0.)mask=box(p,float4(168,77,341,165));
        float meters=box(p,float4(485,157,643,339));
        if(_Cast.y>0. && !solo)meters*=1.-box(p,float4(460,304,560,368));
        if(_Staff.z>0.)meters*=1.-box(p,float4(573,258,670,385));
        mask=max(mask,meters);
        mask=max(mask,box(p,float4(657,413,725,509)));
        mask=max(mask,box(p,float4(829,435,909,541)));
        if(_Cast.x>0.)
            decor+=half3(.38,.06,.02)*oval(p,float2(246,121),float2(32,11))*(.6+.4*sin(_View.y*4.));
    }
    if(_View.z>=3.)
    {
        mask=max(mask,box(p,float4(716,163,866,324)));
        mask=max(mask,box(p,float4(938,133,1092,_Cast.z>0.?251.:303.)));
        mask=max(mask,box(p,float4(753,654,963,815)));
        float edge=1517.;
        if(_Cast.w>0.)edge+=30.*(1.-smoothstep(493.,552.,p.y));
        mask=max(mask,box(p,float4(edge,488,1674,801)));
    }
    col=lerp(col,decor,mask);
    if(any(_Cast))
    {
        float cursor=733.+86.*frac((_Clock.z>0.?_Clock.x:_View.y*1.35)/4.);
        col+=half3(.12,.41,.34)*box(p,float4(730,435,823,488))*(1.-smoothstep(1.,3.,abs(p.x-cursor)));
    }
    if (_Cast.w==0. || solo || p.y<300. || p.x>1550.)
        col=weather(p,col,float2(-60,0));
    if (solo && _Cast[max(0,take)]>0.) col=soloInstrument(p,col,take);
    return col;
}
