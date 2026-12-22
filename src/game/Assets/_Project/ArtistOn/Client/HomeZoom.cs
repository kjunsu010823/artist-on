using System;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.ArtistOn.Agency;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        bool SideShortcuts=>Wide && w>=1400;
        const float HomeRailSide=110;
        Button puzzleShortcut;
        Text shortcutStock;
        Text shortcutArtists;
        int selectedRoom=-1;
        Button roomEntry;
        Text entryTitle;
        RectTransform staffStrip;
        readonly Text[] stripRanks=new Text[4];

        // 방을 클릭하면 카메라만 바뀐다. 관리 패널과 원화는 별도의 상세 버튼으로 연다.
        void OnWorldRoomTapped(int id)
        {
            if(!CanExplore || id<0 || id>=Rooms.Length)return;
            if(page==Page.Build){Construction(id);return;}
            if(a.rooms[id]<1)return;
            world.Focus(id,false);
            SyncHomeZoom();
        }

        void OnHomeStaffTapped(int id)
        {
            if(page==Page.Home && CanExplore && id>=0 && id<Staff.Length && a.staff[id]>=0)
                ShowStaffInfo(id);
        }

        void HomeShortcuts()
        {
            var buttons=Ui.Fill(Ui.Node(view,"Shortcuts"));
            const float width=98, gap=8, topInset=94, bottomInset=148;
            float height=Mathf.Min(94,(h-topInset-bottomInset-4*gap)/5);
            float top=topInset+(h-topInset-bottomInset-(5*height+4*gap))*.5f;
            Button Tool(int order,string name,string icon,string label,Color color,Action click,bool showStock=false)
            {
                var b=Btn(buttons,label,w-width-14,top+order*(height+gap),width,height,click);
                b.name=name;
                b.image.color=Theme.Hex(0x171F31,.96f);
                var copy=b.GetComponentInChildren<Text>();
                Ui.Place(copy.rectTransform,3,showStock?29:34,width-6,showStock?26:height-36);
                copy.fontSize=copy.resizeTextMaxSize=20;
                copy.resizeTextMinSize=17;
                Ui.Icon(b.transform,icon,26,color,(width-26)*.5f,5);
                return b;
            }
            Tool(0,"집중 모드","headphones","집중",Mint,()=>Go(Page.Idle));
            var album=Tool(1,"앨범","disc","앨범",Lilac,()=>Go(a.music.Count==0 && a.rooms[3]>0?Page.Studio:Page.Music),true);
            homeTrendBadge=Txt(album.transform,"주간 트렌드",16,Theme.Muted,3,55,width-6,height-55,true,true);
            RefreshTrendBadge();
            var roster=Tool(2,"아티스트","users","아티스트",Mint,()=>Go(Page.Artists),true);
            shortcutArtists=Txt(roster.transform,"",16,Theme.Muted,3,55,width-6,height-55,true,true);
            shortcutArtists.name="Shortcut artists";
            puzzleShortcut=Tool(3,"외주 퍼즐","console","외주 퍼즐",Theme.AmberTop,
                ()=>{if(a.rooms[1]==0)Construction(1);else Go(Page.PuzzleRoster);},true);
            shortcutStock=Txt(puzzleShortcut.transform,"",16,Theme.Muted,3,55,width-6,height-55,true,true);
            shortcutStock.name="Shortcut stock";
            Tool(4,"경매장","gavel","경매장",Theme.AmberTop,()=>Go(Page.Exchange));
            var build=Btn(buttons,"건설 모드",20,94,170,60,()=>Construction());
            build.image.color=Theme.Hex(0x171F31,.96f);
            Ui.Icon(build.transform,"upgrade",25,Theme.AmberTop,12,17);
            Ui.Place(build.GetComponentInChildren<Text>().rectTransform,42,0,120,60);
            RefreshHomeShortcutStock();

            overview=Btn(view,"전체 보기",0,0,166,66,FitBuilding);
            overview.image.color=Theme.Hex(0x171F31,.96f);
            Ui.Icon(overview.transform,"home",25,Mint,16,20);
            Ui.Place(overview.GetComponentInChildren<Text>().rectTransform,44,0,111,66);
            roomEntry=Btn(view,"",0,0,240,66,()=>{
                if(selectedRoom>=0 && selectedRoom==world.SelectedRoom)OnRoomTapped(selectedRoom);
            },2);
            roomEntry.name="Room details";
            entryTitle=roomEntry.GetComponentInChildren<Text>();
            roomEntry.image.color=Theme.Hex(0x173D3A);
            entryTitle.resizeTextMinSize=19;
            staffStrip=null;
        }

        void RefreshHomeShortcutStock()
        {
            if(shortcutArtists)shortcutArtists.text=a.artists.Count+"명";
            if(!shortcutStock || !puzzleShortcut)return;
            var (count,capacity)=Puzzles.Storage(a);
            bool full=count>=capacity;
            shortcutStock.text=$"{count}/{capacity}";
            shortcutStock.color=full?Theme.AmberTop:count*5>=capacity*4?Theme.Amber:Theme.Muted;
            puzzleShortcut.image.color=full?Theme.Hex(0x342820):Theme.Hex(0x171F31,.96f);
        }

        void CreateStaffStrip()
        {
            const int count=4;
            var art=Resources.Load<Texture2D>(AgencyWorld.Art+"Staff");
            float cell=Mathf.Min(171,(w-60)/count);
            float width=count*(cell+8)-8;
            bool row=SideShortcuts;
            float x=(w-width)*.5f-(row?39:0);
            staffStrip=Ui.Place(Ui.Node(view,"Office staff"),x,h-(row?92:165),width,70);
            for(int i=0;i<count;i++)
            {
                int id=i;
                var b=Btn(staffStrip,"",i*(cell+8),0,cell,70,()=>ShowStaffInfo(id));
                b.name="Office staff "+i;
                b.image.color=Theme.Hex(0x161F30,.98f);
                var role=b.GetComponentInChildren<Text>();
                role.text=Staff[i];
                role.fontSize=role.resizeTextMaxSize=20;
                role.resizeTextMinSize=18;
                role.alignment=TextAnchor.MiddleLeft;
                Ui.Place(role.rectTransform,66,6,cell-70,30);
                var disk=Plate(b.transform,"Portrait",7,8,54,54,Theme.Hex(0x343948),14);
                StaffPortrait(disk,art,i,0,0,54);
                stripRanks[i]=Txt(b.transform,"",18,Theme.Muted,66,34,cell-72,29,true);
            }
        }

        void SyncHomeZoom()
        {
            selectedRoom=world.SelectedRoom;
            focus=selectedRoom;
            lastRoom=selectedRoom;
            bool selected=selectedRoom>=0;
            bool office=selectedRoom==0;
            bool singleRow=SideShortcuts;
            // 좁은 화면의 네 직책은 한 줄 전체를 사용한다. 방을 선택하지 않았을 때 숨은 버튼의 높이는 확보하지 않는다.
            world.HomeInsets(singleRow?93:166,HomeRailSide,office && !singleRow?174:98);
            if(!overview)return;
            overview.gameObject.SetActive(world.IsZoomed);
            roomEntry.gameObject.SetActive(selected);
            float middle=w*.5f;
            float staffWidth=office && singleRow?718:0;
            float backX=selected?middle-210-staffWidth*.5f:middle-83;
            Ui.Place((RectTransform)overview.transform,backX,h-90,166,66);
            if(selected)
            {
                Ui.Place((RectTransform)roomEntry.transform,middle-32+staffWidth*.5f,h-90,244,66);
                entryTitle.text=Rooms[selectedRoom]+"  상세 보기  ›";
            }
            if(office && !staffStrip)CreateStaffStrip();
            if(staffStrip)staffStrip.gameObject.SetActive(office);
            if(!office)return;
            for(int i=0;i<stripRanks.Length;i++)
            {
                int grade=a.staff[i];
                stripRanks[i].text=grade<0?"미채용":Grades[grade]+" 랭크";
                stripRanks[i].color=grade<0?Theme.Muted:Mint;
            }
        }
    }
}
