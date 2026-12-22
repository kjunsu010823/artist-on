using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class AlbumPlayer
    {
        RectTransform focusQueue;
        internal bool FocusQueueOpen => focusQueue!=null;
        int queueTrack;
        bool queuePaused;

        internal bool CloseFocusQueue()
        {
            if (focusQueue == null) return false;
            Remove(focusQueue);
            focusQueue = null;
            return true;
        }

        internal void ShowFocusQueue(RectTransform parent, float width, float height)
        {
            if (focusQueue != null || !agency.rewards.focus || agency.rewards.pending) return;
            focusQueue = Ui.Fill(Ui.Node(parent, "Focus queue"));
            var shade = Block(focusQueue,"Dismiss",0,0,width,height,Theme.Hex(0x050A12,.48f),0);
            Hit(shade,()=>CloseFocusQueue());

            var listed = new System.Collections.Generic.List<int>();
            foreach (int id in Order) if (m.Available(id) && Shipped(id)) listed.Add(id);
            int count = listed.Count;
            float row = Mathf.Min(94,(height-222)/count);
            float w = Mathf.Min(width-40,width>height ? 520 : 680);
            float h = 92 + count*row;
            float x = width>height ? width-w-20 : (width-w)/2;
            var card = Block(focusQueue,"Tracks",x,height-h-116,w,h,Theme.Hex(0x151F2D),22);
            card.GetComponent<Image>().raycastTarget=true;
            Word(card,"재생 목록",27,Theme.Ink,24,10,152,56,true);
            Word(card,count+"곡",20,Mint,165,10,w-310,56,true);
            KeyButton(card,"Close","닫기",w-106,12,90,52,()=>CloseFocusQueue());
            queueTrack = m.current;
            queuePaused = m.paused;
            float y=76;
            foreach (int id in listed)
            {
                bool selected=id==queueTrack;
                float side=Mathf.Min(64,row-20), mid=(row-6)/2, label=side+28;
                var item=Block(card,"Track "+id,14,y,w-28,row-6,selected?Theme.Hex(0x21403E):Theme.Raised);
                Jacket(item,id,10,mid-side/2,side);
                Word(item,Titles[id],22,selected?Mint:Theme.Ink,label,mid-27,w-label-100,32,true);
                Word(item,Subtitle(id),16,Theme.Muted,label,mid+3,w-label-100,24);
                Ui.Icon(item,selected&&!queuePaused?"pause":"play",24,selected?Mint:Theme.Ink,w-78,mid-12);
                Hit(item,()=>
                {
                    if (CloseFocusQueue()) SelectTrack(id);
                });
                y+=row;
            }
        }

        // A track can end naturally while this sheet is open.
        void LateUpdate()
        {
            if (focusQueue == null || (m.current == queueTrack && m.paused == queuePaused)) return;
            var parent = (RectTransform)focusQueue.parent;
            CloseFocusQueue();
            ShowFocusQueue(parent,parent.rect.width,parent.rect.height);
        }
    }
}
