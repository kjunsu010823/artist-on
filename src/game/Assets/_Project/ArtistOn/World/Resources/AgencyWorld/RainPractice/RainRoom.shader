Shader "ARTIST ON/Rain rehearsal"
{
    Properties
    {
        _MainTex ("Empty seats", 2D) = "black" {}
        _Haram ("Haram RGBA", 2D) = "black" {}
        _Voice ("Singing, sway and breath", Vector) = (0,0,0,0)
        _VocalDecor ("Upgrade details", 2D) = "black" {}
        _Microphones ("Vocal microphones", 2D) = "black" {}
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
            #pragma vertex roomVertex
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            // 모바일 GPU에서 vert_img의 half2를 사용하면 같은 픽셀이 눈꺼풀 및 빗방울 마스크의 반대쪽에 놓일 수 있다.
            struct RoomVertex
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            RoomVertex roomVertex(appdata_img v)
            {
                RoomVertex o;
                UNITY_INITIALIZE_OUTPUT(RoomVertex,o);
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord;
                return o;
            }
            sampler2D _MainTex, _Band, _Steps, _Settle;
            sampler2D _Lift, _Strike, _Finish, _Microphones, _VocalDecor;
            float4 _Hands, _Eyes, _Groove;
            float4 _View, _Seats, _Ready;
            float4 _Vocal, _Keys, _Drums, _Strings;
            #include "RainCommon.cginc"
            #include "Haram.cginc"
            #include "BandMotion.cginc"
            // 윤곽 사이의 빈틈으로 영역을 나누어 건반 앞쪽과 마이크 전체를 각각 유지한다.
            float player(float2 p,float4 seats)
            {
                float left = 501. + 30.*smoothstep(310.,392.,p.y) + 21.*smoothstep(462.,535.,p.y);
                float a = lerp(seats.y,seats.x,smoothstep(left-3.,left+3.,p.x));
                float right = 1112. + 20.*smoothstep(450.,510.,p.y)-28.*smoothstep(530.,585.,p.y)-27.*smoothstep(620.,690.,p.y);
                float b = lerp(seats.z,seats.w,smoothstep(right-3.,right+3.,p.x));
                float region = lerp(a,b,smoothstep(751.,764.,p.x));
                return region * smoothstep(141.,193.,p.y) * (1.-smoothstep(805.,841.,p.y))
                       * smoothstep(165.,225.,p.x)*(1.-smoothstep(1428.,1460.,p.x));
            }

            // 마이크, 악기 본체, 악보대는 항상 방에 속하며 걷기와 노래 중의 가림 순서가 일치한다.
            float foreground(float2 p)
            {
                float top=p.x<410.?524.-.16*(p.x-362.):max(494.,516.-1.39*(p.x-410.));
                if (p.x>=453.) top=max(485.,485.+.56*(p.x-493.));
                float bottom=min(683.-.11*(p.x-513.),562.+.8*(p.x-362.));
                float edge=min(p.x-362.,633.-.055*max(0.,p.y-564.)-p.x);
                float keyboard=smoothstep(-1.,1.,min(edge,min(p.y-top,bottom-p.y)));
                float rack=max(abs(p.x+.35*(p.y-490.)-540.)-47.,469.+.51*(p.x-500.)-p.y);
                // 악보대의 가림 처리는 악기 본체까지만 적용하고 악기 아래 신발 끝까지 가리지 않는다.
                keyboard=max(keyboard,1.-smoothstep(-1.,1.,max(rack,p.y-570.)));
                float leg=abs(p.x-602.-.14*(p.y-670.));
                float leftLeg=abs(p.x-392.+.14*(p.y-577.));
                float middleLeg=abs(p.x-461.-.04*(p.y-625.));
                keyboard=max(keyboard,step(665.,p.y)*(1.-smoothstep(10.,12.,leg)));
                keyboard=max(keyboard,step(573.,p.y)*(1.-smoothstep(7.,9.,leftLeg)));
                keyboard=max(keyboard,step(624.,p.y)*(1.-smoothstep(6.,8.,middleLeg)));
                float bench=max(621.+.125*(340.-p.x)+.63*max(260.-p.x,0.),621.+.85*(p.x-346.));
                float stool=step(248.,p.x)*step(p.x,414.)*smoothstep(bench-1.,bench+2.,p.y);
                keyboard=max(keyboard,stool);
                float hair=oval(p,float2(375.,442.),float2(132.,112.))*saturate(_Seats.y+_Ready.y);
                float mic=oval(p,float2(674.,359.),float2(16.5,16.5));
                float2 v=p-float2(677.,360.);
                float2 axis=float2(42.,53.);
                float t=saturate(dot(v,axis)/dot(axis,axis));
                float handle=length(v-axis*t)-lerp(11.,5.,t);
                mic=max(mic,1.-smoothstep(-.5,1.,handle));
                float stand=step(391.,p.y)*(1.-smoothstep(5.,6.5,abs(p.x-698.)));
                return max(max(mic,stand),max(hair,keyboard));
            }

            // 스네어와 두 탐 사이로 바짓가랑이가 보인다. 드럼 헤드와 몸통 윤곽으로 가려야 하며 하나의 사선으로 두 다리를 자르지 않는다.
            float drumShell(float2 p,float2 center,float2 radius,float depth)
            {
                float2 d=p-center;
                d.y-=clamp(d.y,0.,depth);
                float edge=(1.-length(d/radius))*radius.y;
                return smoothstep(-1.,1.,edge);
            }

            float drumFront(float2 p)
            {
                float left=drumShell(p,float2(869.,446.),float2(46.,12.),72.);
                float right=drumShell(p,float2(1042.,444.),float2(45.,11.),52.);
                float snare=drumShell(p,float2(997.,475.),float2(38.,10.),44.);
                float kick=oval(p,float2(934.,560.),float2(77.,81.));
                float post=bandStroke(p,float2(1046.,491.),float2(1049.,617.),5.);
                float tripod=bandStroke(p,float2(1107.,524.),float2(1070.,598.),3.5);
                post=max(post,bandStroke(p,float2(1048.,556.),float2(1093.,611.),3.));
                tripod=max(tripod,bandStroke(p,float2(1112.,522.),float2(1152.,609.),3.));
                tripod=max(tripod,bandStroke(p,float2(1080.,564.),float2(1133.,564.),2.5));
                return max(max(left,right),max(max(snare,kick),max(post,tripod)));
            }

            half3 aisle(float2 p,half3 color,inout float rain)
            {
                bool walking=_Vocal.z!=0.;
                if (walking || (_View.w>0. && (_Ready.x+_Seats.x)>0. && p.x>466. && p.x<768.))
                {
                    float2 local=walking?(p-_Vocal.xy)/abs(_Vocal.z):p-float2(641.,689.);
                    if (walking) local.x*=sign(_Vocal.z);
                    half4 cel=_View.w>0. && !walking ? vocalCel(local) : haramCel(local);
                    float cover=_View.w>0.?1.:1.-foreground(p);
                    if (_View.w==0.) cel.a*=smoothstep(.045,.12,cel.a);
                    float2 shadow=(local-float2(walking?0.:16.,-3.))/float2(102.,21.);
                    color*=1.-.42*saturate(1.-dot(shadow,shadow))*cover;
                    color=lerp(color,cel.rgb,cel.a*cover);
                }
                if (_Drums.z!=0.)
                {
                    float kit=drumFront(p);
                    float plate=oval(p,float2(1107.,402.),float2(52.,12.));
                    plate=max(plate,bandStroke(p,float2(1106.,407.),float2(1106.,417.),7.));
                    float head=oval(p,float2(1270.,408.),float2(100.,85.))*saturate(_Seats.w+_Ready.w);
                    float guitar=step(p.y,625.)*step(481.,p.y)*step(1148.,p.x)*step(p.x,1378.)*saturate(_Seats.w+_Ready.w);
                    float rack = oval(p,float2(1295.,577.),float2(53.,77.));
                    rack=max(rack,bandStroke(p,float2(1341.,569.),float2(1362.,650.),4.5));
                    float neck=bandStroke(p,float2(1346.,399.),float2(1317.,521.),13.);
                    neck=max(neck,bandStroke(p,float2(1345.,397.),float2(1336.,425.),15.));
                    neck=max(neck,bandStroke(p,float2(1337.,441.),float2(1330.,514.),4.));
                    float stand = bandStroke(p,float2(1106.,350.),float2(1107.,575.),3.);
                    float inFront=max(stand,max(max(rack,neck),max(head,guitar)));
                    color=walkLayer(color,p,_Drums,2.,max(max(kit,plate),inFront),true,rain);
                }
                float trunk=step(p.x,372.)*step(731.+abs(p.x-151.)*.31,p.y);
                // 펼친 악보와 컵 손잡이는 캐비닛보다 높아서 항상 신발 앞을 가린다.
                float page=749.+.06*(p.x-200.)+.48*clamp(p.x-236.,0.,20.)+.19*max(p.x-266.,0.);
                trunk=max(trunk,bandEdge(min(min(p.x-197.,314.-p.x),p.y-page+1.)));
                trunk=max(trunk,step(abs(p.x-142.),26.)*step(705.,p.y));
                trunk=max(trunk,bandStroke(p,float2(115.,729.),float2(118.,741.),9.));
                color=walkLayer(color,p,_Keys,0.,trunk,true,rain);
                return walkLayer(color,p,_Strings,3.,0.,true,rain);
            }

            // 마이크 받침은 바닥에 고정하고 인물과 소품을 따로 합성한다.
            half3 microphone(float2 p,half3 color)
            {
                float2 at=(p-float2(698.,329.))/.84+float2(96.,0.);
                if (at.x<1. || at.x>=191. || at.y<1. || at.y>=511.) return color;
                float2 d=(p-float2(701.,739.))/float2(78.,19.);
                color*=1.-.65*saturate(1.-dot(d,d));
                at.x+=192.*clamp(_View.z-1.,0.,2.);
                half4 mic=tex2Dlod(_Microphones,float4(at.x/576.,1.-at.y/512.,0.,0.));
                return lerp(color,mic.rgb,mic.a);
            }

            // 업그레이드 영역만 합성한다. 창틀, 벽면과 바닥의 다른 부분에는 항상 동일한 배경 원화를 사용한다.
            half3 upgrades(float2 p,half3 col)
            {
                if (_View.z<2.) return col;
                float2 at=0.;
                float weight=0.;
                float leftEdge=530.+clamp((340.-p.x)*1.45,0.,130.);
                if (p.x<300. && p.y>180. && p.y<min(620.,leftEdge))
                {
                    at=(p-float2(0.,180.))*.8+float2(0.,416.);
                    weight=smoothstep(0.,26.,min(min(p.y-180.,min(620.,leftEdge)-p.y),300.-p.x));
                }
                else if (_View.z>=3. && p.x>850. && p.x<1030. && p.y>96. && p.y<266.)
                {
                    at=p-float2(850.,96.)+float2(248.,416.);
                    weight=smoothstep(0.,20.,min(90.-abs(p.x-940.),85.-abs(p.y-181.)));
                }
                else if (_View.z>=3. && p.x>1184. && p.x<1664. && p.y>280. && p.y<680.
                      && p.y<530.+.975*(p.x-1210.))
                {
                    at=(p-float2(1184.,280.))*float2(422./480.,.88)+float2(432.,416.);
                    weight=smoothstep(0.,28.,min(min(240.-abs(p.x-1424.),200.-abs(p.y-480.)),530.+.975*(p.x-1210.)-p.y));
                }
                else if (p.x<1536. && p.y>530.)
                {
                    at=p-float2(0.,530.);
                    float edge=min(1536.-p.x,p.y-530.);
                    edge=min(edge,p.y-524.-.93*(p.x-1210.));
                    edge=min(edge,p.y-leftEdge);
                    edge=min(edge,890.-p.y+max(0.,450.-p.x));
                    weight=smoothstep(0.,22.,edge);
                }
                else return col;
                return lerp(col,tex2Dlod(_VocalDecor,float4(at.x/1536.,1.-at.y/768.,0.,0.)).rgb,weight);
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


            // 합주 원화 속 보컬 얼굴과 솔로 아틀라스는 같은 로컬 좌표를 사용한다. 오른쪽 아래의 고정 마이크 영역은 피한다.
            float2 singerPoint(float2 p)
            {
                const float2 origin=float2(485.,204.);
                float2 q=p-origin;
                if(q.x<10. || q.x>168. || q.y<0. || q.y>172.) return p;
                float rim=smoothstep(10.,42.,q.x);
                return p+(haramPortrait(q)-q)*rim;
            }

            half4 frag(RoomVertex i) : SV_Target
            {
                float aspect = _View.x;
                // 16:9 합주 화면에서는 전체 원화를 표시한다. 초광폭 화면에서는 프레임을 약간 아래로 내려 머리카락과 악기 다리를 보존한다.
                float height = max(_View.w==0. ? 696. : 804.,canvas.x/aspect);
                float2 size = float2(height*aspect,height);
                float2 p = (float2(i.uv.x,1.-i.uv.y)-.5)*size + canvas*.5;
                if (_View.w==0.) p.y+=24.*saturate((804.-height)/108.);
                float2 uv = paperUV(p);
                float outside = max(abs(p.x-836.)-836.,abs(p.y-470.5)-470.5);
                if (outside>0.)
                {
                    half3 wash = tex2Dlod(_MainTex,float4(i.uv,0,6)).rgb;
                    return half4(wash*.38 + half3(.005,.003,.013),1.);
                }
                half3 base = tex2D(_MainTex,uv).rgb;
                half3 col=base;
                if (_View.w==0.)
                {
                    // 인접 좌석의 가장자리 블렌딩 영역은 동일한 배경 좌표를 읽어야 한다. 멤버 입퇴장은 덮이는 비율만 변경한다.
                    float2 art=singerPoint(p);
                    float2 bandUV=paperUV(art);
                    if (all(_Seats)) col=tex2D(_Band,bandUV).rgb;
                    else if (any(_Seats)) col=lerp(col,tex2D(_Band,bandUV).rgb,player(p,_Seats));
                    if (any(_Ready)) col=lerp(col,tex2D(_Settle,bandUV).rgb,player(p,_Ready));
                    col=act(art,col);
                }
                if (_View.w>0.) col=upgrades(p,col);
                else col=finish(p,col);
                float rain=1.;
                col=aisle(p,col,rain);
                if (_View.w>0.) col=microphone(p,col);
                bool behindSpeaker=_View.w>0. && _View.z>=3. && p.y>335. && (abs(p.x-1295.)<38. || abs(p.x-1514.)<43. || p.y>375.);
                if (!behindSpeaker)
                {
                    float2 mug=_View.w>0. && _View.z<2.?float2(-200.,0.):float2(145.,711.);
                    col=lerp(col,weather(p,col,mug),rain);
                }
                return half4(col,1.);
            }
            ENDCG
        }
    }
}
