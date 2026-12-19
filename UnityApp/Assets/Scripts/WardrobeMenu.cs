using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace WhaleFocus
{
    public partial class HudView
    {
        RectTransform dressing;
        DeskWardrobe wardrobe;
        Camera dressingCamera;
        Vector3 savedEye;
        Quaternion savedTurn;
        float savedFov,previewAspect;
        RoomOutfit draft;
        int inspect, savedLayers, decorSection;
        bool decorPage;
        const int WallView=10,CatView=11,ClockView=12,SpeakerView=13,SurroundView=14;
        readonly List<Action> repaintGear = new List<Action>();
        bool Dressing => dressing && dressing.gameObject.activeSelf;

        void BuildWardrobe(SceneFactory.Built scene,RectTransform strip,Font font)
        {
            wardrobe=scene.root.GetComponentInChildren<DeskWardrobe>();
            if(!wardrobe || !scene.camera)return;
            dressingCamera=scene.camera;
            strip.sizeDelta=new Vector2(766,54);
            var open=MakeButton(strip,"Wardrobe",font,681,8,78,38,UiTheme.Track,null,out var title,14);
            title.text="换装";
            dressing=MakeRect("Room wardrobe",transform);
            Fill(dressing);
            var block=dressing.gameObject.AddComponent<Image>();
            block.color=Color.clear;
            block.raycastTarget=true;
            var panel=MakeRect("Equipment",dressing);
            Place(panel,new Vector2(1,.5f),new Vector2(1,.5f),new Vector2(-22,0),new Vector2(398,842));
            var bg=UiTheme.CardBg;bg.a=.97f;
            Skin(panel,bg,24).raycastTarget=true;
            Text Label(string id,string text,float x,float y,int size,float w=226,bool bold=false){
                var t=At(MakeLabel(id,panel,font,size,UiTheme.Body,TextAnchor.MiddleLeft),x,y,w,30);
                t.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;t.text=text;return t;
            }
            void Rule(int y){
                At(MakeImage("Divider",panel,null,UiTheme.Hairline),20,y,358,1);
            }
            Button Option(RectTransform host,string id,string text,float x,float y,float w,float h,
                Func<bool> selected,Action pressed,int size=15,Func<bool> available=null)
            {
                var b=MakeButton(host,id,font,x,y,w,h,UiTheme.Track,UiTheme.CardEdge,out var caption,size);
                b.navigation=new Navigation{mode=Navigation.Mode.None};
                caption.text=text;
                var surface=(Image)b.targetGraphic;
                var border=b.transform.Find("Edge").GetComponent<Image>();
                repaintGear.Add(()=>{
                    bool show=available==null||available();
                    b.gameObject.SetActive(show);
                    if(!show)return;
                    bool on=selected!=null && selected();
                    surface.color=on?UiTheme.Ice:UiTheme.Track;
                    border.color=on?Color.clear:UiTheme.CardEdge;
                    caption.color=on?UiTheme.OnColor(UiTheme.Ice):UiTheme.Body;
                    caption.fontStyle=on?FontStyle.Bold:FontStyle.Normal;
                });
                b.onClick.AddListener(()=>pressed());
                return b;
            }
            void Preview(int category){
                wardrobe.Preview(draft);
                if(inspect!=0 && category>0)inspect=category;
                RefreshWardrobe();
            }
            void Choices(string id,int category,int y,int columns,string[] labels,Func<int> get,Action<int> set,int rowHeight=39){
                float w=(358-(columns-1)*7f)/columns;
                for(int i=0;i<labels.Length;i++){
                    int choice=i;
                    Option(panel,id+i,labels[i],20+i%columns*(w+7),y+i/columns*(rowHeight+7),w,rowHeight,
                        ()=>get()==choice,()=>{set(choice);Preview(category);},labels[i].Length>15?12:columns>2?14:15);
                }
            }
            void Section(string name,string text,int category,int y,Func<bool> white,Action<bool> color,Func<bool> stock=null,Action reset=null){
                Label(name,text,22,y,17,146,true);
                if(stock!=null) Option(panel,name+"Stock","原装",188,y,60,29,stock,
                    ()=>{reset();Preview(category);},13);
                for(int i=0;i<2;i++){
                    bool light=i==1;
                    Option(panel,name+(light?"White":"Black"),light?"白色":"黑色",254+i*64,y,60,29,
                        ()=>white()==light,()=>{color(light);Preview(category);},13,()=>stock==null||!stock());
                }
            }

            var host=panel;
            var devices=MakeRect("Devices",host);
            var decor=MakeRect("Decor",host);
            Fill(devices);Fill(decor);
            void SwitchPage(bool room){
                decorPage=room;inspect=room?5+decorSection:0;
                RefreshWardrobe();
            }
            Option(host,"GearTab","桌面设备",20,15,109,39,()=>!decorPage,()=>SwitchPage(false),16);
            Option(host,"DecorTab","房间布置",137,15,109,39,()=>decorPage,()=>SwitchPage(true),16);
            repaintGear.Add(()=>{
                devices.gameObject.SetActive(!decorPage);
                decor.gameObject.SetActive(decorPage);
            });
            panel=decor;
            Rule(68);
            string[] groups={"休息角","窗边","桌面","唱片柜","专属","墙面"};
            int[] order={5,2,0,1,3,4};
            for(int i=0;i<groups.Length;i++){
                int k=order[i];
                Option(decor,"Area"+k,groups[k],20+60.5f*i,84,55.5f,39,()=>decorSection==k,()=>{
                    decorSection=k;inspect=5+k;RefreshWardrobe();
                },13);
            }
            void Area(int k){
                panel=MakeRect("Zone"+k,decor);Fill(panel);
                var zone=panel;
                repaintGear.Add(()=>zone.gameObject.SetActive(decorSection==k));
            }
            void Heading(string text,int y)=>Label("Heading",text,22,y,17,354,true);
            void Hint(string text,int y)=>Label("Hint",text,22,y,14,356);
            void Toggle(string id,string text,int y,Func<bool> on,Action<bool> set,int category=0){
                Label(id+"Label",text,22,y+2,16,208);
                for(int i=0;i<2;i++){
                    bool yes=i==0;
                    Option(panel,id+i,yes?"开启":"关闭",233+i*75,y,69,35,()=>on()==yes,
                        ()=>{set(yes);Preview(category);},14);
                }
            }
            Area(0);
            Heading("懒人沙发",148);
            Choices("Seat",0,185,4,new[]{"深海蓝","陶土橙","雾紫","收起"},()=>draft.seat,i=>draft.seat=i);
            Heading("圆毯",248);
            Choices("Rug",0,285,3,new[]{"暖砂","靛蓝","收起"},()=>draft.rug,i=>draft.rug=i);
            Heading("搭毯",348);
            Choices("Throw",0,385,3,new[]{"焦糖","湖蓝","收起"},()=>draft.blanket,i=>draft.blanket=i);
            Hint("搭毯会随沙发一起收起。",431);
            Toggle("Novels","地上的书",478,()=>!draft.noNovels,v=>draft.noNovels=!v);
            Rule(540);
            Heading("柜后的猫窝",558);
            Choices("Cat",CatView,597,4,new[]{"橘猫","奶牛猫","奶油猫","收起"},()=>draft.cat,i=>draft.cat=i);
            Hint("每完成一个番茄，猫咪会伸个懒腰。",653);
            Option(panel,"FindCat","近看猫咪",20,707,172,39,()=>inspect==CatView,()=>{inspect=CatView;RefreshWardrobe();});
            Option(panel,"FindSeat","看休息角",205,707,172,39,()=>inspect==5,()=>{inspect=5;RefreshWardrobe();});

            Area(1);
            Heading("窗帘",148);
            Choices("Curtain",0,185,3,new[]{"白纱","原装","收起"},()=>draft.curtain,i=>draft.curtain=i);
            Heading("玻璃风铃",248);
            Choices("Bell",0,285,3,new[]{"晴蓝","琥珀","收起"},()=>draft.chime,i=>draft.chime=i);
            Rule(351);
            Toggle("Vines","悬挂绿萝",380,()=>!draft.noVines,v=>draft.noVines=!v);
            Toggle("Rosettes","窗台多肉",443,()=>!draft.noSucculents,v=>draft.noSucculents=!v);
            Toggle("Drops","玻璃雨滴",506,()=>!draft.noRain,v=>draft.noRain=!v);
            Hint("绿萝和风铃随风轻摆，雨天玻璃上会有水珠。",575);
            Hint("关闭雨滴后，窗外依然会随天气变化。",609);

            Area(2);
            Choices("DeskSet",0,145,3,new[]{"精简","阅读","完整"},()=>draft.deskSet,i=>draft.ChooseDesk(i));
            Toggle("Time","电子时钟",202,()=>!draft.noClock,v=>draft.noClock=!v);
            Toggle("Date","翻页日历",249,()=>!draft.noCalendar,v=>draft.noCalendar=!v);
            Toggle("Note","待办便签",296,()=>!draft.noNote,v=>draft.noNote=!v);
            Hint("便签显示第一条未完成的待办。",336);
            Toggle("Doll","角色小摆件",374,()=>!draft.noFigure,v=>draft.noFigure=!v);
            Heading("手机",418);
            Choices("Phone",0,451,3,new[]{"偶尔亮屏","熄屏","收起"},()=>draft.phone,i=>draft.phone=i);
            Heading("杯垫",500);
            Choices("Coaster",0,532,3,new[]{"原装","软木","收起"},()=>draft.coaster,i=>draft.coaster=i);
            Rule(583);
            Toggle("Snapshot","桌面拍立得",596,()=>!draft.noSnapshot,v=>draft.noSnapshot=!v);
            var feedback=Label("PhotoHint","",22,694,14,357);
            Option(panel,"AddPhoto","选择照片",20,648,173,37,null,()=>{
                if(RoomPhoto.Pick(out var image,out var info)){
                    draft.photo=image;draft.noSnapshot=false;Preview(0);
                }
                feedback.text=info;
            });
            Option(panel,"ResetPhoto","恢复风景",204,648,173,37,null,()=>{
                draft.photo=null;feedback.text="";Preview(0);
            });
            Hint("两处相框共用照片，仅在本机保存方形缩略图。",728);
            repaintGear.Add(()=>{
                if(string.IsNullOrEmpty(draft.photo) && feedback.text=="照片已预览，保存后生效")feedback.text="";
            });

            Area(3);
            Toggle("Deck","黑胶唱片机",149,()=>!draft.noDeck,v=>draft.noDeck=!v);
            Toggle("Albums","收藏唱片",208,()=>!draft.noAlbums,v=>draft.noAlbums=!v);
            Toggle("Speaker","复古音箱",267,()=>!draft.noSpeakers,v=>draft.noSpeakers=!v);
            Heading("氛围灯",329);
            Choices("Glow",0,367,3,new[]{"纸灯","木格灯","收起"},()=>draft.glow,i=>draft.glow=i);
            Heading("相框",426);
            Choices("Frame",0,463,3,new[]{"胡桃木","象牙白","收起"},()=>draft.frame,i=>draft.frame=i);
            Hint("在「桌面」里更换照片。",512);
            Rule(567);
            Toggle("Background","后台音乐联动",592,()=>draft.desktopSync,v=>draft.desktopSync=v);
            Hint("保存开启后，收起音乐面板也能联动黑胶与音箱。",645);
            Hint("仅读取播放状态和系统输出音量，不录音。",678);
            Hint("房间自带的环境音始终可以联动。",711);

            Area(4);
            Heading("角色装饰",147);
            var labels=new string[10];labels[0]="跟随人物";labels[9]="全部收起";
            Array.Copy(CastModel.Labels,0,labels,1,8);
            Choices("Theme",0,185,2,labels,()=>draft.theme,i=>draft.theme=i,36);
            var selected=Label("Selected","",22,418,16,356,true);
            Rule(462);
            Toggle("First","",486,()=>!draft.hideFirst,v=>draft.hideFirst=!v,5);
            Toggle("Second","",548,()=>!draft.hideSecond,v=>draft.hideSecond=!v,9);
            Toggle("Third","",610,()=>!draft.hideThird,v=>draft.hideThird=!v,9);
            var first=panel.Find("FirstLabel").GetComponent<Text>();
            var second=panel.Find("SecondLabel").GetComponent<Text>();
            var third=panel.Find("ThirdLabel").GetComponent<Text>();
            repaintGear.Add(()=>{
                int n=draft.theme==0?wardrobe.Life.Cast:draft.theme-1;
                selected.text=n==8?"角色装饰已收起":(draft.theme==0?"正在跟随  ":"已固定  ")+CastModel.Labels[n];
                var descriptions=n==8?null:RoomLife.Themes[n];
                first.text=descriptions?[0]??"沙发摆件";
                second.text=descriptions?[1]??"左侧摆件";
                third.text=descriptions?[2]??"右侧摆件";
            });
            Choices("Stage",9,664,2,new[]{"放在墙架上","放到边桌上"},()=>draft.sideTable?1:0,i=>draft.sideTable=i==1);
            Option(panel,"ViewCushion","看沙发",20,718,173,37,()=>inspect==5,()=>{inspect=5;RefreshWardrobe();});
            Option(panel,"ViewItems","看摆件",204,718,173,37,()=>inspect==9,()=>{inspect=9;RefreshWardrobe();});

            Area(5);
            Heading("显示器上方的挂画",148);
            Choices("Print",WallView,185,3,new[]{"深海鲸游","月下山湖","收起"},()=>draft.wallArt,i=>draft.wallArt=i);
            Hint("两幅画分别挂在书桌和休息角上方，可对调位置。",236);
            Toggle("Strip","墙架暖光",288,()=>!draft.noShelfLight,v=>draft.noShelfLight=!v,WallView);
            Rule(354);
            Heading("窗边挂钟",381);
            Choices("Dial",ClockView,421,3,new[]{"象牙白","午夜蓝","收起"},()=>draft.wallClock,i=>draft.wallClock=i);
            Hint("挂钟跟随电脑时间。",472);
            Toggle("Moons","月相挂饰",527,()=>!draft.noMoons,v=>draft.noMoons=!v,ClockView);
            Rule(596);
            Hint("在「专属」里可以选择墙架上展示的角色摆件。",630);
            Option(panel,"LeftWall","看书桌墙",20,707,173,39,()=>inspect==WallView,()=>{inspect=WallView;RefreshWardrobe();});
            Option(panel,"RightWall","看猫窝墙",204,707,173,39,()=>inspect==ClockView,()=>{inspect=ClockView;RefreshWardrobe();});
            panel=devices;
            Option(host,"Defaults","恢复初始",274,17,102,34,null,
                ()=>{draft=new RoomOutfit();inspect=0;Preview(0);},14);
            Rule(68);
            Section("Display","显示器",1,81,()=>draft.whiteDisplay,v=>draft.whiteDisplay=v);
            Choices("Screen",1,121,2,new[]{"49″  Odyssey G9","57″  Neo G9","30″  21∶9 宽屏","27″  Odyssey G7"},
                ()=>draft.display,i=>draft.display=i);
            Rule(222);
            Section("Keyboard","键盘",2,236,()=>draft.whiteKeys,v=>draft.whiteKeys=v,()=>draft.keyboard==0,()=>draft.keyboard=0);
            Choices("Keys",2,276,2,new[]{"MX 10.1  无线","MX 8.3  无线","MX 9.0  有线","MX 6.0  有线"},
                ()=>draft.keyboard-1,i=>draft.keyboard=i+1);
            Rule(377);
            Section("Mouse","鼠标",3,390,()=>draft.whiteMouse,v=>draft.whiteMouse=v,()=>draft.mouse==0,()=>draft.mouse=0);
            Choices("Pointer",3,430,2,new[]{"毒蝰 V3 Pro","罗技 G PRO X Superlight 2"},()=>draft.mouse-1,i=>draft.mouse=i+1);
            Rule(484);
            Section("Headphones","耳机",4,497,()=>draft.whitePhones,v=>draft.whitePhones=v,
                ()=>draft.headphones==0,()=>draft.headphones=0);
            Choices("Phones",4,537,3,new[]{"ROG 电竞","拜亚动力","索尼头戴"},()=>draft.headphones-1,i=>draft.headphones=i+1);
            Rule(591);
            void DeviceRow(string id,string title,int y,string[] labels,Func<int> get,Action<int> set)
            {
                Label(id+"Label",title,22,y+4,16,96,true);
                float width=(262-6*(labels.Length-1))/(float)labels.Length;
                for(int i=0;i<labels.Length;i++){
                    int item=i;
                    Option(panel,id+i,labels[i],116+(width+6)*i,y,width,38,
                        ()=>get()==item,()=>{set(item);Preview(0);},14);
                }
            }
            DeviceRow("Surround","7.1 音响",607,new[]{"石墨黑","暖白","收起"},()=>draft.surround,i=>{
                draft.surround=i;
                if(inspect!=0 && inspect!=SurroundView)inspect=SpeakerView;
            });
            DeviceRow("Table","桌面",662,new[]{"原始木","电竞白","电竞黑"},()=>draft.desk,i=>{draft.desk=i;inspect=0;});
            DeviceRow("LED","设备灯效",717,new[]{"关闭","冰蓝","暖橙","渐变"},()=>draft.lighting,i=>draft.lighting=i);
            panel=host;
            Rule(777);
            Option(panel,"DiscardGear","取消",20,790,120,39,null,()=>EndWardrobe(false));
            Option(panel,"SaveGear","保存搭配",148,790,230,39,()=>true,()=>EndWardrobe(true),16);

            var angles=MakeRect("Inspect",dressing);
            Place(angles,new Vector2(.5f,0),new Vector2(.5f,0),new Vector2(-210,28),new Vector2(502,54));
            Skin(angles,bg,23).raycastTarget=true;
            var views=new[]{"全景","显示器","键盘","鼠标","耳机","前置","环绕"};
            int[] anglesByIndex={0,1,2,3,4,SpeakerView,SurroundView};
            for(int i=0;i<views.Length;i++){
                int choice=anglesByIndex[i];
                Option(angles,"Inspect"+i,views[i],8+70*i,8,66,38,()=>inspect==choice,
                    ()=>{inspect=choice;RefreshWardrobe();},14);
            }
            var roomViews=MakeRect("Room angles",dressing);
            Place(roomViews,new Vector2(.5f,0),new Vector2(.5f,0),new Vector2(-210,28),new Vector2(296,54));
            Skin(roomViews,bg,23).raycastTarget=true;
            Option(roomViews,"Panorama","全景",8,8,136,38,()=>inspect==0,()=>{inspect=0;RefreshWardrobe();});
            Option(roomViews,"Closer","布置近景",151,8,137,38,()=>inspect!=0,()=>{inspect=5+decorSection;RefreshWardrobe();});
            repaintGear.Add(()=>{
                angles.gameObject.SetActive(!decorPage);roomViews.gameObject.SetActive(decorPage);
            });
            dressing.gameObject.SetActive(false);
            open.onClick.AddListener(()=>{
                ClosePopups();
                draft=wardrobe.Saved.Copy();
                decorPage=false;decorSection=5;feedback.text="";
                inspect=0;
                savedEye=dressingCamera.transform.position;
                savedTurn=dressingCamera.transform.rotation;
                savedFov=dressingCamera.fieldOfView;
                savedLayers=dressingCamera.cullingMask;
                dressing.SetAsLastSibling();
                dressing.gameObject.SetActive(true);
                SetRoomVisibility(0);
                RefreshWardrobe();
            });
        }

        void RefreshWardrobe()
        {
            foreach(var refresh in repaintGear)refresh();
            headphoneParts=wardrobe.Headset.GetComponentsInChildren<Renderer>();
            FrameEquipment();
        }

        void FrameEquipment()
        {
            var view=dressingCamera;
            previewAspect=view.aspect;
            view.ResetProjectionMatrix();
            // Hands or hair can pass directly in front of a product during focus.
            // Hide only those layers in close-ups and keep the animation running.
            view.cullingMask=inspect==0?savedLayers:savedLayers & ~((1<<SceneFactory.CharacterLayer)|(1<<SceneFactory.EyeLayer));
            var origin=wardrobe.transform.position;
            void Look(Vector3 eye,Vector3 point,float fov){
                view.transform.position=origin+eye;
                view.transform.LookAt(origin+point);
                view.fieldOfView=fov;
            }
            if(inspect>=5 && inspect!=7 && inspect!=SpeakerView)origin=Vector3.zero;
            switch(inspect){
                case SpeakerView:
                    Look(new Vector3(-.835f,2.11f,.868f),new Vector3(-1.71f,.963f,1.649f),51);
                    break;
                case SurroundView:
                    Look(new Vector3(2.828f,2.68f,-2.523f),new Vector3(-.024f,.565f,.997f),62);
                    break;
                case 5:
                    Look(RoomLife.Nook+new Vector3(-1.52f,1.172f,-.68f),RoomLife.Nook+Vector3.up*.368f,58);
                    break;
                case 6:
                    Look(new Vector3(-.15f,1.395f,.084f),new Vector3(.893f,1.55f,2.91f),55);
                    break;
                case 7:
                    Look(new Vector3(-1.966f,1.36f,.174f),new Vector3(-1.686f,.809f,1.003f),52);
                    break;
                case 8:
                    Look(new Vector3(.828f,1.157f,1.27f),new Vector3(1.921f,.457f,2.675f),39);
                    break;
                case 9:
                    if(draft.sideTable)
                        Look(new Vector3(-.275f,1.127f,1.633f),new Vector3(.39f,.853f,2.47f),39);
                    else
                        Look(new Vector3(-1.61f,1.602f,2.037f),new Vector3(-1.57f,1.608f,2.936f),33);
                    break;
                case WallView:
                    Look(new Vector3(-1.884f,1.573f,1.705f),new Vector3(-1.52f,1.53f,3.012f),54);
                    break;
                case ClockView:
                    Look(new Vector3(1.838f,1.591f,2.121f),new Vector3(3.44f,1.475f,2.082f),54);
                    break;
                case CatView:
                    Look(RoomLife.CatSpot+new Vector3(-1.22f,.458f,-.28f),RoomLife.CatSpot+Vector3.up*.072f,32);
                    break;
                case 1:
                    var display=DeskDisplay.Screen.transform;
                    var center=display.position-origin;
                    Look(center+display.rotation*new Vector3(.38f,.23f,1.25f),center+Vector3.down*.048f,
                        draft.display==1?54:draft.display==0?47:38);
                    break;
                case 2:
                    var k=SceneFactory.KeyboardCaseCenter;
                    Look(k+new Vector3(.26f,.46f,-.24f),k-Vector3.up*.005f,44);
                    break;
                case 3:
                    var m=SceneFactory.MouseDeskPos;
                    Look(m+new Vector3(-.067f,.174f,-.131f),m+Vector3.up*.017f,43);
                    break;
                case 4:
                    var h=new Vector3(-1.11f,.857f,.669f);
                    Look(h+new Vector3(-.425f,.132f,-.098f),h,42);
                    break;
                default:
                    view.transform.SetPositionAndRotation(savedEye,savedTurn);
                    view.fieldOfView=savedFov;
                    break;
            }
            // Shift the optical centre into the open space beside the inspector.
            float fraction=420f/Mathf.Max(1,((RectTransform)dressing).rect.width);
            var projection=view.projectionMatrix;
            float scale=inspect==0?1-fraction:Mathf.Min(1,view.aspect/(16f/9f));
            projection.m00*=scale;projection.m11*=scale;
            projection.m02+=fraction;projection.m12-=.055f;
            view.projectionMatrix=projection;
        }

        void EndWardrobe(bool save)
        {
            if(!Dressing)return;
            if(save && !wardrobe.Commit()){ShowNotice("保存失败，请检查可用空间");return;}
            if(!save)wardrobe.Preview(wardrobe.Saved);
            headphoneParts=wardrobe.Headset.GetComponentsInChildren<Renderer>();
            dressingCamera.ResetProjectionMatrix();
            dressingCamera.cullingMask=savedLayers;
            dressingCamera.transform.SetPositionAndRotation(savedEye,savedTurn);
            dressingCamera.fieldOfView=savedFov;
            var framing=dressingCamera.GetComponent<RoomFraming>();
            if(framing && savedEye==SceneFactory.IdleCamPos)framing.Fit(dressingCamera);
            dressing.gameObject.SetActive(false);
            stillFor=0;
            SetRoomVisibility(1);
            if(save)ShowNotice("房间搭配已保存");
        }
    }
}
