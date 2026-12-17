using System;
using System.Collections.Generic;

namespace WhaleFocus
{
    // Keep only timing and amplitude. No reply text is retained by the motion.
    internal sealed class SpeechPace
    {
        struct Beat { public float length, peak; }
        readonly Queue<Beat> beats=new Queue<Beat>();
        int index, letters;
        float elapsed;
        public float Open {get;private set;}

        public void Reset()
        {
            beats.Clear(); index=letters=0; elapsed=Open=0;
        }

        public void Feed(string text,int capacity=128)
        {
            if(string.IsNullOrEmpty(text))return;
            foreach(char c in text){
                if(beats.Count>=capacity)break;
                if(c<128 && char.IsLetter(c)){
                    if(letters++%3!=0)continue;
                }else letters=0;
                if(char.IsLetterOrDigit(c)){
                    int phase=(index++*7+c)%11;
                    beats.Enqueue(new Beat{length=.148f+.011f*(phase%6),peak=.39f+.047f*phase});
                }else if(index>0 && "，,、；;：:。！？.!?…\n".IndexOf(c)>=0){
                    beats.Enqueue(new Beat{length="，,、；;：:".IndexOf(c)>=0?.115f:.265f});
                    index=0;
                }
            }
        }

        public void Step(float dt)
        {
            elapsed+=dt;
            while(beats.Count>0){
                var b=beats.Peek();
                if(elapsed<b.length){
                    float t=elapsed/b.length;
                    float k=Math.Min(1,Math.Min(t/.40f,(1-t)/.55f));
                    Open=b.peak*k*k*(3-2*k);
                    return;
                }
                elapsed-=b.length;
                beats.Dequeue();
            }
            elapsed=Open=0;
        }

        public void FromAudio(float[] samples,float dt)
        {
            float sum=0;
            foreach(float s in samples)sum+=s*s;
            float target=Math.Min(.92f,Math.Max(0,((float)Math.Sqrt(sum/samples.Length)-.003f)*18));
            Open+=(target-Open)*(1-(float)Math.Exp(-dt*(target>Open?38:18)));
        }
    }
}
