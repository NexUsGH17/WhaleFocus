using System;
using WhaleFocus.Ai;

class CheckSpeechPlacement
{
    static void Main()
    {
        if(SpeechPlacement.Recent("a\nb\nc\nd",3)!="b\nc\nd" ||
           SpeechPlacement.Recent("你好",3)!="你好")throw new Exception("stream tail");
        foreach(float width in new[]{960f,1200f,1440f,1600f,2100f,3200f})
        foreach(float x in new[]{.28f,.4f,.48f,.52f,.6f})
        foreach(float y in new[]{.1f,.62f,.79f,.98f}){
            float side=0;
            foreach(float w in new[]{80f,120f,248f}){
                var p=SpeechPlacement.Place(width,900,x,y,w,96);
                float sign=Math.Sign(p.x-x*width);
                if(p.x<w/2 || p.x+w/2>width-Math.Min(420,width*.265f)+.01f ||
                   p.y<0 || p.y+96>832 || Math.Abs(p.tail)>w/2 ||
                   (side!=0 && side!=sign))throw new Exception("placement");
                side=sign;
            }
        }
        Console.WriteLine("Speech placement PASS: 360 layouts and rolling transcript");
    }
}
