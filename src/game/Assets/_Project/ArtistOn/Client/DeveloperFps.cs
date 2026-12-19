using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        RectTransform fpsStrip;

        void LayoutGameArea(Rect r)
        {
            // Keep 720 design units available to the game even in landscape.
            // The strip lives above the safe content, outside all page hit areas.
            float strip=DeveloperFps.Visible?28f:0f;
            float k=Mathf.Min(r.width/720f,r.height/(720f+strip));
            canvas.scaleFactor=k;
            w=r.width/k;
            h=r.height/k-strip;
            float left=r.x/k, top=(Screen.height-r.yMax)/k;
            Ui.Place(safe,left,top+strip,w,h);
            if(strip==0)return;
            if(!fpsStrip)
            {
                fpsStrip=Ui.Isolate(Ui.Node(transform,"Developer FPS"));
                fpsStrip.gameObject.AddComponent<DeveloperFps>();
            }
            Ui.Place(fpsStrip,left,top,w,strip);
        }
    }

    // One counter per app, irrespective of the active page or screen orientation.
    public sealed class DeveloperFps : MonoBehaviour
    {
        internal static bool Visible
        {
            get
            {
#if UNITY_EDITOR || ARTIST_ON_QA || ARTIST_ON_DEV
                return true;
#else
                return Debug.isDebugBuild;
#endif
            }
        }

        Text readout;
        int frames;
        double started;
        readonly string[] labels=new string[242];

        void Awake()
        {
            for(int i=0;i<=240;i++)labels[i]=i+" FPS";
            labels[241]="240+ FPS";
            readout=Ui.Label(transform,"— FPS",18,Theme.Teal,true,TextAnchor.MiddleCenter);
            Ui.Fill(readout.rectTransform);
        }

        void OnEnable() => BeginSample();
        void OnApplicationPause(bool paused) { if(!paused)BeginSample(); }
        void BeginSample()
        {
            frames=0;
            started=Time.realtimeSinceStartupAsDouble;
        }

        void Update()
        {
            frames++;
            double now=Time.realtimeSinceStartupAsDouble;
            double elapsed=now-started;
            if(elapsed<.5)return;
            int fps=Mathf.RoundToInt((float)(frames/elapsed));
            readout.text=labels[Mathf.Clamp(fps,0,labels.Length-1)];
            started=now;
            frames=0;
        }
    }
}
