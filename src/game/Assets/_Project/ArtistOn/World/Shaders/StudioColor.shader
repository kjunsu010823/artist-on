Shader "ARTIST ON/Studio vertex light" {
Properties{
  _MainTex("Surface",2D)="white"{}
  [Enum(UnityEngine.Rendering.BlendMode)]_Src("Source",Float)=1
  [Enum(UnityEngine.Rendering.BlendMode)]_Dst("Destination",Float)=0
  [Enum(UnityEngine.Rendering.CullMode)]_Cull("Cull",Float)=2
  [Toggle]_Write("Write depth",Float)=1
  [Toggle(CUTOUT)] _AlphaCut("Cutout",Float)=0
}
SubShader{
  Tags{"RenderType"="Opaque" "Queue"="Geometry"}
  Pass{
    Cull [_Cull] ZWrite [_Write] Blend [_Src] [_Dst]
    CGPROGRAM
    #pragma vertex vert
    #pragma fragment frag
    #pragma shader_feature_local _ CUTOUT
    #include "UnityCG.cginc"
    sampler2D _MainTex; float4 _MainTex_ST;
    struct vin{float4 p:POSITION; half4 c:COLOR; float2 uv:TEXCOORD0;};
    struct vout{float4 p:SV_POSITION; half4 c:COLOR; float2 uv:TEXCOORD0;};
    vout vert(vin i){vout o; o.p=UnityObjectToClipPos(i.p);o.c=i.c;o.uv=TRANSFORM_TEX(i.uv,_MainTex);return o;}
    half4 frag(vout i):SV_Target{
      half4 c=tex2D(_MainTex,i.uv)*i.c;
      #ifdef CUTOUT
      clip(c.a-.38);
      #endif
      return c;
    }
    ENDCG
  }
}
}