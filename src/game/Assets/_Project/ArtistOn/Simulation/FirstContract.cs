namespace MusicTycoon.ArtistOn
{
    public sealed partial class Agency
    {
        public Artist Find(int id) => artists.Find(x=>x.id==id);
        public bool StartAgency(int id)
        {
            if(artists.Count!=0 || id<0 || id>=4) return false;
            AddArtist(id,1);
            FirstBlocks();
            lesson=1;
            return true;
        }
        private Artist AddArtist(int id,int grade)
        {
            var a=new Artist{id=id,name=Names[id],potential=grade};
            a.session=a.Main;
            a.xp[a.Main]=rank>=2?13162:rank==1?120:60;
            artists.Add(a);
            return a;
        }
    }
}
