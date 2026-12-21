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
    half _ScreenFocus;
    float lid(float4 y, float end, float t) {
      float u = 4*t;
      return y.x + dot(saturate(u - float4(0,1,2,3)), float4(y.yzw,end)-y);
    }
    half3 eyelid(float2 p, half3 rgb) {
      bool reading = _Expression.w > 2.5h;
      if ((!reading && _Expression.x < .02h) || _Eyes.y < 1 || p.y < 207 || p.y > 431) return rgb;
      bool left = p.x <= _Eyes.y;
      float2 edges = left ? _Eyes.xy : _Eyes.zw;
      if (p.x < edges.x || p.x > edges.y) return rgb;
      float t = (p.x - edges.x) / max(1,edges.y-edges.x);
      float a = lid(left?_LidLT:_LidRT, left?_Ends.x:_Ends.z, t);
      float b = lid(left?_LidLB:_LidRB, left?_Ends.y:_Ends.w, t);
      float arch = 4*t*(1-t);
      float closed = lerp(a,b,.55) + arch * (6 - 17*_Expression.z);
      // 읽기 동작에서는 위쪽 눈선을 낮추고 원화의 눈꼬리, 흰자, 아래쪽 눈선은 원위치에 둔다.
      float rest = reading ? lerp(a,b,(.29-.13*_ScreenFocus)*arch) : a;
      float lash = lerp(rest,closed,_Expression.x);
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
      if (_Expression.w>2.5h && px.y < 565) {
        // 시선은 책상 위 물체를 향한다. 눈꼬리 쪽으로 움직임을 감쇠해 바깥 눈선과 눈썹 윤곽을 보존한다.
        float2 region = px.x <= _Eyes.y ? _Eyes.xy : _Eyes.zw;
        float t = saturate((px.x-region.x)/max(1,region.y-region.x));
        float a = lid(px.x<=_Eyes.y?_LidLT:_LidRT, px.x<=_Eyes.y?_Ends.x:_Ends.z, t);
        float b = lid(px.x<=_Eyes.y?_LidLB:_LidRB, px.x<=_Eyes.y?_Ends.y:_Ends.w, t);
        float inside = smoothstep(a+2,a+13,px.y)*(1-smoothstep(b-9,b+1,px.y));
        float move = inside*4*t*(1-t);
        i.uv.xy += float2(-_Expression.y*8/1024.0,(7-5*_ScreenFocus)/1536.0)*move;
      }
      if (_Expression.w>.5h && abs(px.y-_Lip.y)<62 && abs(px.x-_Lip.x)<58) {
        float2 d = px-_Lip.xy;
        d.y -= _Lip.z*d.x;
        // 샘플링 순서를 유지하고 가장자리 변위와 기울기를 0으로 만들어 턱 밖의 투명 픽셀이 입 안으로 끌려오지 않게 한다.
        float w = 1-smoothstep(.71,1.27,abs(d.x)/_Lip.w);
        float falloff = saturate(1-abs(d.y)/34);
        float voice = (_Expression.w>1.5h ? 0 : 1)*d.y*_Expression.y*2.35*falloff*falloff;
        float corner = saturate(abs(d.x)/_Lip.w);
        float smile = _Expression.z*5*corner*corner*(1-smoothstep(8,24,abs(d.y)));
        i.uv.y -= (voice+smile)*w/1536;
      }
      #endif
      half4 c=tex2D(_MainTex,i.uv)*i.c;
      #ifdef CUTOUT
      clip(c.a-.38);
      if (_Expression.w>.5h) c.rgb=eyelid(px,c.rgb);
      // 정면 원화에는 미소선만 있으므로 발성 시 입꼬리 사이에 구강과 혀 표면을 덧그린다. 마이크를 든 원화는 기존 입 모양을 유지한다.
      if (_Expression.w>1.5h && _Expression.w<2.5h && abs(px.y-_Lip.y)<46 && abs(px.x-_Lip.x)<54) {
        float2 q = px-_Lip.xy;
        q.y -= q.x*_Lip.z;
        float amount = smoothstep(.04,.98,_Expression.y);
        float u = q.x/(_Lip.w*(.89-.22*amount));
        float arch = 1-u*u;
        float h = 2+amount*15;
        float v = q.y + 6*u*u - 2 - 4*amount;
        float edge = min(h*arch-v,(2+amount*8)*arch+v);
        half3 fill = lerp(half3(.26,.062,.075),half3(.84,.33,.28),smoothstep(.25,.49,v/h-.28*u*u));
        half3 cavity = lerp(half3(.24,.065,.055),fill,smoothstep(0,3,edge));
        c.rgb=lerp(c.rgb,cavity,amount*smoothstep(-2.5,0,edge));
      }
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
