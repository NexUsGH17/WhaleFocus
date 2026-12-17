// Compile with CastGesture.cs. This test uses neither Unity nor a network.
using System;
using WhaleFocus;

class CheckGestures
{
    static void Require(bool valid,string msg){if(!valid)throw new Exception(msg);}
    static void Main()
    {
        foreach(var id in "deepseek openai claude glm kimi qwen gemini xai".Split(' ')){
            foreach(float dt in new[]{1f/24,1f/60,1f/144}){
                var routine=new CastGesture();
                bool work=id=="openai";
                float peak=0,previous=0;
                for(int frame=0;frame<90/dt;frame++){
                    var p=routine.Tick(id,dt,!work,work,false);
                    Require(p.blush==0 && p.hand>=0 && p.hand<=1 && p.lids>=0 && p.lids<=1,id);
                    Require(Math.Abs(p.hand-previous)<2*dt,id+" hand step");previous=p.hand;
                    float action=id switch{
                        "openai"=>p.look,"glm"=>p.lids,"kimi"=>p.smirk,"xai"=>p.shutter,
                        "claude"=>-p.pitch/6,"gemini"=>p.smile,_=>p.hand
                    };
                    peak=Math.Max(peak,action);
                }
                Require(peak>.72f,id+" activation");
                routine=new CastGesture();
                for(int i=0;i<5.7f/dt;i++)previous=routine.Tick(id,dt,!work,work,false).hand;
                for(int i=0;i<20/dt;i++){
                    var p=routine.Tick(id,dt,work,!work,false);
                    if(id=="deepseek")Require(Math.Abs(p.hand-previous)<=2.01f*dt,"interrupted cheek speed");
                    previous=p.hand;
                    if(i*dt>(id=="deepseek"?.8f:.35f))Require(p.hand==0 && p.look==0 && p.shutter==0 && p.smirk==0,id+" release");
                }
                routine.Stroke();
                var pet=routine.Tick(id,.25f,true,false,false);
                Require(id=="claude"?pet.blush>.5f && pet.lids>.9f:pet.blush==0,id+" touch");
                for(int i=0;i<5/dt;i++)pet=routine.Tick(id,dt,true,false,false);
                Require(pet.blush==0,id+" recovery");
            }
            Console.WriteLine(id+" OK");
        }
    }
}
