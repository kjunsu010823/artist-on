using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    // 기기의 현지 시간으로 일조 상태를 결정한다. 날씨는 게임 내부 시간대에 따른 시뮬레이션이며 네트워크나 위치 권한을 요청하지 않는다.
    internal readonly struct AgencySky
    {
        internal readonly float Hour, Sun, Dusk, Rain, Snow;
        internal Vector4 Light => new(Sun, Dusk, Rain, Snow);

        internal AgencySky(float hour, float rain=0, float snow=0)
        {
            Hour=hour;
            Sun=SmoothStep(0,1,InverseLerp(5,8.5f,hour))*SmoothStep(0,1,InverseLerp(20.5f,16.5f,hour));
            Dusk=Max(1-SmoothStep(0,1,Abs(hour-6.5f)/2.2f),1-SmoothStep(0,1,Abs(hour-18.5f)/2.4f));
            Rain=rain;
            Snow=snow;
        }

        static Vector2 Forecast(DateTime block)
        {
            long slot=block.Ticks/(3*TimeSpan.TicksPerHour);
            uint hash=unchecked((uint)slot * 2654435761u);
            hash ^= hash>>16;
            uint draw=hash%100;
            if (draw>=34) return Vector2.zero;
            bool winter=block.Month>=11 || block.Month<=2;
            return winter && draw<23 ? Vector2.up : Vector2.right;
        }

        internal static AgencySky At(DateTime local)
        {
            float hour=(float)local.TimeOfDay.TotalHours;
            float fade=SmoothStep(0,1,(hour%3)/.2f);
            Vector2 weather=Vector2.Lerp(Forecast(local.AddHours(-3)),Forecast(local),fade);
            return new AgencySky(hour,weather.x,weather.y);
        }

#if UNITY_EDITOR
        internal static AgencySky Scenario(string scene, float seconds) => scene switch {
            "CityMorning" => new(6.5f),
            "CityDay" => new(13),
            "CityRain" => new(17.5f,1),
            "CitySnow" => new(22,0,1),
            "CityCycle" => new(5.5f+seconds*3),
            _ => new(10.5f)
        };
        internal static void Verify()
        {
            if (new AgencySky(12).Sun!=1 || new AgencySky(0).Sun!=0 || new AgencySky(18.5f).Dusk<.99f)
                throw new InvalidOperationException("Daylight curve");
            var start = new DateTime(2026,1,1);
            int clear=0,rain=0,snow=0;
            for (int slot=0;slot<365*8;slot++)
            {
                var instant=start.AddHours(3*slot);
                var scene=At(instant.AddMinutes(20));
                if (scene.Snow>0) snow++; else if (scene.Rain>0) rain++; else clear++;
                if (scene.Snow>0 && instant.Month>2 && instant.Month<11 ||
                    Vector4.Distance(At(instant).Light,At(instant.AddSeconds(-1)).Light)>.005f)
                    throw new InvalidOperationException("Season or weather boundary");
            }
            if (clear*rain*snow==0) throw new InvalidOperationException("Missing weather");
            Debug.Log($"SKY PASS slots=2920 clear={clear} rain={rain} snow={snow}");
        }
#endif
    }
}
