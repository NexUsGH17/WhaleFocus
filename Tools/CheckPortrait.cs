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
            float left=0,right=0,smile=0;
            for(int i=-16;i<=16;i++){
                for(int j=-36;j<=6;j++){
                    var v=new CastFace.Sample(lip.x+i*.005f,lip.y-j*.004f,lip.z-.009f);
                    face.Reaction(v,out b,out c);
                    Require(b>=0 && b<=.00226f && c>=0 && c<=.00191f && b*c==0,id+" deformation bounds");
                    if(i>0)left=Math.Max(left,b);
                    if(i<0)right=Math.Max(right,b);
                    smile=Math.Max(smile,c);
                    v.z*=-1;
                    face.Reaction(v,out b,out c);
                    Require(b==0 && c==0,id+" rear isolation");
                }
            }
            Require(left>.002f && right>.0017f && smile>.0017f,id+" expressive range");
        }
        Console.WriteLine("Portrait PASS 32 edge patterns and 8 face reactions");
    }
}
