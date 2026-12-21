using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    // Staff use the same world depth as the desks. Only the manager is present before signing.
    internal sealed class StudioStaff
    {
        readonly Transform[] cast=new Transform[4];
        static readonly int[] Workplaces={0,0,2,3};
        internal static int RoomOf(int id)=>Workplaces[id];
        static readonly Vector3[] Positions={new(-.88f,1.17f,.65f),new(.76f,1.30f,.64f),
            new(-5.5f,1.33f,-1.25f),new(4.41f,1.32f,.52f)};
        // 아틀라스 네 열의 정수리와 발바닥 여백이 서로 다르므로 실제 인물을 기준으로 터치 영역을 배치한다.
        static readonly Vector3[] Crowns={new(.058f,.474f,0),new(-.023f,.474f,0),
            new(-.046f,.467f,0),new(-.078f,.479f,0)};
        RecordingConsole booth;
        Transform producer;

        internal bool TryFigure(int id,out Vector3 head,out Vector3 feet)
        {
            head=feet=default;
            if(id==3 && producer!=null && producer.gameObject.activeInHierarchy)
            {
                // 레벨 2 이상에서는 원화에서 착석한 프로듀서를 재사용하며 머리는 모니터링 동작을 따라 움직인다.
                head=producer.TransformPoint(Vector3.up*.956f);
                feet=producer.TransformPoint(Vector3.down*1.61f);
                return true;
            }
            var person=cast[id];
            if(person==null || !person.gameObject.activeInHierarchy)return false;
            head=person.TransformPoint(Crowns[id]);
            feet=person.TransformPoint(new Vector3(Crowns[id].x,-.478f,0));
            return true;
        }

        internal void SampleRecording(float now,float beat,float strength,bool playing,bool occupied)
        {
            if(booth!=null && booth.Room!=null)booth.Sample(now,beat,strength,playing,occupied);
        }
        internal void Arrange(Transform stage,Transform[] rooms,Agency a,bool live)
        {
            producer=null;
            if(a.rooms[3]<1 || rooms[3]==null)booth=null;
            else
            {
                if(booth==null || booth.Room!=rooms[3])booth=new RecordingConsole(rooms[3]);
                if(booth.Operator!=null)
                {
                    booth.Operator.gameObject.SetActive(!live);
                    if(!live && a.staff[3]>=0)producer=booth.Operator.Find("Monitor");
                }
            }
            for(int i=0;i<cast.Length;i++)
            {
                int office=Workplaces[i];
                bool visible=!live && a.rooms[office]>0 && (a.staff[i]>=0 || i==0 && a.Founding)
                    && (i!=3 || producer==null);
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
