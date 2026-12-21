#if ARTIST_ON_STAGE
using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    // 현재 게임 AudioListener의 최종 믹스만 읽는다. 오디오 스레드에서는 메모리를 할당하거나 파일을 쓰지 않는다.
    public sealed class StageMixCapture : MonoBehaviour
    {
        const int Duration = 8;
        float[] mono;
        int rate, frames;
        double firstDsp;
        volatile bool active, ready;

        internal static StageMixCapture Prepare()
        {
            var camera = Camera.main;
            if (camera == null || !camera.TryGetComponent<AudioListener>(out var listener) || !listener.isActiveAndEnabled)
                throw new InvalidOperationException("Missing active game listener");
            var recorder = listener.gameObject.AddComponent<StageMixCapture>();
            recorder.rate = AudioSettings.outputSampleRate;
            recorder.mono = new float[Duration * recorder.rate];
            return recorder;
        }

        internal void Trigger() => active = true;

        void OnAudioFilterRead(float[] data, int channels)
        {
            if (!active || channels < 1) return;
            if (frames == 0) firstDsp = AudioSettings.dspTime;
            for (int i = 0; i < data.Length && frames < mono.Length; i += channels)
            {
                float value = 0;
                for (int ch = 0; ch < channels; ch++) value += data[i + ch];
                mono[frames++] = value / channels;
            }
            if (frames < mono.Length) return;
            active = false;
            ready = true;
        }

        void Update()
        {
            if (!ready) return;
            ready = false;
            string name = $"stage-{StageProbe.Variant}-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}.wav";
            string path = Path.Combine(Application.persistentDataPath, name);
            int size = frames * 2;
            using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
            using (var wav = new BinaryWriter(file))
            {
                wav.Write(Encoding.ASCII.GetBytes("RIFF"));
                wav.Write(size + 36);
                wav.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                wav.Write(16);
                wav.Write((short)1);
                wav.Write((short)1);
                wav.Write(rate);
                wav.Write(rate * 2);
                wav.Write((short)2);
                wav.Write((short)16);
                wav.Write(Encoding.ASCII.GetBytes("data"));
                wav.Write(size);
                foreach (float x in mono) wav.Write((short)(Mathf.Clamp(x, -1f, 1f) * 32767));
            }
            double offsetMs = (firstDsp - StageProbe.StartDsp) * 1000;
            Debug.Log(FormattableString.Invariant($"ON_STAGE MIX variant={StageProbe.Variant} name={name} rate={rate} frames={frames} firstDsp={firstDsp:F6} offsetMs={offsetMs:F3}"));
            Destroy(this);
        }
    }
}
#endif
