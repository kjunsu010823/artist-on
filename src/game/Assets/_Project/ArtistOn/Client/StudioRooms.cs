#if ARTIST_ON_STAGE && UNITY_ANDROID
using System;
using System.Collections;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        // StageProbe의 임시 데이터만 사용한다. 모든 캡처는 실제 렌더링이 끝난 프레임 버퍼에서 수집한다.
        internal IEnumerator StudioRooms(StudioSmoke guard)
        {
            if(!StageProbe.Active || a.artists.Count!=4 || a.Founding || a.Touring)
                throw new InvalidOperationException("rooms fixture");
            yield return new WaitForSecondsRealtime(.85f);
            guard.Begin();
            a.idleDelay=0;
            a.studioTicks=0;
            for(int i=0;i<a.rooms.Length;i++)a.rooms[i]=1;
            for(int i=0;i<a.staff.Length;i++)a.staff[i]=0;
            var song=player.StageSource;
            if(song==null || song.clip==null)throw new InvalidOperationException("rooms audio");
            if(song.clip.loadState==AudioDataLoadState.Unloaded)song.clip.LoadAudioData();
            while(song.clip.loadState==AudioDataLoadState.Loading)yield return null;
            if(song.clip.loadState!=AudioDataLoadState.Loaded)throw new InvalidOperationException("rooms loading");
            song.mute=true;
            // 실제 턴테이블 왕복과 프레임별 PNG 기록을 위한 충분한 음악 재생 시간을 확보한다.
            song.timeSamples=Mathf.Min(song.clip.samples-1,10*song.clip.frequency);
            a.music.paused=false;
            song.Play();

            void AssignRoom(int room,int mask)
            {
                a.clock=Now;
                foreach(var member in a.artists)
                {
                    bool here=(mask & (1<<member.id))!=0;
                    member.job=here?room:(room==0?1:0);
                    member.rest=here && room==4?30:0;
                    member.energy=member.rest>0?48:100;
                    member.session=member.Main;
                }
                world.Refresh();
            }
            void FocusOn(int room,bool quiet)
            {
                if(page!=Page.Idle)Go(Page.Idle);
                if(page!=Page.Idle)throw new InvalidOperationException("focus blocked");
                SetFocusRoom(room,true);
                QuietFocus(quiet);
            }
            void Capture(string label,int room,int mask,string seats="",bool home=false)
            {
                bool pinned=page==Page.Idle && focusPinned && focusRoom==room;
                if(!StageProbe.Active || RewardsOpen || (home?page!=Page.Home:!pinned) || !song.isPlaying || !song.mute)
                    throw new InvalidOperationException(label+" state");
                int actual=0;
                foreach(var member in a.artists)if(member.Room==room)actual|=1<<member.id;
                if(actual!=mask)throw new InvalidOperationException(label+" roster");
                world.CheckPhoneRoom(room,a.rooms[room],mask,seats,home);
                guard.Capture(label);
                guard.Note($"ROOM name={label} room={room} level={a.rooms[room]} mask={mask} mode={(home?"home":focusQuiet?"quiet":"pinned")} seats={(seats==""?"none":seats)}");
            }

            foreach(int room in new[]{3,1,4,0})
            {
                string label=room switch {3=>"recording",1=>"workshop",4=>"lounge",_=>"office"};
                AssignRoom(room,15);
                FocusOn(room,true);
                for(int level=1;level<=3;level++)
                {
                    a.rooms[room]=level;
                    world.Refresh();
                    yield return new WaitForSecondsRealtime(level==1?2.3f:.62f);
                    yield return new WaitForEndOfFrame();
                    Capture(label+level,room,15,room==4?"1234":"");
                }
                if(room==3)
                {
                    a.rooms[room]=1;
                    for(int id=0;id<4;id++)
                    {
                        AssignRoom(room,1<<id);
                        yield return new WaitForSecondsRealtime(2.3f);
                        yield return new WaitForEndOfFrame();
                        Capture("take"+id,room,1<<id);
                    }
                }
                if(room==0)
                {
                    a.rooms[0]=1;
                    for(int i=1;i<a.staff.Length;i++)a.staff[i]=-1;
                    AssignRoom(0,0);
                    yield return new WaitForSecondsRealtime(2.3f);
                    yield return new WaitForEndOfFrame();
                    Capture("manager",0,0);
                }
            }

            // 좌석 번호는 왼쪽 소파, 오른쪽 소파, 낮은 의자, 턴테이블 순이다. 빈자리는 0, 멤버는 id+1로 표시한다.
            a.rooms[4]=1;
            foreach(int mask in new[]{8,9})
            {
                string label=mask==8?"navy":"duo";
                string seats=mask==8?"4000":"1400";
                AssignRoom(4,mask);
                focus=-1;
                Go(Page.Home);
                // Leaving focus always opens a settlement, even before the first tick.
                // Use the same action as the confirmation button on the temporary save.
                if(page!=Page.Home || !RewardsOpen || !DismissRewards() || RewardsOpen)
                    throw new InvalidOperationException("focus settlement");
                guard.Note("SETTLED "+label);
                FitBuilding();
                yield return new WaitForSecondsRealtime(1.05f);
                yield return new WaitForEndOfFrame();
                Capture(label+"Home",4,mask,seats,true);
                FocusOn(4,false);
                yield return new WaitForSecondsRealtime(mask==8?.7f:2.2f);
                yield return new WaitForEndOfFrame();
                Capture(label+"Focus",4,mask,seats);
                QuietFocus(true);
                yield return new WaitForSecondsRealtime(.4f);
                yield return new WaitForEndOfFrame();
                Capture(label+"Wide",4,mask,seats);
                if(mask!=8)continue;

                // 턴테이블 조작과 복귀가 실제로 끝날 때까지 기다린다. 목표 이미지를 만들기 위해 타이머를 조작하지 않는다.
                float stop=Time.unscaledTime+20;
                while(!world.PhoneAtDeck(3,true) && Time.unscaledTime<stop)
                    yield return null;
                yield return new WaitForEndOfFrame();
                Capture("navyVinyl",4,8,"0004");
                while(!world.PhoneAtDeck(3,false) && Time.unscaledTime<stop)
                    yield return null;
                yield return new WaitForSecondsRealtime(.65f);
                yield return new WaitForEndOfFrame();
                Capture("navyReturn",4,8,seats);
            }
            guard.Finish();
        }
    }

    internal sealed partial class RainFacility
    {
        internal void CheckPhoneRoom(int expected,int level,int mask,string expectedSeats)
        {
            if(room!=expected || material==null || !material.shader.isSupported || Walking ||
               material.GetVector(View).z!=level || material.GetVector(View).w!=room)
                throw new InvalidOperationException($"paint {room} expected {expected} lv={level} moving={Walking}");
            int visible=0;
            var shown=material.GetVector(Cast);
            for(int i=0;i<4;i++)if(shown[i]>.5f)visible|=1<<i;
            if(visible!=mask)throw new InvalidOperationException($"painted members {visible}/{mask}");
            if(room==0 && material.GetVector(Staff)!=(mask==0?new Vector4(1,0,0,0):new Vector4(1,1,1,0)))
                throw new InvalidOperationException("office staff");
            if(room!=4)return;
            var slots=material.GetVector(LoungeSeats);
            for(int i=0;i<4;i++)
                if(slots[i]!=expectedSeats[i]-'0')
                    throw new InvalidOperationException($"painted seats {slots}/{expectedSeats}");
        }
    }

    public sealed partial class AgencyWorld
    {
        internal bool PhoneAtDeck(int actor,bool atDeck)
        {
            foreach(var person in people)
                if(person.OnStage && person.ArtistId==actor && person.Room==4 && person.Station!=null &&
                   person.Station.Deck!=null && !person.Crossing)
                    return person.Station.Excursion==atDeck;
            return false;
        }

        internal void CheckPhoneRoom(int id,int level,int mask,string expectedSeats,bool home)
        {
            if(!image.enabled || !surface || !surface.IsCreated() || agency.rooms[id]!=level ||
               (home ? focus!=-1 || idle || RainVisible : focus!=id || !idle || !RainVisible || facility==null))
                throw new InvalidOperationException("world view "+id);
            if(!home && id==3)facility.CheckTake(recording,level,mask);
            else if(!home)facility.CheckPhoneRoom(id,level,mask,expectedSeats);
            if(id!=4)return;
            // 실제 3D 캐릭터의 자리 예약과 턴테이블 사용 상태를 확인하고 머티리얼 렌더링의 좌석 정보와 각각 대조한다.
            int actual=0;
            foreach(var actor in people)
            {
                if(!actor.OnStage || actor.Room!=4)continue;
                var place=actor.Station;
                if(place==null || place.Owner!=actor.ArtistId || actor.Crossing ||
                   Vector3.Distance(actor.SeatPosition,rooms[4].localPosition+place.Seat)>.001f)
                    throw new InvalidOperationException("physical seat "+actor.ArtistId);
                if(place.Excursion)place=place.Deck;
                int index=expectedSeats.IndexOf((char)('1'+actor.ArtistId));
                if(index<0 || place==null || place!=stations[4,index])
                    throw new InvalidOperationException($"seat {actor.ArtistId}/{expectedSeats}");
                actual|=1<<actor.ArtistId;
            }
            if(actual!=mask)throw new InvalidOperationException($"world members {actual}/{mask}");
        }
    }
}
#endif
