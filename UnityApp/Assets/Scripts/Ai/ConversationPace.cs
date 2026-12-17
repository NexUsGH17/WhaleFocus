namespace WhaleFocus.Ai
{
    // Only remote decisions consume the session budget. Silence is a valid reply.
    internal sealed class ConversationPace
    {
        readonly System.Collections.Generic.Queue<double> calls=new System.Collections.Generic.Queue<double>();
        internal int Limit=>Rhythm==3?72:Rhythm==1?4:12;
        internal int Used=>calls.Count;
        internal double Cooldown(double now)
        {
            while(calls.Count>0&&now-calls.Peek()>=3600)calls.Dequeue();
            if(calls.Count<Limit)return 0;
            return System.Linq.Enumerable.ElementAt(calls,calls.Count-Limit)+3600-now;
        }
        internal bool Waiting {get;private set;}
        internal bool Unanswered {get;private set;}
        internal int Rhythm {get;private set;}
        internal bool Returned,Project;
        float reaction;
        internal void Pat()
        {
            if((Rhythm==0||Rhythm==3)&&!Waiting&&!chat)reaction=seconds+1.5f;
        }
        int beats;
        float seconds;
        bool wasRest,chat;
        internal bool Request(double now)
        {
            if(!Waiting||Cooldown(now)>0)return false;
            calls.Enqueue(now);
            return true;
        }
        internal void SetRhythm(int value){Rhythm=value>=0&&value<=3?value:0;Pause();}
        internal void Cycle(){SetRhythm((Rhythm+1)%4);}
        internal void Interrupted(){Waiting=false;Pause();}
        internal void Complete(string text)
        {
            if(text!=null&&(text.Contains("？")||text.Contains("?")))Unanswered=true;
            Interrupted();
        }
        internal void Reply(){chat=true;Unanswered=false;Interrupted();}
        internal void ResetActor()
        {
            beats=0;chat=Unanswered=Returned=Project=false;
            Interrupted();
        }
        internal void Pause(){seconds=reaction=0;}
        internal float Delay(bool rest)
        {
            if(rest)return 12;
            if(Rhythm==2)return float.PositiveInfinity;
            if(reaction>0)return reaction;
            if(Returned)return Rhythm==1?90:9;
            if(Project)return Rhythm==1?120:24;
            if(Rhythm==1)return beats==0&&!chat?180:1800;
            if(chat)return Rhythm==3?24:150;
            if(beats==0)return 6;
            // Jitter regular turns independently of the per-hour ceiling.
            int drift=(beats*37)%49;
            return Rhythm==3?40+drift%23:270+drift*2;
        }
        internal float Remaining(bool rest)=>System.Math.Max(0,Delay(rest)-seconds);
        internal bool Tick(float dt,bool eligible,bool rest)
        {
            if(wasRest!=rest){Pause();wasRest=rest;}
            if(!eligible||Waiting){Pause();return false;}
            if(dt>0&&dt<=1)seconds+=dt;
            if(seconds<Delay(rest))return false;
            Pause();beats++;chat=false;Waiting=true;
            return true;
        }
    }
}
