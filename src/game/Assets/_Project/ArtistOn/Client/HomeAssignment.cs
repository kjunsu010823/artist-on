using static MusicTycoon.ArtistOn.Agency;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        // 悬停只检查条件。真正提交时才由 Agency.Assign 选择下一个可练习的声部。
        string DropBlock(int artistId,int destination)
        {
            if(destination<0 || destination>=Rooms.Length || a.rooms[destination]<1)
                return "사용할 수 없는 방이에요.";
            var member=a.Find(artistId);
            if(member==null)return "멤버를 찾을 수 없어요.";
            if(member.Room==destination)return "이미 이 방에 있어요.";
            if(a.Held(member) || (a.Producing && destination==3))return null;
            if(destination==3 && member.joinNextRecording)return "다음 녹음에 합류할 예정이에요.";
            int energy=a.CurrentEnergy(member);
            if(destination==4 && energy>=120)return "이미 체력이 가득 찼어요.";
            if(destination>0 && destination<4 && energy<1)return "체력이 1 이상이어야 해요.";
            if(destination==1 && a.Work(member)<=0)return "외주 블록을 먼저 배치하세요.";
            if(destination==2)
            {
                if(!HasLesson(member))return "모든 파트의 숙련도가 최대예요.";
                long cost=a.LessonCost(member);
                if(a.money<cost)return "연습비 "+Cash(cost)+"원이 필요해요.";
            }
            return null;
        }

        void DropArtist(int artistId,int destination)
        {
            if(page!=Page.Home || !CanExplore || recordingWarning!=null)return;
            string reason=DropBlock(artistId,destination);
            if(reason!=null){Notify(reason);return;}
            var member=a.Find(artistId);
            int source=member.Room;
            bool booked=member.joinNextRecording;

            void Apply()
            {
                // 确认期间可能完成休息或结算录音；不得覆盖刚生效的新工作。
                if(page!=Page.Home || !CanExplore)return;
                if(a.Find(artistId)!=member || member.Room!=source || member.joinNextRecording!=booked)
                {
                    Notify("배정 상태가 바뀌었어요. 다시 선택하세요.");
                    return;
                }
                string blocked=DropBlock(artistId,destination);
                if(blocked!=null){Notify(blocked);return;}
                double before=a.Income().Net;
                if(!a.Assign(member,destination)){Notify("현재 배정할 수 없어요.");return;}
                bool saved=TrySave();
                world.SnapAssignment(artistId);
                RefreshHud();
                if(saved)TransferNotice(member,before);
            }

            if(booked)
                Confirm(member.name+"의 다음 녹음 예약을 취소하고\n"+Rooms[destination]+"로 이동할까요?",Apply);
            else
                WithRecordingWarning(member,destination,Apply);
        }
    }
}
