using System;
using System.Collections.Generic;
using WhaleFocus;

internal static class CheckPortrait
{
    static void Require(bool value,string message){
        if(!value)throw new Exception(message);
    }
    static void Main(){
        // All split patterns on two adjacent triangles. In particular the
        // shared diagonal must never have two independently displaced copies.
        for(int mask=0;mask<32;mask++){
            var points=new List<(float x,float y)>{(0,0),(1,0),(1,1),(0,1)};
            var edges=new[]{(0,1),(1,2),(0,2),(2,3),(0,3)};
            int Mid(int i,int j){
                int edge=Array.IndexOf(edges,i<j?(i,j):(j,i));
                Require(edge>=0,"unknown edge");
                if((mask&(1<<edge))==0)return -1;
                var a=points[i];var b=points[j];
                points.Add(((a.x+b.x)*.5f,(a.y+b.y)*.5f));
                return points.Count-1;
            }
            var input=new[]{0,1,2,0,2,3};
            var t=CastFace.SplitEdges(input,Mid);
            int expected=4;
            for(int k=0;k<5;k++)if((mask&(1<<k))!=0)expected++;
            Require(points.Count==expected,"midpoint count");
            Require(mask!=0 || input==t,"unchanged topology");
            float total=0;
            for(int i=0;i<t.Length;i+=3){
                var a=points[t[i]];var b=points[t[i+1]];var c=points[t[i+2]];
                float area=(b.x-a.x)*(c.y-a.y)-(c.x-a.x)*(b.y-a.y);
                Require(area>0,"collapsed or flipped triangle");
                total+=area;
            }
            Require(total==2,"surface coverage");
        }
        foreach(string id in new[]{"deepseek","openai","claude","glm","kimi","qwen","gemini","xai"}){
            var face=new CastFace(id);
            var lip=face.LipPoint;
            face.Reaction(new CastFace.Sample(lip.x,lip.y,lip.z),out var b,out var c);
            Require(b==0 && c==0,id+" lip isolation");
            Require(face.BalanceEyes(new CastFace.Sample(lip.x,lip.y,lip.z))==0,id+" lips moved with eyes");
            float left=0,right=0,smile=0;
            float rise=0,drop=0;
            for(int i=-16;i<=16;i++){
                for(int j=-36;j<=6;j++){
                    var v=new CastFace.Sample(lip.x+i*.005f,lip.y-j*.004f,lip.z-.009f);
                    face.Reaction(v,out b,out c);
                    Require(b>=0 && b<=.00226f && c>=0 && c<=.00191f && b*c==0,id+" deformation bounds");
                    if(i>0)left=Math.Max(left,b);
                    if(i<0)right=Math.Max(right,b);
                    smile=Math.Max(smile,c);
                    float level=face.BalanceEyes(v);
                    Require(Math.Abs(level)<.001,id+" eye adjustment exceeds one millimetre");
                    rise=Math.Max(level,rise);drop=Math.Min(level,drop);
                    v.z*=-1;
                    Require(face.BalanceEyes(v)==0,id+" rear eye offset");
                    face.Reaction(v,out b,out c);
                    Require(b==0 && c==0,id+" rear isolation");
                }
            }
            Require(Math.Abs(rise+drop)<.00001f,id+" unbalanced eyelids");
            if(id=="qwen"||id=="gemini")Require(rise>.0008f,id+" eye correction missing");
            Require(left>.002f && right>.0017f && smile>.0017f,id+" expressive range");
        }
        var dragon=new CastFace("openai");
        var mouth=dragon.LipPoint;
        for(int i=-24;i<=24;i++){
            var v=new CastFace.Sample(mouth.x+i*.001f,mouth.y,mouth.z);
            dragon.Evaluate(v,out _,out float lift,out _);
            Require(lift==0,"dragon mouth turned up during greeting");
        }
        float Lash(float x,float y,float z=.085f){
            var v=new CastFace.Sample((150-x)/1120f,(1620-y)/1120f,z);
            return dragon.RestLid(v,0,.8f);
        }
        // Mirrored in eye-local coordinates, accounting for the scan's one-unit tilt.
        // The shader shapes the lash wing. The mesh only lowers the upper
        // lid by up to 0.8 mm and tapers the displacement at both corners.
        // A second rotation in the mesh used to pull the inner edge upwards.
        for(int dx=0;dx<=36;dx++){
            float upper=Lash(106-dx,220),lower=Lash(106-dx,247);
            Require(upper<=0 && upper>=-.000801f && lower>=0 && lower<=.000217f,"dragon lid envelope");
            Require(Math.Abs(upper-Lash(106+dx,220))<.000001f &&
                    Math.Abs(upper-Lash(190+dx,219))<.000001f,"dragon lid double rotation");
        }
        float wing=Lash(84,220);
        Require(wing<-.00056f && wing>-.00063f && Math.Abs(wing-Lash(212,219))<.00001f,"dragon outer lash");
        float inner=Lash(122,222);
        Require(inner<-.00071f && inner>-.0008f && Math.Abs(inner-Lash(174,221))<.00001f,"dragon inner lid symmetry and drop");
        Require(Lash(106,232)==0 && Lash(190,231)==0,"dragon pupil centres");
        Require(Lash(148,219)==0 && Lash(149,284)==0 && Lash(84,220,-.085f)==0,"dragon socket isolation");
        Console.WriteLine("Portrait PASS 32 edge patterns, 8 face reactions, dragon lash limits and neutral mouth");
    }
}
