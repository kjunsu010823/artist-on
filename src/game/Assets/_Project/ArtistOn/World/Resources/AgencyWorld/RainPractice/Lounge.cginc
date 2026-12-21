half3 visitor(float2 p,int id)
{
    float4 uv=float4(paperUV(p),0.,.45);
    if(id==0)return tex2Dlod(_Deck0,uv).rgb;
    if(id==1)return tex2Dlod(_Deck1,uv).rgb;
    return tex2Dlod(_Deck2,uv).rgb;
}

// -1 in hand or absent, 1 parked on the armrest.
float _LoungeCup;

half3 sofaCup(float2 p, half3 col, float2 centre)
{
    float2 d=p-centre;
    if(abs(d.x)>37. || abs(d.y)>29.) return col;
    col*=1.-.36*oval(d,float2(1.,21.),float2(24.,5.));
    // The original fingers overlap the glaze on both edges. Sample the clean
    // centre of the ceramic below the rim, including the painted reflection.
    float rim=oval(d,float2(0.,-17.),float2(20.,4.9));
    float width=18.7-.06*d.y;
    float body=smoothstep(-1.,.6,min(width-abs(d.x),min(d.y+17.,21.-.009*d.x*d.x-d.y)));
    float2 handle=(d-float2(-19.,2.))/float2(11.,12.);
    float ring=1.-smoothstep(.16,.25,abs(length(handle)-.78));
    float2 sampleAt=float2(374.+d.x*lerp(.54,1.,rim),clamp(481.+d.y,460.,503.));
    half3 glaze=tex2Dlod(_Band,float4(paperUV(sampleAt),0.,.35)).rgb;
    col=lerp(col,glaze*.8,ring);
    return lerp(col,glaze,max(body,rim));
}

float loungeEyes(float2 p,float4 a,float4 b)
{
    return max(box(p,a),box(p,b));
}

half3 lounge(float2 p,half3 vacant,half3 band,half3 beat,half3 decor)
{
    float border=468.+110.*smoothstep(535.,628.,p.y);
    int seat=p.x<border?0:p.x<790.?1:p.x<1090.?2:3;
    int owner=(int)_LoungeSeats[seat]-1;
    half3 col=vacant;
    if(owner>=0)
    {
        float pose=0.;
        half3 actor=band;
        if(owner!=seat)
        {
            actor=visitor(p,seat==3?owner:seat);
            if(seat==3 && _Gesture[owner]>0.)
            {
                // All three alternate plates share the arm pivot, but the sleeves
                // belong to different people. Lift the fingertips on their own cel.
                float hand=box(p,float4(1267.,371.,1333.,429.));
                if(hand>0.)
                {
                    float2 q=p+float2(0.,clamp(.18*(1331.-p.x),0.,10.));
                    half3 lifted=visitor(q,owner);
                    float fade=smoothstep(419.,425.,q.y)*(1.-smoothstep(1296.,1307.,p.x));
                    actor=lerp(actor,lerp(lifted,vacant,fade),hand);
                }
                pose=box(p,float4(1251.,423.,1326.,463.));
            }
        }
        else if(seat==0)
        {
            float eyes=loungeEyes(p,float4(305,343,346,390),float4(352,334,384,378));
            float hands=box(p,float4(226,374,451,557));
            // The cheek slopes down under the near eye, then rises at the lip.
            // Keep a full pixel of separation even at the reduced render scale.
            float jaw=max(379.+12.*(1.-smoothstep(345.,352.,p.x)),412.-.72*(p.x-292.));
            hands*=smoothstep(jaw,jaw+3.,p.y);
            // On the far sleeve the whole elbow is lower than the mouth.
            hands=max(hands,box(p,float4(226,437,325,555)));
            pose=max(_Blink.x*eyes,_Gesture.x*hands);
        }
        else if(seat==1)
        {
            float eyes=loungeEyes(p,float4(595,381,640,418),float4(643,385,675,421));
            float book=box(p,float4(522,436,731,560));
            pose=max(_Blink.y*eyes,_Gesture.y*book);
        }
        else if(seat==2)
        {
            float eyes=loungeEyes(p,float4(918,392,961,438),float4(968,377,997,420));
            float phone=box(p,float4(867,472,1030,585));
            pose=max(_Blink.z*eyes,_Gesture.z*phone);
        }
        else
        {
            float eye=box(p,float4(1364,329,1411,364));
            float hand=box(p,float4(1250,365,1412,464));
            hand*=smoothstep(366.,372.,p.y-.43*max(0.,p.x-1342.));
            pose=max(_Blink.w*eye,_Gesture.w*hand);
        }
        // 따뜻한 색의 벽에서 원화별 기본색 차이가 보이므로 머리카락 끝을 지난 부분에 더 넓은 전환 영역을 사용한다.
        float left=seat==0?161.:seat==1?border:seat==2?790.:1090.;
        float right=seat==0?border:seat==1?790.:seat==2?1090.:1590.;
        float top=seat==0?246.:seat==1?237.:seat==2?286.:190.;
        float fade=lerp(39.,10.,smoothstep(395.,536.,p.y));
        float silhouette=smoothstep(0.,fade,min(p.x-left,right-p.x));
        silhouette*=smoothstep(top-78.,top,p.y)*(1.-smoothstep(800.,847.,p.y));
        col=lerp(vacant,lerp(actor,beat,pose),silhouette);
    }
    float mask=0.;
    if(_View.z>=2.)
    {
        mask=box(p,float4(379,108,623,252));
        mask=max(mask,box(p,float4(1026,259,1139,426)));
    }
    if(_View.z>=3.)
    {
        mask=max(mask,box(p,float4(650,107,1076,251)));
        mask=max(mask,box(p,float4(989,222,1033,301)));
    }
    col=lerp(col,decor,mask);
    if(_LoungeSeats.w>0.)
    {
        float phase=_View.y*3.491;
        float2 labelPos=float2(1234.,446.)+float2(cos(phase)*15.,sin(phase)*4.);
        col+=half3(.38,.24,.11)*oval(p,labelPos,float2(3.5,2.2));
    }
    float2 mug=float2(-60,0);
    if(_LoungeSeats.x==1.)mug=_Gesture.x>0.?float2(364,403):float2(374,463);
    if(_LoungeSeats.x==4.)mug=float2(370,469);
    if(_LoungeCup>0. && _LoungeSeats.x==0.)
    {
        float2 centre=float2(212.,523.);
        col=sofaCup(p,col,centre);
        mug=centre-float2(0.,17.);
    }
    // The deck operator is in front of the rain-streaked glass.
    if(_LoungeSeats.w>0. && p.x>1276. && p.x<1566. && p.y>208.)return col;
    return weather(p,col,mug);
}
