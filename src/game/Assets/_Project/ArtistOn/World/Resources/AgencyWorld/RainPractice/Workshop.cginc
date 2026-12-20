// 坐标对应 1672×941 原画。原画和空场的窗框角度不同，背景、灯具和桌沿固定用空场。
half3 workshopLid(float2 p,float4 eyes,half3 art,float blink)
{
    float2 center=p.x<(eyes.x+eyes.z)*.5?eyes.xy:eyes.zw;
    float2 q=p-center;
    q.y+=q.x*(eyes.x<400.?-.053:.078);
    float2 a=abs(q)/float2(16.6,11.9);
    float cover=1.-smoothstep(.78,1.18,dot(a*a,a*a));
    // 眼线沿上眼睑滑下，完全闭合才遮住下缘，避免半闭时出现两层瞳孔。
    float arch=lerp(-9.5+.031*q.x*q.x,3.8-.020*q.x*q.x,blink);
    float lid=arch+1.+9.*smoothstep(.72,1.,blink);
    cover*=(1.-smoothstep(lid,lid+2.,q.y))*smoothstep(0.,.24,blink);
    float lash=(1.-smoothstep(.55,1.88,abs(q.y-arch)))*(1.-smoothstep(9.,14.,abs(q.x)));
    half3 skin=lerp(half3(.77,.31,.15),half3(.995,.505,.268),smoothstep(-12.,5.,q.y));
    return lerp(art,lerp(skin,half3(.135,.064,.052),lash),cover);
}

// 窗边的金发在深蓝色夜景上有细小的暖色轮廓。保留发丝，滤去原画背后的斜窗格。
float workshopWindowSeat(float2 p,half3 art)
{
    float2 h=(p-float2(1325.,292.))/float2(90.,76.);
    float d=dot(h,h);
    float edge=smoothstep(.055,.255,art.r-art.b);
    float head=lerp(1.,edge,smoothstep(.55,.78,d))*(1.-smoothstep(1.04,1.29,d));
    float collar=1.-smoothstep(32.,37.,abs(p.x-1330.));
    float shoulder=1.-smoothstep(37.,42.,abs(p.x-1328.)-.98*(p.y-365.));
    float body=max(collar,shoulder)*smoothstep(328.,339.,p.y);
    return max(head,body);
}

float workshopSeat(float2 p,float center,half3 art)
{
    float dx=abs(p.x-center);
    if(p.y>520.)
    {
        // 椅腿和踢脚线保持不动，只把坐姿的膝盖、裤脚、鞋子及投影放到椅面前。
        float span=lerp(70.,48.,smoothstep(546.,610.,p.y));
        float feet=1.-smoothstep(span,span+13.,dx);
        return feet*smoothstep(539.,543.,p.y)*(1.-smoothstep(730.,758.,p.y));
    }
    float shoulder=1.-smoothstep(106.,121.,dx);
    float head=1.-smoothstep(112.,145.,dx);
    if(center>1300.)head=workshopWindowSeat(p,art);
    float body=lerp(head,shoulder,smoothstep(385.,407.,p.y))*smoothstep(160.,207.,p.y);
    return body*(1.-smoothstep(502.,517.,p.y));
}

// 同一台电脑从空座画稿独立取样。面板遮住手腕，人物进出时也不切换屏幕大小和位置。
half3 workshopDesk(float2 p,float4 desk,out float cover)
{
    float x=p.x-desk.y;
    float area=(1.-smoothstep(73.,95.,abs(x)))*smoothstep(397.,416.,p.y)*(1.-smoothstep(505.,518.,p.y));
    float2 screen=float2(desk.z+x*(61.5/70.),429.+(p.y-420.)*(74./83.));
    float corner=max(0.,434.-screen.y);
    float radius=62.2-.031*(screen.y-429.)-.14*corner*corner;
    float side=radius-abs(screen.x-desk.z);
    cover=smoothstep(-1.25,.35,side)*smoothstep(427.,428.8,screen.y)*(1.-smoothstep(503.,507.,screen.y));
    return tex2D(_MainTex,paperUV(lerp(p,screen,area))).rgb;
}

half3 workshop(float2 p)
{
    // 从左到右是 Sage、Haram、Plum、Navy。座位、目标屏幕、空场屏幕和杯子分别标定。
    float4 desk,eyes;
    float3 pose,motion;
    if(p.x<488.)
    {
        desk=float4(340.,347.5,358.,456.);
        eyes=float4(337.,350.8,383.5,353.);
        pose=float3(_Cast.y,_Blink.y,_Gesture.y);
        motion=float3(_DeskFocus.y,_DeskScan.y,_DeskBreath.y);
    }
    else if(p.x<810.)
    {
        desk=float4(672.,668.,674.5,781.);
        eyes=float4(649.,339.8,697.,335.9);
        pose=float3(_Cast.x,_Blink.x,_Gesture.x);
        motion=float3(_DeskFocus.x,_DeskScan.x,_DeskBreath.x);
    }
    else if(p.x<1143.)
    {
        desk=float4(1001.,998.,1005.5,1113.);
        eyes=float4(970.,345.7,1020.,344.);
        pose=float3(_Cast.z,_Blink.z,_Gesture.z);
        motion=float3(_DeskFocus.z,_DeskScan.z,_DeskBreath.z);
    }
    else
    {
        desk=float4(1340.,1334.,1337.5,1457.);
        eyes=float4(1304.,342.,1353.,339.);
        pose=float3(_Cast.w,_Blink.w,_Gesture.w);
        motion=float3(_DeskFocus.w,_DeskScan.w,_DeskBreath.w);
    }

    float panel;
    half3 emptyRoom=workshopDesk(p,desk,panel);
    float2 q=p;
    float dx=p.x-desk.x;
    // 以原画的肩线为支点把肘部收向身体，桌面接触线与杯子保持静止。
    float sleeve=smoothstep(391.,448.,p.y)*(1.-smoothstep(482.,495.,p.y));
    sleeve*=1.-smoothstep(86.,103.,abs(dx));
    sleeve*=smoothstep(20.,34.,desk.w-p.x);
    q.x+=dx*.078*sleeve;
    float lift=p.x<desk.y?pose.z:1.-pose.z;
    float key=1.-smoothstep(73.,88.,abs(p.x-desk.y));
    q.y+=.82*lift*key*smoothstep(444.,462.,p.y)*(1.-smoothstep(470.,484.,p.y));

    // 视线从键盘回到屏幕时只轻抬下巴。眼皮与面部共用同一局部坐标。
    float headX=(eyes.x+eyes.z)*.5;
    float head=(1.-smoothstep(63.,100.,abs(p.x-headX)))*smoothstep(201.,288.,p.y)*(1.-smoothstep(367.,408.,p.y));
    float shoulder=(1.-smoothstep(0.,40.,abs(abs(dx)-60.)))*smoothstep(357.,384.,p.y)*(1.-smoothstep(395.,438.,p.y));
    q.y+=head*(2.5*motion.x-4.6+.55*motion.z)+shoulder*1.65*motion.z;
    float2 pupil=q-(q.x<headX?eyes.xy:eyes.zw);
    float iris=1.-smoothstep(.27,1.,dot(pupil*pupil,float2(1./225.,1./100.)));
    float2 gaze=float2(1.28*motion.y,1.15-1.55*motion.x);
    half3 art=tex2D(_Band,paperUV(q-gaze*iris)).rgb;
    // Sage 左袖在画面右侧。借用同件衬衫的卷袖褶皱补到旧屏幕后面，保留背光和椅背的边缘。
    if(pose.x>0. && p.x>389. && p.x<441. && p.y>379. && p.y<487.)
    {
        float fold=smoothstep(393.,430.,q.y)*(1.-smoothstep(438.,469.,q.y));
        float2 sleeveUV=float2(687.+7.*fold-p.x,q.y+4.*fold);
        float edge=min(437.,401.+.51*(q.y-380.))-10.*smoothstep(471.,484.,q.y);
        float blend=smoothstep(389.,412.,p.x)*(1.-smoothstep(edge-2.,edge+3.,p.x));
        blend*=smoothstep(379.,411.,p.y)*(1.-smoothstep(475.,487.,p.y));
        half3 fabric=tex2D(_Band,paperUV(sleeveUV)).rgb;
        art=lerp(art,fabric*half3(.71,.63,.57),blend);
    }
    if(pose.y>0. && q.y>319. && q.y<368.)
        art=workshopLid(q,eyes,art,pose.y);

    float mask=workshopSeat(q,desk.x,art)*(1.-panel);
    // 前景电脑下面沿用空桌的底座，避免露出原画中较靠右的旧机身。
    if(p.x<488.)mask*=1.-smoothstep(482.,488.,p.y)*(1.-smoothstep(505.,516.,p.y))*(1.-smoothstep(74.,82.,abs(p.x-desk.y)));
    float cup=box(p,float4(desk.w-25.,455.,desk.w+30.,504.));
    float2 vapor=(p-float2(desk.w,446.))/float2(14.,32.);
    cup=max(cup,(1.-smoothstep(.25,1.,dot(vapor,vapor)))*.61);
    half3 col=lerp(emptyRoom,art,pose.x*max(mask,cup));
    // 只在空着的窗格上保留雨滴，不让白色雨线落在脸上。
    bool glass=p.x>1308. && p.y<376. && (pose.x<.5 || mask<.05);
    if(glass || (pose.x>.5 && abs(p.x-desk.w)<23. && p.y>385. && p.y<462.))
        col=weather(p,col,float2(desk.w,458.));
    return col;
}
