// 角色独立图集。以两脚中点为局部原点，向右、向下为正，房间道具由调用方遮挡。
sampler2D _Haram;
float4 _HaramPose; // 手臂、眼睛、口型、步态
half4 haramTex(float2 p)
{
    return tex2Dlod(_Haram,float4(p.x/1536.,1.-p.y/512.,0.,0.));
}

half4 haramCel(float2 local)
{
    float stepIndex=_HaramPose.w;
    if (stepIndex>0.)
    {
        // 四张行走原画按脚底对齐，窄帧和宽帧交替排布。
        bool passing=stepIndex==2. || stepIndex==4.;
        float pivot=stepIndex==1.?667.:stepIndex==2.?934.:stepIndex==3.?1177.:1443.;
        float start=stepIndex==1.?520.:stepIndex==2.?808.:stepIndex==3.?1032.:1320.;
        float2 at=local+float2(pivot,495.);
        if (at.x<=start || at.x>=start+(passing?210.:276.) || at.y<=4. || at.y>=507.) return 0.;
        return haramTex(at);
    }
    float2 q=local+float2(161.,491.);
    if (any(q<0.) || q.x>=221. || q.y>=503.) return 0.;
    float arm=_HaramPose.x;
    if (arm!=3. && q.x>=38. && q.x<170. && q.y>=158. && q.y<(arm==0.?346.:298.))
    {
        float2 origin=arm==0.?float2(224.,4.):arm==1.?float2(224.,204.):
                      arm==2.?float2(368.,204.):arm==4.?float2(224.,352.):float2(368.,4.);
        return haramTex(q-float2(36.,156.)+origin);
    }
    half4 body=haramTex(q);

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
