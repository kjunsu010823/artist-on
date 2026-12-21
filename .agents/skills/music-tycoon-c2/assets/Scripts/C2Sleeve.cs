using UnityEngine;
using UnityEngine.UI;
using V = UnityEngine.Vector2;
using F = UnityEngine.Mathf;

// Redrawn in the coordinate system of Haram.png using Art/C2-Keys.png.
// All four poses share the shoulder, rear panel, elbow and wrist landmarks.
// The orange garment is continuous, with no ink around the shoulder joint.
public sealed class C2Sleeve : MaskableGraphic
{
    readonly C2Ink g = new C2Ink();
    internal C2Rig owner;
    static readonly Color32 Coat = new Color32(194,84,49,255),
        Light = new Color32(213,98,55,255), Shade = new Color32(134,58,36,255),
        Dark = new Color32(96,41,28,255), Edge = new Color32(60,28,19,255),
        Knit = new Color32(76,52,59,255), Rib = new Color32(52,34,39,255),
        Border = new Color32(38,23,22,255);
    V torso, across, down, elbow, along, normal;
    float a,b,w,len;
    V T(float x,float y) => torso+(x-521)*across+(y-920)*down;
    V E(float x,float y) => elbow+x*across+y*down;
    V Fp(float x,float y) => elbow+x*normal+y*along;
    V W(float x,float y) => Fp(x,len+y);
    // Pencil contours for the resting, passing and flexed sleeve. The fourth
    // (outward wave) is a correction relative to the flexed pose.
    V K(float x,float y,float mx,float my,float ex,float ey,float dx=0,float dy=0) {
        float u=1-a;
        return T(u*u*x+2*u*a*mx+a*a*ex+w*dx,u*u*y+2*u*a*my+a*a*ey+w*dy);
    }
    public V Pose(V chest,float tilt,float raise,float lift,float swing,float angle) {
        torso=chest; across=new V(F.Cos(tilt),F.Sin(tilt)); down=new V(-across.y,across.x);
        a=raise; b=lift; w=swing;
        normal=new V(F.Cos(angle),F.Sin(angle));
        along=new V(-normal.y,normal.x);
        elbow=K(748,822,851,813,858,702,6,2);
        // Foreshorten along the view direction, never across the cuff.
        len=172-17*b-23*F.Sin(F.PI*b);
        SetVerticesDirty();
        return W(0,0);
    }

    // A complete edge for the side of the jacket underneath the lifted arm.
    void Side() {
        // Follow the changing weight of the pelvis at the waistband.
        g.M(owner.SideEdge(738));
        for(int j=744;j<=936;j+=6)g.L(owner.SideEdge(j));
        g.Stroke(Edge,9);
        g.M(owner.SideEdge(936));
        g.Q(owner.SideEdge(971),owner.SideEdge(982));
        g.Q(owner.SideEdge(990),owner.SideEdge(993)-across*6);
        g.Stroke(Border,8);
    }
    V Seam => owner.SideEdge(756+37*a)+across*2;
    void Cap(bool line) {
        // Shoulder lip starts under the right earcup.
        g.M(T(648,576));
        g.C(K(714,604,713,587,713,580,0,-2),K(746,675,776,640,788,599,2,-3),
            K(777,791,835,705,828,634,3,-4));
        g.C(E(37+10*a,-9-48*a),E(57+11*a,7-25*a),E(57,39));
        g.C(E(51,58),E(27,69+11*a),E(-1,68+11*a));
        g.C(K(700,885,785,880,776,783),K(693,825,713,837,709,758),
            Seam);
        if(line){g.Stroke(Edge,16);return;}
        g.L(T(661,688));g.L(T(655,637));g.L(T(645,618));g.Fill(Coat);
    }
    // Rear lining extends from the side seam all the way to the elbow.
    void Back() {
        g.M(K(681,707,682,697,678,710));
        g.C(K(705,801,751,796,724,725),E(-49,12+40*a),E(9,50));
        g.L(E(19,61+12*a));g.L(E(-1,68+11*a));
        g.C(K(700,885,785,880,776,783),K(693,825,713,837,709,758),
            Seam);
        g.Q(T(670,750),K(681,707,682,697,678,710));g.Fill(Shade);
        g.M(K(684,648,674,647,666,657));
        g.C(K(702,695,704,710,684,694),K(676,734,706,745,697,736),
            K(682,778,750,811,749,767));
        g.Q(K(675,764,684,787,694,759),K(676,753,677,740,676,731));
        g.Q(T(676,686),K(684,648,674,647,666,657));g.Fill(Shade);
        g.M(K(678,692,674,695,671,688));
        g.Q(K(671,757,671,747,673,759),K(689,800,691,797,692,801));
        g.Q(K(679,743,678,744,679,730),K(678,692,674,695,671,688));g.Fill(Dark);
        // Two tapered folds move from the side to the front as the elbow opens.
        g.M(K(693,752,721,735,697,693,1,2));
        g.Q(K(702,742,770,679,719,605,9,-3),K(714,699,822,732,809,628,4,1));
        g.Q(K(704,757,772,698,758,627,6,-3),K(693,752,721,735,697,693,1,2));g.Fill(Shade);
        g.M(K(680,754,697,753,686,747));
        g.Q(K(683,763,742,740,713,703),K(696,739,777,739,753,683));
        g.Q(K(689,780,742,765,742,711),K(691,801,746,787,732,732));
        g.Q(K(681,773,707,775,702,737),K(680,754,697,753,686,747));g.Fill(Shade);
    }

    // Ballooned lower sleeve. Both sides run under the ribbed cuff. The
    // outside of the elbow sits inside a long arc, never a separate disk.
    void Fore(bool line) {
        g.M(W(41,-31));
        g.Q(W(66,-43),W(57,-69));
        g.C(W(89,-105),Fp(68+21*a,41-18*a),Fp(28+40*a,-32+10*a));
        g.C(Fp(12+24*a,-66-12*a),Fp(-49,-79),Fp(-62,-26));
        g.C(Fp(-72-17*a,15),W(-74-14*a,-100),W(-53,-69));
        g.Q(W(-63,-48),W(-41,-32));
        if(line){g.Stroke(Edge,16);return;}
        g.Q(W(0,-21),W(41,-31));g.Fill(Coat);
    }
    void Shadow() {
        // Continue the shadow of the back panel around the rolling elbow.
        g.M(Fp(-62,-26));
        g.C(Fp(-72-17*a,15),W(-74-14*a,-100),W(-53,-69));
        g.Q(W(-63,-48),W(-41,-32));
        g.L(W(-34,-35));g.Q(W(-51,-51),W(-34,-76));
        g.C(W(3,-112),Fp(46,75),Fp(40,52));
        g.Q(Fp(1,56),Fp(-38-10*a,16-21*b));
        g.Q(Fp(-56,-7-25*b),Fp(-42,-50));
        g.Q(Fp(-57,-43),Fp(-62,-26));g.Fill(Shade);
        // Changing angle of the inward fold when the wrist is raised.
        g.M(W(56,-70));g.Q(W(57,-57),W(44,-45));
        g.Q(W(18,-78),W(-14,-87));
        g.Q(W(24,-90),W(56,-70));g.Fill(Shade);
        if(a>.001f) {
            g.M(W(54,-87));g.Q(W(43,-102),Fp(24,34));
            g.Q(Fp(59,27),W(54,-87));
            var c=Light;c.a=(byte)(170*a);
            g.Fill(c);
        }
        // Visible inner elbow crease, tapering into the fabric rather than
        // tracing the entire forearm with a dark seam.
        if(b>.32f) {
            float turn=F.SmoothStep(0,1,(b-.32f)/.68f);
            var c=Shade;c.a=(byte)(255*turn);
            g.M(W(54,-62));
            g.C(W(66,-91),Fp(82,44),Fp(36,-31));
            g.Q(Fp(114,-19),W(54,-62));g.Fill(c);
            c=Dark;c.a=(byte)(200*turn);
            g.M(W(55,-62));g.Q(Fp(83,22),Fp(58,-6));
            g.Q(Fp(79,5),W(55,-62));g.Fill(c);
        }
    }
    void Cuff() {
        g.M(W(-47,-43));g.C(W(-39,-60),W(36,-60),W(47,-43));
        g.Q(W(51,-25),W(44,1));
        g.C(W(34,12),W(-29,13),W(-44,1));
        g.Q(W(-49,-19),W(-47,-43));g.Fill(Knit);g.Stroke(Border,8);
        g.M(W(-45,-43));g.Q(W(-38,-51),W(-22,-50));
        g.Q(W(-38,-33),W(-31,4));g.L(W(-41,0));g.Q(W(-46,-25),W(-45,-43));g.Fill(Rib);
        for(int i=-2;i<=2;i++){
            float x=15*i;
            g.M(W(x,-49+1.1f*i*i));g.Q(W(x*1.03f,-23),W(x*.96f,5-i*i));g.Stroke(Rib,4);
        }
    }
    protected override void OnPopulateMesh(VertexHelper h) {
        h.Clear();if(len<1)return;
        float scale=F.Abs(rectTransform.lossyScale.x);
        g.Begin(h,1/F.Max(.1f,scale));
        Side();
        // Outline the union first, then the exposed planes of fabric.
        Cap(true);Fore(true);
        Cap(false);Back();Fore(false);Shadow();
        Cuff();
    }
}

