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
        Button fullNotice, overview;
        Text nextAction;
        RectTransform storageBanner;
        Text storageCount;
        int recommended;
        int lastRoom=-1;
        bool openMix;
        int constructionRoom;
        RectTransform[] highlights;
        bool CanExplore => (page==Page.Home || page==Page.Build) && !Guiding && !RewardsOpen && !review;
        static readonly int[] Milestones = {0,750,15800,108000};

        void DrawHud()
        {
            hud=new HubHeader(view,()=>Go(Page.Profile),()=>Go(Page.Home),
                ()=>Go(Page.Mail),()=>HomeMenu(true),()=>Go(Page.Options));
            hud.Arrange(w,Wide);
            hud.Navigate(null);
            hud.BindLocal(Portraits.Find(a.artists[0].name),()=>Go(Page.Money),Guiding);
            RefreshHud();
        }

        void RefreshHud()
        {
            if(hud==null)return;
            int peak=a.artists.Max(x=>x.Score);
            var info=new HubHudSnapshot(a.money,0,UnreadLetters+UnreadAlerts,a.title,a.rank+1,peak,
                Milestones[a.rank],a.rank==3?(int?)null:Milestones[a.rank+1],a.artists.Count,4);
            hud.Refresh(info,false,false);
            var net=a.Income().Net;
            hud.ShowIncome("예상 순수익  "+SignedRate(net)+"/분",RateColor(net));
            if(fullNotice!=null && nextAction!=null)
            {
                bool full=Puzzles.IsFull(a);
                recommended=full?1:a.HasMoment?3:a.published==0 && a.rooms[3]>0?2:0;
                fullNotice.gameObject.SetActive(recommended>0);
                bool inHud=Wide && w>=1200;
                // 窄屏把满仓提示放在全景和专注模式之间，避免遮住一楼的角色。
                float left=(w-NoticeWidth)/2;
                float top=inHud?11:full?Theme.Hud+14:h-HomeDockHeight-(h>w*1.6f?190:78);
                Ui.Place((RectTransform)fullNotice.transform,full && !inHud?left-11:left,top,NoticeWidth,62);
                fullNotice.image.color=full?Theme.Hex(0x342820):inHud?Theme.Hex(0x352D23):Theme.Amber;
                storageBanner.gameObject.SetActive(full);
                nextAction.gameObject.SetActive(!full);
                if(full)
                    storageCount.text=a.puzzle.blocks.Count(b=>b.owner<0)+" / "+Puzzles.StorageCapacity(a,Math.Max(1,a.rooms[0]));
                else nextAction.text=recommended==3?a.MomentLead.name+"의 이야기   ›":"첫 앨범   ·   내 파트 들어보기  ›";
            }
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
            lastRoom=id;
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
            const float y=Theme.Hud+14;
            if(build)
            {
                Btn(view,"‹  건설 마치기",18,y,178,62,()=>{FitBuilding();Go(Page.Home);},2);
                Btn(view,"전체 보기",w-164,y,146,62,FitBuilding);
                return;
            }
            overview=Btn(view,"전체 보기",18,y,146,62,FitBuilding);
            overview.gameObject.SetActive(world.IsZoomed);
            var b=Btn(view,"",w-187,y,169,62,()=>Go(Page.Idle),2);
            b.name="집중 모드";
            Ui.Icon(b.transform,"headphones",27,Mint,14,17);
            Txt(b.transform,"집중 모드",21,Mint,44,0,114,62,true,true);
        }

        void HomeMenu(bool news)
        {
            if(review || RewardsOpen || Guiding)return;
            var mask=review=Plate(view,"Home menu",0,0,w,h,Theme.Hex(0x030919,.65f),0);
            void CloseMenu()
            {
                review=null;
                mask.gameObject.SetActive(false);
                if(Application.isPlaying)Destroy(mask.gameObject);else DestroyImmediate(mask.gameObject);
            }
            Ui.Touch(Ui.Fill(Ui.Node(mask,"Dismiss")),CloseMenu);
            var names=new[]{"아티스트","관리직","아티스트 영입","모의 경매","외주 퍼즐","건설 모드","재무 장부","설정"};
            var links=new[]{Page.People,Page.Office,Page.Scout,Page.Auction,Page.PuzzleRoster,Page.Build,Page.Money,Page.Options};
            var icons=new[]{"user","briefcase","userplus","gavel","console","upgrade","chart","settings"};
            if(news)
            {
                names=new[]{"우편    "+UnreadLetters,"알림    "+UnreadAlerts};
                links=new[]{Page.Mail,Page.Alerts};
                icons=new[]{"mail","bell"};
            }
            float width=Math.Min(w-36,690), height=news?194:460;
            var card=Plate(mask,"Menu", (w-width)/2,h-height-24,width,height,Theme.Hex(0x161F30),24);
            card.GetComponent<Image>().raycastTarget=true;
            Txt(card,news?"소식함":"기획사 관리",27,Theme.Ink,24,12,width-174,62,true);
            Btn(card,"닫기",width-110,14,90,54,CloseMenu);
            float cell=(width-52)/2;
            for(int i=0;i<names.Length;i++)
            {
                var link=links[i];
                var button=Btn(card,names[i],20+(i%2)*(cell+12),88+(i/2)*88,cell,78,()=>{
                    CloseMenu();
                    if(link==Page.Build){Construction();return;}
                    if(link==Page.PuzzleRoster && a.rooms[1]==0){Construction(1);return;}
                    if(link==Page.People && a.Find(artist)==null)artist=a.artists[0].id;
                    Go(link);
                });
                Ui.Icon(button.transform,icons[i],30,Mint,20,24);
                var text=button.GetComponentInChildren<Text>();
                Ui.Place(text.rectTransform,66,0,cell-80,78);
                text.alignment=TextAnchor.MiddleLeft;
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
        void StorageChoice()
        {
            if(review!=null || Guiding || RewardsOpen)return;
            var mask=review=Plate(view,"Storage choice",0,0,w,h,Theme.Hex(0x030919,.72f),0);
            void Close()
            {
                review=null;
                mask.gameObject.SetActive(false);
                if(Application.isPlaying)Destroy(mask.gameObject);else DestroyImmediate(mask.gameObject);
            }
            Ui.Touch(Ui.Fill(Ui.Node(mask,"Dismiss storage")),Close);
            float width=Math.Min(w-44,660);
            const float height=366;
            var card=Plate(mask,"Puzzle storage",(w-width)/2,(h-height)/2,width,height,Theme.Hex(0x161F30),24);
            card.GetComponent<Image>().raycastTarget=true;
            Txt(card,"퍼즐 보관함 정리",28,Theme.Ink,24,16,width-156,52,true);
            Btn(card,"닫기",width-108,14,88,58,Close);
            Txt(card,"빈칸을 만들면 새 블록을 받을 수 있어요.",21,Theme.Muted,24,68,width-48,38);
            void Option(string title,string note,string icon,float y,bool place,Action open)
            {
                var b=Btn(card,title,22,y,width-44,104,open,place?2:3);
                var label=b.GetComponentInChildren<Text>();
                label.alignment=TextAnchor.MiddleLeft;
                Ui.Place(label.rectTransform,76,9,width-174,43);
                Ui.Icon(b.transform,icon,34,label.color,21,35);
                Txt(b.transform,note,20,Theme.Ink,76,51,width-174,40);
                Txt(b.transform,"›",34,label.color,width-106,0,48,104,false,true);
            }
            Option("퍼즐 맞추기","멤버를 골라 퍼즐판에 블록을 놓아요.","console",122,true,()=>Go(Page.PuzzleRoster));
            Option("조합하기","같은 성급의 블록 3개를 1개로 합쳐요.","link",240,false,OpenMix);
        }
        void OpenMix()
        {
            if(Guiding || RewardsOpen)return;
            if(a.Find(artist)==null)artist=a.artists[0].id;
            openMix=true;
            Go(Page.Puzzle);
        }
        const float HomeDockHeight=94, NoticeWidth=346;
        void Home(bool resume)
        {
            homeSize=new Vector2(w,h);
            if(a.Founding || (guideOnly && a.founderAgency)){FoundingTour();return;}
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
            if(resume && !Wide && lastRoom>=0 && focus<0)focus=lastRoom;
            if(focus>=0 && a.rooms[focus]==0)focus=-1;
            Ui.Place(scene,0,Theme.Hud,w,y-Theme.Hud);
            world.Focus(focus,false);
            world.Refresh();
            if(resume)
            {
                if(overview)overview.gameObject.SetActive(world.IsZoomed);
                return;
            }
            ModeSelector(false);
            var dock=Plate(view,"Shortcuts",0,y,w,dockHeight,Theme.Hex(0x161B29),0);
            string[] names={"사옥","앨범","관리"};
            string[] icons={"briefcase","disc","console"};
            float cell=Math.Min(w/3,278), start=(w-3*cell)*.5f;
            for(int i=0;i<3;i++)
            {
                int idx=i;
                var n=Ui.Place(Ui.Node(dock,names[i]),start+cell*i,0,cell,dockHeight);
                Ui.Touch(n,()=>{
                    if(idx==0){FitBuilding();return;}
                    if(idx==1){Go(a.music.Count==0 && a.rooms[3]>0?Page.Studio:Page.Music);return;}
                    HomeMenu(false);
                });
                var tint=i==0?Mint:Theme.Ink;
                if(i==0)Plate(n,"Current",cell*.3f,0,cell*.4f,4,tint,2);
                Ui.Icon(n,icons[i],33,tint,cell/2-16,12);
                Txt(n,names[i],21,tint,3,49,cell-6,37,true,true);
                if(i==1)Txt(n,a.music.Count+"/6",18,Mint,cell/2+22,10,56,32,true);
            }
            fullNotice=Btn(view,"",0,0,NoticeWidth,62,()=>{
                if(recommended==1)StorageChoice();
                else if(recommended==3)Go(Page.Moment);
                else if(recommended==2){Go(Page.Studio);player.PreviewLineup();}
            },1);
            fullNotice.name="Next action";
            nextAction=fullNotice.GetComponentInChildren<Text>();
            if(Wide && w>=1200)nextAction.color=Theme.Amber;
            storageBanner=Ui.Fill(Ui.Node(fullNotice.transform,"Full puzzle storage"));
            Ui.Icon(storageBanner,"alert",27,Theme.AmberTop,14,18);
            Txt(storageBanner,"퍼즐 보관함 가득",21,Theme.Ink,51,0,149,62,true);
            var counter=Plate(storageBanner,"Storage counter",205,12,99,38,Theme.AmberTop,12);
            storageCount=Txt(counter,"",19,Theme.AmberInk,2,0,95,38,true,true);
            Txt(storageBanner,"›",30,Theme.AmberTop,307,0,32,62,true,true);
            RefreshHud();
        }

        static string Effect(Agency agency,int r,int lv)
        {
            if(lv==0)return "미건설";
            return r switch{
                0=>"보관함 "+Puzzles.StorageCapacity(agency,lv)+"칸",
                1=>"외주 수익 +"+(lv-1)*10+"%",
                2=>"경험치 +"+(lv-1)*10+"%",
                3=>"녹음 "+(lv==1?10:lv==2?7.5:5)+"분",
                _=>"완전 회복 "+Agency.FullRestSeconds(lv)/60+"분"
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
            if(page==Page.Home && overview && overview.gameObject.activeSelf!=world.IsZoomed)
                overview.gameObject.SetActive(world.IsZoomed);
            if(highlights!=null && (page==Page.Build || (page==Page.Home && a.Founding)))PlaceLevels();
        }
        void PlaceLevels()
        {
            var area=scene.rect;
            for(int i=0;i<highlights.Length;i++)
            {
                var mark=highlights[i];
                if(mark==null)continue;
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
