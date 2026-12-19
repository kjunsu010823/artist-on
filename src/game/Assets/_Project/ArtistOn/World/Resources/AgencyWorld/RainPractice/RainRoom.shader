Shader "ARTIST ON/Rain rehearsal"
{
    Properties
    {
        _MainTex ("Empty seats", 2D) = "black" {}
        _Band ("Ensemble", 2D) = "black" {}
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
            sampler2D _MainTex, _Band;
            float4 _View, _Seats;
            static const float2 canvas = float2(1672.,941.);
            float2 paperUV(float2 p) { return float2(p.x,941.-p.y)/canvas; }
            float hash(float v) { return frac(52.982 * frac(v * .06711056)); }

            // 按轮廓之间的空隙分区，键盘前沿和麦克风各自保留完整。
            float player(float2 p)
            {
                float left = 501. + 48.*smoothstep(310.,392.,p.y) + 24.*smoothstep(462.,535.,p.y);
                float a = lerp(_Seats.y,_Seats.x,smoothstep(left-3.,left+3.,p.x));
                float right = 1112. + 20.*smoothstep(450.,510.,p.y)-19.*smoothstep(600.,700.,p.y);
                float b = lerp(_Seats.z,_Seats.w,smoothstep(right-3.,right+3.,p.x));
                float region = lerp(a,b,smoothstep(751.,764.,p.x));
                return region * smoothstep(141.,193.,p.y) * (1.-smoothstep(805.,841.,p.y))
                       * smoothstep(165.,225.,p.x)*(1.-smoothstep(1428.,1460.,p.x));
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
                half3 col = weather(p,lerp(base,players,player(p)));
                return half4(col,1.);
            }
            ENDCG
        }
    }
}
