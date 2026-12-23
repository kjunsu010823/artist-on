using static MusicTycoon.ArtistOn.Agency;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        // 드래그 중에는 조건만 검사한다. 실제 확정할 때 Agency.Assign이 다음 연습 가능한 파트를 선택한다.
        string DropBlock(int artistId,int destination,bool allowWorkSetup=false)
        {
            if(destination<0 || destination>=Rooms.Length || a.rooms[destination]<1)
                return "사용할 수 없는 방이에요.";
            var member=a.Find(artistId);
            if(member==null)return "멤버를 찾을 수 없어요.";
            if(member.Room==destination)return "이미 이 방에 있어요.";
            if(a.Held(member) || (a.Producing && destination==3))return null;
            int energy=a.CurrentEnergy(member);
            if(destination==4 && energy>=120)return "이미 체력이 가득 찼어요.";
            if(destination>0 && destination<4 && energy<1)return "체력이 1 이상이어야 해요.";
            if(destination==1 && !allowWorkSetup && a.Work(member)<=0)return "외주 블록을 먼저 배치하세요.";
            if(destination==2)
            {
                if(!HasLesson(member))return "모든 파트의 숙련도가 최대예요.";
                long cost=a.LessonCost(member);
                if(a.money<cost)return "연습비 "+Cash(cost)+"원이 필요해요.";
            }
            return null;
        }

        bool CanOpenWorkPuzzle(int artistId,int destination)
        {
            if(destination!=1)return false;
            var member=a.Find(artistId);
            return member!=null && a.Work(member)<=0 &&
                DropBlock(artistId,destination,true)==null;
        }

        bool OfferWorkPuzzle(int artistId,int destination)
        {
            if(!CanOpenWorkPuzzle(artistId,destination))return false;
            var member=a.Find(artistId);
            int source=member.Room;
            bool booked=member.joinNextRecording;
            Confirm(member.name+"의 외주 퍼즐이 비어 있어요.\n블록을 장착하고 외주 시작을 누르면 작업실에 배치돼요.",()=>{
                if(page!=Page.Home || !CanExplore || a.Find(artistId)!=member ||
                   member.Room!=source || member.joinNextRecording!=booked)
                {
                    Notify("배정 상태가 바뀌었어요. 다시 선택하세요.");
                    return;
                }
                string blocked=DropBlock(artistId,1,true);
                if(blocked!=null){Notify(blocked);return;}
                OpenPuzzle(member);
            },"퍼즐 바로가기");
            return true;
        }

        void DropArtist(int artistId,int destination)
        {
            if(page!=Page.Home || !CanExplore || recordingWarning!=null)return;
            if(OfferWorkPuzzle(artistId,destination))return;
            string reason=DropBlock(artistId,destination);
            if(reason!=null){Notify(reason);return;}
            var member=a.Find(artistId);
            int source=member.Room;
            bool booked=member.joinNextRecording;

            void Apply()
            {
                // 확인 중에도 휴식이나 녹음 정산이 완료될 수 있으므로 새로 시작된 업무를 덮어쓰지 않는다.
                if(page!=Page.Home || !CanExplore)return;
                if(a.Find(artistId)!=member || member.Room!=source || member.joinNextRecording!=booked)
                {
                    Notify("배정 상태가 바뀌었어요. 다시 선택하세요.");
                    return;
                }
                string blocked=DropBlock(artistId,destination);
                if(blocked!=null){if(!OfferWorkPuzzle(artistId,destination))Notify(blocked);return;}
                double before=a.Income().Net;
                if(!a.Assign(member,destination)){Notify("현재 배정할 수 없어요.");return;}
                bool saved=TrySave();
                world.SnapAssignment(artistId);
                RefreshHud();
                if(saved)TransferNotice(member,before);
            }

            if(booked && destination!=3)
                Confirm(member.name+"의 다음 녹음 예약을 취소하고\n"+Rooms[destination]+"로 이동할까요?",Apply);
            else
                WithRecordingWarning(member,destination,Apply);
        }
    }
}
