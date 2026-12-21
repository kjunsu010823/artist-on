using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    // Two independent generations. No server snapshot, accounts or device identifiers.
    public sealed class AgencyStore
    {
        readonly string path;
        public AgencyStore(string directory) => path=directory;
        string Slot(long revision) => Path.Combine(path,"studio-"+(revision & 1)+".json");
        public Agency Load()
        {
            Agency best=null;
            bool found=false;
            for(int i=0;i<2;i++)
            {
                if(!File.Exists(Slot(i))) continue;
                found=true;
                Agency a;
                try { a=JsonUtility.FromJson<Agency>(File.ReadAllText(Slot(i))); }
                catch(ArgumentException) { continue; }
                if(a==null||a.revision<1) continue;
                if(a.format>1)throw new InvalidDataException("이 기록을 열려면 더 최신 버전이 필요해요.");
                if(a.format!=1 || a.artists==null || a.rooms?.Length!=5 || a.staff?.Length!=4)continue;
                if(best==null || a.revision>best.revision)best=a;
            }
            if(best==null && found)throw new InvalidDataException("저장 파일을 읽지 못했어요. 기존 기록은 보존했어요.");
            if(best==null)return new Agency{seed=Guid.NewGuid().GetHashCode(),growthCurveVersion=Agency.CurrentGrowthCurveVersion};
            // 기존 경험치를 보존하고 새 성장 기준을 적용한다.
            best.growthCurveVersion=Agency.CurrentGrowthCurveVersion;
            best.RestoreProgress();
            return best;
        }
        public void Write(Agency a)
        {
            Directory.CreateDirectory(path);
            a.growthCurveVersion=Agency.CurrentGrowthCurveVersion;
            long previous=a.revision++;
            try
            {
                string file=Slot(a.revision),tmp=file+".tmp";
                byte[] data=Encoding.UTF8.GetBytes(JsonUtility.ToJson(a));
                using(var stream=new FileStream(tmp,FileMode.Create,FileAccess.Write,FileShare.None))
                {
                    stream.Write(data,0,data.Length);
                    stream.Flush(true);
                }
                if(File.Exists(file))File.Delete(file);
                File.Move(tmp,file);
            }
            catch { a.revision=previous; throw; }
        }
    }
}
