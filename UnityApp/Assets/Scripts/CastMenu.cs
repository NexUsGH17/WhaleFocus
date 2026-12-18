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
            var button=MakeButton(strip,"Appearance",font,413,8,78,38,UiTheme.Track,null,out var caption,14);
            var menu=appearanceMenu=MakeRect("CastMenu",strip);
            At(menu,146,62,352,318);
            var bg=UiTheme.CardBg;bg.a=1;Skin(menu,bg,18).raycastTarget=true;
            var header=At(MakeLabel("Title",menu,font,14,UiTheme.Body,TextAnchor.MiddleCenter),6,7,340,27);
            header.text="选择外观 · 不改变聊天服务";
            string current=scene.character.GetComponent<CastModel>().Id;
            string provider=scene.app.store.Data.providerId;
            const string key="wf.cast.look.v1";
            string pin=PlayerPrefs.GetString(key,"");
            void Switch(string id,bool save)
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
                        Debug.LogWarning("[Cast] "+e.Message);ShowNotice("外观加载失败，保留原角色");return;
                    }
                    scene.character=next;scene.app.characterRoot=next.transform;
                    if(scene.chat)scene.chat.FollowActor(next.transform);
                    old.SetActive(false);Destroy(old);
                    current=id;
                }
                if(save){pin=id;PlayerPrefs.SetString(key,id);PlayerPrefs.Save();}
                caption.text=CastModel.Labels[ix];
                header.text=(pin==""?"跟随服务":"固定外观")+"  ·  "+caption.text+"  ·  仅切换模型";
                menu.gameObject.SetActive(false);
            }
            for(int i=0;i<8;i++){
                int k=i;
                var pick=MakeButton(menu,"Cast"+i,font,12+(i%2)*167,41+(i/2)*45,160,38,UiTheme.Track,null,out var text,15);
                text.text=CastModel.Labels[i];
                pick.onClick.AddListener(()=>Switch(CastModel.Ids[k],true));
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
            auto.onClick.AddListener(()=>{pin="";PlayerPrefs.DeleteKey(key);PlayerPrefs.Save();Switch(provider,false);});
            button.onClick.AddListener(()=>{
                bool show=!menu.gameObject.activeSelf;ClosePopups();menu.gameObject.SetActive(show);
            });
            menu.gameObject.SetActive(false);
            caption.text="外观";
            Switch(pin==""?provider:pin,false);
            if(scene.ai)scene.ai.ProviderChanged+=()=>{
                provider=scene.ai.CharacterId;
                if(pin=="")Switch(provider,false);
            };
        }
    }
}
