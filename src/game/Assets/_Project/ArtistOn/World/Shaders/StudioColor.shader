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
    #ifdef CUTOUT
    float4 _Eyes, _Ends, _LidLT, _LidLB, _LidRT, _LidRB, _Lip;
    half4 _Expression, _Skin;
    float lid(float4 y, float end, float t) {
      float u = 4*t;
      return y.x + dot(saturate(u - float4(0,1,2,3)), float4(y.yzw,end)-y);
    }
    half3 eyelid(float2 p, half3 rgb) {
      if (_Expression.x < .02h || _Eyes.y < 1 || p.y < 207 || p.y > 431) return rgb;
      bool left = p.x <= _Eyes.y;
      float2 edges = left ? _Eyes.xy : _Eyes.zw;
      if (p.x < edges.x || p.x > edges.y) return rgb;
      float t = (p.x - edges.x) / max(1,edges.y-edges.x);
      float a = lid(left?_LidLT:_LidRT, left?_Ends.x:_Ends.z, t);
      float b = lid(left?_LidLB:_LidRB, left?_Ends.y:_Ends.w, t);
      float arch = 4*t*(1-t);
      float closed = lerp(a,b,.55) + arch * (6 - 17*_Expression.z);
      float lash = lerp(a,closed,_Expression.x);
      float weight = 2+3*arch;
      half cover = smoothstep(a-3,a,p.y)*(1-smoothstep(lash,lash+3,p.y));
      cover = max(cover,_Expression.x*_Expression.x*smoothstep(a-3,a,p.y)*(1-smoothstep(b,b+2,p.y)));
      half ink = 1 - smoothstep(weight-1,weight+1.5,abs(p.y-lash));
      half3 skin = _Skin.rgb * (1-.04h*abs(2*t-1));
      return lerp(lerp(rgb,skin,cover),half3(.137,.071,.105),ink);
    }
    #endif
    struct vin{float4 p:POSITION; half4 c:COLOR; float2 uv:TEXCOORD0;};
    struct vout{float4 p:SV_POSITION; half4 c:COLOR; float2 uv:TEXCOORD0;};
    vout vert(vin i){vout o; o.p=UnityObjectToClipPos(i.p);o.c=i.c;o.uv=TRANSFORM_TEX(i.uv,_MainTex);return o;}
    half4 frag(vout i):SV_Target{
      #ifdef CUTOUT
      float2 px = float2(i.uv.x,1-i.uv.y)*float2(1024,1536);
      if (_Expression.w>.5h && abs(px.y-_Lip.y)<62 && abs(px.x-_Lip.x)<58) {
        float2 d = px-_Lip.xy;
        d.y -= _Lip.z*d.x;
        // 保持采样顺序，边缘的位移和斜率都归零，避免把下巴外的透明像素拉进口部。
        float w = 1-smoothstep(.71,1.27,abs(d.x)/_Lip.w);
        float falloff = saturate(1-abs(d.y)/34);
        float voice = d.y*_Expression.y*2.35*falloff*falloff;
        float smile = _Expression.z*8*saturate(abs(d.x)/_Lip.w)*(1-smoothstep(8,24,abs(d.y)));
        i.uv.y -= (voice+smile)*w/1536;
      }
      #endif
      half4 c=tex2D(_MainTex,i.uv)*i.c;
      #ifdef CUTOUT
      clip(c.a-.38);
      if (_Expression.w>.5h) c.rgb=eyelid(px,c.rgb);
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
