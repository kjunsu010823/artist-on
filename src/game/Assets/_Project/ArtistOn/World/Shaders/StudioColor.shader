Shader "ARTIST ON/Studio vertex light" {
Properties{
  _MainTex("Surface",2D)="white"{}
  [Enum(UnityEngine.Rendering.BlendMode)]_Src("Source",Float)=1
  [Enum(UnityEngine.Rendering.BlendMode)]_Dst("Destination",Float)=0
  [Enum(UnityEngine.Rendering.CullMode)]_Cull("Cull",Float)=2
  [Toggle]_Write("Write depth",Float)=1
  [HideInInspector] _ColorMask("Target channels",Float)=15
  [Toggle(CUTOUT)] _AlphaCut("Cutout",Float)=0
}
SubShader{
  Tags{"RenderType"="Opaque" "Queue"="Geometry"}
  Pass{
    Cull [_Cull] ZWrite [_Write] Blend [_Src] [_Dst]
    ColorMask [_ColorMask]
    CGPROGRAM
    #pragma vertex vert
    #pragma fragment frag
    #pragma shader_feature_local _ CUTOUT
    #include "UnityCG.cginc"
    sampler2D _MainTex; float4 _MainTex_ST;
    half4 _ArtistOnFocusLight;
    struct vin{float4 p:POSITION; half4 c:COLOR; float2 uv:TEXCOORD0;};
    struct vout{float4 p:SV_POSITION; half4 c:COLOR; float2 uv:TEXCOORD0;};
    vout vert(vin i){vout o; o.p=UnityObjectToClipPos(i.p);o.c=i.c;o.uv=TRANSFORM_TEX(i.uv,_MainTex);return o;}
    half4 frag(vout i):SV_Target{
      half4 c=tex2D(_MainTex,i.uv)*i.c;
      #ifdef CUTOUT
      clip(c.a-.38);
      #endif
      // A pool of warm light over the performers, fading to blue at the room edges.
      if (_ArtistOnFocusLight.w > 0.0h) {
        half2 uv = (i.p.xy / _ScreenParams.xy - 0.5h) * 2.0h;
        half radius = dot(uv, uv);
        half centre = saturate(1.0h - radius * 1.2h);
        half edge = smoothstep(0.14h, 1.55h, radius);
        c.rgb *= lerp(half3(1,1,1),half3(.54h,.58h,.72h),edge);
        c.rgb += (centre * _ArtistOnFocusLight.rgb) * (0.12h + c.rgb);
        half adjacent = smoothstep(2.02h, 3.25h, abs(uv.y)*_ArtistOnFocusLight.w*.5h);
        c.rgb = lerp(c.rgb, c.rgb*half3(.18h,.22h,.31h)+half3(.016h,.024h,.044h), adjacent);
      }
      return c;
    }
    ENDCG
  }
}
}
