#if UNITY_EDITOR
using System;
using System.Linq;
using MusicTycoon.Features.Mail;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        static readonly string[] MailShots={"MailAvailable","MailFull","MailOnline","MailLegacyReward","MailMany"};

        void MailPreview(string label)
        {
            if(label=="MailOnline")
            {
                auctionInbox=true;
                auctionLetters=new MailApi.Board{mails=new[]{
                    new MailApi.Letter{mailId=1,type="REWARD",title="주간 트렌드 보상",itemId=1,itemName="바이닐",itemQty=12,createdAt="12.22 09:00",expiresAt="01.21 09:00",remainingSeconds=800},
                    new MailApi.Letter{mailId=2,type="AUCTION_REFUND",title="경매 입찰금 반환",currencyAmount=750000,createdAt="12.22 09:20",remainingSeconds=-1},
                    new MailApi.Letter{mailId=3,type="ADMIN_GRANT",title="운영자 지급",itemId=2,itemName="기념 배지",itemQty=3,createdAt="12.22 08:40",remainingSeconds=1800,expiresAt="01.21 08:40",claimed=true}
                }};
                Go(Page.Mail);
                return;
            }
            a.puzzle.autoMix=-1;
            a.staff[0]=1;
            Puzzles.Advance(a,3600);
            a.puzzle.supplyProgress=0;
            var bag=a.puzzle.blocks;
            if(label!="MailFull")
            {
                for(int i=0;i<2;i++)bag.Remove(bag.First(b=>b.owner<0));
            }
            if(label=="MailLegacyReward")
            {
                a.Accrue(a.clock+300,true,out _);
                for(int i=0;i<4;i++)
                    a.MailPuzzle(new PuzzleBlock{uid=a.puzzle.nextId++,grade=i%4,session=i,shape=i+1,trait=i},Now);
                a.rewards.mailedBlocks=4;
                Go(Page.Home);
                return;
            }
            int quantity=label=="MailMany"?25:4;
            for(int i=0;i<quantity;i++)
                a.MailPuzzle(new PuzzleBlock{uid=a.puzzle.nextId++,grade=i%4,session=i%6,shape=i%4+1,trait=i%5},Now);
            a.openedLetters=1;
            Go(Page.Mail);
        }

        void CheckMail(string label)
        {
            if(label=="MailLegacyReward")
            {
                if(!a.rewards.pending || a.rewards.mailedBlocks<=0)throw new InvalidOperationException("Missing mailed receipt");
                rewardShield.GetComponentsInChildren<Button>().Single(b=>b.name.StartsWith("우편함",StringComparison.Ordinal)).onClick.Invoke();
                if(page!=Page.Mail || a.rewards.pending || a.PendingPuzzleMail==0)
                    throw new InvalidOperationException("Receipt to inbox lost mail");
            }
            else if(label=="MailAvailable")
            {
                view.GetComponentsInChildren<Button>().First(b=>b.name=="받기").onClick.Invoke();
                if(a.PendingPuzzleMail!=3)throw new InvalidOperationException("Individual mail claim");
                TapSeat("전체 수령");
                if(a.PendingPuzzleMail!=2 || !Puzzles.IsFull(a))throw new InvalidOperationException("Partial bulk mail claim");
                TapSeat("읽은 우편 삭제");
                if(a.puzzleMail.Count!=2 || a.puzzleMail.Any(m=>m.claimed))
                    throw new InvalidOperationException("Unread mail deletion");
            }
            else if(label=="MailFull")
            {
                if(view.GetComponentsInChildren<Button>().Any(b=>b.name=="전체 수령" && b.interactable) ||
                    view.GetComponentsInChildren<Button>().Any(b=>b.name=="받기" && b.interactable))
                    throw new InvalidOperationException("Full inventory claim enabled");
                TapSeat("읽은 우편 삭제");
                if(a.PendingPuzzleMail!=4)throw new InvalidOperationException("Deleted pending attachment");
            }
            else if(label=="MailOnline")
            {
                if(!view.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("바이닐 ×12")) ||
                    !view.GetComponentsInChildren<Button>().Any(b=>b.name=="전체 수령" && b.interactable))
                    throw new InvalidOperationException("Missing online attachment or bulk action");
            }
            else if(label=="MailMany")
            {
                TapSeat("›");
                if(mailPage!=1)throw new InvalidOperationException("Mail pagination");
                TapSeat("전체 수령");
                if(a.PendingPuzzleMail!=23 || !a.puzzleMail.Take(2).All(m=>m.claimed) ||
                    !Puzzles.IsFull(a))throw new InvalidOperationException("Bulk claim across pages");
            }
            Debug.Log("MAIL UI PASS "+label+" "+w+"x"+h);
        }
    }
}
#endif
