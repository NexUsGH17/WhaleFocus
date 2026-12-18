// Independent nominal desk geometry probe. Does not simulate skin deformation.
using System;
using System.IO;
using System.Collections.Generic;
using System.Numerics;
using WhaleFocus;
using V=System.Numerics.Vector3;

class CheckDesk
{
    const float rad=MathF.PI/180;
    static V Yaw(float a)=>new V(MathF.Sin(rad*a),0,MathF.Cos(rad*a));
    static void Main(string[] args)
    {
        var files=Directory.GetFiles(args[0],"*.bytes");
        if(files.Length!=8)throw new Exception("Expected eight cast meshes");
        foreach(var file in files){
            using var r=new BinaryReader(File.OpenRead(file));
            var bones=new Dictionary<string,V>();
            r.ReadInt32();
            int count=r.ReadInt32();
            var mobile=new HashSet<int>();
            bool claude=Path.GetFileNameWithoutExtension(file)=="claude";
            int head=-1,brooch=0,chin=0,frill=0;
            for(int i=0;i<count;i++){
                var name=r.ReadString();r.ReadInt32();
                bones.Add(name,new V(r.ReadSingle(),r.ReadSingle(),r.ReadSingle()));
                if(name=="Head")head=i;
                if(name.EndsWith("Arm")||name.Contains("Hand"))mobile.Add(i);
            }
            // Use the actual crown, ears, horns and hair rather than the head pivot.
            int vertices=r.ReadInt32();
            var top=new List<V>();
            float[] share=new float[vertices],bindY=new float[vertices];
            for(int i=0;i<vertices;i++){
                V point=new V(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                if(point.Y>1.2f)top.Add(point);
                bindY[i]=point.Y;
                r.BaseStream.Position+=20;
                float sum=0,headMass=0;
                for(int j=0;j<4;j++){
                    int index=r.ReadByte();float w=r.ReadSingle();
                    if(index>=count || !(w>=0 && w<=1))throw new InvalidDataException("bone");
                    if(index==head)headMass+=w;
                    if(mobile.Contains(index))share[i]+=w;
                    sum+=w;
                }
                if(MathF.Abs(sum-1)>.0001f)throw new InvalidDataException("weights");
                if(claude && headMass>0){
                    float x=MathF.Abs(point.X),y=point.Y,z=point.Z;
                    var (hold,neck)=FocusMotion.ClaudeCollar(x,y,z);
                    if(!(hold>=0&&hold<=1&&neck>=0&&neck<=1))throw new Exception("collar range");
                    if(x<.039f&&y>1.10f&&y<1.178f&&z>.05f){
                        if(hold!=1||neck!=0)throw new Exception("flower or tie turns with head");
                        brooch++;
                    }
                    if(x<.04f&&y>1.206f&&y<1.24f&&z>.084f){
                        if(hold!=0)throw new Exception("chin pinned to collar");
                        chin++;
                    }
                    if(x<.038f&&y>1.195f&&y<1.205f&&z>.02f&&z<.06f){
                        if(hold<.99f||neck<=0||neck>.30f)throw new Exception("collar rim");
                        frill++;
                    }
                }
            }
            if(claude){
                if(brooch<100||chin<3||frill<5)throw new Exception("missing collar landmarks");
                Console.WriteLine($"Claude PASS flower/tie={brooch} frill={frill} chin={chin}");
            }
            if(top.Count<100)throw new InvalidDataException();
            int indices=r.ReadInt32();
            if(indices!=240000)throw new InvalidDataException("triangles");
            float limit=bones["LeftArm"].Y-.136f;
            for(int j=0;j<indices;j+=3){
                int a=r.ReadInt32(),b=r.ReadInt32(),c=r.ReadInt32();
                if(MathF.Max(bindY[a],MathF.Max(bindY[b],bindY[c]))>=limit)continue;
                float hi=MathF.Max(share[a],MathF.Max(share[b],share[c]));
                float lo=MathF.Min(share[a],MathF.Min(share[b],share[c]));
                if(hi-lo>.01f)throw new Exception(file+" sleeve bridge");
            }
            foreach(string side in new[]{"Left","Right"}){
                V span=bones[side+"HandIndex1"]-bones[side+"HandPinky1"];
                V finger=(bones[side+"HandMiddle1"]+bones[side+"HandRing1"])*.5f-bones[side+"Hand"];
                if(span.Z<.032f || MathF.Abs(V.Dot(V.Normalize(span),V.Normalize(finger)))>.001f)
                    throw new Exception(file+" palm frame");
            }
            // Check projected head-to-hip distance against the RC13 standard camera.
            // Isolate the lens comparison from the physical cast scale.
            const float scale=FocusMotion.SeatedScale;
            var home=new V(-1.2f,FocusMotion.SeatLift,1.36f);
            var focus=new V(FocusMotion.FocusX,FocusMotion.SeatLift,FocusMotion.FocusZ);
            float ProjectedSize(V eye,float yaw,float pitch,float fov){
                var matrix=Matrix4x4.CreateRotationY(-124*rad)
                    *Matrix4x4.CreateTranslation(new V(-1.2f,0,1.36f)-eye)
                    *Matrix4x4.CreateRotationY(-yaw*rad)*Matrix4x4.CreateRotationX(-pitch*rad);
                float Y(string joint){
                    var point=V.Transform(bones[joint],matrix);
                    return point.Y/point.Z;
                }
                return (Y("Head")-Y("Hips"))/(2*MathF.Tan(fov*rad/2));
            }
            float ratio=ProjectedSize(new V(PortraitFrame.X,PortraitFrame.Y,PortraitFrame.Z),
                PortraitFrame.Yaw,PortraitFrame.Pitch,PortraitFrame.Fov)
                /ProjectedSize(new V(-1.973f,1.285f,.220f),34.65f,9.25f,42.5f);
            if(!(ratio>.76f && ratio<.84f))throw new Exception(file+" framing ratio "+ratio);
            Console.WriteLine($"{Path.GetFileNameWithoutExtension(file)} projected size {ratio:P1}");
            float margin=1;
            foreach(float aspect in new[]{4f/3,16f/10,16f/9,21f/9})
            for(int mode=0;mode<3;mode++)
            for(int j=0;j<=10;j++){
                float u=j/10f;
                var camera=new V(PortraitFrame.X,PortraitFrame.Y,PortraitFrame.Z);
                V root=V.Lerp(home,focus,u);
                var view=Matrix4x4.CreateRotationY(-PortraitFrame.ViewYaw(aspect)*rad)
                    *Matrix4x4.CreateRotationX(-PortraitFrame.Pitch*rad);
                var matrix=Matrix4x4.CreateScale(scale)*Matrix4x4.CreateRotationY((-124+75*u)*rad)
                    *Matrix4x4.CreateTranslation(root-camera)*view;
                float height=PortraitFrame.Height(aspect,mode);
                foreach(var point in top){
                    var v=V.Transform(point,matrix);
                    margin=MathF.Min(margin,.5f-.5f*v.Y/(v.Z*height));
                }
            }
            if(!(margin>.10f))throw new Exception(file+" crown margin "+margin);
            Console.WriteLine($"{Path.GetFileNameWithoutExtension(file)} crown margin {margin:P1}");
            V left=Yaw(-139),fw=Yaw(-49),up=V.UnitY;
            V World(V p)=>focus+scale*(-left*p.X+up*p.Y+fw*p.Z);
            V spine=World(bones["Spine"]);
            V dir=new V(-1.5025f,0,1.8575f)-World(bones["Spine2"]);
            dir.Y=0;
            float worst=-1,after=-1;
            foreach(bool key in new[]{true,false}){
                string prefix=key?"Left":"Right";
                V c=bones[prefix+"Shoulder"],a=bones[prefix+"Arm"],e=bones[prefix+"ForeArm"];
                float clav=V.Distance(c,a),l=V.Distance(a,e),b=V.Distance(e,bones[prefix+"Hand"]);
                float span=MathF.Sqrt(l*l+b*b-2*l*b*MathF.Cos(150*rad));
                string id=Path.GetFileNameWithoutExtension(file) switch {
                    "ds"=>"deepseek","gpt"=>"openai","grok"=>"xai",var name=>name};
                var lap=FocusMotion.Lap(id,key);
                var goalLap=bones["Hips"]+new V(key?-lap.side:lap.side,lap.height,lap.depth);
                V shoulder=a-new V(0,.022f,.012f);
                var actual=shoulder+V.Normalize(goalLap-shoulder)*MathF.Min(span,V.Distance(goalLap,shoulder));
                // The DS apron rises above its thighs. Test the wrist at the apron surface,
                // and project fingertips along the same normalized direction as OrientHand.
                float inward=lap.inward+.047f;
                float inset=.148f*MathF.Cos(lap.pitch*rad)*inward/MathF.Sqrt(1+inward*inward);
                // The whale rests one hand on the other. Their plan-view outlines
                // overlap, so test the offset between the wrists in depth as well.
                bool onLap=id=="deepseek"
                    ? actual.Y>=.73f && actual.Y<=.78f && actual.Z>=.21f && actual.Z<=.27f &&
                      MathF.Abs(actual.X)>(key?.07f:.11f) && MathF.Abs(actual.X)<(key?.095f:.14f) &&
                      FocusMotion.Lap(id,true).depth-FocusMotion.Lap(id,false).depth>=.025f
                    : actual.Y<=.712f && actual.Y>=.61f && actual.Z>=.1f && lap.side-inset>=.03f && MathF.Abs(actual.X)>.1f;
                if(!onLap)
                    throw new Exception($"{id} {prefix} lap {actual}");
                for(int i=0;i<=100;i++){
                    float z=i*.003f;
                    float seated=FocusMotion.Drape(.12f,.32f,z,1f);
                    if(seated>z || seated>.11f || FocusMotion.Drape(.1f,.3f,z,0)!=z)
                        throw new Exception("seated drape");
                }
                span*=scale;clav*=scale;
                foreach(float lean in new[]{6f,7f,8f}){
                    var q=Quaternion.CreateFromAxisAngle(V.Normalize(V.Cross(up,dir)),lean*rad);
                    V pivot=spine+V.Transform(World(c)-spine,q);
                    V axis=V.Transform(V.Normalize((key?left:-left)+up*.12f),q);
                    for(int i=key?-1:0;i<=(key?1:11);i++){
                        V goal=key?new V(-1.62f,.831f,1.81f)+left*.062f-fw*.010f-Yaw(-40)*.096f*scale
                            + (i==1?fw*.008f:i==-1?left*.011f:V.Zero)
                            :new V(-1.385f,.812f,1.905f)-fw*.103f*scale-left*.012f+Math.Min(i,1)*(left*.016f+fw*.006f);
                        float keys=Math.Max(0,(i-1)/10f);
                        if(keys>0){
                            var mouse=new V(-1.385f,.812f,1.905f)-fw*.103f*scale-left*.012f;
                            var typing=new V(-1.62f,.831f,1.81f)-left*.085f-fw*.105f;
                            goal=V.Lerp(mouse,typing,keys)+up*(.114f*keys*(1-keys));
                        }
                        var swing=Quaternion.CreateFromAxisAngle(up,rad*(key?0:keys>0?-4*keys:i==1?2.8f:0));
                        var shoulderAxis=V.Transform(axis,swing);
                        float miss=V.Distance(pivot+shoulderAxis*clav,goal)-span;
                        float k=FocusMotion.Shoulder(miss,1);
                        V swung=V.Normalize(V.Lerp(shoulderAxis,V.Normalize(goal-pivot),k));
                        float remaining=V.Distance(pivot+swung*clav,goal)-span;
                        if(!(remaining<=-.004f && k>=0 && k<=.18f && (!key?k==0:true)))
                            throw new Exception($"{file} {prefix} {remaining} {k} i={i}");
                        worst=Math.Max(worst,miss);after=Math.Max(after,remaining);
                    }
                }
            }
            Console.WriteLine($"{Path.GetFileNameWithoutExtension(file)} min reserve (mm) {-1000*worst:F1} -> {-1000*after:F1}");
        }
        Console.WriteLine("Desk PASS");
    }
}
