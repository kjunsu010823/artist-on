// 매니저의 머리, 등받이, 장부와 의자 다리만 가져온다.
// 벽면과 바닥의 조명은 인원이나 자세에 관계없이 비어 있는 원화에서 유지한다.
float managerShape(float2 p)
{
    float2 h=(p-float2(697.,333.))/float2(97.,86.);
    float head=1.-smoothstep(.88,1.05,dot(h,h));
    head=max(head,strokeMask(p,float2(643,289),float2(683,275),34.));
    float chair=box(p,float4(603,386,810,519))*(1.-smoothstep(501.,519.,p.y));
    float book=smoothstep(613.,638.,p.x)*(1.-smoothstep(546.,563.,p.y));
    book*=box(p,float4(605,490,828,569));
    // 가구의 하단은 다리 윤곽을 따라 감쇠시켜 양옆에 밝은 사각 반사가 남지 않게 한다.
    float rise=saturate((p.y-630.)/85.);
    float bottom=smoothstep(620.,631.,p.y)*(1.-smoothstep(742.,755.,p.y));
    bottom*=smoothstep(634.-18.*rise,647.-14.*rise,p.x);
    bottom*=1.-smoothstep(799.+9.*rise,811.+14.*rise,p.x);
    bottom*=1.-smoothstep(711.,730.,p.y)*(1.-smoothstep(649.,688.,p.x));
    float shade=box(p,float4(754,394,890,580));
    shade*=1.-smoothstep(563.,580.,p.y);
    shade*=1.-smoothstep(866.,890.,p.x)*smoothstep(453.,483.,p.y);
    return smoothstep(604.,610.,p.x)*max(max(head,chair),max(book,max(bottom,shade)));
}

// 발표자의 종이가 움직여도 앞에 있는 조명은 고정한다.
float greenShade(float2 p)
{
    float y=p.y;
    float w=49.+6.*smoothstep(415.,440.,y);
    float glass=box(p,float4(820.-w,410.,820.+w,456.));
    float cap=box(p,float4(794,400,848,416));
    return max(max(cap,glass),box(p,float4(757,426,884,442)));
}

float officeRim(float2 p)
{
    // 탁자 양끝에서 앞쪽 두 사람의 무릎과 소매는 상판보다 앞에 놓인다.
    float left=225.+51.*smoothstep(599.,612.,p.y)+14.*smoothstep(611.,635.,p.y);
    float right=1335.-.47*(p.y-575.);
    float between=(_Cast.y>0.?smoothstep(left,left+5.,p.x):1.)*
                  (_Cast.w>0.?1.-smoothstep(right-6.,right,p.x):1.);
    float rim=smoothstep(583.,595.,p.y)*(1.-smoothstep(627.,635.,p.y));
    return rim*between;
}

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
        float head=strokeMask(p,float2(694,341),float2(731,354),59.);
        head=max(head,strokeMask(p,float2(747,331),float2(754,359),34.));
        head=max(head,box(p,float4(675,375,747,415)));
        float pen=box(p,float4(621,431,719,519));
        pen=max(pen,strokeMask(p,float2(676,450),float2(717,504),9.));
        pen=max(pen,strokeMask(p,float2(653,462),float2(686,526),6.));
        float note=step(frac(t*.57),.34);
        pose=max(note*head,step(frac(t*1.14),.42)*pen);
    }
    else if(x<map)
    {
        visible=_Staff.y;
        float lids=max(box(p,float4(888,266,917,296)),box(p,float4(923,256,962,286)));
        pose=step(frac(t*.35+.3),.09)*lids;
        // 미소 원화의 눈높이를 기본 얼굴에 맞춰 이마와 입술은 바꾸지 않는다.
        if(pose>0.)beat=tex2Dlod(_Beat,float4(paperUV(p+float2(0.,x<920.?3.:5.)),0.,0.)).rgb;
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

    float weights=lerp(_Cast.y,_Cast.x,smoothstep(left-9.,left+9.,x));
    float manager=_Staff.x*managerShape(p);
    weights=lerp(weights,manager,smoothstep(576.,606.,x));
    weights=lerp(weights,_Staff.y,smoothstep(lamp-6.,lamp+6.,x));
    weights=lerp(weights,_Cast.z,smoothstep(map-9.,map+9.,x));
    weights=lerp(weights,_Cast.w,smoothstep(right-6.,right+6.,x));

    // 사람을 합성한 뒤에도 상판의 연속된 앞면과 뒤쪽 스탠드의 바닥은 한 장으로 처리한다.
    float occupied=weights*box(p,float4(42,169,1610,807))*(1.-officeRim(p));
    if(_Cast.y<.5)occupied*=1.-box(p,float4(188,474,365,562));
    half3 actor=lerp(band,beat,pose*visible);
    // 짙은 회색 소매와 재킷에 실내 조명의 따뜻한 반사광을 준다.
    float jacket=strokeMask(p,float2(682,449),float2(753,462),43.);
    jacket=max(jacket,strokeMask(p,float2(666,440),float2(649,479),21.));
    float fabric=jacket*(1.-smoothstep(.10,.22,abs(actor.r-actor.b)));
    actor+=half3(.065,.014,-.009)*fabric*_Staff.x;
    half3 col=lerp(vacant,actor,occupied);
    if(_Staff.y>0.)
    {
        float page=box(p,float4(825,333,1000,443));
        col=lerp(col,lerp(band,beat,step(frac(t*.49+.5),.36)),page);
    }
    // 발표자가 없을 때는 서류와 그 뒤의 의자를 배경 위로 가져오지 않는다.
    if(_Staff.x>0.)
    {
        if(_Staff.y<.5)
            col=lerp(col,decor,box(p,float4(795,360,890,456)));
        else col=lerp(col,band,greenShade(p));
    }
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
