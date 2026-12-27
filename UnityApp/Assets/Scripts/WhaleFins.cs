using System.Collections.Generic;
using UnityEngine;

namespace WhaleFocus
{
    // The two fins on the seated whale share a mesh with the bows and hair.
    // The rest axes of the imported joints are parallel to the model axes.
    internal sealed class WhaleFins
    {
        readonly Transform[] hinges=new Transform[4];
        readonly System.Random random=new System.Random();
        readonly int first,head;
        float next=1.25f,age=2,pace=1,strength,other,delay;
        float last,roll,nod,rollLag,nodLag;
        int leader,queuedSide;
        bool petQueued;
        bool sampled,pair=true,firstBeat=true;

        readonly string actorId;
        readonly Vector3[] ends=new Vector3[2];
        internal static bool Available(string id)=>id=="deepseek" || id=="glm" || id=="gemini" || id=="openai" || id=="xai";
        // Socket, flexible outer third and hit target in the unposed scan.
        // Deliberately leave the horns, bows, stars and twin buns on the skull.
        Vector3 Ear(int side,int segment){
            bool baseJoint=segment==0,endJoint=segment==1;
            Vector3 p=actorId switch{
                "glm"=>baseJoint?new(109,1387,0):endJoint?new(178,1401,-19):new(221,1413,-27),
                "gemini"=>baseJoint?new(89,1357,21):endJoint?new(125,1405,26):new(142,1437,35),
                "openai"=>baseJoint?new(92,1246,5):endJoint?new(133,1253,-3):new(156,1259,-14),
                "xai"=>baseJoint?new(94,1207,4):endJoint?new(115,1217,0):new(129,1222,-5),
                _=>baseJoint?new(107,1244,32):endJoint?new(177,1227,25):new(208,1217,17)
            };
            p.x*=side;
            if(actorId=="glm")p.x+=6;
            if(actorId=="gemini"){p.x-=4.5f;if(side<0){p.y+=4;p.z+=12;}}
            return p*.001f;
        }

        internal WhaleFins(string id,int skull,ref Transform[] bones,ref Matrix4x4[] bind)
        {
            actorId=id;head=skull;
            first=bones.Length;
            System.Array.Resize(ref bones,first+4);
            System.Array.Resize(ref bind,first+4);
            for(int i=0;i<4;i++){
                int side=i<2?-1:1;
                bool end=(i&1)!=0;
                var pivot=Ear(side,end?1:0);
                if(end)ends[i/2]=Ear(side,2)-pivot;
                int child=first+i,parent=end?child-1:skull;
                var joint=new GameObject((side<0?"Left":"Right")+(end?" fin tip":" fin root")).transform;
                joint.SetParent(bones[parent],false);
                joint.localPosition=bind[parent].MultiplyPoint3x4(pivot);
                bones[child]=hinges[i]=joint;
                bind[child]=Matrix4x4.Translate(-joint.localPosition)*bind[parent];
            }
        }

        internal BoneWeight Binding(Vector3 mm,out float move){
            int sign=mm.x<0?-1:1;
            float x=Mathf.Abs(mm.x),y=mm.y,z=mm.z,tip;
            float S(float v,float a,float b)=>FocusMotion.Ease(v,a,b);
            switch(actorId){
                case "glm":
                    x=Mathf.Abs(mm.x-6);
                    move=S(x,108,149)*S(y,1338,1374)*(1-S(z,17,44))*
                        S(z,-67,-46)*(1-S(y,1432,1454));
                    tip=S(x,165,214);break;
                case "gemini":
                    x=Mathf.Abs(mm.x+4.5f);
                    if(sign<0){y-=4;z-=12;}
                    move=S(y,1354,1398)*S(x,68,108)*S(z,-38,-10)*(1-S(z,47,63));
                    tip=S(y,1398,1437);break;
                case "openai":
                    move=S(x,98,128)*S(y,1224,1244)*(1-S(y,1266,1286))*S(z,-42,-19)*(1-S(z,17,29));
                    tip=S(x,130,155);break;
                case "xai":
                    move=S(x,101,123)*S(y,1197,1216)*(1-S(y,1225,1238))*S(z,-21,-7)*(1-S(z,19,32))*(1-S(x,132,147));
                    tip=S(x,116,132);break;
                default:
                    float outer=S(x,128,150);
                    float depth=Mathf.Lerp(S(z,17,23),1,outer)*(1-S(z,43,50));
                    move=x>226||y<1199||z<=6?0:S(x,106,129)*(1-S(y,1232,1281))*depth;
                    tip=S(x,170,208);break;
            }
            int root=first+(sign<0?0:2);
            return CastHair.Blend(head,1-move,root,move*(1-tip),root+1,move*tip,0,0);
        }

        internal void Skin(List<Vector3> vertices,List<BoneWeight> weights)
        {
            // The socket is under the side hair. Weight the full inner fin,
            // fading into the welded bow above and the locks on either side
            // of it in depth. Use position to keep UV duplicates together.
            for(int i=0;i<vertices.Count;i++){
                var p=vertices[i]*1000;
                if(p.y<1190 || Mathf.Abs(p.x)<64 || Mathf.Abs(p.z)>70)continue;
                var binding=Binding(p,out float move);
                if(move>0)weights[i]=binding;
            }
        }

        // Hit-test the projected fins at their current angle, including the
        // distal segment. Use screen distance so a zoomed-out tip is tappable.
        internal int SideAt(Camera camera,Vector2 pointer,float radius)
        {
            int hit=0;
            float best=Mathf.Max(6,radius*.22f);
            for(int i=0;i<4;i+=2){
                int side=i==0?-1:1;
                var a=camera.WorldToScreenPoint(hinges[i].position);
                var b=camera.WorldToScreenPoint(hinges[i+1].TransformPoint(ends[i/2]));
                if(a.z<=0 || b.z<=0)continue;
                Vector2 line=b-a,offset=pointer-(Vector2)a;
                float u=Mathf.Clamp01(Vector2.Dot(offset,line)/Mathf.Max(.01f,line.sqrMagnitude));
                float d=(offset-line*u).magnitude;
                if(d<best){best=d;hit=side;}
            }
            return hit;
        }

        float Range(float lo,float hi)=>Mathf.Lerp(lo,hi,(float)random.NextDouble());

        // A pet is more emphatic than noticing a message. Do not restart
        // mid-stroke when a stream produces multiple notifications.
        internal void Perk(int side=0,bool pet=false)
        {
            if(age<.69f){
                // The two ears may still be on opposite strokes. Keep the
                // most recent touch until both are back near rest.
                if(pet){petQueued=true;queuedSide=side;}
                return;
            }
            petQueued=false;
            Begin(side,pet?1f:.90f,true);
        }

        void Begin(int side,float amount,bool twice)
        {
            firstBeat=false;
            next=Range(6.4f,12.5f);
            age=0;
            strength=amount;
            pair=twice;
            leader=side!=0?side:(random.Next(2)==0?-1:1);
            other=side!=0?.50f:Range(.80f,.96f);
            delay=side!=0?.069f:Range(.026f,.057f);
            pace=Range(.92f,1.08f);
        }

        // A small preparatory dip, an alert lift, a lighter second flap,
        // then a damped return. Sample analytically at either frame rate.
        float Stroke(float t)
        {
            float Ease(float a,float b)=>FocusMotion.Ease(t,a,b);
            if(t<=0 || t>=.81f)return 0;
            if(t<.048f)return -.108f*Ease(0,.048f);
            if(t<.162f)return -.108f+1.108f*Ease(.048f,.162f);
            if(t<.291f)return 1-1.29f*Ease(.162f,.291f);
            if(!pair)return -.29f+.405f*Ease(.291f,.41f)-.115f*Ease(.41f,.59f);
            if(t<.407f)return -.29f+1.034f*Ease(.291f,.407f);
            if(t<.537f)return .744f-.931f*Ease(.407f,.537f);
            return -.187f+.302f*Ease(.537f,.65f)-.115f*Ease(.65f,.81f);
        }

        internal void Animate(CompanionMotion actor)
        {
            if(!actor || !actor.isActiveAndEnabled){
                if(sampled){
                    foreach(var joint in hinges)joint.localRotation=Quaternion.identity;
                    age=2;sampled=false;petQueued=false;rollLag=nodLag=0;
                }
                return;
            }
            float now=actor.MotionTime;
            float dt=sampled?Mathf.Clamp(now-last,0,.08f):0;
            var skull=hinges[0].parent;
            float bank=skull.right.y,pitch=skull.forward.y;
            if(dt>0){
                // Trail slight head movements independently of the active flap.
                float filter=1-Mathf.Exp(-dt*13);
                rollLag=Mathf.Lerp(rollLag,Mathf.Clamp((bank-roll)/dt*2.8f,-2,2),filter);
                nodLag=Mathf.Lerp(nodLag,Mathf.Clamp((pitch-nod)/dt*2,-1.2f,1.2f),filter);
            }
            last=now;sampled=true;roll=bank;nod=pitch;
            age=Mathf.Min(2,age+dt*pace);
            if(petQueued && age>=.69f)Perk(queuedSide,true);
            float desk=actor.app?actor.app.ArmBlend:0;
            next-=dt*(1-desk*.42f);
            if(next<=0){
                bool both=firstBeat || random.Next(4)!=0;
                float amount=(firstBeat?.94f:Range(.58f,.87f))*(1-.32f*desk);
                Begin(both?0:(random.Next(2)==0?-1:1),amount,firstBeat || random.Next(3)!=0);
            }
            for(int i=0;i<4;i+=2){
                int side=i==0?-1:1;
                float t=age-(side==leader?0:delay);
                float gain=strength*(side==leader?1:other);
                float a=gain*Stroke(t);
                // The whole fin follows the socket. Only the last few cm
                // yield to inertia, with no second lift at the tip.
                float trail=gain*(Stroke(t-.031f)-Stroke(t));
                float lag=-side*rollLag+nodLag;
                float root=Mathf.Clamp(15.5f*a+.42f*lag,-5,16.5f);
                float tip=Mathf.Clamp(5.4f*trail+.15f*lag,-3,3);
                float lift=actorId switch{"gemini"=>.68f,"glm"=>.82f,"openai"=>.34f,"xai"=>.27f,_=>1};
                float cant=actorId=="gemini"?.77f:actorId=="glm"?.24f:.11f;
                root*=lift; tip*=lift;
                hinges[i].localRotation=Quaternion.Euler(-root*(actorId=="gemini"?.49f:0),side*root*cant,side*root);
                hinges[i+1].localRotation=Quaternion.AngleAxis(side*tip,Vector3.forward);
            }
        }
    }
}
