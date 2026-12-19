half3 workshop(float2 p,half3 vacant,half3 band,half3 beat,half3 decor)
{
    float visible,pose;
    if(p.x<486.)
    {
        visible=_Cast.y;
        pose=change(p,1,float4(305,443,362,499),float4(249,521,411,632));
    }
    else if(p.x<825.)
    {
        visible=_Cast.x;
        pose=change(p,0,float4(560,214,638,275),float4(503,300,682,380));
    }
    else if(p.x<1132.)
    {
        visible=_Cast.z;
        pose=change(p,2,float4(973,228,1050,281),float4(895,294,1095,389));
    }
    else
    {
        visible=_Cast.w;
        pose=change(p,3,float4(1349,421,1417,492),float4(1240,484,1433,637));
    }
    half3 col=lerp(vacant,lerp(band,beat,pose),visible*box(p,float4(112,130,1558,837)));
    float mask=0.;
    if(_View.z>=2.)
    {
        mask=box(p,float4(95,108,358,320));
        mask=max(mask,box(p,float4(675,274,731,352)));
        mask=max(mask,box(p,float4(815,270,893,363)));
    }
    if(_View.z>=3.)
    {
        mask=max(mask,box(p,float4(666,114,949,279)));
        mask=max(mask,box(p,float4(361,235,443,326)));
        float edge=1489.;
        if(_Cast.w>0.)edge+=23.*smoothstep(514.,625.,p.y);
        float rack=box(p,float4(edge,341,1679,695));
        mask=max(mask,rack);
        float cursor=708.+205.*frac(_Clock.x/8.);
        float light=1.-smoothstep(1.,3.,abs(p.x-cursor));
        decor+=half3(.52,.34,.18)*light*box(p,float4(705,158,919,253))*_Clock.z;
    }
    col=lerp(col,decor,mask);
    if(_Cast.x>0. && _Gesture.x>0.)
        col+=half3(.29,.13,.04)*oval(p,float2(617,364),float2(7,4));
    return weather(p,col,float2(492,568));
}

// 后排走到桌边时，从前排的发梢和琴架后经过。
float workshopFront(float2 p)
{
    float left=max(oval(p,float2(262,430),float2(127,106)),oval(p,float2(199,470),float2(55,91)));
    float right=oval(p,float2(1397,430),float2(100,93));
    float desks=max(box(p,float4(270,546,481,667)),box(p,float4(1177,545,1420,672)));
    return max(desks,max(_Cast.y*left,_Cast.w*right));
}
