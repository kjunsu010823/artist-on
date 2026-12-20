using System;
using System.Linq;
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

        void FoundingTour()
        {
            int index=guideOnly?guideIndex:a.founderStep;
            var line=DebutScenes[index];
            bool last=index==FounderScenes-1;
            float header=78,height=Math.Min(278,h*.33f);
            float stageHeight=h-height-header;
            focus=-1;
            Ui.Place(scene,0,header,w,stageHeight);
            world.Focus(-1,false);
            world.Refresh();
            var head=Plate(view,"Founding",0,0,w,header,Theme.Hex(0x141B2B),0);
            Txt(head,(guideOnly?"다시 보기":"첫 음반")+"    "+(index+1)+" / "+FounderScenes,24,Theme.Amber,22,0,194,header,true);
            string staff=index==0?"매니저 대기 중":"운영진 "+a.staff.Count(g=>g>=0);
            string progress=guideOnly?"창립 이야기   ·   보상 없음":$"멤버 {a.artists.Count}    {staff}    음반 {a.published}";
            Txt(head,progress,20,Theme.Ink,220,0,w-410,header,true,true);
            if(guideOnly || !last)Btn(head,guideOnly?"설명 닫기":"건너뛰기",w-172,9,151,60,SkipTour);
            if(!guideOnly && line.room>=0)
            {
                var mask=Ui.Place(Ui.Node(view,"First facility"),0,header,w,stageHeight);
                mask.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
                highlights=new RectTransform[Rooms.Length];
                var mark=highlights[line.room]=Ui.Node(mask,Rooms[line.room]);
                Ui.Fill(Ui.Shape(mark,"Open",Shapes.Ring(10,4),Theme.Amber).rectTransform);
                Ui.Touch(mark,()=>{if(a.founderStep==index && !review)ProgressFounding(false);});
                PlaceLevels();
            }
            var card=Plate(view,"Founding guide",0,h-height,w,height,Theme.Hex(0x192134),0);
            float width=Math.Min(860,w-48),left=(w-width)*.5f;
            Plate(card,"Progress",0,0,w*(index+1)/FounderScenes,5,Mint,0);
            Txt(card,line.speaker,25,Mint,left,12,width,42,true);
            string detail=line.line;
            if(!guideOnly && index==FounderRelease)
                detail=$"평점 {a.DebutScore}   ·   발매 지수 {a.DebutIndex(Now)}   ·   제작비 {a.DebutCost:N0}원 지원\n발매하면 첫 음반이 보관함에 들어가요.";
            if(!guideOnly && last)
                detail=$"순수익 +{a.founderProfit:N0}원   ·   첫 24시간 급여 9만 원 지원\n다섯 방에 불이 켜졌어요. 다음 목표는 기획사 B등급이에요.";
            Txt(card,detail,23,Theme.Ink,left,52,width,height-154);
            bool listen=!guideOnly && line.demo!=0;
            float extra=listen?192:0;
            if(listen)
            {
                Btn(card,"다시 듣기",left,height-91,178,70,()=>player.FoundingDemo(line.demo),2);
                player.FoundingDemo(line.demo);
            }
            Btn(card,guideOnly?(last?"설명 닫기":"다음"):line.action,left+extra,height-91,width-extra,70,()=>{
                if((guideOnly?guideIndex:a.founderStep)==index && !review)ProgressFounding(false);
            },1);
        }
    }
}
