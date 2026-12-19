Shader "ARTIST ON/Rain rehearsal"
{
    Properties
    {
        _MainTex ("Empty seats", 2D) = "black" {}
        _Band ("Ensemble", 2D) = "black" {}
        _Settle ("Take a seat", 2D) = "black" {}
        _Steps ("Walk cycle", 2D) = "black" {}
        _Lift ("In-between", 2D) = "black" {}
        _Strike ("Downbeat", 2D) = "black" {}
        _Finish ("Instrument upgrades", 2D) = "black" {}
    }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex, _Band, _Steps, _Settle;
            sampler2D _Lift, _Strike, _Finish;
            float4 _Hands, _Eyes, _Groove;
            float4 _View, _Seats, _Ready;
            float4 _Vocal, _Keys, _Drums, _Strings;
            #include "RainCommon.cginc"
            // 按轮廓之间的空隙分区，键盘前沿和麦克风各自保留完整。
            float player(float2 p,float4 seats)
            {
                float left = 501. + 30.*smoothstep(310.,392.,p.y) + 21.*smoothstep(462.,535.,p.y);
                float a = lerp(seats.y,seats.x,smoothstep(left-3.,left+3.,p.x));
                float right = 1112. + 20.*smoothstep(450.,510.,p.y)-55.*smoothstep(590.,657.,p.y);
                float b = lerp(seats.z,seats.w,smoothstep(right-3.,right+3.,p.x));
                float region = lerp(a,b,smoothstep(751.,764.,p.x));
                return region * smoothstep(141.,193.,p.y) * (1.-smoothstep(805.,841.,p.y))
                       * smoothstep(165.,225.,p.x)*(1.-smoothstep(1428.,1460.,p.x));
            }

            half3 aisle(float2 p,half3 color)
            {
                if (_Vocal.z!=0.)
                {
                    float piano=step(362.,p.x)*step(p.x,632.)*step(max(468.+.58*(p.x-500.),468.+.52*(500.-p.x)),p.y);
                    float hair=oval(p,float2(375.,442.),float2(132.,112.))*saturate(_Seats.y+_Ready.y);
                    color=walk(color,p,_Vocal,1.,max(hair,piano));
                }
                if (_Drums.z!=0.)
                {
                    float kit=step(p.x,1088.)*step(max(431.,454.-.18*abs(p.x-948.)),p.y);
                    float plate=oval(p,float2(1107.,402.),float2(52.,12.));
                    float head=oval(p,float2(1270.,408.),float2(100.,85.))*saturate(_Seats.w+_Ready.w);
                    float guitar=step(p.y,625.)*step(481.,p.y)*step(1148.,p.x)*step(p.x,1378.)*saturate(_Seats.w+_Ready.w);
                    float rack = oval(p,float2(1295.,577.),float2(53.,77.));
                    float neck = step(abs(p.x-1347.+(p.y-383.)*.216),11.)*step(383.,p.y)*step(p.y,525.);
                    float stand = step(abs(p.x-1106.),3.)*step(348.,p.y)*step(p.y,531.);
                    float inFront=max(stand,max(max(rack,neck),max(head,guitar)));
                    color=walk(color,p,_Drums,2.,max(max(kit,plate),inFront));
                }
                float trunk=step(p.x,372.)*step(731.+abs(p.x-151.)*.31,p.y);
                trunk=max(trunk,step(abs(p.x-142.),26.)*step(705.,p.y));
                color=walk(color,p,_Keys,0.,trunk);
                return walk(color,p,_Strings,3.,0.);
            }

            half3 finish(float2 p, half3 col)
            {
                if (_View.z<2.) return col;
                float panel=box(p,float4(512.,563.,632.,676.))*smoothstep(569.,576.,p.x+max(p.y-594.,0.)*1.34);
                float emblem=oval(p,float2(933.,569.),float2(62.,60.));
                float mask=max(panel,emblem);
                if (_View.z>=3.)
                {
                    float amp=box(p,float4(1426.,407.,1606.,686.));
                    float gold=box(p,float4(1070.,110.,1182.,254.));
                    float fairy=box(p,float4(82.,-15.,350.,134.));
                    mask=max(mask,max(gold,max(fairy,amp)));
                }
                return lerp(col,tex2Dlod(_Finish,float4(paperUV(p),0.,.38)).rgb,mask);
            }

            // 局部绘片单独曝光，空座不触发。鼓手两只手的节拍及吉他的换把时间相互独立。
            half3 act(float2 p,half3 col)
            {
                float mask=0., pose=0., offset=0.;
                if(_Seats.y>0. && p.x<505.)
                {
                    if(p.y<503.) { mask=box(p,float4(400.,431.,464.,495.)); pose=_Eyes.y; }
                    else { mask=box(p,float4(381.,522.,506.,618.)); pose=_Hands.y; }
                }
                else if(_Seats.x>0. && p.x<733.)
                {
                    float mouth=box(p,float4(640.,326.,674.,351.));
                    if (mouth>.01) { mask=mouth; pose=_Hands.x; }
                    else
                    {
                        mask=box(p,float4(597.,272.,682.,343.));
                        mask*=1.-smoothstep(332.,338.,p.y)*smoothstep(634.,645.,p.x);
                        pose=_Eyes.x;
                    }
                }
                else if(_Seats.z>0. && p.x>=856. && p.x<1092.)
                {
                    if(p.x>907. && p.x<1003. && p.y<347.)
                    {
                        mask=box(p,float4(908.,293.,1000.,346.));
                        mask*=1.-smoothstep(334.,340.,p.y)*(1.-smoothstep(947.,955.,p.x));
                        pose=_Eyes.z;
                    }
                    else if(p.x<999.)
                    {
                        pose=_Groove.x;
                        mask=box(p,float4(871.,370.,1000.,458.));
                        float stick=abs((p.x-875.)-.72*(p.y-337.));
                        if(pose>1.)mask=max(mask,box(p,float4(866.,327.,929.,398.))*(1.-smoothstep(6.,11.,stick)));
                    }
                    else
                    {
                        pose=_Hands.z;
                        float hit=pose>1.?1.:0.;
                        offset=hit*9.;
                        float limit=hit>.5 ? 1060. : 1089.;
                        mask=box(p,float4(997.,312.,1089.,433.+hit*16.));
                        if (p.y>377. && p.y<416.)mask*=1.-smoothstep(limit-5.,limit,p.x);
                    }
                }
                else if(_Seats.w>0. && p.x>1137.)
                {
                    if(p.y<475.) {mask=box(p,float4(1213.,404.,1276.,463.));pose=_Eyes.w;}
                    else if(p.x<1270.) {mask=box(p,float4(1140.,476.,1240.,624.));pose=_Hands.w;}
                    else {mask=box(p,float4(1293.,542.,1361.,616.));pose=_Groove.y;}
                }
                if(pose<.5 || mask<=0.)return col;
                float4 coord=float4(paperUV(p+float2(0.,offset)),0.,.45);
                half3 cel = pose>1.5 ? tex2Dlod(_Strike,coord).rgb : tex2Dlod(_Lift,coord).rgb;
                return lerp(col,cel,mask);
            }

            half4 frag(v2f_img i) : SV_Target
            {
                float aspect = _View.x;
                float height = max(804.,canvas.x/aspect);
                float2 size = float2(height*aspect,height);
                float2 p = (float2(i.uv.x,1.-i.uv.y)-.5)*size + canvas*.5;
                float2 uv = paperUV(p);
                float outside = max(abs(p.x-836.)-836.,abs(p.y-470.5)-470.5);
                if (outside>0.)
                {
                    half3 wash = tex2Dlod(_MainTex,float4(i.uv,0,6)).rgb;
                    return half4(wash*.38 + half3(.005,.003,.013),1.);
                }
                half3 base = tex2D(_MainTex,uv).rgb;
                half3 players = tex2D(_Band,uv).rgb;
                half3 col = lerp(base,players,player(p,_Seats));
                if (any(_Ready)) col=lerp(col,tex2D(_Settle,uv).rgb,player(p,_Ready));
                col = weather(p,aisle(p,finish(p,act(p,col))),float2(145.,711.));
                return half4(col,1.);
            }
            ENDCG
        }
    }
}
