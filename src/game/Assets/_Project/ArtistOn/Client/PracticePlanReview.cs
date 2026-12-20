#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        string practiceFixture;

        void SeedPracticePlan()
        {
            var x=a.Find(0);
            x.energy=1;
            x.progress=4;
            if(practiceFixture=="PracticeUpper")x.xp[x.Main]=Agency.Milestones[2]-120;
            if(practiceFixture=="PracticeLimit")
            {
                x.session=2;
                x.xp[x.session]=x.Cap(x.session)-1;
                x.follow=false;
            }
        }

        public static int CapturePracticePlan(string path,int width,int height)
        {
            if(!Application.isBatchMode || Application.isPlaying)throw new InvalidOperationException("Use a dedicated review editor");
            Directory.CreateDirectory(path);
            int count=0;
            foreach(string label in new[]{"PracticeRest","PracticeUpper","PracticeLimit"})
            {
                var root=new GameObject(label,typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));
                var app=root.AddComponent<ArtistOnApp>();
                app.enabled=false;
                try
                {
                    string file=Path.Combine(path,$"{label}-{width}x{height}.png");
                    app.practiceFixture=label;
                    app.ReviewPage(width,height,"EarnPractice",file);
                    app.ReviewType(file,"EarnPractice",app.review);
                    app.CheckHomeLayout(file);
                    string Read(string key)=>app.review.GetComponentsInChildren<Text>().Single(t=>t.name==key).text;
                    var goal=Read("Practice goal");
                    var detail=Read("Practice stamina");
                    if(Read("Practice tuition").Length==0 || Read("Practice ETA").Length==0 ||
                       label=="PracticeRest" && (!goal.Contains("C → B") || !detail.Contains("휴식 1회")) ||
                       label=="PracticeUpper" && (!goal.Contains("A → S") || !detail.Contains("전환")) ||
                       label=="PracticeLimit" && !goal.Contains("파트 최대치"))
                        throw new InvalidOperationException(label+" incorrect projection");
                    string before=JsonUtility.ToJson(app.a);
                    app.TapSeat("Practice session 4");
                    app.TapSeat("취소");
                    if(JsonUtility.ToJson(app.a)!=before || app.review)throw new InvalidOperationException("Forecast changed save");
                    ++count;
                }
                finally
                {
                    root.SetActive(false);
                    var stage=GameObject.Find("ARTIST ON • Diorama");
                    if(stage)stage.SetActive(false);
                }
            }
            return count;
        }
    }
}
#endif
