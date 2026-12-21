using System;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.ArtistOn.Agency;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        bool SideShortcuts=>Wide && w>=1200;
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
            bool column=SideShortcuts;
            float first=column?w-104:w-340;
            void Tool(int order,string name,string icon,string label,Color color,Action click)
            {
                float left=column?first:first+110*order;
                float top=column?(h-276)*.5f+98*order:94;
                var b=Btn(buttons,label,left,top,column?84:102,column?82:62,click);
                b.name=name;
                b.image.color=Theme.Hex(0x171F31,.96f);
                var copy=b.GetComponentInChildren<Text>();
                Ui.Place(copy.rectTransform,column?0:37,column?43:0,column?84:60,column?33:62);
                copy.fontSize=copy.resizeTextMaxSize=20;
                copy.resizeTextMinSize=18;
                Ui.Icon(b.transform,icon,column?30:25,color,column?27:10,column?11:18);
            }
            Tool(0,"집중 모드","headphones","집중",Mint,()=>Go(Page.Idle));
            Tool(1,"앨범","disc","앨범",Lilac,()=>Go(a.music.Count==0 && a.rooms[3]>0?Page.Studio:Page.Music));
            Tool(2,"관리","briefcase","관리",Theme.AmberTop,()=>HomeMenu(false));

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
            world.HomeInsets(singleRow?93:166,singleRow?110:16,office && !singleRow?174:98);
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
