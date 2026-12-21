using System;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class Agency
    {
        internal static readonly int[] BuildOrder = {0,2,1,4,3};
        public bool Touring => Founding || (artists.Count>0 && guided && lesson<=BuildOrder.Length);

        // The current lesson is the number of facilities already introduced.
        public void AdvanceTour(long now, bool skip=false)
        {
            if(Founding){NextFounding(now,skip);return;}
            if(!Touring)return;
            lesson=Math.Max(1,lesson);
            var lead=artists[0];
            do
            {
                if(lesson==BuildOrder.Length)
                {
                    if(!Automated)Hire(0);
                    FinishTour(now);
                    if(Work(lead)>0)Assign(lead,1);
                    return;
                }
                int room=BuildOrder[lesson++];
                if(rooms[room]==0)ImproveRoom(room);
                if(!skip && (room==1 || room==2))Assign(lead,room);
            }while(skip);
        }

        public void FinishTour(long now)
        {
            if(Founding || !Touring)return;
            guided=false;
            lesson=BuildOrder.Length+1;
            // First paid interval starts when control returns to the player.
            clock=Math.Max(now,clock);
        }

        public Artist Find(int id) => artists.Find(x=>x.id==id);
        public bool StartAgency(int id)
        {
            if(Founding || artists.Count!=0 || id<0 || id>=4) return false;
            AddArtist(id,1);
            FirstBlocks();
            lesson=1;
            return true;
        }
        private Artist AddArtist(int id,int grade)
        {
            var a=new Artist{id=id,name=Names[id],potential=grade};
            a.session=a.Main;
            // Agency promotion must not grant a personal puzzle tier on signing.
            a.xp[a.Main]=rank==0?60:120;
            artists.Add(a);
            return a;
        }
    }
}
