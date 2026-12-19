sampler2D _MainTex;
float4 _View, _Clock;
static const float2 paper=float2(1672.,941.);

struct BoothVertex { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
BoothVertex boothVertex(appdata_img v)
{
    BoothVertex o;
    o.pos=UnityObjectToClipPos(v.vertex);
    o.uv=v.texcoord;
    return o;
}

float2 boothUV(float2 p) { return float2(p.x,paper.y-p.y)/paper; }

half4 boothFragment(BoothVertex i):SV_Target
{
    float height=max(paper.y,paper.x/_View.x);
    float2 size=float2(_View.x*height,height);
    float2 p=(float2(i.uv.x,1.-i.uv.y)-.5)*size+paper*.5;
    if(any(p<0.) || any(p>paper))
    {
        half3 edge=tex2Dlod(_MainTex,float4(boothUV(p),0.,6.)).rgb;
        return half4(edge*.4+half3(.009,.003,.008),1.);
    }
    return half4(tex2D(_MainTex,boothUV(p)).rgb,1.);
}
