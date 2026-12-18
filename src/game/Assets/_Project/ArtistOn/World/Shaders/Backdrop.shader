Shader "ARTIST ON/Backdrop" {
SubShader{
 Tags{"Queue"="Geometry+490"}
 Pass {
 Cull Off ZWrite Off ZTest LEqual
 CGPROGRAM
 #include "UnityCG.cginc"
 #pragma vertex vert
 #pragma fragment frag
 #if defined(UNITY_REVERSED_Z)
 #define AOSTUDIO_FAR 0.0
 #else
 #define AOSTUDIO_FAR 1.0
 #endif
 struct v2f{float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
 v2f vert(appdata_base i){v2f o;o.pos=float4(i.vertex.xy*2,AOSTUDIO_FAR,1);o.uv=i.texcoord;return o;}
 half4 frag(v2f i):SV_Target{
   half2 p=i.uv-half2(.52,.53);half r=saturate(dot(p,p)*2.46h);
   half3 c=lerp(half3(.21,.19,.24),half3(.045,.061,.10),sqrt(r));
   half2 q=(i.uv-half2(.5,.188))*half2(2.1,8.7);half v=saturate(1-dot(q,q));
   return half4(c*(1-.48*v*v),1);
 }
 ENDCG
 }
}
}