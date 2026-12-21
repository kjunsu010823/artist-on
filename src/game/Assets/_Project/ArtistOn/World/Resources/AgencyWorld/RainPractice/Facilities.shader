Shader "ARTIST ON/Rain facilities"
{
    Properties
    {
        _MainTex ("Empty room", 2D) = "black" {}
        _StudioPlayers ("Painted keys and drums", 2D) = "black" {}
        _StudioViolin ("Painted violinist", 2D) = "black" {}
        _Band ("At work", 2D) = "black" {}
        _Beat ("Action", 2D) = "black" {}
        _Decor ("Furnishings", 2D) = "black" {}
        _Steps ("Walk cycle", 2D) = "black" {}
        _Deck0 ("Haram selects a record", 2D) = "black" {}
        _Deck1 ("Sage selects a record", 2D) = "black" {}
        _Deck2 ("Plum selects a record", 2D) = "black" {}
    }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            CGPROGRAM
            #pragma vertex facilityVertex
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            // 모바일에서도 원화 윤곽에는 전체 정밀도의 UV가 필요하다.
            struct FacilityVertex { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            FacilityVertex facilityVertex(appdata_img v)
            {
                FacilityVertex o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord;
                return o;
            }
            sampler2D _MainTex, _Band, _Beat, _Decor, _Steps;
            sampler2D _Deck0, _Deck1, _Deck2;
            float4 _LoungeSeats;
            float4 _View, _Clock, _Cast, _Staff, _Blink, _Gesture;
            float4 _DeskFocus, _DeskScan, _DeskBreath;
            float4 _Walk0, _Walk1, _Walk2, _Walk3;
            #include "RainCommon.cginc"

            // 눈 깜박임과 동작은 따로 프레임을 선택해 네 멤버가 동시에 움직이지 않게 한다.
            float change(float2 p,int id,float4 face,float4 hand)
            {
                return max(_Blink[id]*box(p,face),_Gesture[id]*box(p,hand));
            }
            float strokeMask(float2 p,float2 a,float2 b,float r)
            {
                float2 axis=b-a;
                float2 d=p-a-saturate(dot(p-a,axis)/dot(axis,axis))*axis;
                return 1.-smoothstep(r-1.5,r+1.,length(d));
            }
            #include "Office.cginc"
            #include "Workshop.cginc"
            #include "Lounge.cginc"

            half4 frag(FacilityVertex i) : SV_Target
            {
                float height=max(847.,canvas.x/_View.x);
                float2 size=float2(height*_View.x,height);
                float2 p=(float2(i.uv.x,1.-i.uv.y)-.5)*size+canvas*.5;
                if(any(p<0.) || any(p>canvas))
                {
                    half3 wash=tex2Dlod(_MainTex,float4(i.uv,0.,6.)).rgb;
                    return half4(wash*.38+half3(.005,.003,.013),1.);
                }
                float2 uv=paperUV(p);
                half3 col;
                if(_View.w==1.)col=workshop(p);
                else
                {
                    half3 vacant=tex2D(_MainTex,uv).rgb;
                    half3 band=tex2D(_Band,uv).rgb;
                    half3 beat=tex2D(_Beat,uv).rgb;
                    half3 decor=tex2D(_Decor,uv).rgb;
                    if(_View.w==4.)col=lounge(p,vacant,band,beat,decor);
                    else col=office(p,vacant,band,beat,decor);
                }
                float opacity=1.;
                col=walkLayer(col,p,_Walk0,1.,0.,true,opacity);
                col=walkLayer(col,p,_Walk2,2.,0.,true,opacity);
                col=walkLayer(col,p,_Walk1,0.,0.,true,opacity);
                col=walkLayer(col,p,_Walk3,3.,0.,true,opacity);
                return half4(col,1.);
            }
            ENDCG
        }
        // 콘솔실의 전체 구도를 보존한다. 카메라 안 연주자, 악기, 벽은 동일한 원화 좌표로 투영한다.
        Pass
        {
            Name "VocalBooth"
            Cull Off ZWrite Off ZTest Always
            CGPROGRAM
            #pragma vertex boothVertex
            #pragma fragment boothFragment
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "VocalBooth.cginc"
            ENDCG
        }
    }
}
