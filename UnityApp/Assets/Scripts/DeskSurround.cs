using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace WhaleFocus
{
    public sealed partial class RoomLife
    {
        // Three desktop speakers, four freestanding satellites and one bass cabinet.
        // This is the room model. It never changes the Windows speaker configuration.
        Transform frontSet, surroundSet, centreChannel, fern;
        Material speakerFinish;
        readonly Transform[] diaphragms=new Transform[8];
        const int driverBlack=0x10121c, carbon=0x262e3d, brassRing=0xc49869;
        static readonly V FaceTilt=P(90,0,0);

        static void SpeakerCone(Shape b,V at,float radius,bool trim)
        {
            V Back(float distance)=>at+V.back*(distance*radius);
            b.Rod(at,Back(.06f),radius,driverBlack,40);
            b.Hoop(Back(.065f),radius*.954f,radius*.047f,trim?brassRing:slate,FaceTilt,40);
            b.Hoop(Back(.064f),radius*.816f,radius*.091f,carbon,FaceTilt,40);
            b.Hoop(Back(.076f),radius*.705f,radius*.036f,driverBlack,FaceTilt,40);
            b.Rod(Back(.062f),Back(.113f),radius*.69f,0x485568,36,radius*.52f);
            b.Hoop(Back(.109f),radius*.53f,radius*.02f,0x667082,FaceTilt,36);
        }

        Transform MonitorBox(Transform parent,string id,bool center=false,bool sub=false)
        {
            var t=Node(parent,id);
            float h=sub?.308f:center?.069f:.183f,w=sub?.278f:center?.246f:.123f;
            float depth=sub?.302f:center?.066f:.116f;
            float y=h*.5f;
            var box=New();
            box.Puff(Up(y),P(w,h,depth),0xf4f5f6,.212f,seg:36);
            box.Draw(t,"Satin enclosure",mat:speakerFinish);
            var b=New();
            var active=New();
            var led=New();
            var face=P(0,y,-depth*.5f);
            b.Puff(face,P(w-.011f,h-.012f,.009f),0x1a1f2a,.23f,seg:32);
            void Driver(float x,float dy,float r,bool move)
            {
                V at=face+P(x,dy,-.0045f);
                SpeakerCone(b,at,r,move);
                (move?active:b).Puff(at+V.back*(.1f*r),P(.91f*r,.91f*r,.36f*r),driverBlack,.91f,seg:22);
                if(move)active.Hoop(at+V.back*(.173f*r),.382f*r,.016f*r,carbon,FaceTilt,28);
            }
            if(center){
                Driver(-.076f,0,.024f,true);
                Driver(.076f,0,.024f,true);
                Driver(0,.004f,.014f,false);
                led.Box(face+P(0,-.017f,-.0051f),P(.023f,.0021f,.0015f),ivory);
                // Mount to the underside of the curved panel, clear of the macro pad.
                for(int side=-1;side<=1;side+=2)
                    b.Box(P(.061f*side,h+.004f,.016f),P(.023f,.022f,.019f),carbon);
            }else if(sub){
                Driver(0,.016f,.115f,true);
                b.Puff(face+P(0,-.113f,-.005f),P(.17f,.021f,.004f),driverBlack,.47f);
                for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2)
                    b.Disk(P(i*.103f,-.009f,j*.11f),.023f,.019f,carbon);
            }else{
                b.Puff(P(0,-.003f,0),P(.108f,.009f,.097f),driverBlack,.41f);
                Driver(0,-.024f,.048f,true);
                Driver(0,.048f,.0213f,false);
                for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2)
                    b.Puff(face+P(.043f*i,.073f*j,-.0043f),V.one*.0033f,slate,seg:8);
                led.Box(face+P(0,-.078f,-.005f),P(.017f,.0026f,.001f),ivory);
            }
            b.Draw(t,"Baffle");
            active.Draw(t,"Diaphragm");
            if(!sub)led.Draw(t,"Status",mat:Equipment.DeviceLight);
            return t;
        }

        void BuildSurround()
        {
            speakerFinish=paint.Own(new Material(paint.fabric){name="Satin speaker finish"});
            speakerFinish.SetFloat("_Glossiness",.33f);
            frontSet=Node(desk,"Desktop audio");
            surroundSet=Node(transform,"Surround stands");
            fern=desk.Find("Desk fern");
            var left=MonitorBox(frontSet,"Front L");
            var right=Instantiate(left,frontSet,false);
            right.name="Front R";
            left.localPosition=P(-2.136f,SceneFactory.RiserTop+.0075f,1.067f);
            left.localRotation=Quaternion.Euler(0,-54,0);
            right.localPosition=P(-1.138f,SceneFactory.DeskTop+.0075f,2.206f);
            right.localRotation=Quaternion.Euler(0,6,0);
            centreChannel=MonitorBox(frontSet,"Center",true);
            var bass=MonitorBox(frontSet,"Subwoofer",sub:true);
            bass.localPosition=P(-1.953f,.019f,2.242f);
            bass.localRotation=Quaternion.Euler(0,-27,0);
            diaphragms[0]=left.Find("Diaphragm");
            diaphragms[1]=right.Find("Diaphragm");
            diaphragms[2]=centreChannel.Find("Diaphragm");
            diaphragms[3]=bass.Find("Diaphragm");
            void Satellite(int i,string id,V floor)
            {
                var support=Node(surroundSet,id+" stand",floor);
                var d=floor-SceneFactory.ChairSpot;
                support.localRotation=Quaternion.LookRotation(d,V.up);
                var post=New();
                post.Disk(Up(.01f),.142f,.02f,carbon,36);
                post.Disk(Up(.022f),.128f,.005f,slate,36);
                post.Rod(Up(.022f),Up(1.036f),.016f,carbon,14,.011f);
                post.Hoop(Up(.095f),.016f,.002f,brassRing);
                post.Box(Up(1.036f),P(.144f,.012f,.127f),carbon);
                post.Draw(support,"Weighted stand");
                Shadow(support,V.zero,.48f,.42f);
                var satellite=Instantiate(left,support,false);
                satellite.name=id;
                satellite.localPosition=Up(1.05f);
                satellite.localRotation=Quaternion.identity;
                satellite.localScale=V.one*1.085f;
                diaphragms[i]=satellite.Find("Diaphragm");
            }
            Satellite(4,"Side L",P(-2.243f,0,-.427f));
            Satellite(5,"Side R",P(-.289f,0,2.637f));
            Satellite(6,"Rear L",P(-1.108f,0,-1.372f));
            Satellite(7,"Rear R",P(2.585f,0,1.23f));
            left.localScale=V.one*.915f;
            Shadow(left,Up(-.0082f),.213f,.192f);
            Shadow(right,Up(-.0075f),.213f,.192f);
            Shadow(bass,Up(-.019f),.557f,.55f);
        }
        void SurroundStyle(RoomOutfit o)
        {
            if(!frontSet)BuildSurround();
            bool installed=o.surround!=2;
            Visible(frontSet,installed);Visible(surroundSet,installed);
            // Keep accessories and their contact shadows together across all three presets.
            clockFace.localPosition=installed?P(-1.909f,.75f,1.065f):P(-2.117f,.875f,1.04f);
            desk.Find("Extras/Macro pad").localPosition=installed?P(0,0,-.204f):V.zero;
            var cactus=desk.Find("Cactus");
            cactus.localPosition=installed?P(.005f,0,-.171f):V.zero;
            float scale=installed?.69f:1f;
            fern.localScale=V.one*scale;
            fern.localPosition=installed?P(-1.049f,.75f,2.335f)-P(-1.177f,.75f,2.316f)*scale:V.zero;
            if(!installed)return;
            var panel=desk.Find(WideMonitor.Name+"/Curved panel");
            var glass=panel.Find("Display").GetComponent<MeshFilter>().sharedMesh;
            float bottom=glass.bounds.min.y-.021f;
            centreChannel.localPosition=panel.localPosition+panel.localRotation*P(0,bottom-.079f,.012f);
            centreChannel.localRotation=panel.localRotation*Quaternion.Euler(0,180,0);
            var tint=o.surround==1?new Color(.94f,.932f,.908f):new Color(.155f,.177f,.216f);
            speakerFinish.color=tint;
            speakerFinish.SetColor("_EmissionColor",tint*.25f);
        }

        void PulseSpeakers(float strength)
        {
            float travel=-.0038f*strength;
            for(int i=0;i<diaphragms.Length;i++)
                diaphragms[i].localPosition=P(0,0,i==3?travel*2:travel);
        }
    }
}
