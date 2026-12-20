Shader "ARTIST ON/Haram sprite"
{
    Properties
    {
        _Haram ("Haram RGBA", 2D) = "black" {}
        _Voice ("Singing, sway and breath", Vector) = (0,0,0,0)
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
            half4 frag(v2f_img i) : SV_Target
            {
                float2 local=float2(i.uv.x,1.-i.uv.y)*float2(320.,512.)-float2(160.,491.);
                return _Voice.x>0. && _HaramPose.w==0. ? vocalCel(local) : haramCel(local);
            }
            ENDCG
        }
    }
}
