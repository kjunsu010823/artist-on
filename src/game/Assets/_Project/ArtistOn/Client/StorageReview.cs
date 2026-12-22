#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public static partial class Puzzles
    {
        internal static void SeedStorageStock(Agency a,int count)
        {
            var state=a.puzzle;
            state.blocks.RemoveAll(b=>b.owner<0);
            state.autoMix=-1;
            state.supplyProgress=0;
            for(int i=0;i<count;i++)Issue(state,i%4,i%6,i%16,i%5);
        }
    }

    public sealed partial class ArtistOnApp
    {
        static readonly string[] StorageShots={"StorageExpandC","StorageExpandS","Storage1000","StorageFullReward"};

        void StoragePreview(string label)
        {
            a.staff[0]=0;
            a.rooms[0]=a.rooms[1]=1;
            a.rank=0;
            a.puzzle.storageUpgrades=0;
            if(label=="StorageFullReward")
            {
                Puzzles.SeedStorageStock(a,48);
                a.Accrue(a.clock+300,true,out _);
                Go(Page.Home);
                return;
            }
            if(label!="StorageExpandC")
            {
                a.rank=3;
                a.staff[0]=3;
                a.rooms[0]=a.rooms[1]=3;
                a.puzzle.storageUpgrades=label=="Storage1000"?11:10;
                a.money=200000000;
            }
            else a.money=150000;
            int capacity=Puzzles.Storage(a).capacity;
            Puzzles.SeedStorageStock(a,label=="Storage1000"?capacity:Math.Min(capacity,16));
            if(label=="Storage1000"){Go(Page.Puzzle);return;}
            Go(Page.Home);
            StorageChoice();
            TapSeat("보관함 확장");
        }

        void CheckStorage(string label)
        {
            void Require(bool pass,string problem)
            {
                if(!pass)throw new InvalidOperationException("STORAGE UI: "+problem);
            }
            if(label=="StorageFullReward")
            {
                Require(a.PendingPuzzleMail==0 && a.rewards.mailedBlocks==0 &&
                    Puzzles.IsFull(a) && a.rewards.pieces.Count==2,"offline capacity without mail");
                rewardShield.GetComponentsInChildren<Button>().Single(b=>b.name=="보관함 정리").onClick.Invoke();
                Require(!a.rewards.pending && review && page==Page.Home,"receipt to storage choice");
                TapSeat("보관함 확장");
                Require(view.GetComponentsInChildren<RectTransform>().Any(r=>r.name=="Expand storage"),"direct storage expansion");
            }
            else if(label=="Storage1000")
            {
                int shown()=>view.GetComponentsInChildren<ScrollRect>().Single(s=>s.name=="Inventory blocks").content
                    .GetComponentsInChildren<RectTransform>().Count(r=>r.name.StartsWith("Block ",StringComparison.Ordinal) &&
                        int.TryParse(r.name.Substring(6),out _));
                Require(Puzzles.Storage(a)==(1000,1000) && shown()==120,"1000 slots with bounded rendering");
                for(int page=0;page<8;page++)TapSeat("다음");
                Require(shown()==40 && view.GetComponentsInChildren<Button>().Any(b=>b.name=="다음"&&!b.interactable),"last inventory page");
                TapSeat("이전");
                Require(shown()==120,"previous page");
            }
            else
            {
                bool early=label=="StorageExpandC";
                int before=Puzzles.Storage(a).capacity;
                long money=a.money;
                TapSeat("확장하기");
                Require(before==(early?50:930) && Puzzles.Storage(a).capacity==(early?100:1000) &&
                    a.money==money-(early?10000:120000000),"quoted capacity and currency");
            }
            Debug.Log("STORAGE UI PASS "+label+" "+w+"x"+h);
        }
    }
}
#endif
