using System;
using System.Linq;
using UnityEngine.UI;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using static MusicTycoon.ArtistOn.Agency;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        // Room numbers are simulation ids. Bits identify audible ballad parts, not member ids.
        static readonly (string speaker,string line,string action,int room,int demo)[] DebutScenes={
            ("매니저","기획실에 불을 켰어요. 계약하면 제가 외주를 구하고\n휴식을 마친 멤버를 원래 일로 돌려보낼게요.","매니저와 첫 계약",-1,0),
            ("윤하람  ·  보컬","제가 부른 데모예요. 아직 목소리 하나뿐이지만\n이 노래로 첫 음반을 내고 싶어요.","윤하람 영입",-1,1),
            ("윤하람","기획실 옆 빈방에 마이크를 놓을까요?\n후렴부터 맞춰 보고 싶어요.","1층 연습실 열기",2,1),
            ("매니저","하람이와 호흡을 맞출 멤버가 필요하겠어요.\n후보를 찾아 잠재력을 살펴볼 사람을 만나요.","스카우터와 계약",-1,0),
            ("세이지  ·  피아노","하람이의 노래에 피아노를 얹어 봤어요.\n마지막 소절을 같이 들어 볼래요?","세이지 영입",-1,3),
            ("매니저","첫 편곡 의뢰가 도착했어요. 작업실에 하람이의\n보컬 블록을 놓으면 외주 보수를 받을 수 있어요.","작업실 열고 첫 블록 놓기",1,0),
            ("트레이너","첫 블록이 놓였네요. 이제 멤버마다 연습할 세션을\n정해 보죠. 하람은 보컬, 세이지는 피아노예요.","트레이너와 계약",-1,0),
            ("플럼  ·  드럼","둘의 호흡이 좋아요! 제가 드럼으로 박자를 잡을게요.\n이번 연습으로 보컬과 피아노가 실무에 도달해요.","플럼 영입하고 연습 마치기",-1,11),
            ("플럼","드럼 치고 잠깐 쉴래요. 작업실 옆 빈방에\n편히 쉴 수 있는 소파를 놓아 줄래요?","2층 휴게실 열기",4,0),
            ("네이비  ·  스트링","플럼이 쉬는 동안 마지막 화음을 채워 볼게요.\n회복되면 매니저가 다시 연습실로 안내해 줄 거예요.","네이비 영입",-1,15),
            ("매니저","플럼도 돌아왔고 네 파트가 모두 모였어요.\n테라스 옆 마지막 빈방에 녹음 장비를 들여요.","3층 녹음실 열기",3,0),
            ("프로듀서","노래마다 필요한 평점과 발매 지수가 달라요.\n〈첫눈에〉는 네 파트, 평점 66, 지수 650이 필요해요.","프로듀서와 계약",-1,0),
            ("프로듀서  ·  발라드","하람의 보컬과 세이지의 피아노에\n네이비의 스트링과 플럼의 드럼을 더해요.","네 파트로 녹음",-1,15),
            ("프로듀서  ·  〈첫눈에〉","네 파트가 완성됐어요. 제작비는 창립 지원으로 해결했어요.\n발매하면 첫 음반이 보관함에 들어가요.","〈첫눈에〉 발매",-1,15),
            ("매니저  ·  첫 음반 발매","다섯 방에 모두 불이 켜졌어요.\n다음 목표는 기획사 B등급 승급이에요.","사옥 운영 시작",-1,0)
        };

        // The world holds this Agency reference. Restore in place if the save slot could not be committed.
        bool SaveFounding(Action apply)
        {
            var snapshot=JsonUtility.ToJson(a);
            try
            {
                apply();
                if(TrySave())return true;
            }
            catch(Exception e)
            {
                Debug.LogException(e);
                Notify("이 장면을 마치지 못했어요. 다시 시도해 주세요.");
            }
            JsonUtility.FromJsonOverwrite(snapshot,a);
            a.puzzle.cache=null;
            Puzzles.Init(a);
            if(a.Founding)player.Init(a,Save);
            world.Refresh();
            return false;
        }

        void ProgressFounding(bool skip)
        {
            if(guideOnly)
            {
                if(++guideIndex>=FounderScenes)SkipTour();
                else Go(Page.Home);
                return;
            }
            if(!a.Founding)return;
            bool firstAlbum=a.published==0;
            player.StopFoundingDemo();
            if(!SaveFounding(()=>a.NextFounding(Now,skip)))return;
            if(firstAlbum && a.published==1)player.Init(a,Save);
            focus=-1;
            Go(Page.Home);
            if(!a.Founding && skip)Notify($"창립 완료   ·   〈첫눈에〉 발매   +{a.founderProfit:N0}원");
        }

        static readonly string[] Chapters={"나의 기획사","첫 수익","아티스트 성장","첫 번째 음반","기획사 운영"};
        static readonly int[] ChapterEnds={3,6,10,14,15};
        RectTransform foundingDragLabel;

        bool FoundingAssignment=> !guideOnly && a!=null && a.Founding &&
            (a.founderStep==2 && a.rooms[2]>0 || a.founderStep==8 && a.rooms[4]>0);
        bool FoundingWorldActive=>page==Page.Home && FoundingAssignment && !review;

        void FoundingPlaceRoom()
        {
            int step=a.founderStep;
            if(step!=2 && step!=5 && step!=8)return;
            if(!SaveFounding(a.PrepareFoundingRoom))return;
            Go(Page.Home);
        }

        void CarryFoundingMember(int id,Vector2 uv,bool over)
        {
            if(!FoundingWorldActive || id!=(a.founderStep==2?0:2))return;
            if(!foundingDragLabel)
            {
                foundingDragLabel=Plate(view,"Tutorial carry",0,0,220,54,Theme.Hex(0x243C42));
                Txt(foundingDragLabel,a.Find(id).name+"  ·  이동",20,Mint,8,0,204,54,true,true);
            }
            foundingDragLabel.SetAsLastSibling();
            foundingDragLabel.gameObject.SetActive(true);
            Ui.Place(foundingDragLabel,Mathf.Clamp(uv.x*scene.rect.width-110,8,w-228),
                Mathf.Clamp((1-uv.y)*scene.rect.height+scene.anchoredPosition.y*-1-68,92,h-72),220,54);
        }

        void DropFoundingMember(int id,int room)
        {
            if(foundingDragLabel)foundingDragLabel.gameObject.SetActive(false);
            if(!FoundingWorldActive || id!=(a.founderStep==2?0:2) || room!=(a.founderStep==2?2:4))return;
            ProgressFounding(false);
        }

        float FoundingHeader(int index)
        {
            int chapter=Array.FindIndex(ChapterEnds,n=>index<n);
            bool tall=w<960;
            float header=tall?112:86, margin=18;
            var head=Plate(view,"Founding",0,0,w,header,Theme.Hex(0x141B2B),0);
            float nameWidth=tall?Mathf.Min(360,w*.51f):Mathf.Min(410,w*.37f);
            Ui.Icon(head,"disc",36,Theme.Amber,20,14);
            Txt(head,a.title,28,Theme.Ink,66,6,nameWidth-66,42,true);
            Txt(head,Grades[a.rank]+" 랭크",19,Mint,66,48,90,27,true);
            int peak=a.artists.Count==0?0:a.artists.Max(x=>x.Score);
            float progress=a.rank==3?1:Mathf.Clamp01((peak-Milestones[a.rank])/(float)(Milestones[a.rank+1]-Milestones[a.rank]));
            Ui.Place(Ui.Bar(head,progress,Mint),160,61,Mathf.Max(14,nameWidth-175),7);
            float skipWidth=tall?140:156;
            if(guideOnly || index!=FounderScenes-1)
                Btn(head,guideOnly?"설명 닫기":"건너뛰기",w-skipWidth-margin,12,skipWidth,52,SkipTour);
            float left=tall?margin:nameWidth+24, width=tall?w-margin*2:w-nameWidth-skipWidth-margin*2-30;
            float y=tall?78:12;
            Txt(head,$"{chapter+1}/5  {Chapters[chapter]}"+(guideOnly?" · 다시 보기":""),24,Theme.Amber,left,y,width,tall?28:38,true,true);
            if(!tall)Txt(head,guideOnly?"보상 없는 안내":$"아티스트 {a.artists.Count}명  ·  음반 {a.published}개",17,Theme.Muted,left,49,width,25,false,true);
            float step=(width-24)/5;
            for(int n=0;n<5;n++)Plate(head,"Chapter "+n,left+n*(step+6),header-6,step,4,n<=chapter?Mint:Theme.Track,2);
            return header;
        }

        void FoundingPuzzle(float header)
        {
            scene.gameObject.SetActive(false);
            var tip=Plate(view,"Puzzle lesson",0,header,w,48,Theme.Hex(0x253B45),0);
            Txt(tip,"첫 외주  ·  블록을 길게 눌러 판에 놓고 확정한 다음 외주를 시작하세요.",21,Mint,18,0,w-36,48,true,true);
            var area=Ui.Place(Ui.Node(view,"Guided puzzle"),0,header+48,w,h-header-48);
            Puzzles.Show(area,a,0,Save,()=>{
                if(a.Work(a.Find(0))>0)ProgressFounding(false);
                else Notify("블록 한 개를 배치하고 외주를 시작해 주세요.");
            },work:()=>{
                if(a.Work(a.Find(0))>0)ProgressFounding(false);
            },founding:true);
        }

        void FoundingPartChoices(RectTransform card,int index,float left,float width,float height)
        {
            bool practice=index==7;
            int[] members=practice?new[]{0,1}:new[]{0,1,3,2};
            float gap=8,cell=(width-(members.Length-1)*gap)/members.Length;
            for(int i=0;i<members.Length;i++)
            {
                int slot=i,id=members[i];
                bool chosen=(a.founderChoices&(1<<i))!=0;
                var member=a.Find(id);
                string copy=(chosen?"✓ ":"")+Sessions[member.Main]+"\n"+member.name;
                var button=Btn(card,copy,left+i*(cell+gap),height-150,cell,62,()=>{
                    if(!SaveFounding(()=>{if(!a.ChooseFoundingPart(slot,id))throw new InvalidOperationException("배정할 수 없어요.");}))return;
                    Go(Page.Home);
                },chosen?2:0);
                if(chosen)button.image.color=Theme.Hex(0x27504B);
            }
        }

        void FoundingTour()
        {
            int index=guideOnly?guideIndex:a.founderStep;
            var line=DebutScenes[index];
            bool last=index==FounderScenes-1;
            bool choice=!guideOnly && (index==7 || index==12);
            bool needsRoom=!guideOnly && (index==2 || index==5 || index==8) && a.rooms[line.room]==0;
            bool puzzle=!guideOnly && index==5 && a.rooms[1]>0;
            bool assignment=FoundingAssignment;
            float header=FoundingHeader(index);
            if(puzzle){FoundingPuzzle(header);return;}
            float height=Mathf.Min(choice?282:244,h*(choice?.40f:.34f));
            float stageHeight=h-height-header;
            focus=-1;
            Ui.Place(scene,0,header,w,stageHeight);
            world.Focus(-1,false);
            world.Refresh();
            foundingDragLabel=null;
            if(assignment)
            {
                world.ArtistTapped=null;
                world.StaffTapped=null;
                world.RoomTapped=room=>{if(room==(index==2?2:4))ProgressFounding(false);};
                world.ArtistDrag=CarryFoundingMember;
                world.ArtistRelease=DropFoundingMember;
                world.Interactive=true;
            }
            if(!guideOnly && line.room>=0)
            {
                var mask=Ui.Place(Ui.Node(view,"First facility"),0,header,w,stageHeight);
                mask.gameObject.AddComponent<RectMask2D>();
                highlights=new RectTransform[Rooms.Length];
                var mark=highlights[line.room]=Ui.Node(mask,Rooms[line.room]);
                Ui.Fill(Ui.Shape(mark,"Open",Shapes.Ring(10,4),Theme.Amber).rectTransform);
                if(!assignment)Ui.Touch(mark,()=>{
                    if(a.founderStep==index && !review)
                    {
                        if(needsRoom)FoundingPlaceRoom();
                        else ProgressFounding(false);
                    }
                });
                PlaceLevels();
            }
            var card=Plate(view,"Founding guide",0,h-height,w,height,Theme.Hex(0x192134),0);
            float width=Mathf.Min(880,w-48),left=(w-width)*.5f;
            Txt(card,line.speaker,25,Mint,left,10,width,38,true);
            string detail=line.line;
            string next=line.action;
            if(!guideOnly)
            {
                if(needsRoom)
                {
                    detail=$"{Rooms[line.room]}에 표시된 공간을 눌러 시설을 열어 주세요. 창립 지원으로 비용은 무료예요.";
                    next=Rooms[line.room]+" 열기";
                }
                else if(assignment)
                {
                    detail=index==2?"윤하람을 길게 눌러 연습실로 끌어 놓으세요. 방을 눌러도 배정할 수 있어요.":
                        "첫 연습 완료 · 보컬과 피아노 실무 달성! 체력 24인 플럼을 휴게실로 끌어 놓으세요.";
                    next=Rooms[line.room]+"에 배치";
                }
                else if(index==6 && a.founderWorkPay>0)
                    detail=$"첫 외주 수익 +{a.founderWorkPay:N0}원 정산 완료! 작업실의 게이지가 차면 30초마다 보수를 받아요.";
                else if(index==7)
                {
                    detail="하람의 보컬과 세이지의 피아노를 선택해 연습을 시작하세요. 첫 연습은 실무 숙련도까지 지원해요.";
                    next="플럼 영입 및 첫 연습 완료";
                }
                else if(index==12)
                {
                    detail="각 파트에 맞는 아티스트를 선택하세요. 네 자리가 모두 채워지면 녹음을 시작해요.";
                    next="네 파트 녹음 시작";
                }
                else if(index==FounderRelease)
                    detail=$"4/4파트 충족  ·  평점 {a.DebutScore}/66  ·  발매 지수 {a.DebutIndex(Now)}/650\n제작비 {a.DebutCost:N0}원 창립 지원 · 〈첫눈에〉 해금";
                else if(last)
                    detail=$"순수익 +{a.founderProfit:N0}원  ·  첫 24시간 급여 9만 원 지원\n다음 목표는 기획사 B등급. 외주와 연습을 배치해 보세요.";
            }
            float detailBottom=choice?height-157:height-84;
            Txt(card,detail,22,Theme.Ink,left,48,width,Mathf.Max(28,detailBottom-48));
            if(choice)FoundingPartChoices(card,index,left,width,height);
            bool listen=!guideOnly && line.demo!=0;
            float extra=listen?Mathf.Min(174,width*.25f):0;
            if(listen)
            {
                Btn(card,"다시 듣기",left,height-76,extra-10,60,()=>player.FoundingDemo(line.demo),2);
                if(!choice || a.founderChoices==0)player.FoundingDemo(line.demo);
            }
            bool ready=!choice || (a.founderChoices&(index==7?3:15))==(index==7?3:15);
            Btn(card,guideOnly?(last?"설명 닫기":"다음"):ready?next:"위 배정을 먼저 완료하세요",left+extra,height-76,width-extra,60,
                ready?()=>{if((guideOnly?guideIndex:a.founderStep)==index && !review){if(needsRoom)FoundingPlaceRoom();else ProgressFounding(false);}}:null,1);
        }
    }
}
