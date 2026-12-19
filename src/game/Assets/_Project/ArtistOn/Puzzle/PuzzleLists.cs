using System;
using System.Collections.Generic;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public static partial class Puzzles
    {
        sealed partial class Panel
        {
            readonly Dictionary<string,float> scrollPositions=new();
            void RememberScrolls()
            {
                if(!page)return;
                foreach(var list in page.GetComponentsInChildren<ScrollRect>())
                    if(list.content)scrollPositions[list.name]=list.content.anchoredPosition.y;
            }

            RectTransform ScrollList(Transform parent,string name,float x,float y,float w,float h,float contentHeight,ref ScrollRect scroll)
            {
                bool restore=!ReferenceEquals(scroll,null);
                var area=Box(parent,name,x,y,w,h,Theme.Hex(0x0B192C,.74f),10);
                area.GetComponent<Image>().raycastTarget=true;
                area.gameObject.AddComponent<RectMask2D>();
                scroll=area.gameObject.AddComponent<ScrollRect>();
                scroll.horizontal=false;
                scroll.vertical=true;
                scroll.movementType=ScrollRect.MovementType.Clamped;
                scroll.scrollSensitivity=55;
                scroll.decelerationRate=.08f;
                scroll.viewport=area;
                float max=Mathf.Max(0,contentHeight-h);
                float top=restore && scrollPositions.TryGetValue(name,out float saved)?Mathf.Clamp(saved,0,max):0;
                var content=Ui.Place(Ui.Node(area,"Content"),0,-top,w,Mathf.Max(contentHeight,h));
                scroll.content=content;
                if(max>0)
                {
                    float length=h-12,grab=Mathf.Min(length,Mathf.Max(32,length*h/contentHeight));
                    var track=Box(area,"Track",w-9,6,5,length,Line,2);
                    var thumb=Box(track,"Scroll position",0,0,5,grab,Sky,2);
                    void Position(float amount) => thumb.anchoredPosition=new Vector2(0,-Mathf.Clamp01(amount)*(length-grab));
                    Position(top/max);
                    scroll.onValueChanged.AddListener(value=>Position(1-value.y));
                }
                return content;
            }

            // Automatic mixing uses an inclusive upper limit. Manual selection
            // and batch mixing can independently include or omit each grade.
            void StarChecklist(Transform p,float x,float y,float width,float height,int mask,int enabledMask,Action<int> change,bool cumulative=false)
            {
                mask&=enabledMask;
                float cell=(width+6)/5,boxW=cell-6;
                for(int i=0;i<=4;i++)
                {
                    bool all=i==0;
                    int bit=all?enabledMask:1<<(i-1);
                    bool available=(enabledMask&bit)!=0;
                    bool active=available && (mask&bit)==bit;
                    bool partial=all && mask!=0 && mask!=enabledMask;
                    string name=all?"전체":i+"★";
                    var tile=Box(p,name,x+i*cell,y,boxW,height,
                        !available?Deep:active?Theme.Hex(0x204452):Card,10);
                    var face=tile.GetComponent<Image>();face.raycastTarget=true;
                    var button=tile.gameObject.AddComponent<Button>();
                    button.targetGraphic=face;button.interactable=available;
                    if(active)Edge(tile,Mint,10);
                    const float size=21;
                    float left=Mathf.Max(5,(boxW-65)*.5f);
                    var check=Box(tile,"Checkbox",left,(height-size)/2,size,size,active||partial?Mint:Deep,5);
                    if(active)Ui.Icon(check,"check",17,Deep,2,2);
                    else if(partial)Box(check,"Some",4,9,13,3,Deep,1);
                    else Edge(check,available?Sky:Line,5,1.5f);
                    Label(tile,name,left+size+2,0,boxW-left-size-5,height,20,
                        available?(all?Theme.Ink:Gold):Theme.Disabled,true,TextAnchor.MiddleCenter);
                    button.onClick.AddListener(()=>{
                        if(!available || !tile || !tile.gameObject.activeInHierarchy)return;
                        int next=all?(active?0:enabledMask):cumulative?
                            (mask==2*bit-1?bit-1:2*bit-1):mask^bit;
                        change(next&enabledMask);
                    });
                }
            }
        }
    }
}
