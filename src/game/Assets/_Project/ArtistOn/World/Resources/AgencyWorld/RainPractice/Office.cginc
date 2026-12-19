half3 office(float2 p, half3 vacant, half3 band, half3 beat, half3 decor)
{
    float visible,pose;
    float t=_View.y;
    if(p.x<344.)
    {
        visible=_Cast.y;
        pose=change(p,1,float4(217,407,292,483),float4(203,487,332,591));
    }
    else if(p.x<596.)
    {
        visible=_Cast.x;
        pose=change(p,0,float4(426,318,525,397),float4(399,401,571,514));
    }
    else if(p.x<823.)
    {
        visible=_Staff.x;
        float note=step(frac(t*.57),.34);
        pose=max(note*box(p,float4(600,235,792,413)),
                 step(frac(t*1.14),.42)*box(p,float4(608,433,806,542)));
    }
    else if(p.x<1070.)
    {
        visible=_Staff.y;
        pose=max(step(frac(t*.35+.3),.09)*box(p,float4(881,241,976,316)),
                 step(frac(t*.49+.5),.36)*box(p,float4(826,328,999,445)));
    }
    else if(p.x<(p.y>610.?1247.:1292.))
    {
        visible=_Cast.z;
        pose=change(p,2,float4(1111,343,1213,419),float4(1095,427,1247,556));
    }
    else
    {
        visible=_Cast.w;
        pose=change(p,3,float4(1377,387,1454,454),float4(1307,456,1479,578));
    }
    half3 col=lerp(vacant,lerp(band,beat,pose),visible*box(p,float4(30,167,1634,817)));
    float mask=0.;
    if(_View.z>=2.)
    {
        mask=box(p,float4(534,97,913,265));
        if(_Staff.y>0.)mask*=1.-box(p,float4(846,179,982,297));
        if(_Staff.x>0.)mask*=1.-box(p,float4(631,243,724,287));
        mask=max(mask,box(p,float4(864,478,929,563)));
    }
    if(_View.z>=3.)
    {
        mask=max(mask,box(p,float4(1050,81,1174,245)));
        mask=max(mask,box(p,float4(22,98,249,301)));
        mask=max(mask,box(p,float4(25,298,82,398)));
    }
    return weather(p,lerp(col,decor,mask),float2(420,530));
}
