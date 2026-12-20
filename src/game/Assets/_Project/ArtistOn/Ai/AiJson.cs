#if ARTIST_ON_AI || UNITY_EDITOR // editor: ArtistOnAiChecks builds snapshots; players without ARTIST_ON_AI get none of this
using System.Globalization;
using System.Text;

namespace MusicTycoon.ArtistOn.Ai
{
    /// <summary>Tiny JSON writer for the snapshot. Korean keys and nested objects are beyond JsonUtility.</summary>
    internal sealed class AiJson
    {
        readonly StringBuilder sb = new StringBuilder(4096);
        bool first = true;

        public AiJson Open() { Comma(); sb.Append('{'); first = true; return this; }
        public AiJson Open(string key) { Key(key); sb.Append('{'); first = true; return this; }
        public AiJson Close() { sb.Append('}'); first = false; return this; }
        public AiJson List(string key) { Key(key); sb.Append('['); first = true; return this; }
        public AiJson End() { sb.Append(']'); first = false; return this; }

        public AiJson Put(string key, long v) { Key(key); sb.Append(v.ToString(CultureInfo.InvariantCulture)); return this; }
        public AiJson Put(string key, double v) { Key(key); sb.Append(System.Math.Round(v, 4).ToString("0.####", CultureInfo.InvariantCulture)); return this; }
        public AiJson Put(string key, bool v) { Key(key); sb.Append(v ? "true" : "false"); return this; }
        public AiJson Put(string key, string v) { Key(key); Str(v); return this; }
        public AiJson Item(string v) { Comma(); Str(v); return this; }

        void Key(string key) { Comma(); Str(key); sb.Append(':'); }
        void Comma() { if (!first) sb.Append(','); first = false; }

        void Str(string v)
        {
            sb.Append('"');
            foreach (char c in v ?? "")
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4"));
                else sb.Append(c);
            }
            sb.Append('"');
        }

        public override string ToString() => sb.ToString();
    }
}
#endif
