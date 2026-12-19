using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace WhaleFocus
{
    public sealed partial class RoomLife
    {
        HudView hud;
        AmbientSound sound;
        Transform cabinet,vinyl,shadeTrim;
        readonly Transform[] caps=new Transform[2],frames=new Transform[2];
        float speed,cone;

        void FurnishCabinet()
        {
            cabinet=room.Find("Listening corner");
            if(!cabinet)return;
            if(sound)sound.roomManaged=true;
            int n=0;
            foreach(Transform child in cabinet)if(child.name=="Dust cap")caps[n++]=child;
            vinyl=cabinet.Find("Record");
            var m=New();
            for(int i=0;i<13;i++)m.Hoop(Up(.002f),.06f+i*.0078f,.00064f,i%3==1?0x424559:0x2d2e44,seg:80);
            m.Hoop(Up(.0049f),.045f,.0013f,walnut);
            m.Puff(P(-.022f,.005f,.012f),P(.024f,.002f,.021f),rose);
            m.Draw(vinyl,"Pressed grooves");
            var cage=New();
            for(int i=0;i<12;i++){
                float a=Tau*i/12;
                cage.Pipe(t=>{
                    float r=.145f*Sin(.23f+t*2.68f);
                    return P(r*Cos(a),.134f*Cos(.23f+t*2.68f),r*Sin(a));
                },.0038f,walnut,20);
            }
            cage.Hoop(Up(.131f),.033f,.004f,gold);
            shadeTrim=cage.Draw(cabinet,"Lantern ribs",P(.300f,.696f,-.031f));
            for(int i=0;i<2;i++)frames[i]=Portrait(cabinet,P(.106f,.518f,-.12f),40,i==0?oak:ivory,.139f);
        }
        void MusicStyle(RoomOutfit o)
        {
            if(!cabinet)FurnishCabinet();
            if(!cabinet)return;
            foreach(Transform item in cabinet){
                switch(item.name){
                    case "Speaker shell":case "Driver rim":case "Grille":case "Driver":case "Dust cap":
                        Visible(item,!o.noSpeakers);break;
                    case "Platter":case "Record":case "Spindle":case "Bearing":case "Tonearm":case "Plinth":case "Baseplate":
                        Visible(item,!o.noDeck);break;
                    case "Red sleeves":case "Dark sleeves":case "Jackets":case "Labels":
                        Visible(item,!o.noAlbums);break;
                    case "Lamp base":case "Lamp stem":case "Paper lamp":
                        Visible(item,o.glow!=2);break;
                }
            }
            Visible(shadeTrim,o.glow==1);
            Visible(room.Find("Paper halo"),o.glow!=2);
            Visible(room.Find("Paper bounce"),o.glow!=2);
            for(int i=0;i<2;i++)Visible(frames[i],o.frame==i);
        }
        void MusicMotion(float dt)
        {
            if(!cabinet)return;
            bool ambient=sound && sound.Audible;
            bool music=hud && hud.DesktopPlaying;
            speed=MoveTowards(speed,(ambient||music)?200:0,240*dt);
            if(speed>0 && !style.noDeck)vinyl.Rotate(V.up,speed*dt,Space.Self);
            if(style.noSpeakers && style.surround==2)return;
            float peak=Max(music?hud.OutputPeak:0,ambient?sound.Peak():0);
            cone=Max(peak,cone-5.4f*dt);
            float movement=Pow(cone,.58f);
            if(style.surround!=2)PulseSpeakers(movement);
            if(style.noSpeakers)return;
            foreach(var cap in caps){
                var p=cap.localPosition;
                p.z=-.132f-.011f*movement;
                cap.localPosition=p;
            }
        }
    }
}
