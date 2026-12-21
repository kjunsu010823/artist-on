using UnityEngine;
using UnityEngine.UI;
using V = UnityEngine.Vector2;
using F = UnityEngine.Mathf;

// Reference coordinates measured on Plum's C2 1024x1536 pose. Y is down.
// Original body motion, with a separately articulated jacket and cuff.
public sealed class PlumRig : MaskableGraphic
{
    const float Tau = 2f * F.PI;
    static readonly V Neck = new V(520,477), Spine = new V(520,834);
    static readonly V Cuff=new V(716,949);
    const float Armpit=636, ReachEnd=768;
    PlumSleeve sleeve;
    // The zipped jacket ends well above the wrist. Trace the inward tuck,
    // ribbed hem and two trouser edges separately to keep hand pixels out.
    static readonly float[] Row = {636,650,680,710,730,740,750,770,785,800,812,822,840,856,872,890,900,920,944,960,982,1000,1020,1050,1074,1085};
    static readonly float[] Edge = {650,650,642,634,632,633,638,651,659,660,655,647,646,646,648,650,649,659,662,664,666,666,666,673,676,680};
    struct Bone {
        public V origin, end;
        public float c,s;
        public Bone(V a,V b,float r) {
            origin=a;end=b;c=F.Cos(r);s=F.Sin(r);
        }
        public V Point(V p) {
            p-=origin;
            return end+new V(p.x*c-p.y*s,p.x*s+p.y*c);
        }
        public V Axis(V v) {return new V(v.x*c-v.y*s,v.x*s+v.y*c);}
    }
    Bone hips,chest,head,hair,glove,other;
    float lift, open, upperRaise, nod;
    float cached = -1;
    bool wasWave;
    Texture2D source;
    RawImage palm;
    public override Texture mainTexture => source ? source : Texture2D.whiteTexture;

    static float Ramp(float x) {x=F.Clamp01(x);return x*x*(3-2*x);}
    // All spatial weights use the same ordering as smoothstep(edge0, edge1, x).
    static float Gate(float edge0,float edge1,float value) => Ramp((value-edge0)/(edge1-edge0));
    static float Interval(float t,float a,float b,float c,float d) => Gate(a,b,t)*(1-Gate(c,d,t));
    public static void ValidateWeights()
    {
        if(Gate(521,636,430)!=0 || Gate(521,636,768)!=1 ||
            Gate(392,329,300)!=1 || Gate(392,329,419)!=0 ||
            BodyLimit(1512)<746 || BodyLimit(1160)<720 ||
            Interval(2.1f,1.04f,1.77f,3.67f,4.4f)!=1 ||
            Interval(.5f,1.04f,1.77f,3.67f,4.4f)!=0)
            throw new System.InvalidOperationException("Invalid Plum skeletal weights");
        Debug.Log("PLUM_WEIGHTS_OK face=0 upper=1 feet=locked");
    }
    static V Mix(V a,V b,float u) => a+(b-a)*u;
    protected override void Awake()
    {
        base.Awake();raycastTarget=false;
        ValidateWeights();
        source=Resources.Load<Texture2D>("C1/Plum");
        var tex=Resources.Load<Texture2D>("C1/Palm");
        if(!source || !tex)throw new System.Exception("Missing Plum materials");
        var layer=new GameObject("플럼 뒷판 · 트랙 줄무늬 · 시보리",typeof(RectTransform),typeof(CanvasRenderer));
        var sr=layer.GetComponent<RectTransform>();
        sr.SetParent(transform,false);
        sr.anchorMin=sr.anchorMax=sr.pivot=V.up;
        sr.anchoredPosition=V.zero;
        sr.sizeDelta=new V(1180,1536);
        sleeve=layer.AddComponent<PlumSleeve>();
        sleeve.owner=this;
        sleeve.raycastTarget=false;
        Debug.Log("PLUM_READY cloth=rear+front+stripe+cuff poseKeys=4");
        var child=new GameObject("왼손 손바닥",typeof(RectTransform),typeof(CanvasRenderer),typeof(RawImage));
        palm=child.GetComponent<RawImage>(); palm.raycastTarget=false;
        palm.texture=tex;
        var r=palm.rectTransform;
        r.SetParent(transform,false);
        // The palm extends behind the opening so its flat cut is always hidden.
        r.SetAsFirstSibling();
        r.anchorMin=r.anchorMax=V.up;r.pivot=new V(448f/1024f,1-1230f/1536f);
        r.sizeDelta=new V(162,243);
        palm.enabled=false;
    }
    public void Sample(float timeSeconds,bool wave)
    {
        float t=F.Repeat(timeSeconds,6);
        if(t==cached && wave==wasWave)return;
        cached=t;wasWave=wave;
        float ph=Tau*t/6;
        float breath=.5f-.5f*F.Cos(2*ph);
        float balance=F.Sin(ph)*.80f+.20f*F.Sin(3*ph);
        float gesture=wave?Interval(t,.74f,1.66f,3.65f,4.73f):0;
        upperRaise=wave?Interval(t,.96f,1.65f,3.73f,4.5f):0;
        lift=wave?Interval(t,1.04f,1.77f,3.67f,4.4f):0;
        open=wave?Interval(t,1.28f,1.53f,3.96f,4.22f):0;
        float hello=wave?Interval(t,1.59f,1.92f,3.35f,3.86f):0;
        float osc=(t-1.74f)*Tau/0.97f;
        float lead=F.Sin(osc)*hello, lag=F.Sin(osc-.68f)*hello;
        float sit=wave?Interval(t,.76f,1.04f,1.04f,1.46f)+.66f*Interval(t,4.16f,4.50f,4.50f,4.95f):0;
        float dx=balance*20-gesture*20;
        V pelvis=Spine+new V(dx,4*balance*balance+sit*10-2*breath);
        hips=new Bone(Spine,pelvis,.021f*balance+.014f*gesture);
        float tilt=-.022f*balance-.043f*gesture+.009f*lead;
        chest=new Bone(Spine,pelvis-new V(0,8.5f*breath+gesture*4),tilt);
        nod=wave?Interval(t,1.28f,1.68f,1.68f,2.28f):0;
        float headRoll=-.031f*F.Sin(ph-.25f)-.047f*gesture+.009f*lag+.009f*F.Sin(2*ph-.35f);
        head=new Bone(Neck,chest.Point(Neck)+new V(0,nod*10-1.7f*F.Sin(2*ph-.48f)),headRoll);
        hair=new Bone(Neck,head.end,headRoll+.012f*F.Sin(ph-.8f)+.011f*hello*F.Sin(osc-1.2f));
        V idleJoint=new V(352,578);
        other=new Bone(idleJoint,chest.Point(idleJoint),-.012f*F.Sin(ph-.56f)+.018f*gesture-.007f*F.Sin(2*ph-.74f));
        float foreAngle=-2.77f*lift-.14f*lead-.012f*F.Sin(ph-.65f)*(1-lift);
        // The sleeve and both hand sprites use precisely the same moving wrist.
        V wrist=sleeve.Pose(chest.end,tilt,upperRaise,lift,lead,foreAngle);
        float handAngle=foreAngle-.143f*open-.223f*lag+.014f*F.Sin(2*ph-.85f);
        glove=new Bone(Cuff,wrist,handAngle);
        bool spread=open>.22f;
        palm.enabled=spread;
        if(spread) {
            var r=palm.rectTransform;
            V pos=wrist-glove.Axis(new V(0,2));
            r.anchoredPosition=new V(pos.x,-pos.y);
            // The character's left thumb points toward the center of the face.
            r.localRotation=Quaternion.Euler(0,0,-(handAngle+F.PI)*F.Rad2Deg);
            float spreadWidth=F.SmoothStep(.65f,.97f,(open-.22f)/.78f);
            r.localScale=new Vector3(-spreadWidth,.86f+.13f*open,1);
        }
        SetVerticesDirty();
    }
    static V Uv(V p) => new V(p.x/1024,1-p.y/1536);
    static readonly Color32 White=new Color32(255,255,255,255);
    static void Add(VertexHelper h,V pos,V tex) {
        h.AddVert(new Vector3(pos.x,-pos.y,0),White,Uv(tex));
    }
    static float Cut(float y) {
        for(int i=1;i<Row.Length;i++)if(y<=Row[i])
            return F.Lerp(Edge[i-1],Edge[i],(y-Row[i-1])/(Row[i]-Row[i-1]));
        return Edge[Edge.Length-1];
    }
    // One indexed trunk from hair to soles. Unsplit left side. Column 32 is the actual
    // fabric seam: only duplicate the underarm vertices, never the shoulder or collar.
    const int BodyColumns=32;
    static float BodyLimit(float y) {
        if(y<=Armpit)return 624+26*Gate(519,574,y);
        if(y<=1085)return Cut(y);
        return 680+93*Gate(1085,1160,y);
    }
    internal V SideEdge(float y) => Body(new V(BodyLimit(y)-2,y));
    V Body(V p) {
        float x=p.x,y=p.y;
        if(y<=478) return Mix(head.Point(p),hair.Point(p),Gate(368,0,y));
        if(y>=1434)return p;
        V c=chest.Point(p);
        V spine=Mix(c,hips.Point(p),Gate(668,884,y));
        V basePose=Mix(head.Point(p),spine,Gate(478,530,y));
        // Keep the complete turned collar and the zipper on the same thorax.
        float influence=Gate(532,803,y)*Gate(384,332,x)*Gate(1090,1068,y);
        V left=Mix(basePose,other.Point(p),influence);
        // Ease out the side of the jacket as the back stretches. Weight goes
        // to zero before reaching the turned collar, zipper or ribbed waistband.
        float ease=upperRaise*Gate(561,650,x)*Gate(560,696,y)*Gate(818,736,y);
        return Mix(left,p,Gate(930,1434,y))+chest.Axis(new V(8,-4))*ease;
    }
    static void Quad(VertexHelper h,int a,int b,int c,int d) {
        h.AddTriangle(a,b,c);
        h.AddTriangle(b,d,c);
    }
    void SkinBody(VertexHelper h) {
        int last=-1;
        const int fork=57,end=fork+22;
        for(int j=0;j<=142;j++) {
            float y=j<=34 ? 521f*j/34 : j<=fork ? 521+(j-34)*5 :
                j<=end ? Armpit+(j-fork)*6 : j<=114 ? ReachEnd+(j-end)*317f/35 : 1085+(j-114)*451f/28;
            int start=h.currentVertCount;
            float seam=BodyLimit(y);
            for(int i=0;i<=BodyColumns;i++) {
                V p=new V(F.Lerp(100,seam,i/(float)BodyColumns),y);
                Add(h,Body(p),p);
            }
            // The bob and collar are intact. The hidden side seam continues
            // under the replacement sleeve even when the arm swings forward.
            if(j<=34){
                for(int i=1;i<=18;i++) {
                    V p=new V(F.Lerp(seam,924,i/18f),y);
                    Add(h,Body(p),p);
                }
            }
            if(last>=0) {
                int n=BodyColumns+(j<=34?18:0);
                for(int i=0;i<n;i++)
                    Quad(h,last+i,last+i+1,start+i,start+i+1);
            }
            last=start;
        }
    }
    void ClosedHand(VertexHelper h) {
        if(palm.enabled)return;
        int first=h.currentVertCount;
        for(int j=0;j<=12;j++){
            float y=947+j*11f;
            for(int i=0;i<=8;i++){
                float margin=669.8f+7*Gate(1017,1039,y);
                V p=new V(F.Lerp(margin,775,i/8f),y);
                Add(h,glove.Point(p),p);
                if(j>0 && i>0) {
                    int n=first+9*j+i;
                    Quad(h,n-10,n-9,n-1,n);
                }
            }
        }
    }
    protected override void OnPopulateMesh(VertexHelper h) {
        h.Clear(); if(cached<0 || !source)return;
        SkinBody(h);
        ClosedHand(h);
    }
}
