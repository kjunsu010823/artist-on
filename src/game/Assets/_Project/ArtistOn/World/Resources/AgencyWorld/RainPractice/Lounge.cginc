half3 visitor(float2 p,int id)
{
    float4 uv=float4(paperUV(p),0.,.45);
    if(id==0)return tex2Dlod(_Deck0,uv).rgb;
    if(id==1)return tex2Dlod(_Deck1,uv).rgb;
    return tex2Dlod(_Deck2,uv).rgb;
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
            if(seat==3)pose=_Gesture[owner]*box(p,float4(1246,362,1332,467));
        }
        else if(seat==0)
        {
            pose=change(p,0,float4(309,337,389,384),float4(254,377,457,557));
        }
        else if(seat==1)
        {
            pose=change(p,1,float4(569,356,678,433),float4(522,436,749,576));
        }
        else if(seat==2)
        {
            pose=change(p,2,float4(917,365,1006,455),float4(874,462,1026,572));
        }
        else
        {
            pose=change(p,3,float4(1342,318,1430,383),float4(1240,356,1411,474));
        }
        // 暖色墙面上能看出不同原画的底色，越过发梢后用较宽的过渡带。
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
    return weather(p,col,mug);
}
