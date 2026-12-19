// 两张静态手臂与外套共用图集。手掌在麦克风之前，外套在其后。
sampler2D _GripArt;
float4 _Grip;
half4 gripArt(float2 at)
{
    return tex2Dlod(_GripArt,float4(at.x/512.,1.-at.y/192.,0.,0.));
}

half4 jacket(float2 q,half4 cel)
{
    float band=min(min(q.x-45.,194.-q.x),min(q.y-159.,312.-q.y));
    if (band<=0.) return cel;
    return lerp(cel,gripArt(q+float2(-39.,-150.)),smoothstep(0.,10.,band));
}

half4 handPose(float2 p)
{
    if (_Grip.x>0.)
    {
        float2 at=p-float2(540.,352.);
        if (any(at<0.) || at.x>=184. || at.y>=128.) return 0.;
        return gripArt(at+float2(168.,0.));
    }
    float2 rest=p-float2(514.,364.);
    if (any(rest<0.) || rest.x>=132. || rest.y>=184.) return 0.;
    return gripArt(rest+float2(360.,0.));
}
