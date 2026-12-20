using System;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class Agency
    {
        // 녹음 가능한 멤버: 휴식 중이 아니고 체력 20 이상.
        internal static bool CanRecord(Artist a) => a!=null && a.Room!=4 && a.energy>=20;
        internal static int PartTier(Artist a,int part) => Math.Max(0,Math.Min(3,a.Skill(part)));

        // 최고 편성 찾기. 녹음실 추천(AlbumPlayer.Arrange)과 AI 스냅샷이 같이 쓴다.
        // 고정 멤버 넷을 네 자리에 모두 배정해 보고, 채운 자리 수 → 파트 점수 → 주 세션 순으로 고른다.
        // allowed가 null이면 녹음 가능한 멤버 전원이 후보다. 빈 자리는 -1.
        internal int[] BestLineup(int style,Func<Artist,bool> allowed=null)
        {
            var best=new[] {-1,-1,-1,-1};
            var row=new[] {-1,-1,-1,-1};
            int bestValue=-1;
            void Search(int slot,int value)
            {
                if(slot==4)
                {
                    if(value>bestValue) {bestValue=value;Array.Copy(row,best,4);}
                    return;
                }
                foreach(var a in artists)
                {
                    if(!CanRecord(a) || (allowed!=null && !allowed(a)) || Array.IndexOf(row,a.id,0,slot)>=0) continue;
                    row[slot]=a.id;
                    int part=Parts[style][slot];
                    Search(slot+1,value+1000+10*PartPoints[PartTier(a,part)]+(a.Main==part?1:0));
                }
                row[slot]=-1;
                Search(slot+1,value);
            }
            Search(0,0);
            return best;
        }
    }
}
