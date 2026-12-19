Shader "ARTIST ON/Rain facilities"
{
    Properties
    {
        _MainTex ("Empty room", 2D) = "black" {}
        _Band ("At work", 2D) = "black" {}
        _Beat ("Action", 2D) = "black" {}
        _Decor ("Furnishings", 2D) = "black" {}
        _Clean ("Clear floor", 2D) = "black" {}
        _Seated ("Occupied floor", 2D) = "black" {}
        _Players ("Instrument or station", 2D) = "black" {}
        _SoloTake ("Dedicated recording slot", Float) = 0
        _Steps ("Walk cycle", 2D) = "black" {}
        _Producer ("Producer and engineer", 2D) = "black" {}
        _ProducerAlone ("Producer only", 2D) = "black" {}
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
            // 原画轮廓在移动端也需要全精度 UV。
            struct FacilityVertex { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            FacilityVertex facilityVertex(appdata_img v)
            {
                FacilityVertex o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord;
                return o;
            }
            sampler2D _Clean, _Players, _Seated;
            float _SoloTake;
            sampler2D _MainTex, _Band, _Beat, _Decor, _Steps;
            sampler2D _Producer, _ProducerAlone;
            sampler2D _Deck0, _Deck1, _Deck2;
            float4 _LoungeSeats;
            float4 _View, _Clock, _Cast, _Staff, _Blink, _Gesture;
            float4 _Walk0, _Walk1, _Walk2, _Walk3;
            #include "RainCommon.cginc"

            // 眨眼与手势分别取帧，避免全员同步。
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
            #include "Recording.cginc"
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
                half3 vacant=tex2D(_MainTex,uv).rgb;
                half3 band=tex2D(_Band,uv).rgb;
                half3 beat=tex2D(_Beat,uv).rgb;
                half3 decor=tex2D(_Decor,uv).rgb;
                half3 col;
                float front=0.;
                if(_View.w==1.)
                {
                    col=workshop(p,vacant,band,beat,decor);
                    if(_Walk0.z!=0. || _Walk2.z!=0.) front=workshopFront(p);
                }
                else if(_View.w==3.)col=recording(p,vacant,band,beat,decor);
                else if(_View.w==4.)col=lounge(p,vacant,band,beat,decor);
                else col=office(p,vacant,band,beat,decor);
                float opacity=1.;
                col=walkLayer(col,p,_Walk0,1.,front,true,opacity);
                col=walkLayer(col,p,_Walk2,2.,front,true,opacity);
                col=walkLayer(col,p,_Walk1,0.,0.,true,opacity);
                col=walkLayer(col,p,_Walk3,3.,0.,true,opacity);
                return half4(col,1.);
            }
            ENDCG
        }
        // 玻璃窗、门和控制台始终完整入镜。宽屏只延展暗色边缘，不裁掉推子。
        Pass
        {
            Name "VocalBooth"
            Cull Off ZWrite Off ZTest Always
            CGPROGRAM
            #pragma vertex boothVertex
            #pragma fragment boothFragment
            #pragma multi_compile_local _ BOOTH_MIX
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "VocalBooth.cginc"
            ENDCG
        }
    }
}
