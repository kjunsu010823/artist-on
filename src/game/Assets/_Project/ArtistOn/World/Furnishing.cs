using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    // Furniture shares the room's unlit material. Lighting is baked into each face
    // in gamma space, so the mobile renderer needs no per-object lights or colliders.
    internal sealed class Furnishing
    {
        readonly List<Vector3> vertices=new();
        readonly List<int> faces=new();
        readonly List<Color32> colors=new();
        readonly List<Vector2> uv=new();
        internal static Color ColorOf(int hex)=>new(((hex>>16)&255)/255f,((hex>>8)&255)/255f,(hex&255)/255f);
        static Color Tint(int rgb,float amount)
        {
            var c=ColorOf(rgb)*amount;
            c.a=1;
            return c;
        }

        internal void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color ca,Color cb,Color cc,Color cd)
        {
            int index=vertices.Count;
            vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(d);
            colors.Add(ca);colors.Add(cb);colors.Add(cc);colors.Add(cd);
            uv.Add(Vector2.zero);uv.Add(Vector2.up);uv.Add(Vector2.one);uv.Add(Vector2.right);
            faces.Add(index);faces.Add(index+1);faces.Add(index+2);
            faces.Add(index);faces.Add(index+2);faces.Add(index+3);
        }
        void Plate(Vector3 p, Vector3 x,Vector3 y,int rgb,float gain)
        {
            var low=Tint(rgb,gain*.86f);var high=Tint(rgb,gain*1.06f);
            Quad(p-x-y,p-x+y,p+x+y,p+x-y,low,high,high,low);
        }
        internal void Box(float x,float y,float z,float w,float h,float depth,int rgb)
        {
            var p=new Vector3(x,y,z);
            Vector3 a=Vector3.right*(w*.5f),b=Vector3.up*(h*.5f),c=Vector3.forward*(depth*.5f);
            Plate(p-c,a,b,rgb,1);Plate(p+c,-a,b,rgb,.63f);
            Plate(p+b,a,c,rgb,1.21f);Plate(p-b,a,-c,rgb,.52f);
            Plate(p+a,c,b,rgb,.76f);Plate(p-a,-c,b,rgb,.84f);
        }

        internal void Rod(Vector3 a,Vector3 b,float radius,int rgb)
        {
            Vector3 axis=(b-a).normalized;
            if(axis.sqrMagnitude<.1f)return;
            Vector3 u=Vector3.Cross(axis,Abs(axis.y)<.95f?Vector3.up:Vector3.right).normalized*radius;
            Vector3 v=Vector3.Cross(axis,u);
            Vector3 prev=u;
            var cap=Tint(rgb,1.18f);
            for(int i=1;i<=10;i++)
            {
                float angle=i*(2*PI/10);
                var cur=u*Cos(angle)+v*Sin(angle);
                var c=Tint(rgb,.9f+.23f*Vector3.Dot((cur+prev).normalized,new Vector3(-.4f,.9f,-.3f)));
                Quad(a+prev,a+cur,b+cur,b+prev,c,c,c,c);
                Quad(a,a+cur,a+prev,a,c,c,c,c);
                Quad(b,b+prev,b+cur,b,cap,cap,cap,cap);
                prev=cur;
            }
        }
        internal void Disc(float x,float y,float z,float rx,float ry,float rz,int rgb)
        {
            Vector3 polar(int i,int j)
            {
                float t=i*PI/6, f=(j-3)*PI/6;
                return new Vector3(x+rx*Cos(t)*Cos(f),y+ry*Sin(f),z+rz*Sin(t)*Cos(f));
            }
            for(int j=0;j<6;j++)
            for(int i=0;i<12;i++)
            {
                float l=.90f+.26f*Sin((j-3)*PI/6)-.09f*Cos((i+.5f)*PI/6);
                Color a=Tint(rgb,l), b=Tint(rgb,l+.09f);
                Quad(polar(i,j),polar(i,j+1),polar(i+1,j+1),polar(i+1,j),a,b,b,a);
            }
        }
        // Caller owns the returned mesh. Each logical prop can be moved or replaced independently.
        internal MeshRenderer Bake(Transform parent,string name)
        {
            var mesh=new Mesh{name="Studio • "+name};
            if(vertices.Count>=65535)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetUVs(0,uv);mesh.SetTriangles(faces,0);
            return AgencyWorld.Shape(parent,name,mesh,Resources.Load<Material>(AgencyWorld.Art+"Emblem"));
        }
    }
}
