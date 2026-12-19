using System;
using UnityEngine;
using UnityEngine.UI;

namespace WhaleFocus
{
    public partial class HudView
    {
        RectTransform appearanceMenu;
        internal void BuildCast(SceneFactory.Built scene,SceneFactory.Config cfg)
        {
            var strip=(RectTransform)transform.Find("RoomControls");
            var font=UiFont();
            BuildWeatherMenu(strip,font);
            BuildMusicMenu(strip,font);
            BindHeadphones(scene);
            BuildWardrobe(scene,strip,font);
            var button=MakeButton(strip,"Appearance",font,413,8,78,38,UiTheme.Track,null,out var caption,14);
            var menu=appearanceMenu=MakeRect("CastMenu",strip);
            At(menu,146,62,352,318);
            var bg=UiTheme.CardBg;bg.a=1;Skin(menu,bg,18).raycastTarget=true;
            var header=At(MakeLabel("Title",menu,font,14,UiTheme.Body,TextAnchor.MiddleCenter),6,7,340,27);
            string current=scene.character.GetComponent<CastModel>().Id;
            var app=scene.app;
            string provider=scene.ai?.CharacterId ?? app.store.Data.providerId;
            const string key="wf.cast.look.v1";
            string pin=PlayerPrefs.GetString(key,"");
            app.AppearancePinned=Array.IndexOf(CastModel.Ids,pin)>=0;
            bool Switch(string id,bool pinned)
            {
                int ix=Array.IndexOf(CastModel.Ids,id);if(ix<0)ix=0;
                id=CastModel.Ids[ix];
                if(id!=current){
                    var old=scene.character;
                    GameObject next=null;
                    try{
                        next=CastModel.Spawn(id,old.transform.parent);
                        next.transform.SetPositionAndRotation(old.transform.position,old.transform.rotation);
                        SceneFactory.BindCast(next,scene.app,cfg);
                    }
                    catch(Exception e){
                        if(next)Destroy(next);
                        UiTheme.SetProvider(current);
                        Debug.LogWarning("[Cast] "+e.Message);ShowNotice("外观加载失败，保留原角色");return false;
                    }
                    scene.character=next;scene.app.characterRoot=next.transform;
                    if(scene.chat)scene.chat.FollowActor(next.transform);
                    old.SetActive(false);Destroy(old);
                    current=id;
                }
                // The palette belongs to the visible cast. Do not reset the conversation
                // or bind a new provider when the user picks a different appearance.
                app.AppearancePinned=pinned;
                UiTheme.SetProvider(current);
                caption.text=introTitle.text=CastModel.Labels[ix];
                header.text=pinned?"角色和主题已固定  ·  聊天服务不变":"角色和主题跟随聊天服务";
                menu.gameObject.SetActive(false);
                return true;
            }
            for(int i=0;i<8;i++){
                int k=i;
                var pick=MakeButton(menu,"Cast"+i,font,12+(i%2)*167,41+(i/2)*45,160,38,UiTheme.Track,null,out var text,15);
                text.text=CastModel.Labels[i];
                pick.onClick.AddListener(()=>{
                    if(!Switch(CastModel.Ids[k],true))return;
                    PlayerPrefs.SetString(key,current);
                    PlayerPrefs.Save();
                });
            }
            var fade=MakeButton(menu,"Immersion",font,12,268,327,36,UiTheme.Track,null,out var fadeLabel,14);
            void DescribeFade()=>fadeLabel.text=immersive?"沉浸模式  开  ·  静止 5 秒后隐藏":"沉浸模式  关  ·  保持面板可见";
            DescribeFade();
            fade.onClick.AddListener(()=>{
                immersive=!immersive;
                PlayerPrefs.SetInt(FadePreference,immersive?1:0);
                PlayerPrefs.Save();
                DescribeFade();
                menu.gameObject.SetActive(false);
            });
            var framing=scene.camera?scene.camera.GetComponent<RoomFraming>():null;
            if(framing){
                var zoom=MakeButton(menu,"Framing",font,194,224,145,36,UiTheme.Track,null,out var zoomLabel,14);
                zoomLabel.text="镜头 · "+framing.Label;
                zoom.onClick.AddListener(()=>{
                    framing.Cycle();zoomLabel.text="镜头 · "+framing.Label;
                    menu.gameObject.SetActive(false);
                });
            }
            var auto=MakeButton(menu,"AutoCast",font,12,224,framing?175:327,36,UiTheme.Track,null,out var label,14);
            label.text="跟随聊天服务切换";
            auto.onClick.AddListener(()=>{
                if(!Switch(provider,false))return;
                PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            });
            button.onClick.AddListener(()=>{
                bool show=!menu.gameObject.activeSelf;ClosePopups();menu.gameObject.SetActive(show);
            });
            menu.gameObject.SetActive(false);
            caption.text="外观";
            Switch(app.AppearancePinned?pin:provider,app.AppearancePinned);
            if(scene.ai)scene.ai.ProviderChanged+=()=>{
                provider=scene.ai.CharacterId;
                if(!app.AppearancePinned)Switch(provider,false);
            };
        }
    }
}
