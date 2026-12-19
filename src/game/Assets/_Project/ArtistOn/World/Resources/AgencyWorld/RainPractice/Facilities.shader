Shader "ARTIST ON/Rain facilities"
{
    Properties
    {
        _MainTex ("Empty room", 2D) = "black" {}
        _Band ("At work", 2D) = "black" {}
        _Beat ("Action", 2D) = "black" {}
        _Decor ("Furnishings", 2D) = "black" {}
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
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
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
            #include "Office.cginc"
            #include "Workshop.cginc"
            #include "Recording.cginc"
            #include "Lounge.cginc"

            half4 frag(v2f_img i) : SV_Target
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
                col=walk(col,p,_Walk0,1.,front);
                col=walk(col,p,_Walk2,2.,front);
                col=walk(col,p,_Walk1,0.,0.);
                col=walk(col,p,_Walk3,3.,0.);
                return half4(col,1.);
            }
            ENDCG
        }
    }
}
