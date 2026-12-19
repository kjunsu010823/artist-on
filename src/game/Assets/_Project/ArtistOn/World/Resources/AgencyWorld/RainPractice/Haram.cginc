// 角色独立图集。以两脚中点为局部原点，向右、向下为正，房间道具由调用方遮挡。
sampler2D _Haram;
float4 _HaramPose; // 手臂、眼睛、口型、保留
half4 haramTex(float2 p)
{
    return tex2Dlod(_Haram,float4(p.x/512.,1.-p.y/512.,0.,0.));
}

half4 haramCel(float2 local)
{
    float2 q=local+float2(161.,491.);
    if (any(q<0.) || q.x>=221. || q.y>=503.) return 0.;
    half4 body=haramTex(q);
    if (_HaramPose.x==0. && q.x>=38. && q.x<170. && q.y>=158. && q.y<346.)
        return haramTex(q+float2(188.,-152.));

    // 两种眼神和三种口型可独立曝光。只在脸部范围内换色，发梢和下颌轮廓不变化。
    if (q.x>110. && q.x<196. && q.y>86. && q.y<149.)
    {
        bool lips=q.x>153. && q.x<181. && q.y>125.;
        float pose=lips?_HaramPose.z:(_HaramPose.y>0.?1.:0.);
        if (pose>0.)
        {
            half4 patch=haramTex(q+float2(260.,pose==2.?268.:344.));
            body.rgb=lerp(body.rgb,patch.rgb,patch.a);
        }
    }
    return body;
}
