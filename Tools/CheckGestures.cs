// Compile with CastGesture.cs. This test uses neither Unity nor a network.
using System;
using WhaleFocus;

class CheckGestures
{
    static void Require(bool valid,string msg){if(!valid)throw new Exception(msg);}
    static void CheckCup(float dt,float stop,bool speaking)
    {
        var routine=new CastGesture();
        bool sip=false;
        for(int frame=0;frame< (15+stop)/dt;frame++){
            routine.RestStep(dt,true,false);
            var r=routine.Rest;
            Require(r.lift==0 || r.grasp==1,"grip before lifting");
            Require(r.sip==0 || r.lift>.86f,"early sip");
            sip|=r.sip>.999f;
        }
        if(stop>=4)Require(sip,"missing sip");
        // Include an interruption lasting only a single tick. A brief reply
        // must not restart the lift or resume an interrupted hold.
        for(int i=0;i<1f/dt;i++){
            var before=routine.Rest;
            routine.RestStep(dt,speaking,speaking && i==0);
            var r=routine.Rest;
            Require(r.lift==0 || r.grasp==1,"dropped cup");
            Require(r.lift<=before.lift+.0001f && r.grasp<=before.grasp+.0001f,"reversed return");
            Require(before.lift-r.lift<=3.17f*dt && before.grasp-r.grasp<=3.72f*dt,"snap on interruption");
        }
        Require(!routine.Rest.HandsBusy,"did not release desk");
    }

    static void Main()
    {
        foreach(float dt in new[]{1f/24,1f/60,1f/144})
            foreach(float t in new[]{.68f,1.58f,2.45f,3.7f,4.2f,5.38f,6.74f,7.35f,8.5f}){
                CheckCup(dt,t,true);
                CheckCup(dt,t,false);
            }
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
