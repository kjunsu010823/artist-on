using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    // Staff use the same world depth as the desks. Only the manager is present before signing.
    internal sealed class StudioStaff
    {
        readonly Transform[] cast=new Transform[3];
        static readonly int[] Workplaces={0,0,2};
        static readonly Vector3[] Positions={new(-.88f,1.17f,.65f),new(.76f,1.30f,.64f),new(-5.5f,1.33f,-1.25f)};
        RecordingConsole booth;

        internal void SampleRecording(float now,float beat,float strength,bool playing,bool occupied)
        {
            if(booth!=null && booth.Room!=null)booth.Sample(now,beat,strength,playing,occupied);
        }
        internal void Arrange(Transform stage,Transform[] rooms,Agency a,bool live)
        {
            if(a.rooms[3]<1 || rooms[3]==null)booth=null;
            else
            {
                if(booth==null || booth.Room!=rooms[3])booth=new RecordingConsole(rooms[3]);
                if(booth.Operator!=null)booth.Operator.gameObject.SetActive(!live);
            }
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
                    cast[i].localScale=i==0?new Vector3(1.86f,2.32f,1):new Vector3(1.95f,2.60f,1);
                }
                cast[i].localPosition=rooms[office].localPosition+Positions[i];
                cast[i].gameObject.SetActive(true);
            }
        }
#if UNITY_EDITOR
        internal int Visible()
        {
            int n=booth!=null && booth.Operator!=null && booth.Operator.gameObject.activeSelf?1:0;
            foreach(var c in cast)if(c!=null && c.gameObject.activeSelf)n++;
            return n;
        }
#endif
    }
}
