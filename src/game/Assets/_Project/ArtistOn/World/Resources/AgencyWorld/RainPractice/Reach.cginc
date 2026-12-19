// 以原画像素为单位，肩、肘、腕三个枢轴分开。图集各分区保留透明边界。
sampler2D _ReachArt;
float4 _Grip, _Joints;
half4 reachArt(float2 at)
{
    return tex2Dlod(_ReachArt,float4(at.x/512.,1.-at.y/256.,0.,0.));
}

// 旋转后一个屏幕像素可能跨过三列手指原画。只在运动部件上进行四点覆盖采样。
// 先预乘再平均，避免把图集透明边缘的颜色带进袖口。
half4 reachTap(float2 p)
{
    half4 c=reachArt(p);
    return half4(c.rgb*c.a,c.a);
}

half4 movingPiece(float2 p,float radius)
{
    float2 a=float2(.88,.42)*radius;
    float2 b=float2(-a.y,a.x);
    return .25*(reachTap(p-a)+reachTap(p+a)+reachTap(p-b)+reachTap(p+b));
}

half4 jacket(float2 q, half4 cel)
{
    float band=min(min(q.x-45.,194.-q.x),min(q.y-159.,312.-q.y));
    if (band<=0.) return cel;
    return lerp(cel,reachArt(q+float2(-39.,-150.)),smoothstep(0.,10.,band));
}

float2 alongBone(float2 v,float2 axis)
{
    return float2(dot(v,float2(axis.y,-axis.x)),dot(v,axis));
}

half3 sleeve(float2 at, float2 center, half3 col, float weight)
{
    float2 pos=at+center;
    if (any(abs(pos-float2(center.x,92.))>float2(49.,86.))) return col;
    half4 piece=movingPiece(pos,1.12);
    return col*(1.-piece.a*weight)+piece.rgb*weight;
}

half3 gripArm(float2 p,half3 col)
{
    if (p.x<500. || p.x>750. || p.y<326. || p.y>570.) return col;
    float2 shoulder=float2(587.,403.), elbow=_Joints.xy, wrist=_Joints.zw;
    float2 upper=alongBone(p-shoulder,(elbow-shoulder)/54.);
    // 肩内侧的暗线与外套同色渐接，保留外侧的轮廓和逆光。
    float inside=smoothstep(1.,17.,upper.x)*(1.-smoothstep(12.,32.,upper.y));
    col=sleeve(upper/.53,float2(220.,40.),col,1.-.87*inside);
    float2 palm=alongBone(p-wrist,_Grip.yz)/.37;
    if (abs(palm.x)<46. && palm.y>-6. && palm.y<107.)
    {
        half4 openHand=movingPiece(palm+float2(435.,12.),1.55);
        half4 closed=movingPiece(palm+float2(435.,140.),1.55);
        half4 hand=lerp(openHand,closed,_Grip.w);
        col=col*(1.-hand.a)+hand.rgb;
    }
    float2 lower=alongBone(p-elbow,(wrist-elbow)/57.);
    return sleeve(lower/.5,float2(328.,47.),col,smoothstep(-16.,-5.,lower.y));
}
