// 앞줄 두 좌석 사이에만 놓이는 모니터링 테이블. 스피커는 LV2, 파형은 LV3.
half4 workstation(float2 p)
{
    float2 q=(p-float2(578.,523.))/float2(516.,247.);
    if(_View.z<2. || any(q<0.) || any(q>1.))return 0.;
    half4 desk=tex2Dlod(_Players,float4(q.x,1.-q.y,0.,0.));
    if(_View.z<3.)
    {
        if(q.x>.26 && q.x<.74)desk.a*=smoothstep(.445,.46,q.y);
    }
    else
    {
        float cursor=.30+.40*frac(_Clock.x/8.);
        float light=1.-smoothstep(.001,.006,abs(q.x-cursor));
        desk.rgb+=half3(.52,.34,.18)*light*step(.07,q.y)*step(q.y,.37)*_Clock.z;
    }
    return desk;
}

half3 workshop(float2 p,half3 vacant,half3 band,half3 beat,half3 decor)
{
    float visible,eyes,hands,pose;
    if(p.x<498.)
    {
        visible=_Cast.y;
        eyes=box(p,float4(306,457,359,497));
        hands=max(strokeMask(p,float2(300,569),float2(379,545),24.),
                  strokeMask(p,float2(311,600),float2(380,583),24.));
        pose=max(eyes*_Blink.y,hands*_Gesture.y);
    }
    else if(p.x<825.)
    {
        visible=_Cast.x;
        eyes=max(box(p,float4(570,231,608,259)),box(p,float4(615,226,636,257)));
        hands=max(strokeMask(p,float2(544,330),float2(609,354),25.),
                  strokeMask(p,float2(617,321),float2(656,346),23.));
        pose=max(eyes*_Blink.x,hands*_Gesture.x);
    }
    else if(p.x<1132.)
    {
        visible=_Cast.z;
        eyes=max(box(p,float4(981,244,1005,268)),box(p,float4(1015,244,1046,271)));
        hands=max(strokeMask(p,float2(976,309),float2(916,342),22.),
                  strokeMask(p,float2(971,328),float2(986,351),20.));
        hands=max(hands,strokeMask(p,float2(1065,327),float2(1032,361),26.));
        pose=max(eyes*_Blink.z,hands*_Gesture.z);
    }
    else
    {
        visible=_Cast.w;
        eyes=box(p,float4(1351,446,1408,480));
        hands=max(strokeMask(p,float2(1287,514),float2(1362,550),25.),
                  strokeMask(p,float2(1328,584),float2(1401,596),26.));
        hands=max(hands,strokeMask(p,float2(1306,494),float2(1278,547),10.));
        pose=max(eyes*_Blink.w,hands*_Gesture.w);
    }
    if(_View.z<2.)
    {
        float floorBlend=smoothstep(509.,548.,p.y);
        float2 uv=paperUV(p);
        vacant=lerp(vacant,tex2Dlod(_Clean,float4(uv,0.,0.)).rgb,floorBlend);
        band=lerp(band,tex2Dlod(_Seated,float4(uv,0.,0.)).rgb,floorBlend);
    }
    if(p.y>529. && p.x>436. && p.x<574.)visible=_Cast.y;
    half3 col=lerp(vacant,lerp(band,beat,pose),visible*box(p,float4(112,130,1558,837)));
    float mask=0.;
    if(_View.z>=2.)mask=box(p,float4(95,108,358,320));
    if(_View.z>=3.)
    {
        mask=max(mask,box(p,float4(361,235,443,326)));
        float edge=1489.;
        if(_Cast.w>0.)edge+=23.*smoothstep(514.,625.,p.y);
        mask=max(mask,box(p,float4(edge,341,1679,695)));
    }
    col=lerp(col,decor,mask);
    if(_View.z>=2.)
    {
        half4 station=workstation(p);
        col*=1.-.34*oval(p,float2(836.,745.),float2(279.,48.));
        col=lerp(col,station.rgb,station.a);
    }
    if(_Cast.x>0. && _Gesture.x>0.)
        col+=half3(.29,.13,.04)*oval(p,float2(617,364),float2(7,4));
    return weather(p,col,_Cast.y>0.?float2(492,568):float2(-50.,0.));
}

// 后排走到桌边时，从前排的发梢和琴架后经过。
float workshopFront(float2 p)
{
    float left=max(oval(p,float2(262,430),float2(127,106)),oval(p,float2(199,470),float2(55,91)));
    float right=oval(p,float2(1397,430),float2(100,93));
    float desks=max(box(p,float4(270,546,481,667)),box(p,float4(1177,545,1420,672)));
    return max(workstation(p).a,max(desks,max(_Cast.y*left,_Cast.w*right)));
}
