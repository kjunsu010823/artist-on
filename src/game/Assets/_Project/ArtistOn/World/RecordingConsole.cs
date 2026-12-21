using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    // 프로듀서는 레벨 2 이상 녹음실의 고정 배경 인물로, 아티스트 좌석을 차지하거나 직원의 고용 상태를 바꾸지 않는다.
    internal sealed class RecordingConsole
    {
        const int Wood=0x924A30, Oak=0xC67A39, Dark=0x281B25, Ink=0x191827, Trim=0xE89F4F;
        const float Mid=3.31f, Screen=2.51f, Top=.985f, Pixel=.00405f, Spine=4.31f;
        const float HeadY=1.797f, SleeveZ=-.891f;
        readonly Transform tally, playhead, fader, hand, head, hood, vuLeft, vuRight;
        readonly float travel;
        internal readonly Transform Room, Operator;

        internal RecordingConsole(Transform room)
        {
            Room=room;
            tally=room.Find("Recording.Tally");
            playhead=room.Find("Recording.Playhead");
            travel=playhead.localScale.x;
            vuLeft=room.Find("Recording.Left");
            vuRight=room.Find("Recording.Right");
            Operator=room.Find("Recording.Technician");
            if(Operator==null)return;
            hood=Operator.Find("Hood");
            head=Operator.Find("Monitor");
            hand=Operator.Find("Hand");
            fader=Operator.Find("Fader");
        }

        internal void Sample(float now,float beat,float strength,bool playing,bool occupied)
        {
            if(tally.gameObject.activeSelf!=occupied)tally.gameObject.SetActive(occupied);
            var pose=RainFacility.EngineerPose(now,beat,strength,playing);
            playhead.localPosition=Vector3.right*((occupied?pose.w:0)-.5f)*travel;
            float gain=occupied?Mathf.Clamp01(.25f+.42f*strength+.22f*pose.y):.04f;
            vuLeft.localScale=new Vector3(1,gain,1);
            vuRight.localScale=new Vector3(1,Mathf.Clamp01(gain+(occupied?.13f*pose.z:0)),1);
            if(Operator==null || !Operator.gameObject.activeSelf)return;
            if(!occupied)pose*=.15f;
            // 같은 변위 벡터로 손끝과 페이더를 움직인다. 머리 회전축은 뒤쪽 옷깃 아래에 둔다.
            var slide=Vector3.down*(pose.x*Pixel);
            // Keep the fingertips with the fader. Move the shoulders around the seated waist.
            float lift=.009f*Mathf.Sin(now*2.45f)-.007f*pose.y;
            hood.localPosition=new Vector3(-.012f*pose.z,lift,-.866f);
            hand.localPosition=slide+Vector3.forward*SleeveZ;
            fader.localPosition=slide;
            head.localPosition=new Vector3(Spine-.022f*pose.z,HeadY+lift-.014f*pose.y,-.93f);
            head.localRotation=Quaternion.Euler(0,0,-1.03f*pose.z-.46f*pose.y);
        }

        internal static void Build(Transform room,int level,float door)
        {
            var paint=Resources.Load<Texture2D>(AgencyWorld.Art+"RainPractice/Recording/Booth"+level);
            var surface=Resources.Load<Material>(AgencyWorld.Art+"Emblem");
            var block=new MaterialPropertyBlock();
            block.SetTexture("_MainTex",paint);
            // 해당 레벨에 이미 존재하는 원화의 텍스처 좌표를 사용한다. 화면, 문패, 인물이 한 텍스처를 공유하며 두 번째 이미지를 로드하지 않는다.
            Transform Print(Transform parent,string label,Vector3 origin,params (int row,int left,int right)[] rows)
            {
                int n=rows.Length;
                var vertices=new Vector3[n*2];
                var uv=new Vector2[n*2];
                var colors=new Color32[n*2];
                var triangles=new int[(n-1)*6];
                for(int i=0;i<n;++i)
                {
                    var row=rows[i];
                    int a=i*2;
                    for(int k=0;k<2;k++)
                    {
                        int x=k==0?row.left:row.right;
                        uv[a+k]=new Vector2(x/1672f,1-row.row/941f);
                        colors[a+k]=Color.white;
                        vertices[a+k]=new Vector3(Spine+(x-1236)*Pixel,HeadY+(728-row.row)*Pixel,0)
                            -new Vector3(origin.x,origin.y,0);
                    }
                    if(i==n-1)break;
                    int j=i*6;
                    triangles[j]=a;triangles[j+1]=a+1;triangles[j+2]=a+3;
                    triangles[j+3]=a;triangles[j+4]=a+3;triangles[j+5]=a+2;
                }
                var mesh=new Mesh{name="Studio • "+label,vertices=vertices,uv=uv,colors32=colors,triangles=triangles};
                var print=AgencyWorld.Shape(parent,label,mesh,surface);
                print.SetPropertyBlock(block);
                print.transform.localPosition=origin;
                return print.transform;
            }

            Transform Decal(string label,float x,float y,float z,float width,float height,int l,int t,int r,int b)
            {
                Vector3 pivot=new(Spine+((l+r)*.5f-1236)*Pixel,HeadY+(728-(t+b)*.5f)*Pixel,0);
                var plate=Print(room,label,pivot,(t,l,r),(b,l,r));
                plate.localScale=new Vector3(width/((r-l)*Pixel),height/((b-t)*Pixel),1);
                plate.localPosition=new Vector3(x,y,z);
                return plate;
            }
            Decal("Recording.Tally",door,3.617f,2.523f,1.29f,.50f,1408,49,1565,108);
            var f=new Furnishing();
            for(int s=-1;s<=1;s+=2)
            {
                float x=Mid+s*2.035f;
                f.Box(x,.46f,.19f,.21f,.92f,1.15f,Wood);
                f.Box(x,.49f,-.399f,.14f,.84f,.034f,Oak);
                f.Box(x,.053f,.19f,.27f,.106f,1.22f,Dark);
                if(level>=2)
                {
                    float sp=Screen+s*(level==3?1.215f:1.070f);
                    f.Box(sp,1.474f,.72f,.532f,.985f,.49f,Dark);
                    f.Box(sp,1.474f,.446f,.489f,.906f,.065f,0x513038);
                    f.Disc(sp,1.721f,.391f,.087f,.087f,.041f,Ink);
                    f.Disc(sp,1.343f,.372f,.222f,.222f,.064f,Ink);
                    f.Disc(sp,1.343f,.324f,.174f,.174f,.053f,Trim);
                    f.Disc(sp,1.343f,.275f,.088f,.088f,.044f,Ink);
                }
            }
            f.Box(Mid,.815f,.185f,4.44f,.17f,1.43f,Dark);
            f.Box(Mid,Top-.065f,.19f,4.62f,.13f,1.62f,Wood);
            f.Box(Mid,Top-.029f,-.628f,4.62f,.04f,.027f,Oak);
            float width=level==3?1.83f:1.48f;
            float y=level==1?1.54f:1.93f;
            f.Box(Screen,y,.752f,width,1.03f,.136f,Ink);
            if(level==1)
            {
                f.Box(Screen,1.022f,.21f,width,.074f,1.01f,Dark);
                f.Box(4.63f,1.21f,.09f,.93f,.45f,.68f,Dark);
                f.Box(4.63f,1.21f,-.266f,.904f,.40f,.056f,0xA45534);
                for(int i=0;i<2;i++)f.Disc(4.45f+i*.36f,1.21f,-.307f,.127f,.127f,.067f,Ink);
                Decal("Recording.Wave",Screen,y,.675f,width-.15f,.897f,726,729,932,844);
            }
            else
            {
                f.Box(Screen,1.236f,.762f,.18f,.51f,.13f,Ink);
                if(level==2)Decal("Recording.Wave",Screen,y,.675f,width-.15f,.897f,690,688,927,781);
                else
                {
                    // 레벨 3에서는 원화 화면의 정적 재생 헤드를 지우고 현재 박자의 진행 상태만 표시한다.
                    float left=(width-.15f)*(233f/354f),right=width-.15f-left;
                    Decal("Recording.Wave",Screen-right*.5f,y,.675f,left,.897f,615,698,848,781);
                    Decal("Recording.WaveRight",Screen+left*.5f,y,.675f,right,.897f,852,698,973,781);
                }
            }
            f.Bake(room,"Recording.Desk");
            var cursor=new Furnishing();
            cursor.Box(Screen/(width-.21f),y,.653f,.013f,.818f,.015f,0xF5EAC1);
            cursor.Bake(room,"Recording.Playhead").transform.localScale=new Vector3(width-.21f,1,1);
            // Stereo meters share the two outer edges of the waveform monitor.
            for(int side=-1;side<=1;side+=2)
            {
                var meter=new Furnishing();
                for(int j=0;j<10;j++)
                    meter.Box(0,j*.073f,0,.035f,.053f,.014f,j<7?0x56E9C3:j<9?0xFFC562:0xFF7854);
                var bar=meter.Bake(room,side<0?"Recording.Left":"Recording.Right").transform;
                bar.localPosition=new Vector3(Screen+side*(width*.5f-.047f),y-.36f,.634f);
            }
            if(level==1)return;

            var parent=new GameObject("Recording.Technician"){layer=AgencyWorld.Layer}.transform;
            parent.SetParent(room,false);
            var chair=new Furnishing();
            chair.Box(Spine,.863f,-.887f,1.10f,.339f,.395f,Dark);
            chair.Disc(Spine,.636f,-.928f,.634f,.144f,.324f,0x5D3040);
            chair.Box(Spine,.336f,-.961f,.145f,.61f,.14f,Ink);
            for(int s=-1;s<=1;s+=2)
            {
                chair.Rod(new Vector3(Spine,.233f,-.966f),new Vector3(Spine+s*.493f,.103f,-.975f),.048f,Ink);
                chair.Disc(Spine+s*.493f,.091f,-.975f,.093f,.093f,.054f,Ink);
                chair.Box(Spine+s*.261f,.444f,-.729f,.202f,.516f,.194f,Dark);
                chair.Disc(Spine+s*.281f,.164f,-.708f,.154f,.089f,.171f,0x523439);
            }
            // 등받이와 좌석 쿠션을 좁은 띠로 연결하면서 양쪽을 안으로 모아 둥근 좌석이 사각 등받이를 관통하지 않게 한다.
            void Pad(float b,float t,float w0,float w1,int c0,int c1)
            {
                Color bottom=Furnishing.ColorOf(c0),top=Furnishing.ColorOf(c1);
                chair.Quad(new(Spine-w0,b,-1.229f),new(Spine-w1,t,-1.229f),
                           new(Spine+w1,t,-1.229f),new(Spine+w0,b,-1.229f),bottom,top,top,bottom);
            }
            Pad(.526f,.565f,.426f,.558f,0x2D1626,0x351A29);
            Pad(.565f,.65f,.558f,.665f,0x351A29,0x46202E);
            Pad(.65f,.86f,.665f,.731f,0x46202E,0x31192A);
            Pad(.86f,.98f,.731f,.756f,0x31192A,0x211524);
            var cushion=Print(parent,"Leather",new Vector3(0,0,-1.235f),
                (837,1267,1351),(840,1231,1406),(847,1174,1450),(855,1150,1466),
                (869,1134,1479),(885,1127,1484),(906,1120,1487),(938,1114,1487));
            // 원화 후드 상의 아래쪽에 이미 등받이의 테두리 빛이 들어 있다. 카메라의 4도 하향 각도를 보정해 두 텍스처가 겹치게 한다.
            cushion.localPosition+=Vector3.up*.026f;
            chair.Bake(parent,"Operator chair").transform.localPosition=Vector3.right*.261f;
            // 원화의 뒤통수, 옷깃, 왼팔 바깥 윤곽에 맞춰 메시를 구성하고 이음매는 후드 상의 안쪽으로 숨긴다.
            Print(parent,"Hood",new Vector3(0,0,-.866f),
                (722,1279,1322),(729,1218,1334),(744,1149,1345),(759,1135,1360),
                (778,1119,1371),(793,1102,1387),(836,1077,1403),(885,1040,1393),(940,1013,1380));
            var monitor=Print(parent,"Monitor",new Vector3(Spine,HeadY,-.93f),
                (492,1197,1214),(498,1186,1244),(510,1182,1267),(517,1154,1279),
                (528,1138,1291),(536,1132,1297),(544,1124,1326),(556,1117,1340),
                (564,1115,1347),(571,1115,1349),(582,1108,1349),(590,1108,1357),
                (607,1115,1363),(620,1116,1365),(635,1127,1364),(644,1141,1357),
                (659,1136,1348),(674,1134,1338),(700,1145,1314),(707,1156,1301),
                (718,1183,1276),(728,1194,1271),(736,1194,1232));
            // A small brass headphone shell and enamel insert follow the same head pivot.
            var cans=new Furnishing();
            cans.Disc(-.372f,.218f,-.014f,.105f,.132f,.026f,0x532938);
            cans.Disc(-.378f,.222f,-.040f,.091f,.116f,.023f,0xFFB246);
            cans.Disc(-.382f,.221f,-.064f,.064f,.083f,.017f,0x492536);
            cans.Box(-.383f,.224f,-.084f,.029f,.064f,.009f,0xFFC97A);
            cans.Bake(monitor,"Studio headphones");
            float tip=level==2?864:901;
            // 최고 레벨 콘솔에서는 손이 더 오른쪽에 놓인다. 마지막 페이더는 항상 해당 원화의 손끝과 일치시킨다.
            int d=level==2?0:37;
            Print(parent,"Hand",new Vector3(0,0,SleeveZ),
                (840,901+d,926+d),(844,886+d,931+d),(851,880+d,939+d),(861,871+d,952+d),
                (868,863+d,994+d),(874,864+d,1017+d),(882,900+d/2,1062),(897,931+d/2,1076),
                (914,948+d/2,1061),(939,973+d/2,1030));
            float fingerX=Spine+(tip-1236)*Pixel;
            var rail=new Furnishing();
            int count=level==3?15:8;
            const float pitch=.178f;
            float bank=fingerX+pitch*(level==3?1.0f:-1.5f);
            float span=pitch*count+.136f;
            rail.Box(bank,1.204f,.07f,span,.437f,1.103f,Dark);
            rail.Box(bank,1.216f,-.49f,span-.074f,.388f,.045f,0x4D3537);
            for(int i=0;i<count;++i)
            {
                int n=i-(level==3?6:5);
                float x=fingerX+n*pitch;
                rail.Box(x,1.179f,-.532f,.041f,.233f,.035f,Ink);
                rail.Box(x,1.35f,-.533f,.086f,.041f,.027f,i%3==2?0xE76D46:Trim);
                if(n!=0)rail.Box(x,1.181f+.067f*Mathf.Sin(i*2.4f),-.56f,.093f,.057f,.044f,0xFCEBBF);
            }
            rail.Bake(room,"Recording.Controls");
            var cap=new Furnishing();
            cap.Box(fingerX,HeadY+(728-(871+d*.12f))*Pixel,-.568f,.095f,.064f,.057f,0xFFF1CB);
            cap.Bake(parent,"Fader");
        }

    }
}
