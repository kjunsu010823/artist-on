Shader "ARTIST ON/Haram sprite"
{
    Properties
    {
        _Haram ("Haram RGBA", 2D) = "black" {}
        _GripArt ("Static grip and rest", 2D) = "black" {}
        _Grip ("Direct pose", Vector) = (0,0,0,0)
        _HaramPose ("Arm, eyes, mouth, walk", Vector) = (0,0,2,0)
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
            #include "Haram.cginc"
            #include "GripPose.cginc"
            half4 frag(v2f_img i) : SV_Target
            {
                float2 local=float2(i.uv.x,1.-i.uv.y)*float2(320.,512.)-float2(160.,491.);
                if (_Grip.y<.5 || _HaramPose.w>0.) return haramCel(local);
                half4 body=jacket(local+float2(161.,491.),haramCel(local,3.));
                half4 arm=handPose(local+float2(641.,689.));
                half a=arm.a+body.a*(1.-arm.a);
                return half4((arm.rgb*arm.a+body.rgb*body.a*(1.-arm.a))/max(.0001,a),a);
            }
            ENDCG
        }
    }
}
