// 모든 윤곽은 합주 배경의 픽셀 좌표를 사용한다. 마스크는 시작점과 끝점을 덮어 사각형 조각의 배경이 함께 따라오지 않게 한다.
float bandStroke(float2 p,float2 a,float2 b,float radius)
{
    float2 axis=b-a;
    float2 d=p-a-axis*saturate(dot(p-a,axis)/dot(axis,axis));
    return 1.-smoothstep(radius-1.5,radius+1.,length(d));
}

float bandEdge(float dist)
{
    return smoothstep(0.,2.,dist);
}

// 앞머리, 코끝, 턱선, 마이크는 항상 배경 원화에서 가져온다. 감은 눈과 입 모양은 독립적으로 전환할 수 있다.
float2 bandSinger(float2 p)
{
    float split=p.y-335.5+.6*(p.x-642.);
    float nearEye=min(min(p.x-601.,646.-p.x),min(p.y-max(304.,807.-.8*p.x),340.-p.y));
    float farEye=min(min(p.x-653.,677.-p.x),min(p.y-289.,321.-p.y));
    farEye=min(farEye,674.5+.21*(p.y-304.)-p.x);
    float mouth=min(min(p.x-640.,669.-p.x),min(p.y-326.,348.-p.y));
    return smoothstep(0.,2.5,float2(max(min(-split,nearEye),farEye),min(mouth,min(split,1009.-p.x-p.y))));
}

float pianoHands(float2 p)
{
    float farHand=bandStroke(p,float2(410.,569.),float2(454.,573.),11.);
    farHand=max(farHand,bandStroke(p,float2(406.,557.),float2(448.,542.),13.));
    float nearHand=bandStroke(p,float2(410.,598.),float2(476.,590.),13.);
    nearHand=max(nearHand,bandStroke(p,float2(409.,592.),float2(457.,568.),14.));
    nearHand=max(nearHand,bandStroke(p,float2(451.,564.),float2(480.,596.),12.));
    nearHand=max(nearHand,bandStroke(p,float2(412.,601.),float2(430.,599.),12.));
    nearHand=max(nearHand,bandStroke(p,float2(468.,592.),float2(484.,599.),9.));
    float cuff=407.-.24*(p.y-582.);
    return max(nearHand,farHand)*bandEdge(p.x-min(397.+.12*(p.y-541.),cuff));
}

float drumLids(float2 p)
{
    float nearEye=min(min(p.x-950.,992.-p.x),min(p.y-max(312.,311.+.36*(p.x-961.)),344.-p.y));
    float farEye=min(min(p.x-917.,940.-p.x),min(p.y-306.,333.-p.y));
    farEye=min(farEye,930.+.68*(p.y-307.)-p.x);
    return bandEdge(max(nearEye,farEye));
}

float leftStick(float2 p,float pose)
{
    float arm=bandStroke(p,float2(901.,416.),float2(931.,429.),19.);
    arm=max(arm,bandStroke(p,float2(943.,419.),float2(947.,435.),15.5));
    arm=max(arm,bandStroke(p,float2(944.,442.),float2(956.,442.),9.));
    float rest=bandStroke(p,float2(953.,438.),float2(995.,452.),5.);
    rest*=bandEdge(997.5-p.x);
    if (pose>1.5)
    {
        arm=max(arm,bandStroke(p,float2(901.,411.),float2(926.,402.),16.));
        return max(max(arm,rest),bandStroke(p,float2(875.,337.),float2(939.,420.),5.5));
    }
    return max(max(arm,rest),bandStroke(p,float2(949.,416.),float2(993.,396.),5.));
}

// 오른손의 타격점은 드럼 가장자리보다 9픽셀 아래다. 내려온 손과 스틱만 조정하고 들린 스틱은 기존 경로를 따라 지운다.
float rightStick(float2 p,float pose,out float offset)
{
    float rest=bandStroke(p,float2(1017.,420.),float2(1076.,327.),6.5);
    float arm=bandStroke(p,float2(1013.,415.),float2(1031.,405.),18.5);
    offset=0.;
    if (pose>1.5)
    {
        float tip=bandStroke(p,float2(1023.,426.),float2(1071.,438.),5.5);
        arm=max(arm,bandStroke(p,float2(1006.,415.),float2(1026.,425.),14.5));
        offset=9.*smoothstep(374.,394.,p.y);
        return max(max(arm,rest),tip);
    }
    return max(max(arm,rest),bandStroke(p,float2(1005.,415.),float2(1068.,375.),5.));
}

float picking(float2 p,float pose)
{
    float arm=bandStroke(p,float2(1174.,526.),float2(1184.,546.),29.);
    float fingers=bandStroke(p,float2(1186.,541.),float2(1211.,568.),18.);
    fingers=max(fingers,bandStroke(p,float2(1185.,559.),float2(1209.,596.),18.));
    if (pose>1.5) fingers=max(fingers,bandStroke(p,float2(1204.,599.),float2(1209.,604.),14.));
    return max(arm*smoothstep(514.,525.,p.y),fingers)*bandEdge(min(1231.-p.x,619.-p.y));
}

float fretting(float2 p)
{
    float digits=bandStroke(p,float2(1320.,569.),float2(1331.,573.),16.);
    digits=max(digits,bandStroke(p,float2(1329.,554.),float2(1336.,578.),8.));
    float wrist=bandStroke(p,float2(1325.,581.),float2(1338.,599.),14.);
    return max(digits,wrist)*bandEdge(min(p.y-550.+.1*(p.x-1314.),1348.+max(0.,p.y-581.)*.45-p.x));
}

half3 act(float2 p,half3 col)
{
    if (p.y<285. || p.y>620.) return col;
    float mask=0., pose=0., offset=0.;
    float2 at=p;
    if (_Seats.x>0. && p.x>600. && p.x<678. && p.y<350.)
    {
        float2 face=bandSinger(p);
        mask=max(face.x,face.y);
        pose=face.y>0.?_Hands.x:_Eyes.x;
        if (face.x>0. && p.x>652.)
        {
            at.x-=2.;
            at.y=max(298.,p.y+2.);
        }
    }
    else if (_Seats.y>0. && p.x>380. && p.x<505.)
    {
        if (p.y<503.)
        {
            float side=min(455.,453.-.52*(p.y-472.));
            mask=bandEdge(min(min(p.x-410.,side-p.x),min(p.y-max(455.,457.+.62*(432.-p.x)),493.-p.y)));
            // 원화에서 반쯤 감은 눈의 눈썹 끝은 조금 낮다. 같은 원화의 이마 피부색으로 경계를 연결한다.
            at=lerp(float2(441.,467.),p,smoothstep(462.,471.,p.y));
            pose=_Eyes.y;
        }
        else {mask=pianoHands(p);pose=_Hands.y;}
    }
    else if (_Seats.z>0. && p.x>=860. && p.x<1092.)
    {
        if (p.y<350. && p.x>907. && p.x<1000.) { mask=drumLids(p); pose=_Eyes.z; }
        else if (p.x<999.) {pose=_Groove.x; mask=leftStick(p,pose);}
        else {pose=_Hands.z; mask=rightStick(p,pose,offset);}
    }
    else if (_Seats.w>0. && p.x>1137. && p.x<1360.)
    {
        if (p.y<475.)
        {
            float top=max(425.,425.+.46*(p.x-1232.));
            float side=min(1264.,1254.+.59*(p.y-435.));
            mask=bandEdge(min(min(p.x-1225.,side-p.x),min(p.y-top,460.-p.y)));

            pose=_Eyes.w;
        }
        else if (p.x<1270.)
        {
            pose=_Hands.w;
            mask=picking(p,pose);
            // 소맷단 바깥 가장자리는 연속성을 유지하며 두 원화의 이음매는 소매 내부에서 맞춘다.
            offset=(pose>1.5?12.:5.)*(1.-smoothstep(519.,552.,p.y));
        }
        else {mask=fretting(p);pose=_Groove.y;}
    }
    if(pose<.5 || mask<=0.)return col;
    float4 coord=float4(paperUV(at+float2(0.,offset)),0.,.45);
    half3 cel = pose>1.5 ? tex2Dlod(_Strike,coord).rgb : tex2Dlod(_Lift,coord).rgb;
    return lerp(col,cel,mask);
}
