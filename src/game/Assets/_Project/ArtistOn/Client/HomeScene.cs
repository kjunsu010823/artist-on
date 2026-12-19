using System;
using System.Linq;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Hub;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.ArtistOn.Agency;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        HubHeader hud;
        HubHeader cachedHud;
        RectTransform cachedHome;
        Vector2 homeSize;
        Button fullNotice;
        bool openMix;
        int constructionRoom;
        RectTransform[] highlights;
        bool CanExplore => (page==Page.Home || page==Page.Build) && !Guiding && !RewardsOpen && !review;
        static readonly int[] Milestones = {0,750,15800,108000};

        void DrawHud()
        {
            hud=new HubHeader(view,()=>Go(Page.Profile),()=>Go(Page.Home),
                ()=>Go(Page.Mail),()=>Go(Page.Alerts),()=>Go(Page.Options));
            hud.Arrange(w,Wide);
            hud.Navigate(null);
            hud.BindLocal(Portraits.Find(a.artists[0].name),()=>Go(Page.Money),Guiding);
            RefreshHud();
        }

        void RefreshHud()
        {
            if(hud==null)return;
            int peak=a.artists.Max(x=>x.Score);
            var info=new HubHudSnapshot(a.money,UnreadLetters,UnreadAlerts,a.title,a.rank+1,peak,
                Milestones[a.rank],a.rank==3?(int?)null:Milestones[a.rank+1],a.artists.Count,4);
            hud.Refresh(info,false,false);
            if(fullNotice)fullNotice.gameObject.SetActive(Puzzles.IsFull(a));
        }

        void OnArtistTapped(int id)
        {
            if(!CanExplore || page!=Page.Home || a.Find(id)==null)return;
            artist=id;
            focus=a.Find(id).Room;
            Go(Page.People);
        }
        void OnRoomTapped(int id)
        {
            if(!CanExplore || id<0 || id>4)return;
            if(page==Page.Build){Construction(id);return;}
            if(a.rooms[id]==0)return;
            OpenRoom(id);
        }
        void Construction(int id=-1)
        {
            constructionRoom=id>=0?id:focus>=0?focus:0;
            focus=-1;
            Go(Page.Build);
        }
        void FitBuilding()
        {
            focus=-1;
            world.ResetView();
            world.Focus(-1,false);
        }
        void ModeSelector(bool build)
        {
            const float y=Theme.Hud+10;
            var tabs=Plate(view,"Mode",18,y,274,62,Theme.Alpha(Night,.96f),17);
            Btn(tabs,"일반",4,4,124,54,()=>{if(build){focus=-1;Go(Page.Home);}},build?0:2);
            Btn(tabs,"건설 모드",132,4,138,54,()=>{if(!build)Construction();},build?1:0);
            Btn(view,"전체 보기",w-164,y,146,62,FitBuilding);
            if(!build)
            {
                var b=Btn(view,"",w-335,y,161,62,()=>Go(Page.Idle));
                Ui.Icon(b.transform,"headphones",29,Mint,13,16);
                Txt(b.transform,"집중 모드",21,Mint,44,0,108,62,true,true);
            }
        }
        // Room controls and artist details share the same camera and home sizes.
        // Navigating elsewhere or rotating the screen drops the old layout.
        bool SwitchHome(Page destination)
        {
            bool inspecting=destination==Page.People || destination==Page.Room;
            if(page==Page.Home && inspecting && view && !Guiding)
            {
                cachedHome=view; cachedHud=hud; view=null;
                cachedHome.gameObject.SetActive(false);
            }
            bool reuse=cachedHome && destination==Page.Home && homeSize==new Vector2(w,h);
            if(cachedHome && !reuse && (!inspecting || homeSize!=new Vector2(w,h)))
            {
                if(Application.isPlaying)Destroy(cachedHome.gameObject);
                else DestroyImmediate(cachedHome.gameObject);
                cachedHome=null;cachedHud=null;
            }
            hud=reuse?cachedHud:null;
            return reuse;
        }
        void OpenMix()
        {
            if(Guiding || RewardsOpen)return;
            if(a.Find(artist)==null)artist=a.artists[0].id;
            openMix=true;
            Go(Page.Puzzle);
        }
        const float HomeDockHeight=94;
        void Home(bool resume)
        {
            homeSize=new Vector2(w,h);
            if(resume)
            {
                cachedHome=null;cachedHud=null;
                view.gameObject.SetActive(true);
                RefreshHud();
            }
            else DrawHud();
            if(Guiding){Tour();return;}
            const float dockHeight=HomeDockHeight;
            float y=h-dockHeight;
            if(focus>=0 && a.rooms[focus]==0)focus=-1;
            Ui.Place(scene,0,Theme.Hud,w,y-Theme.Hud);
            world.Focus(focus,false);
            world.Refresh();
            if(resume)return;
            ModeSelector(false);
            var dock=Plate(view,"Shortcuts",0,y,w,dockHeight,Theme.Hex(0x161B29),0);
            string[] names={"기획실","영입 · 경매","외주 퍼즐","앨범 제작","음악 보관함"};
            string[] icons={"briefcase","userplus","console","mic","disc"};
            var dest=new[]{Page.Office,Page.Scout,Page.PuzzleRoster,Page.Studio,Page.Music};
            float cell=Math.Min(w/5,222), start=(w-5*cell)*.5f;
            for(int i=0;i<5;i++)
            {
                Page link=dest[i];
                var n=Ui.Place(Ui.Node(dock,names[i]),start+cell*i,0,cell,dockHeight);
                Ui.Touch(n,()=>{
                    if(link==Page.Studio && a.rooms[3]==0){Construction(3);return;}
                    if(link==Page.PuzzleRoster && a.rooms[1]==0){Construction(1);return;}
                    Go(link);
                });
                var tint=i==2?Mint:i==3?Theme.Amber:Theme.Ink;
                Ui.Icon(n,icons[i],34,tint,cell/2-17,12);
                Txt(n,names[i],21,tint,3,49,cell-6,37,true,true);
                if(i==4)Txt(n,a.music.Count+"/6",17,Mint,cell/2+21,10,43,27,true);
            }
            fullNotice=Btn(view,"보관함 가득 참   ·   조합하기  ›",18,y-71,320,58,OpenMix,1);
            fullNotice.gameObject.SetActive(Puzzles.IsFull(a));
        }

        static string Effect(Agency agency,int r,int lv)
        {
            if(lv==0)return "미건설";
            return r switch{
                0=>"보관함 "+Puzzles.StorageCapacity(agency,lv)+"칸",
                1=>"외주 수익 +"+(lv-1)*10+"%",
                2=>"경험치 +"+(lv-1)*10+"%",
                3=>"녹음 "+(lv==1?10:lv==2?7.5:5)+"분",
                _=>"회복 "+(lv==1?30:lv==2?20:15)+"분"
            };
        }
        void Facilities()
        {
            DrawHud();
            int r=constructionRoom,level=a.rooms[r];
            float edge=h-208;
            Ui.Place(scene,0,Theme.Hud,w,edge-Theme.Hud);
            world.Focus(-1,false);
            world.Refresh();
            // Clip construction markers to the same area as the camera. The tap
            // still reaches the world image for pinch, pan and room selection.
            var mask=Ui.Place(Ui.Node(view,"Room levels"),0,Theme.Hud,w,edge-Theme.Hud);
            mask.gameObject.AddComponent<RectMask2D>();
            highlights=new RectTransform[5];
            for(int i=0;i<highlights.Length;i++)
            {
                var mark=Ui.Node(mask,Rooms[i]);
                highlights[i]=mark;
                bool current=i==r;
                var tint=current?Theme.Amber:Theme.Ink;
                if(current)Ui.Fill(Ui.Shape(mark,"Selection",Shapes.Ring(10,4),tint).rectTransform);
                var badge=Plate(mark,"Room level",7,6,133,34,current?Theme.Amber:Theme.Hex(0x0C1523,.89f),8);
                Txt(badge,Rooms[i]+"  Lv."+a.rooms[i],18,current?Theme.AmberInk:tint,3,0,127,34,true,true);
            }
            PlaceLevels();
            ModeSelector(true);
            var tray=Plate(view,"Construction",0,edge,w,208,Theme.Hex(0x151C29),0);
            float unit=Math.Min((w-30)/5,216);
            for(int i=0;i<5;i++)
            {
                int id=BuildOrder[i];
                string lv=a.rooms[id]==0?"+ 신설":"Lv."+a.rooms[id];
                var b=Btn(tray,"",(w-5*unit)/2+i*unit,10,unit-6,76,()=>Construction(id),id==r?1:0);
                var c=id==r?Theme.AmberInk:Theme.Ink;
                Txt(b.transform,Rooms[id],23,c,0,4,unit-6,33,true,true);
                Txt(b.transform,(1+i/2)+"F  ·  "+lv,18,id==r?c:Theme.Muted,0,37,unit-6,32,false,true);
            }
            int needed=level==1?1:level==2?3:0;
            long fee=a.RoomCost(r);
            bool gated=a.rank<needed;
            string effect=Effect(a,r,level);
            if(level<3)effect+="   →   "+Effect(a,r,level+1);
            Txt(tray,Rooms[r]+"   "+(level==3?"최고 레벨":gated?"기획사 "+Grades[needed]+" 필요":"Lv."+(level+1)+" 개선"),22,Theme.Ink,23,99,w-309,40,true);
            Txt(tray,effect,21,Mint,23,143,w-305,44);
            Btn(tray,level==3?"개선 완료":gated?"기획사 승급":fee==0?"무료 증축":Cash(fee)+"원  개선",w-277,105,254,78,level==3?null:()=>{
                if(gated){Go(Page.Profile);return;}
                Confirm(Rooms[r]+"을 Lv."+(level+1)+"로 올릴까요?\n"+effect+"   ·   "+Cash(fee)+"원",()=>{
                    string error=a.ImproveRoom(r);
                    if(error!=""){Notify(error);return;}
                    Done(Rooms[r]+" Lv."+a.rooms[r]+" 완성");
                });
            },gated?3:1);
        }

        void LateUpdate()
        {
            if(page==Page.Build && highlights!=null)PlaceLevels();
        }
        void PlaceLevels()
        {
            var area=scene.rect;
            for(int i=0;i<highlights.Length;i++)
            {
                var mark=highlights[i];
                bool visible=world.TryRoomRect(i,out var region) && region.Overlaps(new Rect(0,0,1,1));
                if(mark.gameObject.activeSelf!=visible)mark.gameObject.SetActive(visible);
                if(!visible)continue;
                var anchor=new Vector2(area.width*region.xMin,area.height*(region.yMax-1));
                var span=Vector2.Scale(area.size,region.size);
                if(mark.anchoredPosition!=anchor || mark.sizeDelta!=span)
                    Ui.Place(mark,anchor.x,-anchor.y,span.x,span.y);
            }
        }
    }
}
