Shader "ARTIST ON/Rain rehearsal"
{
    Properties
    {
        _MainTex ("Empty seats", 2D) = "black" {}
        _Band ("Ensemble", 2D) = "black" {}
        _Settle ("Take a seat", 2D) = "black" {}
        _Steps ("Walk cycle", 2D) = "black" {}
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
            float4 _View, _Seats, _Ready;
            float4 _Vocal, _Keys, _Drums, _Strings;
            static const float2 canvas = float2(1672.,941.);
            float2 paperUV(float2 p) { return float2(p.x,941.-p.y)/canvas; }
            float hash(float v) { return frac(52.982 * frac(v * .06711056)); }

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

            // 走动使用两帧独立全身原画，以鞋底为支点切换，不拉伸四肢。
            half3 walk(half3 color,float2 p,float4 motion,float column,float occlusion)
            {
                if (motion.z==0. || occlusion>=1.) return color;
                float2 q=(p-motion.xy)/abs(motion.z);
                float2 shadow=q/float2(110.,20.);
                color *= 1.-.38*saturate(1.-dot(shadow,shadow))*(1.-occlusion);
                float cx=column<.5?235.:column<1.5?597.:column<2.5?963.:1330.;
                float2 at=float2(cx+q.x*sign(motion.z),lerp(474.,1002.,motion.w)+q.y);
                if (abs(at.x-column*384.-192.)>190. || abs(at.y-motion.w*512.-256.)>252.)return color;
                half4 cel=tex2Dlod(_Steps,float4(at.x/1536.,1.-at.y/1024.,0.,.45));
                return lerp(color,cel.rgb,cel.a*(1.-occlusion));
            }

            float oval(float2 p,float2 origin,float2 extent)
            {
                float2 d=(p-origin)/extent;
                return 1.-smoothstep(.94,1.,dot(d,d));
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

            half3 weather(float2 p, half3 color)
            {
                float time = _View.y;
                float2 w = p-float2(1236.,0.);
                if (w.x>0 && p.y < 292.+.356*w.x && p.y>5.+.23*w.x)
                {
                    float divider = min(min(abs(w.x-65.),abs(w.x-124.)),min(abs(w.x-208.),abs(w.x-343.)));
                    float row = min(abs(p.y-116.-w.x*.253),abs(p.y-221.-w.x*.301));
                    float x = w.x*.145 + .0018*p.y;
                    float seed = hash(floor(x));
                    float y = frac(p.y*.012 - time*(1.7+seed*1.9)+seed*43.);
                    float streak = (1.-smoothstep(.015,.125,abs(frac(x)-.5)))*smoothstep(.65,1.,y);
                    color += half3(.18,.24,.35)*streak*smoothstep(6.,12.,min(row,divider));
                    float2 d = (p-float2(1547,106))*.105;
                    color.r += .28*saturate(1.-dot(d,d))*pow(.5+.5*cos(time*3.1),8.);
                }
                float h=(711.-p.y)*.014;
                if(h>0 && h<1 && abs(p.x-145.)<22.)
                {
                    float d = p.x - 145. - 9.*h*sin(h*8.-time*2.);
                    color += half3(.11,.072,.04)*exp2(-.09*d*d)*sin(h*3.14159);
                }
                return color;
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
                col = weather(p,aisle(p,col));
                return half4(col,1.);
            }
            ENDCG
        }
    }
}
