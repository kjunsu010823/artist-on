using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    // Staff use the same world depth as the desks. Only the manager is present before signing.
    internal sealed class StudioStaff
    {
        readonly Transform[] cast=new Transform[4];
        static readonly int[] Workplaces={0,0,2,3};
        static readonly Vector3[] Positions={new(-.22f,1.29f,.62f),new(-4.74f,1.27f,.31f),
            new(-5.5f,1.33f,-1.25f),new(3.52f,1.28f,.18f)};

        internal void Arrange(Transform stage,Transform[] rooms,Agency a,bool live)
        {
            for(int i=0;i<cast.Length;i++)
            {
                int office=Workplaces[i];
                bool visible=!live && a.rooms[office]>0 && (a.staff[i]>=0 || i==0 && a.Founding);
                if(!visible)
                {
                    if(cast[i]!=null)cast[i].gameObject.SetActive(false);
                    continue;
                }
                if(cast[i]==null)
                {
                    var r=AgencyWorld.Shape(stage,"Staff "+i,Resources.GetBuiltinResource<Mesh>("Quad.fbx"),
                        Resources.Load<Material>(AgencyWorld.Art+"Artist"));
                    var p=new MaterialPropertyBlock();
                    p.SetTexture("_MainTex",Resources.Load<Texture2D>(AgencyWorld.Art+"Staff"));
                    p.SetVector("_MainTex_ST",new Vector4(.25f,1,.25f*i,0));
                    r.SetPropertyBlock(p);
                    cast[i]=r.transform;
                    cast[i].localScale=new Vector3(1.95f,2.60f,1);
                }
                cast[i].localPosition=rooms[office].localPosition+Positions[i];
                cast[i].gameObject.SetActive(true);
            }
        }
#if UNITY_EDITOR
        internal int Visible()
        {
            int n=0;
            foreach(var c in cast)if(c!=null && c.gameObject.activeSelf)n++;
            return n;
        }
#endif
    }
}
