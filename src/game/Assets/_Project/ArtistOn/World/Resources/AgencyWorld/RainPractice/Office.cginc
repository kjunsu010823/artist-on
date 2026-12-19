// 참석자의 몸, 책, 의자가 같은 경계에서 나타나도록 책상 위아래를 따로 나눈다.
half3 office(float2 p,half3 vacant,half3 band,half3 beat,half3 decor)
{
    float t=_View.y;
    float visible,pose,eyes,hands;
    float x=p.x, y=p.y;
    float left=349.+57.*smoothstep(457.,488.,y)*(1.-smoothstep(566.,606.,y))
                    +29.*smoothstep(581.,637.,y);
    float lamp=822.+61.*smoothstep(376.,403.,y)*(1.-smoothstep(567.,603.,y));
    float map=1058.-56.*smoothstep(495.,522.,y)*(1.-smoothstep(579.,608.,y));
    float right=1297.+23.*smoothstep(484.,547.,y)-79.*smoothstep(579.,636.,y);
    if(x<left)
    {
        visible=_Cast.y;
        eyes=box(p,float4(225,428,284,464));
        hands=max(strokeMask(p,float2(228,562),float2(294,522),25.),
                  strokeMask(p,float2(239,568),float2(313,566),23.));
        pose=max(eyes*_Blink.y,hands*_Gesture.y);
    }
    else if(p.x<596.)
    {
        visible=_Cast.x;
        eyes=max(box(p,float4(437,341,484,378)),box(p,float4(495,334,519,372)));
        hands=max(strokeMask(p,float2(425,481),float2(495,459),24.),
                  strokeMask(p,float2(482,453),float2(542,434),26.));
        hands=max(hands,strokeMask(p,float2(520,481),float2(548,470),19.));
        pose=max(eyes*_Blink.x,hands*_Gesture.x);
    }
    else if(x<lamp)
    {
        visible=_Staff.x;
        // 고개를 숙일 때 안경과 얼굴을 하나의 포즈로 전환한다.
        float head=box(p,float4(602,236,792,416));
        float pen=strokeMask(p,float2(654,456),float2(691,510),31.);
        float note=step(frac(t*.57),.34);
        pose=max(note*head,step(frac(t*1.14),.42)*pen);
    }
    else if(x<map)
    {
        visible=_Staff.y;
        float lids=box(p,float4(885,247,967,299));
        float page=box(p,float4(825,333,1000,443))*(1.-box(p,float4(762,393,892,461)));
        pose=max(step(frac(t*.35+.3),.09)*lids,step(frac(t*.49+.5),.36)*page);
    }
    else if(x<right)
    {
        visible=_Cast.z;
        eyes=max(box(p,float4(1119,365,1145,399)),box(p,float4(1156,368,1208,400)));
        hands=max(strokeMask(p,float2(1125,453),float2(1160,511),27.),
                  strokeMask(p,float2(1139,479),float2(1176,548),11.));
        hands=max(hands,strokeMask(p,float2(1182,502),float2(1227,503),23.));
        pose=max(eyes*_Blink.z,hands*_Gesture.z);
    }
    else
    {
        visible=_Cast.w;
        eyes=box(p,float4(1373,397,1444,432));
        hands=max(strokeMask(p,float2(1335,524),float2(1347,553),23.),
                  strokeMask(p,float2(1396,506),float2(1446,540),28.));
        hands=max(hands,strokeMask(p,float2(1406,534),float2(1433,553),24.));
        pose=max(eyes*_Blink.w,hands*_Gesture.w);
    }

    // 맨바닥과 소품을 비운 탁자를 공용으로 사용한다.
    // 전경의 탁자 모서리는 같은 바탕에서 이어지고, 의자 아래 그림자만 부드럽게 합친다.
    float weights=lerp(_Cast.y,_Cast.x,smoothstep(left-9.,left+9.,x));
    weights=lerp(weights,_Staff.x,smoothstep(574.,613.,x));
    weights=lerp(weights,_Staff.y,smoothstep(lamp-7.,lamp+7.,x));
    weights=lerp(weights,_Cast.z,smoothstep(map-9.,map+9.,x));
    weights=lerp(weights,_Cast.w,smoothstep(right-6.,right+6.,x));
    float table=smoothstep(576.,605.,y)*(1.-smoothstep(623.,639.,y));
    weights=lerp(weights,0.,table*box(p,float4(361.,558.,1251.,658.)));
    float occupied=weights*box(p,float4(42,169,1610,807));
    half3 col=lerp(vacant,lerp(band,beat,pose*visible),occupied);
    // 발표자가 없는 자리에서 서류가 조명 뒤에 잘려 남지 않게 한다.
    if(_Staff.x>0. && _Staff.y<.5)
        col=lerp(col,decor,box(p,float4(799,365,889,455)));
    float mask=0.;
    if(_View.z>=2.)
    {
        mask=box(p,float4(534,97,913,265));
        if(_Staff.y>0.)mask*=1.-box(p,float4(846,179,982,297));
        if(_Staff.x>0.)mask*=1.-box(p,float4(631,243,724,287));
        float clock=box(p,float4(870,481,925,557));
        clock*=1.-smoothstep(921.,925.,x);
        mask=max(mask,clock);
    }
    if(_View.z>=3.)
    {
        mask=max(mask,box(p,float4(1050,81,1174,245)));
        mask=max(mask,box(p,float4(22,98,249,301)));
        mask=max(mask,box(p,float4(25,298,82,398)));
    }
    return weather(p,lerp(col,decor,mask),float2(-50.,0.));
}
