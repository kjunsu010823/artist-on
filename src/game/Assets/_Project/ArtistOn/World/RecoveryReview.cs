#if UNITY_EDITOR
using System;
using System.IO;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    internal sealed partial class WorldPerformer
    {
        internal GameObject ReviewBody => artist.gameObject;
        internal bool ActivityVisible => tag.gameObject.activeInHierarchy;
    }

    public sealed partial class AgencyWorld
    {
        // Measure the rasterised silhouette, independently of the runtime anchor.
        // The artist is drawn alone at the visible UI size, with the same pose and camera.
        internal void VerifyRecoveryBar(int id, RectTransform bar, string file, string shot, int frame)
        {
            var actor = Array.Find(people, p => p.OnStage && p.ArtistId == id);
            if (actor == null || actor.Room != 4 || actor.ActivityVisible)
                throw new InvalidOperationException("Unexpected badge or missing resting actor " + id);
            var area = image.rectTransform.rect;
            int w = Mathf.RoundToInt(area.width), h = Mathf.RoundToInt(area.height);
            int centre = Mathf.RoundToInt(bar.anchoredPosition.x + bar.rect.width * .5f);
            int bottom = Mathf.RoundToInt(-bar.anchoredPosition.y + bar.rect.height);
            int radius = Mathf.CeilToInt(bar.rect.width);
            int x = Mathf.Max(0, centre - radius), y = Mathf.Max(0, bottom - radius);
            int sw = Mathf.Min(w - x, 2 * radius), sh = Mathf.Min(h - y, 3 * radius);
            var body = actor.ReviewBody;
            var oldTarget = lens.targetTexture;
            var oldActive = RenderTexture.active;
            int layer = body.layer, mask = lens.cullingMask;
            Color oldClear = lens.backgroundColor;
            var target = RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32);
            var sample = new Texture2D(sw,sh,TextureFormat.RGBA32,false);
            try
            {
                body.layer=31;
                lens.cullingMask=1<<31;
                lens.targetTexture=target;
                lens.backgroundColor=Color.black;
                lens.Render();
                RenderTexture.active=target;
                sample.ReadPixels(new Rect(x,h-y-sh,sw,sh),0,0,false);
                var pixels=sample.GetPixels32();
                int top=-1, left=sw, right=-1;
                for(int row=0; row<sh; ++row)
                {
                    for(int col=0; col<sw; ++col)
                    {
                        var c=pixels[(sh-1-row)*sw+col];
                        if(c.r+c.g+c.b<10)continue;
                        if(top<0)top=row;
                        left=Mathf.Min(left,col);
                        right=Mathf.Max(right,col);
                    }
                    if(top>=0 && row-top>=radius*.55f)break;
                }
                if(top<0)throw new InvalidOperationException("Missing hair silhouette "+shot+" "+id);
                int gap=y+top-bottom;
                float dx=centre-(x+(left+right+1)*.5f);
                File.AppendAllText(Path.Combine(Path.GetDirectoryName(file),"hair.csv"),
                    FormattableString.Invariant($"{shot},{frame},{id},{centre},{bottom},{y+top},{gap},{dx},{bar.rect.width},{bar.rect.height}\n"));
                if(gap<1 || gap>7 || Mathf.Abs(dx)>Mathf.Max(3,bar.rect.width*.12f))
                    throw new InvalidOperationException($"Bar/head mismatch {shot} frame {frame} actor {id}: gap {gap}, dx {dx}");
            }
            finally
            {
                body.layer=layer;
                lens.cullingMask=mask;
                lens.backgroundColor=oldClear;
                lens.targetTexture=oldTarget;
                RenderTexture.active=oldActive;
                RenderTexture.ReleaseTemporary(target);
                DestroyImmediate(sample);
            }
        }
    }
}
#endif
