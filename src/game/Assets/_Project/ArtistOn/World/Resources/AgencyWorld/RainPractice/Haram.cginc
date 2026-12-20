// 角色独立图集。以两脚中点为局部原点，向右、向下为正，房间道具由调用方遮挡。
sampler2D _Haram;
float4 _HaramPose; // 手臂、眼睛、口型、步态
half4 haramTex(float2 p)
{
    return tex2Dlod(_Haram,float4(p.x/1536.,1.-p.y/512.,0.,0.));
}

// 在原画的像素坐标中沿眼睑和唇角收边。两眼分别取样，保留鼻尖、刘海和下颌的底色。
// 近眼瞳孔的下缘紧挨嘴角，用同一条斜线分隔，两个通道不会在同一像素上竞争。
float2 haramFaceCoverage(float2 q)
{
    float split=q.y-131.5+.6*(q.x-155.);
    float nearTop=max(101.,213.-.8*q.x);
    float nearEye=min(min(q.x-116.,158.5-q.x),min(q.y-nearTop,136.-q.y));
    nearEye=min(nearEye,-split);
    float farEye=min(min(q.x-165.,187.-q.x),min(q.y-91.,120.-q.y));
    farEye=min(farEye,184.+.35*(q.y-101.)-q.x);
    float lips=min(min(q.x-154.,180.-q.x),min(q.y-124.,148.-q.y));
    lips=min(lips,min(split,320.-q.x-q.y));
    return smoothstep(0.,2.5,float2(max(nearEye,farEye),lips));
}

// 正面与侧面原画并非同一透视。合奏和独唱共用侧面图的耳根、眼线、下颌基准。
// 先换算到原画坐标，再一起采样头部、眼睑和口型；衣领处收回到原始坐标。
float2 haramPortrait(float2 q)
{
    // 以嘴角为固定点收窄近侧脸颊，保留嘴、远眼和话筒之间的间距。
    float collar=1.-smoothstep(142.,172.,q.y);
    float chin=1.-smoothstep(6.,26.,abs(q.x-142.));
    q.x+=min(0.,q.x-154.)*.145*collar;
    q.y-=3.5*chin*smoothstep(149.,157.,q.y)*collar;
    return q;
}

half4 haramCel(float2 local,float arm)
{
    float stepIndex=_HaramPose.w;
    if (stepIndex>0.)
    {
        // 四张行走原画按脚底对齐，窄帧和宽帧交替排布。
        bool passing=stepIndex==2. || stepIndex==4.;
        float pivot=stepIndex==1.?667.:stepIndex==2.?934.:stepIndex==3.?1177.:1443.;
        float start=stepIndex==1.?520.:stepIndex==2.?808.:stepIndex==3.?1032.:1320.;
        float2 at=local+float2(pivot,495.);
        half4 walkCel=0.;
        if (at.x>start && at.x<start+(passing?210.:276.) && at.y>4. && at.y<507.)
            walkCel=haramTex(at);
        return walkCel;
    }
    float2 q=local+float2(161.,491.);
    if (any(q<0.) || q.x>=221. || q.y>=503.) return 0.;
    if (arm!=3. && q.x>=38. && q.x<170. && q.y>=158. && q.y<(arm==0.?346.:298.))
    {
        float2 origin=arm==0.?float2(224.,4.):arm==1.?float2(224.,204.):
                      arm==2.?float2(368.,204.):arm==4.?float2(224.,352.):float2(368.,4.);
        return haramTex(q-float2(36.,156.)+origin);
    }
    q=haramPortrait(q);
    if (q.x<0.) return 0.;
    half4 body=haramTex(q);

    if (q.x>116. && q.x<187. && q.y>91. && q.y<148. && any(_HaramPose.yz))
    {
        float2 mask=haramFaceCoverage(q);
        float weight=max(mask.x,mask.y);
        float pose=mask.y>0.?_HaramPose.z:(_HaramPose.y>0.?1.:0.);
        if (weight>0. && pose>0.)
        {
            // 闭眼原画里的鼻尖偏高。对齐远眼的下睑，让鼻尖始终来自底图。
            float offset=pose==2.?268.:344.;
            if (mask.x>0. && q.x>165.) offset-=3.;
            half4 patch=haramTex(q+float2(260.,offset));
            body.rgb=lerp(body.rgb,patch.rgb,weight*patch.a);
        }
    }
    return body;
}

half4 haramCel(float2 local)
{
    return haramCel(local,_HaramPose.x);
}

// 上身的整张原画按帧平移，手和外套不分层。重心变化在膝盖处收住，鞋底和地面不滑动。
float4 _Voice;
half4 vocalCel(float2 local)
{
    float upper=1.-smoothstep(282.,409.,local.y+491.);
    return haramCel(local-_Voice.yz*upper,3.);
}
