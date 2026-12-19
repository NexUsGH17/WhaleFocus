using UnityEngine;
using UnityEngine.UI;
using V=UnityEngine.Vector3;
using System;
using System.Globalization;

namespace WhaleFocus
{
    public sealed partial class RoomLife
    {
        Transform clockFace,notePad,calendar,phone,phoneLight,snapshot,saucer,woodRim;
        Text digits,memo,bookDate,weekDay,screenTime;
        float checkDesk,phoneTimer=16f;
        string lastTask,photoKey;
        int minute=-1,date;
        Material picture;
        Texture2D thumbnail;

        static Text PrintOn(Transform root,V p,float width,float height,int rgb,int size)
        {
            var panel=new GameObject("Print",typeof(RectTransform),typeof(Canvas));
            var rect=(RectTransform)panel.transform;
            rect.SetParent(root,false);
            rect.localPosition=p;
            rect.sizeDelta=new Vector2(width,height)*2000;
            rect.localScale=V.one*.0005f;
            panel.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
            var text=new GameObject("Ink",typeof(RectTransform),typeof(Text)).GetComponent<Text>();
            var r=text.rectTransform;r.SetParent(rect,false);
            r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.sizeDelta=Vector2.zero;
            text.font=HudView.UiFont();text.fontSize=size;text.fontStyle=FontStyle.Bold;
            text.supportRichText=false;text.raycastTarget=false;
            text.alignment=TextAnchor.MiddleCenter;text.color=RoomPaletteMesh.ColorOf(rgb);
            text.resizeTextForBestFit=true;text.resizeTextMinSize=12;text.resizeTextMaxSize=size;
            return text;
        }

        void Worktop()
        {
            var m=New();
            m.Puff(Up(.035f),P(.157f,.069f,.054f),oak,.32f);
            m.Puff(P(0,.035f,-.026f),P(.146f,.058f,.008f),night,.35f);
            clockFace=m.Draw(desk,"Desk clock",P(-2.117f,.875f,1.04f),-5);
            Shadow(clockFace,V.zero,.245f,.106f);
            digits=PrintOn(clockFace,P(0,.036f,-.031f),.135f,.054f,0xffdc94,86);

            m=New();
            m.Box(Up(.005f),P(.121f,.01f,.056f),oak);
            m.Box(Up(.057f),P(.115f,.106f,.004f),0xffda80);
            m.Box(P(0,.109f,0),P(.034f,.015f,.008f),rose,P(0,0,-6));
            for(int k=0;k<3;k++)m.Box(P(0,.027f+.023f*k,-.0023f),P(.091f,.00092f,.0004f),0xe4b26c);
            notePad=m.Draw(desk,"Next task",P(-1.758f,.75f,1.171f),9);
            Shadow(notePad,V.zero,.19f,.099f);
            memo=PrintOn(notePad,P(0,.056f,-.0033f),.099f,.078f,0x59383b,42);

            m=New();
            m.Box(Up(.004f),P(.114f,.008f,.062f),walnut);
            m.Box(Up(.048f),P(.106f,.081f,.009f),ivory);
            m.Box(P(0,.078f,-.0046f),P(.106f,.023f,.002f),0xd45946);
            for(int j=-1;j<=1;j++)m.Hoop(P(j*.032f,.088f,0),.008f,.0016f,gold,P(0,0,90),16);
            calendar=m.Draw(desk,"Flip calendar",P(-1.322f,.75f,.65f),42);
            Shadow(calendar,V.zero,.21f,.109f);
            bookDate=PrintOn(calendar,P(0,.038f,-.0055f),.099f,.054f,night,64);
            weekDay=PrintOn(calendar,P(0,.076f,-.006f),.09f,.02f,ivory,30);

            m=New();
            m.Puff(Up(.005f),P(.077f,.01f,.149f),slate,.23f);
            m.Puff(Up(.01f),P(.073f,.003f,.145f),night,.25f);
            m.Box(P(-.039f,.005f,.023f),P(.002f,.004f,.032f),gold);
            phone=m.Draw(desk,"Phone",P(-1.632f,.75f,.907f),-4);
            m=New();
            m.Puff(V.zero,P(.069f,.139f,.002f),0x396080,.27f);
            m.Puff(P(0,.062f,-.001f),P(.022f,.005f,.002f),night,.6f);
            m.Puff(P(0,-.026f,-.001f),P(.055f,.018f,.002f),0x94d6dc,.52f);
            m.Box(P(0,-.063f,-.001f),P(.022f,.001f,.001f),ivory);
            Shadow(phone,V.zero,.139f,.237f);
            phoneLight=m.Draw(phone,"Wake screen",Up(.012f),mat:paint.Bright());
            phoneLight.localRotation=Quaternion.Euler(90,0,0);
            screenTime=PrintOn(phoneLight,P(0,.032f,-.0015f),.064f,.034f,ivory,46);

            saucer=desk.Find("Saucer");
            m=New();m.Disk(Up(.0024f),.058f,.0048f,oak);
            m.Hoop(Up(.005f),.053f,.0014f,gold);
            woodRim=m.Draw(desk,"Cork mat",P(-1.609f,.75f,1.128f));

            picture=paint.Own(new Material(Shader.Find("Standard")){name="Keepsake"});
            picture.EnableKeyword("_EMISSION");picture.SetFloat("_Glossiness",.05f);
            picture.SetColor("_EmissionColor",Color.white*.34f);
            snapshot=Portrait(desk,P(-1.757f,.75f,.951f),13,ivory,.094f);
        }

        Transform Portrait(Transform parent,V pos,float yaw,int border,float w)
        {
            var m=New();
            m.Box(Up(.63f*w),P(w,1.21f*w,.05f*w),border);
            m.Box(Up(.035f*w),P(.82f*w,.07f*w,.45f*w),oak);
            m.Rod(P(0,.6f*w,0),P(0,.03f*w,.23f*w),.036f*w,walnut);
            var frame=m.Draw(parent,"Keepsake",pos,yaw);
            Shadow(frame,V.zero,w*1.73f,w*.86f);
            var img=Node(frame,"Photo",P(0,.713f*w,-.028f*w));
            img.gameObject.AddComponent<MeshFilter>().sharedMesh=paint.Own(WindowSky.QuadMesh(Vector2.one*w*.86f,Color.white));
            img.gameObject.AddComponent<MeshRenderer>().sharedMaterial=picture;
            return frame;
        }

        void DeskStyle(RoomOutfit o)
        {
            if(!clockFace)Worktop();
            Visible(desk.Find("Extras"),o.deskSet==2);
            Visible(desk.Find("Pens"),o.deskSet!=0);
            Visible(desk.Find("Cactus"),o.deskSet!=0);
            Visible(desk.Find("Reading stack/ForeBooks"),o.deskSet!=0);
            Visible(desk.Find("Reading stack/Bookmark"),o.deskSet!=0);
            Visible(desk.Find("Books shadow"),o.deskSet!=0);
            Visible(clockFace,!o.noClock);Visible(notePad,!o.noNote);Visible(calendar,!o.noCalendar);
            Visible(saucer,o.coaster==0);Visible(woodRim,o.coaster==1);
            Visible(phone,o.phone!=2);Visible(snapshot,!o.noSnapshot);
            if(photoKey!=o.photo || !picture.mainTexture){
                ReleaseDetails();
                photoKey=o.photo;
                thumbnail=RoomPhoto.Decode(photoKey);
                var tex=thumbnail?thumbnail:Resources.Load<Texture2D>("Sky/sunset_orange");
                picture.mainTexture=tex;picture.SetTexture("_EmissionMap",tex);
                float ratio=Mathf.Min(1,(float)tex.height/tex.width);
                picture.mainTextureScale=new Vector2(ratio,1);
                picture.mainTextureOffset=new Vector2((1-ratio)*.5f,0);
            }
            checkDesk=0;
            DeskMotion(0);
        }
        void ReleaseDetails(){if(thumbnail)WindowSky.Release(thumbnail);thumbnail=null;}
        void DeskMotion(float dt)
        {
            phoneTimer=(phoneTimer+dt)%49;
            Visible(phoneLight,style.phone==0 && phoneTimer<4.2f);
            if((checkDesk-=dt)>0)return;
            checkDesk=.5f;
            var now=DateTime.Now;
            UpdateHands(now);
            if(minute!=now.Hour*60+now.Minute){
                minute=now.Hour*60+now.Minute;
                digits.text=screenTime.text=now.ToString("HH:mm",CultureInfo.InvariantCulture);
            }
            if(date!=now.DayOfYear){
                date=now.DayOfYear;
                bookDate.text=now.ToString("MM/dd",CultureInfo.InvariantCulture);
                weekDay.text="星期"+"日一二三四五六"[(int)now.DayOfWeek];
            }
            var data=app.store.Data;
            string s=data.quickTask;
            foreach(var t in data.todos)if(!t.done && !string.IsNullOrWhiteSpace(t.text)){s=t.text;break;}
            if(string.IsNullOrWhiteSpace(s))s="记得喝水";
            if(s==lastTask)return;
            lastTask=s;
            s=s.Trim().Replace('\n',' ').Replace('\r',' ');
            var stops=StringInfo.ParseCombiningCharacters(s);
            memo.text=stops.Length>16?s.Substring(0,stops[15])+"…":s;
        }
    }
}
