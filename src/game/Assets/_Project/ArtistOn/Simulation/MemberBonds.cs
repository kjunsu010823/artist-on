using System;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class Agency
    {
        // 고정 멤버 ID로 여섯 쌍을 구성한다. 기존 저장 데이터에 이 필드가 없으면 0에서 시작한다.
        public int[] bonds;
        const int Familiar=10, Close=30;
        static int Pair(int x,int y)
        {
            if (x==y || x<0 || y<0 || x>3 || y>3) return -1;
            int a=Math.Min(x,y), b=Math.Max(x,y);
            return a*(7-a)/2+b-a-1;
        }

        internal int Friendship(int x,int y)
        {
            int k=Pair(x,y);
            if(k<0 || bonds==null || k>=bonds.Length)return 0;
            return bonds[k]>=Close?2:bonds[k]>=Familiar?1:0;
        }

        // 실제 정산에 참여한 멤버를 기준으로 집계한다. 연습 실패, 휴식, 예약만 한 멤버는 제외한다.
        internal void Together(int members,int points)
        {
            if(points<=0 || (members&(members-1))==0)return;
            if(bonds==null || bonds.Length!=6)Array.Resize(ref bonds,6);
            for(int i=0;i<3;i++)
                if ((members & (1<<i))!=0)
                    for(int j=i+1;j<4;j++)
                        if ((members & (1<<j))!=0)
                        {
                            int k=Pair(i,j);
                            bonds[k]=Math.Min(Close,Math.Clamp(bonds[k],0,Close)+Math.Min(Close,points));
                        }
        }

#if UNITY_EDITOR
        internal static void VerifyBonds()
        {
            var test=new Agency{clock=1000};
            Puzzles.Init(test);
            test.StartAgency(0);
            test.AdvanceTour(1000,true);
            test.money=9000000;
            test.artists[0].job=2;
            test.artists.Add(new Artist{id=1,job=2,name=Names[1],session=1});
            test.artists.Add(new Artist{id=2,job=2,name=Names[2],energy=0});
            if(!test.Assign(test.artists[2],4))throw new InvalidOperationException("Practice rest setup");
            if (test.Friendship(0,1)!=0) throw new InvalidOperationException("Old save bond");
            test.Advance(1240);
            if(test.BondPoints(1,2)!=0 || test.Find(2).energy!=120)
                throw new InvalidOperationException("Rest gives no bond");
            test.Advance(1300);
            if (test.Friendship(1,0)!=1 || test.BondPoints(1,2)!=2 || test.Friendship(1,1)!=0)
                throw new InvalidOperationException("Shared practice");
            var copy=UnityEngine.JsonUtility.FromJson<Agency>(UnityEngine.JsonUtility.ToJson(test));
            if (copy.Friendship(0,1)!=1) throw new InvalidOperationException("Saved bond");
            test.artists[0].job=test.artists[1].job=3;
            test.studioTicks=test.Cycle-1;
            test.Advance(1330);
            if(test.bonds[0]!=16) throw new InvalidOperationException("Recording bond");
            for(int i=0;i<6;i++) test.Together(15,10);
            for(int x=0;x<4;x++)for(int y=0;y<4;y++)
                if(test.Friendship(x,y)!=(x==y?0:2))throw new InvalidOperationException("Pair identity");
            foreach(int p in test.bonds)if(p!=Close)throw new InvalidOperationException("Bond cap");
            UnityEngine.Debug.Log("BOND PASS pairs=6 practice=10 recording=6 rest=0 save=ok");
        }
#endif
    }
}
