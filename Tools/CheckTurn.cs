using System;
using WhaleFocus;
class CheckTurn
{
    static void Check(bool b){if(!b)throw new Exception("Motion invariant");}
    static void Main(){
        foreach(int fps in new[]{24,30,48,60,120,144}){
            var m=new FocusMotion();
            Check(!m.HoldDesk(.1f,false,true));
            m.Snap(true);
            Check(!m.HoldDesk(.1f,true,false));
            Check(m.HoldDesk(1,false,true));
            Check(!m.HoldDesk(16,false,true));
            m.HoldDesk(.1f,true,false);
            Check(!m.HoldDesk(.1f,false,false));
            Check(!m.HoldDesk(.1f,false,true));
            m.Snap(false);
            float dt=1f/fps;
            for(int actor=0;actor<8;actor++){
                var phrase=new DeskPhrase();
                int cycles=0;
                bool held=false;
                for(int frame=0;frame<fps*62;frame++){
                    float beforeTime=phrase.Time,keys=phrase.Keys;
                    phrase.Step(dt,actor,true,true);
                    Check(phrase.Activity>=0 && phrase.Activity<=1 && phrase.Rest>=0 && phrase.Rest<=1);
                    Check(Math.Abs(phrase.Keys-keys)<2.4f*dt);
                    if(phrase.Time<beforeTime)cycles++;
                    if(phrase.Keys==1 && !held){
                        held=true;
                        float at=phrase.Time;
                        for(int j=0;j<fps*2;j++)phrase.Step(dt,actor,true,false);
                        Check(phrase.Time==at && phrase.Activity==0 && phrase.Rest==1 && phrase.Keys==1);
                    }
                }
                Check(cycles>=2 && held);
                phrase.Step(dt,actor,false,false);
                Check(phrase.Time==0 && phrase.Keys==0 && phrase.Rest==0);
            }
            float maxYaw=0,maxTravel=0;
            int frames=0;
            for(int i=0;i<fps*2;i++){
                float prev=m.Turn;
                FocusMotion.Wrist(m.Arms,false,out var last,out _,out _);
                m.Advance(dt,1.38f,true);
                if(m.Phase<1f)frames++;
                Check(m.Turn>=prev && m.Gaze>=m.Turn-.00001f && m.Turn>=m.Roll-.00001f);
                maxYaw=Math.Max(maxYaw,(m.Turn-prev)*75*fps);
                foreach(bool mouse in new[]{false,true}){
                    FocusMotion.Wrist(m.Arms,mouse,out var x,out var y,out var z);
                    Check(x>=0 && x<=1 && y+.00001f>=x && z>=0 && z<=.046f);
                    if(!mouse)maxTravel=Math.Max(maxTravel,(x-last)*fps);
                    if(x>.5f && x<.9f)Check(z>.01f);
                }
            }
            Check(m.Phase==1 && m.Arms==1 && m.Roll==1 && m.Turn==1);
            for(int frame=0;frame<fps*1500;frame++){
                m.Advance(dt,1.38f,true);
                Check(FocusMotion.CounterLean(m.Arms,7)==3.5f);
            }
            foreach(bool left in new[]{true,false})
            for(int sample=0;sample<=100;sample++){
                float shift=sample*.02f-1;
                var lap=FocusMotion.Settle(left,shift,1.12f,0,0);
                Check(Math.Abs(lap.slide)<.0043f && Math.Abs(lap.roll)<10 && lap.curl<1.16f);
                Check(FocusMotion.Settle(left,shift,1,1,0)==(0f,0f,0f,0f));
                Check(FocusMotion.Settle(left,shift,1,0,1)==(0f,0f,0f,0f));
            }
            Console.WriteLine($"{fps} fps: {(frames+1)*dt:F3}s peak yaw {maxYaw:F1} deg/s, reach {maxTravel:F2}/s");
            for(int i=0;i<fps*2;i++)m.Advance(dt,1.38f,false);
            Check(m.Phase==0 && m.Arms==0 && m.Turn==0);
            Check(FocusMotion.CounterLean(m.Arms,7)==0f);
            for(int i=0;i<fps*6;i++){
                float p=m.Phase;
                m.Advance(dt,1.38f,(i*4/fps)%3!=2);
                Check(Math.Abs(p-m.Phase)<=dt/1.38f+.00001f);
            }
            m.Snap(false);m.Advance(.6f,1.38f,true);var before=m.Phase;
            m.Advance(.02f,1.38f,false);Check(m.Phase>=before);
            m.Advance(5f,1.38f,false);Check(m.Phase==0);
        }
        Console.WriteLine("Turn PASS");
    }
}
