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
        int inspect, savedLayers;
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

            Label("Title","房间换装",22,18,23,200,true);
            Option(panel,"Defaults","恢复初始",274,17,102,34,null,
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
            Label("Surface","桌面",22,602,17,100,true);
            Choices("Table",0,639,3,new[]{"原始木","电竞白","电竞黑"},()=>draft.desk,i=>{draft.desk=i;inspect=0;},37);
            Label("Light","设备灯效",22,686,17,160,true);
            Choices("LED",0,723,4,new[]{"关闭","冰蓝","暖橙","渐变"},()=>draft.lighting,i=>draft.lighting=i,36);
            Rule(777);
            Option(panel,"DiscardGear","取消",20,790,120,39,null,()=>EndWardrobe(false));
            Option(panel,"SaveGear","保存搭配",148,790,230,39,()=>true,()=>EndWardrobe(true),16);

            var angles=MakeRect("Inspect",dressing);
            Place(angles,new Vector2(.5f,0),new Vector2(.5f,0),new Vector2(-210,28),new Vector2(407,54));
            Skin(angles,bg,23).raycastTarget=true;
            var views=new[]{"全景","显示器","键盘","鼠标","耳机"};
            for(int i=0;i<views.Length;i++){
                int choice=i;
                Option(angles,"Inspect"+i,views[i],8+79*i,8,75,38,()=>inspect==choice,
                    ()=>{inspect=choice;RefreshWardrobe();},14);
            }
            dressing.gameObject.SetActive(false);
            open.onClick.AddListener(()=>{
                ClosePopups();
                draft=wardrobe.Saved.Copy();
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
            switch(inspect){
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
