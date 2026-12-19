half3 recording(float2 p,half3 vacant,half3 band,half3 beat,half3 decor)
{
    float visible,pose;
    if(p.x<383.)
    {
        visible=_Cast.x;
        pose=change(p,0,float4(201,277,273,331),float4(135,315,200,405));
        pose=max(pose,_Gesture.x*box(p,float4(230,327,273,354)));
    }
    else if(p.x<960.)
    {
        visible=_Cast.y;
        pose=change(p,1,float4(576,420,634,479),float4(534,501,741,646));
    }
    else if(p.x<1245.)
    {
        visible=_Cast.z;
        pose=change(p,2,float4(1042,316,1122,370),float4(1004,403,1112,494));
        pose=max(pose,_Gesture.z*box(p,float4(1073,366,1116,392)));
    }
    else
    {
        visible=_Cast.w;
        pose=change(p,3,float4(1391,386,1462,444),float4(1463,410,1549,536));
        pose=max(pose,_Gesture.w*box(p,float4(1324,520,1384,593)));
    }
    half3 col=lerp(vacant,lerp(band,beat,pose),visible*box(p,float4(117,196,1562,830)));
    if(_Staff.z>0.)
    {
        float4 uv=float4(paperUV(p),0.,.45);
        float behind=box(p,float4(562,245,751,424));
        if(_Cast.y>0.)
        {
            // 调音师的头发在前景，避免指挥图层遮掉眨眼动作。
            behind*=1.-box(p,float4(549,386,631,442));
            col=lerp(col,tex2Dlod(_Producer,uv).rgb,behind);
        }
        else
        {
            behind=max(behind,box(p,float4(563,413,668,493)));
            behind=max(behind,box(p,float4(575,479,629,536)));
            col=lerp(col,tex2Dlod(_ProducerAlone,uv).rgb,behind);
        }
    }
    float mask=0.;
    if(_View.z>=2.)
    {
        mask=box(p,float4(168,77,341,165));
        float meters=box(p,float4(485,157,643,339));
        if(_Cast.y>0.)meters*=1.-box(p,float4(460,304,560,368));
        if(_Staff.z>0.)meters*=1.-box(p,float4(573,258,670,385));
        mask=max(mask,meters);
        mask=max(mask,box(p,float4(657,413,725,509)));
        mask=max(mask,box(p,float4(829,435,909,541)));
        if(_Cast.x>0.)
            decor+=half3(.38,.06,.02)*oval(p,float2(246,121),float2(32,11))*(.6+.4*sin(_View.y*4.));
    }
    if(_View.z>=3.)
    {
        mask=max(mask,box(p,float4(716,163,866,324)));
        mask=max(mask,box(p,float4(938,133,1092,_Cast.z>0.?251.:303.)));
        mask=max(mask,box(p,float4(753,654,963,815)));
        float edge=1517.;
        if(_Cast.w>0.)edge+=30.*(1.-smoothstep(493.,552.,p.y));
        mask=max(mask,box(p,float4(edge,488,1674,801)));
    }
    col=lerp(col,decor,mask);
    if(_Cast.x+_Cast.y+_Cast.z>0.)
    {
        float cursor=733.+86.*frac((_Clock.z>0.?_Clock.x:_View.y*1.35)/4.);
        col+=half3(.12,.41,.34)*box(p,float4(730,435,823,488))*(1.-smoothstep(1.,3.,abs(p.x-cursor)));
    }
    return weather(p,col,float2(-60,0));
}
