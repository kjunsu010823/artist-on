#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        void SeedGrowth(string label)
        {
            a.studioTicks=0;
            a.staff[0]=label is "HQGrowthPieces" or "HQGrowthSummary" or "HQGrowthDetail"?3:1;
            a.clock=a.recoveryClock=10000;
            a.rewards=new RewardLedger();
            int members=label switch {"HQGrowthSolo"=>1,"HQGrowthPair"=>2,"HQGrowthTrio"=>3,_=>4};
            a.artists.RemoveRange(members,4-members);
            foreach(var x in a.artists)
            {
                x.energy=120;x.progress=0;x.rest=0;
                x.job=x.id==0?1:2;
                x.session=x.Main;
                if(label=="HQGrowthDepleted"){x.energy=1;x.progress=4;}
                if(label=="HQGrowthPractice")x.job=2;
                if(label=="HQGrowthBars")
                {
                    x.job=x.id==0?1:x.id==3?3:2;
                    x.xp[x.Main]=225;
                    a.studioTicks=8;
                }
                if(label is "HQGrowthPieces" or "HQGrowthSummary" or "HQGrowthDetail")x.job=x.id>1?3:x.job;
                if(label=="HQGrowthRoster")x.job=x.id==3?0:x.job;
            }
        }

        void ReviewGrowth(string label)
        {
            if(label=="HQGrowthBars")
            {
                a.recoveryClock=a.clock+19;
                world.RenderFrame(12);
                if(scene.GetComponentsInChildren<RectTransform>().Count(t=>t.name.StartsWith("Activity bar ",StringComparison.Ordinal))!=4)
                    throw new Exception("Activity meters missing");
                var fill=scene.GetComponentsInChildren<RectTransform>().Single(t=>t.name=="Activity bar 0").Find("Track/Fill") as RectTransform;
                if(!fill || Mathf.Abs(fill.anchorMax.x-19f/30f)>.001f)throw new Exception("Incorrect income timer");
                return;
            }
            if(label=="HQGrowthRoster")
            {
                OnRoomTapped(4);
                Canvas.ForceUpdateCanvases();
                world.RenderFrame(11);
                // 네 명의 원화로 긴 후보 목록만 재현한다. 실제 저장 데이터에는 추가하지 않는다.
                for(int i=4;i<20;i++)a.artists.Add(new Artist{id=i,name=Agency.Names[i%4],energy=120});
                TapSeat("Room slot 0");
                var sc=seatPanel.body.GetComponentInChildren<ScrollRect>();
                Canvas.ForceUpdateCanvases();
                if(!sc || sc.content.rect.height<=sc.viewport.rect.height)throw new Exception("Not scrolling");
                sc.verticalNormalizedPosition=0;
                Canvas.ForceUpdateCanvases();
                TapSeat("Candidate 19");
                if(seatPanel.selected.id!=19 || seatPanel.scrollContent.anchoredPosition.y<80)throw new Exception("Lost scroll");
                return;
            }
            bool offline=label is "HQGrowthSummary" or "HQGrowthDetail" or "HQGrowthSolo" or "HQGrowthPieces" or "HQGrowthPair" or "HQGrowthTrio";
            if(offline)
            {
                long before=a.money;
                var saved=a.artists.Select(x=>x.xp.Sum()).ToArray();
                int start=a.puzzle.nextId;
                a.Accrue(a.clock+3600,true,out _,liveGains);
                var r=a.rewards;
                if(!r.pending || a.money-before!=r.Net || r.Gross!=r.workByArtist.Sum()+r.studioByArtist.Sum() ||
                   r.firstBlockId!=start || liveGains.work.Sum()!=0 || liveGains.xp.Sum()!=0 ||
                   a.artists.Any(x=>Math.Abs(x.xp.Sum()-saved[x.id]-r.xp[x.id])>.0001))
                    throw new Exception("Receipt delta");
                if((label=="HQGrowthSummary" || label=="HQGrowthDetail") && (r.studioByArtist[2]<=0 || r.studioByArtist[3]<=0 || r.xp[1]<=0 || r.workByArtist[0]<=0))
                    throw new Exception("Missing individual receipt");
                DrawRewards();
                if(label=="HQGrowthPieces")rewardShield.GetComponentsInChildren<Button>().Single(b=>b.name=="Inspect pieces").onClick.Invoke();
                if(label=="HQGrowthDetail")rewardShield.GetComponentsInChildren<Button>().Single(b=>b.name=="Toggle reward detail").onClick.Invoke();
                if(label=="HQGrowthPieces" && (!rewardPieces || rewardShield.GetComponentsInChildren<RectTransform>()
                    .Count(t=>t.name.StartsWith("Award ",StringComparison.Ordinal))!=r.pieces.Count))throw new Exception("Missing pieces");
                if(label=="HQGrowthDetail" && !rewardDetails)throw new Exception("Missing breakdown");
                return;
            }
            if(label=="HQGrowthPractice" || label=="HQGrowthWork")
            {
                OnRoomTapped(label=="HQGrowthWork"?1:2);
                Canvas.ForceUpdateCanvases();
                world.RenderFrame(11);
            }
            var beforeXp=a.Find(1).xp.Sum();
            long earned=a.earned;
            if(a.Accrue(a.clock+29,false,out _,liveGains)!=0 || liveGains.work.Sum()!=0 || liveGains.xp.Sum()!=0)
                throw new Exception("Too early");
            a.Accrue(a.clock+30,false,out _,liveGains);
            if(Math.Abs(a.Find(1).xp.Sum()-beforeXp-liveGains.xp[1])>.0001 || a.earned-earned!=liveGains.work.Sum())
                throw new Exception("Incorrect gain");
            world.ShowGains(liveGains,12);
            world.Refresh();
            world.RenderFrame(12.6f);
            var labels=scene.GetComponentsInChildren<Text>().Where(x=>x.transform.parent.name.StartsWith("Gain ",StringComparison.Ordinal)).ToArray();
            int shown=labels.Length;
            if(shown!=(label=="HQGrowthWork"?1:4))throw new Exception("Gain count "+shown);
            Rect Bounds(Text x)
            {
                var rect=(RectTransform)x.transform.parent;
                return new Rect(rect.anchoredPosition.x,-rect.anchoredPosition.y,rect.rect.width,rect.rect.height);
            }
            for(int i=0;i<shown;i++)for(int j=0;j<i;j++)
                if(Bounds(labels[i]).Overlaps(Bounds(labels[j])))throw new Exception("Overlapping gains");
        }

        void SeedRecordingMeter(string label)
        {
            SeedGrowth("HQGrowthBars");
            if(label.StartsWith("HQRecordingMeterDone",StringComparison.Ordinal))a.staff[0]=-1;
        }

        void ReviewRecordingMeter(string label)
        {
            const string path="Agency view/Activity bar 4";
            bool done=label.StartsWith("HQRecordingMeterDone",StringComparison.Ordinal);
            bool zoom=label is "HQRecordingMeterZoom" or "HQRecordingMeterDone";
            a.recoveryClock=a.clock+19;
            if(zoom)OnWorldRoomTapped(3);
            Canvas.ForceUpdateCanvases();
            world.RenderFrame(12);
            float progress=(a.studioTicks+19f/30)/a.Cycle;
            if(done)
            {
                a.recoveryClock=a.clock;
                a.studioTicks=a.Cycle-1;
                a.Accrue(a.clock+30,false,out _,liveGains);
                if(!liveGains.recorded || a.artists.Any(x=>x.Room==3))
                    throw new Exception("Recording completion must survive artists leaving the room");
                world.ShowGains(liveGains,12);
                world.Refresh();
                world.RenderFrame(12.35f);
                progress=1;
            }
            Canvas.ForceUpdateCanvases();
            var meter=scene.Find(path) as RectTransform;
            if(!meter || !meter.gameObject.activeInHierarchy || !world.TryRoomRect(3,out var room))
                throw new Exception("Missing recording meter");
            var bar=meter.Find("Track") as RectTransform;
            var fill=bar.Find("Fill") as RectTransform;
            var labelText=meter.GetComponentInChildren<Text>(true);
            float top=-meter.anchoredPosition.y;
            float roomTop=(1-room.yMax)*h;
            if(top<roomTop-12 || top>roomTop+Mathf.Max(12,room.height*h*.15f) ||
                meter.anchoredPosition.x<Mathf.Max(0,room.xMin*w) ||
                meter.anchoredPosition.x+meter.rect.width>Mathf.Min(w,room.xMax*w)+1)
                throw new Exception("Recording meter outside the room header");
            var producer=scene.Find("Agency view/Staff markers/Staff tag 3") as RectTransform;
            if(producer && producer.gameObject.activeInHierarchy)
            {
                var meterBounds=new Rect(meter.anchoredPosition.x,top,meter.rect.width,meter.rect.height);
                var tagBounds=new Rect(producer.anchoredPosition.x,-producer.anchoredPosition.y,producer.rect.width,producer.rect.height);
                if(meterBounds.Overlaps(tagBounds))throw new Exception("Recording meter overlaps producer");
            }
            if(Mathf.Abs(fill.anchorMax.x-progress)>.001f ||
                labelText.gameObject.activeInHierarchy!=(zoom || done) ||
                ((zoom || done) && labelText.text!=(done?"녹음 완료":Mathf.FloorToInt(progress*100)+"%")) ||
                bar.Find("Completion shine").GetComponent<Image>().enabled!=done)
                throw new Exception("Recording progress or completion state");
            if(!zoom && !done)
            {
                var work=scene.Find("Agency view/Activity bar 0/Track/Fill") as RectTransform;
                if(!work || !work.gameObject.activeInHierarchy || Mathf.Abs(work.anchorMax.x-19f/30)>.001f)
                    throw new Exception("Work timer regression");
            }
            Debug.Log($"RECORDING METER PASS {label} {w}x{h} top={top:F1} roomTop={roomTop:F1} progress={progress:F3}");
        }

        void CheckRecordingMeter(string label)
        {
            if(label.StartsWith("HQRecordingMeterDone",StringComparison.Ordinal))
            {
                world.RenderFrame(14);
                if(scene.Find("Agency view/Activity bar 4").gameObject.activeInHierarchy)
                    throw new Exception("Stale recording completion");
            }
        }

        void CheckGrowth(string label)
        {
            if(RewardsOpen)
            {
                long before=a.money;
                if((rewardDetails || rewardPieces) && (!DismissRewards() || !RewardsOpen))throw new Exception("Details consumed reward");
                if(!DismissRewards() || RewardsOpen || DismissRewards() || before!=a.money)throw new Exception("Payment replay");
            }
            else if(label!="HQGrowthRoster")
            {
                world.RenderFrame(14.1f);
                if(scene.GetComponentsInChildren<Text>().Any(x=>x.transform.parent.name.StartsWith("Gain ",StringComparison.Ordinal)))
                    throw new Exception("Stale gain effect");
            }
        }
    }
}
#endif
