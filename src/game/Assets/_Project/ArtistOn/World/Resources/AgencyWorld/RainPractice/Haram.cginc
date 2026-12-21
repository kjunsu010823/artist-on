// 캐릭터별 독립 아틀라스다. 두 발 중점을 로컬 원점으로 하고 오른쪽과 아래를 양의 방향으로 한다. 방 소품의 가림 처리는 호출자가 담당한다.
sampler2D _Haram;
float4 _HaramPose; // 팔, 눈, 입 모양, 보행
half4 haramTex(float2 p)
{
    return tex2Dlod(_Haram,float4(p.x/1536.,1.-p.y/512.,0.,0.));
}

// 원화 픽셀 좌표에서 눈꺼풀과 입꼬리를 따라 경계를 정리한다. 두 눈은 각각 샘플링하고 코끝, 앞머리, 턱의 기본색은 유지한다.
// 가까운 눈의 동공 아래쪽은 입꼬리와 인접해 있다. 같은 사선으로 두 영역을 구분하여 한 픽셀에서 두 채널이 충돌하지 않게 한다.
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

// 정면과 측면 원화는 투시가 다르다. 합주와 솔로는 측면 원화의 귀 뿌리, 눈선, 턱선 기준을 공유한다.
// 원화 좌표로 변환한 후 머리, 눈꺼풀, 입 모양을 함께 샘플링하고 옷깃에서 기존 좌표로 복원한다.
float2 haramPortrait(float2 q)
{
    // 입꼬리를 고정점으로 가까운 쪽 볼 너비를 줄이며 입, 먼 쪽 눈, 마이크 사이 간격을 유지한다.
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
        // 걷기 원화 4장은 발바닥 기준으로 정렬하며 좁은 프레임과 넓은 프레임을 교대로 배치한다.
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
            // 눈을 감은 원화의 코끝은 조금 높다. 먼 쪽 눈의 아래 눈꺼풀을 맞추고 코끝은 항상 배경 원화에서 가져온다.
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

// 상반신 원화 전체를 프레임에 맞춰 이동하며 손과 외투는 분리하지 않는다. 무게중심 변화는 무릎에서 흡수해 신발과 지면이 미끄러지지 않게 한다.
float4 _Voice;
half4 vocalCel(float2 local)
{
    float upper=1.-smoothstep(282.,409.,local.y+491.);
    return haramCel(local-_Voice.yz*upper,3.);
}
