using System;
using UnityEngine;

namespace WhaleFocus
{
    // Apply digit articulation after the arm IK and camera-facing gestures.
    [DefaultExecutionOrder(10020)]
    public sealed class CastHands : MonoBehaviour
    {
        internal struct InputPose
        {
            public float desk,contact,keys,click,keyOffset;
            public Vector3 leftPress,rightPress;
        }
        internal InputPose input;
        Material skin;
        Texture2D tint;
        Hand left,right;
        internal Transform LeftPalm=>left?.Frame;
        internal Transform RightPalm=>right?.Frame;
        CompanionMotion motion;
        void Start(){motion=GetComponent<CompanionMotion>();}
        void LateUpdate(){
            if(!motion)return;
            left.Pose(motion,input);
            right.Pose(motion,input);
        }
        void OnDestroy(){
            if(skin)Destroy(skin);
            if(tint)Destroy(tint);
            if(left!=null)Destroy(left.mesh);
            if(right!=null)Destroy(right.mesh);
        }
        internal void Relight(Color color,float day,float work)=>CastModel.Light(skin,color,day,work);
        internal void Build(string id,Transform rig,Transform[] bones,Vector3[] pos,BoneWeight[] weights,ref int[] triangles){
            Color tone=id switch {
                "gemini"=>new Color(1,.80f,.79f),"kimi"=>new Color(1,.917f,.908f),
                "openai"=>new Color(.992f,.932f,.913f),_=>new Color(1,.898f,.85f)
            };
            // A small colour ramp for warm pads, knuckles and satin nail beds.
            tint=new Texture2D(32,32,TextureFormat.RGB24,false){name="Hand tones",wrapMode=TextureWrapMode.Clamp};
            for(int y=0;y<32;y++)for(int x=0;x<32;x++){
                var c=Color.Lerp(tone,new Color(.99f,.69f,.66f),x/31f*.75f);
                var nail=id=="gemini"?new Color(.87f,.63f,.88f):new Color(1,.725f,.718f);
                tint.SetPixel(x,y,Color.Lerp(c,nail,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.38f,.72f,y/31f))));
            }
            tint.Apply(false,true);
            skin=CastModel.Portrait("Hands",tint,.18f);
            left=new Hand(true,id,rig,bones,skin);
            right=new Hand(false,id,rig,bones,skin);
            var outside=new bool[pos.Length];
            left.Fit(id,pos,weights,outside);
            right.Fit(id,pos,weights,outside);
            int k=0;
            for(int i=0;i<triangles.Length;i+=3){
                if(outside[triangles[i]]&&outside[triangles[i+1]]&&outside[triangles[i+2]])continue;
                triangles[k++]=triangles[i];triangles[k++]=triangles[i+1];triangles[k++]=triangles[i+2];
            }
            Array.Resize(ref triangles,k);
        }

        sealed class Hand
        {
            readonly Transform frame;
            internal Transform Frame=>frame;
            readonly Transform[] links=new Transform[17];
            readonly bool left;
            readonly int wrist,fore;
            readonly float sign;
            readonly Vector3 origin,forward,radial,dorsal,armAxis;
            internal readonly Mesh mesh;
            internal Hand(bool left,string id,Transform rig,Transform[] bones,Material material){
                this.left=left;sign=left?1:-1;
                string side=left?"Left":"Right";
                wrist=Array.FindIndex(bones,t=>t.name=="mixamorig:"+side+"Hand");
                fore=Array.FindIndex(bones,t=>t.name=="mixamorig:"+side+"ForeArm");
                var root=bones[wrist];
                origin=rig.InverseTransformPoint(root.position);
                Vector3 Joint(string n)=>rig.InverseTransformPoint(Array.Find(bones,t=>t.name==root.name+n).position);
                forward=((Joint("Middle1")+Joint("Ring1"))*.5f-origin).normalized;
                var back=sign*Vector3.Cross(forward,Joint("Index1")-Joint("Pinky1")).normalized;
                radial=sign*Vector3.Cross(back,forward);dorsal=back;
                armAxis=(origin-rig.InverseTransformPoint(bones[fore].position)).normalized;
                frame=new GameObject(side+" palm").transform;
                frame.SetParent(root,false);
                frame.rotation=rig.rotation*Quaternion.LookRotation(forward,back);
                links[0]=frame;links[1]=bones[fore];
                for(int i=0;i<5;i++){
                    Transform parent=frame;
                    for(int j=0;j<3;j++){
                        var t=links[2+i*3+j]=new GameObject((i==4?"Thumb":"Digit "+i)+"."+j).transform;
                        t.SetParent(parent,false);
                        var point=i==4?HandSurface.Thumb[j]:new Vector3(HandSurface.X[i],HandSurface.Y[i],
                            HandSurface.Base[i]+(j==0?0:HandSurface.A[i])+(j==2?HandSurface.B[i]:0));
                        point.x*=sign;
                        t.position=frame.TransformPoint(point*HandSurface.Unit);
                        parent=t;
                    }
                }
                mesh=new HandSurface().Build(sign,frame,links);
                if(id!="gemini")
                    CastTrim.FitSleevedWrist(mesh,frame.InverseTransformDirection(rig.TransformDirection(armAxis)));
                var renderer=frame.gameObject.AddComponent<SkinnedMeshRenderer>();
                renderer.sharedMesh=mesh;renderer.sharedMaterial=material;
                renderer.bones=links;renderer.rootBone=frame;
                renderer.localBounds=new Bounds(Vector3.zero,Vector3.one*.4f);
                renderer.updateWhenOffscreen=true;renderer.quality=SkinQuality.Bone2;
            }
            internal void Fit(string id,Vector3[] pos,BoneWeight[] weights,bool[] outside){
                // These two scans are cut out by SleeveFit at both arm joints.
                if(id=="deepseek" || id=="openai")return;
                // The authored cuffs end at different depths relative to the joint.
                // Narrow the last strip inside the new wrist instead of leaving a cut edge.
                var align=Quaternion.FromToRotation(forward,armAxis);
                float cuffEnd=id switch{
                    "claude"=>-.002f,"glm"=>.009f,
                    "kimi"=>0,"qwen"=>-.021f,"gemini"=>left?.058f:.012f,"xai"=>left?.031f:.025f,_=>0
                };
                for(int i=0;i<pos.Length;i++){
                    float end=cuffEnd;
                    int dominant=weights[i].boneIndex0;
                    if(dominant!=wrist && dominant!=fore)continue;
                    float d=Vector3.Dot(pos[i]-origin,forward);
                    if(id=="kimi"||id=="xai"||id=="glm"||id=="claude"||id=="gemini"){
                        // Turn the cut edge under the cuff in a ring. Bind cloth
                        // to the forearm so the hand can rotate independently.
                        if(d<-.082f)continue;
                        float blend=FocusMotion.Ease(d,-.082f,Mathf.Min(-.029f,end-.015f));
                        var centre=id switch{
                            "kimi"=>dorsal*.012f,
                            "xai"=>-radial*.015f-dorsal*.009f,
                            "gemini"=>-radial*.008f+dorsal*.019f,
                            _=>Vector3.zero
                        };
                        var off=align*(pos[i]-origin-forward*d-centre);
                        float edge=FocusMotion.Ease(d,end-.024f,end);
                        float reach=d-Mathf.Max(0,end+.008f)*blend;
                        float radius=off.magnitude;
                        var ring=off.normalized*Mathf.Lerp(Mathf.Min(.070f,radius),.018f,edge);
                        pos[i]=Vector3.Lerp(pos[i],origin+armAxis*reach+ring,blend);
                        if(d>-.048f)weights[i]=new BoneWeight{boneIndex0=fore,weight0=1};
                        outside[i]=d>end;
                        continue;
                    }
                    if(d<end-.013f)continue;
                    outside[i]=d>end;
                    float shrink=FocusMotion.Ease(d,end-.013f,end);
                    pos[i]=Vector3.Lerp(pos[i],origin+forward*end,shrink);
                }
            }

            static float Mix(float a,float b,float t)=>Mathf.Lerp(a,b,t);
            internal void Pose(CompanionMotion m,InputPose state){
                var rest=m.Rest;
                float work=state.desk;
                float keys=left?1:state.keys;
                var strikes=left?state.leftPress:state.rightPress;
                float mouse=left?0:work*(1-keys);
                float hold=left?FocusMotion.Ease(rest.grasp,.67f,1):0;
                float brush=left?rest.brush:0;
                float cheek=left&&m.Actor=="deepseek"?m.Gesture.hand:0;
                float prop=left&&(m.Actor=="qwen"||m.Actor=="xai")?m.Gesture.hand:0;
                float time=m.MotionTime;
                float extension=CastGesture.StretchArm(m.Actor,left)>0?rest.stretch:0;
                float open=Mathf.Max(brush,extension);
                float lift=4*keys*(1-keys)*work;
                for(int i=0;i<4;i++){
                    float beat=Mathf.Sin(time*5-(left?0:2.4f)-i*.77f);
                    // Briefly lift one finger at a time, then settle without pushing into the fabric.
                    float pulse=-rest.fidget*(.5f+.5f*beat);
                    float relax=.6f*Mathf.Sin(time*1.55f-i*.35f)+m.Shift*(left?1:-1);
                    float knuckle=6+i*2.0f+relax+4*pulse;
                    float pip=17+i*4.5f+relax+15*pulse;
                    float fan=(1.5f-i)*.12f;
                    if(m.Actor=="deepseek"){
                        knuckle+=(left?6:4)+i*.6f;
                        pip+=left?5:3;
                        fan=(i-1.5f)*1.2f;
                    }
                    if(m.Actor=="claude"){
                        // Relax the upper fingers so they lie over the lower
                        // hand. The existing gesture and desk blends take over.
                        knuckle+=(left?-1.5f:-2.5f)+i*.64f;
                        pip+=(left?-4.6f:-3.6f)+i*.70f;
                        fan=(i-1.5f)*(left?1.66f:1.44f);
                    }else if(m.Actor=="kimi" || m.Actor=="qwen"){
                        knuckle+=1.5f+i*.64f;
                        pip+=2.4f+i*.70f;
                        fan=(i-1.5f)*.82f;
                    }
                    knuckle=Mix(knuckle,4+2*i,open);
                    pip=Mix(pip,9+2*i,open);
                    fan+=open*(1.5f-i)*3;
                    if(extension>0){
                        float fold=FocusMotion.Ease(extension,.06f,.82f);
                        knuckle=Mix(knuckle,55+4*i,fold);
                        pip=Mix(pip,80+2*i,fold);
                        fan*=1-.85f*fold;
                    }
                    if(brush>0){
                        float curl=brush*(1.4f+rest.sweep*2.0f);
                        knuckle+=curl*(.8f+.3f*i);
                        pip+=curl*(1.2f+.5f*i);
                    }
                    knuckle=Mix(knuckle,1+i*.8f,cheek);
                    pip=Mix(pip,8+i*4,cheek);
                    knuckle=Mix(knuckle,19+i*3,prop);
                    pip=Mix(pip,(m.Actor=="xai"&&i==0?24+16*m.Gesture.shutter:40)+i*3,prop);
                    knuckle=Mix(knuckle,38+i*3,hold);
                    pip=Mix(pip,72+i*3,hold);
                    fan=Mix(fan,0,hold);
                    float press=i<3?strikes[i]:0;
                    float tap=press*state.contact;
                    float side=mouse*(i>=2?1:0);
                    float bend=Mix(pip,27+i*2+tap*5,work);
                    bend=Mix(bend,18+i*3+state.click*(i==0?4:i==1?.75f:0),mouse);
                    bend+=lift*10+side*10;
                    float dip=bend*(.47f+.13f*extension);
                    fan=Mix(fan,(1.5f-i)*3.1f,work);
                    fan=Mix(fan,i<2?(i==0?1:-1):-6,mouse);
                    int root=2+3*i;
                    links[root+1].localRotation=Quaternion.Euler(bend,0,0);
                    links[root+2].localRotation=Quaternion.Euler(dip,0,0);
                    knuckle=Mix(knuckle,4+i*1.4f,work);
                    if(state.contact>0){
                        // Aim the pad, not the joint, at the sloping button or keycap.
                        float level=Mix(.781f,ArmIk.KeyTop+state.keyOffset,keys)+.006f;
                        level+=keys*(.007f*(1-press)+(i==3?.002f:0));
                        level-=mouse*(i==0?state.click*.002f:0);
                        float baseAngle=Touch(root,i,fan,level);
                        knuckle=Mix(knuckle,Mix(baseAngle,14+i,side)+lift*7,state.contact);
                    }
                    links[root].localRotation=Quaternion.Euler(knuckle,sign*fan,0);
                }
                // Opposition starts at the thumb base. Use a different plane from the fingers.
                float toward=Mix(-17,4,work)+mouse*12+hold*26+cheek*12+prop*22+rest.fidget*(2+3*Mathf.Sin(time*5));
                float spread=Mix(-10,1,work)-mouse*11+brush*3+hold*6+prop*11;
                if(m.Actor=="claude"){
                    float lap=(1-work)*(1-Mathf.Max(hold,brush));
                    toward+=lap*(left?11:8);
                    spread+=lap*6;
                }
                float stretch=FocusMotion.Ease(extension,.12f,.91f);
                toward=Mix(toward,20,stretch);
                spread=Mix(spread,-1,stretch);
                links[14].localRotation=Quaternion.Euler(toward,sign*spread,-sign*(1+hold*8+stretch*14));
                links[15].localRotation=Quaternion.Euler(3+hold*10+stretch*22,-sign*(8+hold*13+stretch*16),0);
                links[16].localRotation=Quaternion.Euler(4+stretch*18,-sign*(6+hold*12+stretch*14),0);
            }
            float Touch(int root,int i,float fan,float level){
                var knuckle=links[root];
                knuckle.localRotation=Quaternion.Euler(0,sign*fan,0);
                var tip=links[root+2].TransformPoint(Vector3.forward*((HandSurface.C[i]-4)*HandSurface.Unit));
                var reach=tip-knuckle.position;
                float length=Mathf.Max(.001f,reach.magnitude);
                float from=Mathf.Asin(Mathf.Clamp(reach.y/length,-1,1));
                float to=Mathf.Asin(Mathf.Clamp((level-knuckle.position.y)/length,-1,1));
                return Mathf.Clamp((from-to)*Mathf.Rad2Deg,-13,34);
            }
        }
    }
}
