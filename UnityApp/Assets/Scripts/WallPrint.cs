using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace WhaleFocus
{
    // Draw once at room scale. Both prints use the same 3:4 mount and paper grain.
    internal sealed class WallPrint
    {
        const int W=300,H=400;
        readonly Color32[] sheet=new Color32[W*H];
        readonly List<Vector2> contour=new();
        readonly List<float> intersections=new();
        uint seed=1643;
        float Noise(){seed=unchecked(1664525*seed+1013904223);return (seed>>8)*(1f/16777216);}

        void Stroke(int y,float x0,float x1,Color32 ink)
        {
            if((uint)y>=H)return;
            int start=Max(0,RoundToInt(x0)),end=Min(W,RoundToInt(x1));
            int offset=(H-y-1)*W;
            for(int x=start;x<end;x++)sheet[offset+x]=ink;
        }
        void Sky(int a,int b,int top=0)
        {
            for(int y=top;y<H;y++)
                Stroke(y,0,W,Color.Lerp(RoomPaletteMesh.ColorOf(a),RoomPaletteMesh.ColorOf(b),(y-top)/(float)(H-top)));
        }
        void Oval(float x,float y,float w,float h,int c)
        {
            Color32 ink=RoomPaletteMesh.ColorOf(c);
            for(int k=CeilToInt(y-h);k<=y+h;k++){
                float r=w*Sqrt(Max(0,1-Pow((k-y)/h,2)));
                Stroke(k,x-r,x+r,ink);
            }
        }
        void Start(float x,float y){contour.Clear();contour.Add(new Vector2(x,y));}
        void Line(float x,float y)=>contour.Add(new Vector2(x,y));
        void Bend(float x,float y,float u,float v,float endX,float endY)
        {
            var p=contour[contour.Count-1];
            var b=new Vector2(x,y);var c=new Vector2(u,v);var d=new Vector2(endX,endY);
            for(int i=1;i<=20;i++){
                float t=i/20f,s=1-t;
                contour.Add(s*s*s*p+3*s*s*t*b+3*s*t*t*c+t*t*t*d);
            }
        }
        void Fill(int ink)
        {
            Color32 c=RoomPaletteMesh.ColorOf(ink);
            float top=H,baseY=0;
            foreach(var p in contour){top=Min(top,p.y);baseY=Max(baseY,p.y);}
            for(int y=Max(0,FloorToInt(top));y<Min(H,CeilToInt(baseY));y++){
                intersections.Clear();
                var a=contour[contour.Count-1];
                foreach(var b in contour){
                    if((a.y>y)!=(b.y>y))intersections.Add(a.x+(b.x-a.x)*(y-a.y)/(b.y-a.y));
                    a=b;
                }
                intersections.Sort();
                for(int k=1;k<intersections.Count;k+=2)Stroke(y,intersections[k-1],intersections[k],c);
            }
        }
        void Sea()
        {
            const int foam=0xb8f6e5, blue=0x132950, ink=0x081939;
            // Broken shafts of daylight seen from beneath the surface.
            Sky(0x73e7dc,0x102151);
            var water=(Color32[])sheet.Clone();
            for(int i=0;i<7;i++){
                float top=-35+i*56,foot=top-121+i*11;
                Start(top,0);Line(top+6+Noise()*28,0);
                Line(foot+42,218);Line(foot,218);Fill(0xb5f9e9);
            }
            for(int j=0;j<224;j++){
                float tint=SmoothStep(0,1,j/218f);
                for(int x=0;x<W;x++){
                    int k=(H-j-1)*W+x;
                    sheet[k]=Color.Lerp(sheet[k],water[k],tint);
                }
            }
            for(int j=0;j<92;j++){
                float y=Noise()*Noise()*56;
                Oval(Noise()*W,y,3+Noise()*35,.85f+Noise()*2,foam);
            }
            // The trailing flukes and the upward curve of the whale.
            Start(68,242);Bend(93,170,164,91,237,90);
            Bend(280,89,295,124,250,169);
            Bend(196,225,116,199,80,254);
            Bend(84,278,114,267,127,301);
            Bend(98,290,73,307,58,270);
            Bend(24,272,22,244,6,227);
            Bend(30,240,48,227,68,242);Fill(blue);
            Start(99,187);Bend(110,168,120,153,83,162);Bend(103,167,94,187,99,187);Fill(blue);
            Start(73,239);Bend(100,168,188,78,254,98);
            Bend(180,99,138,158,73,239);Fill(0x4187ae);
            Start(85,245);Bend(152,186,222,204,274,116);
            Bend(260,207,131,201,85,245);Fill(foam);
            for(int i=0;i<5;i++){
                Start(126+i*8,217-i*3);
                Bend(179,191+i*2,254,179,272,123+i*4);
                Bend(249,185,178,199+i*2,126+i*8,217-i*3);Fill(0x3f829c);
            }
            Start(146,182);Bend(154,229,201,269,249,255);
            Bend(193,236,219,173,146,182);Fill(blue);
            Start(158,210);Bend(184,236,210,248,241,255);
            Bend(206,259,174,242,158,210);Fill(0x4579a7);
            Oval(223,150,5.4f,5.4f,foam);Oval(224,149,3,3,ink);
            for(int i=0;i<45;i++){
                float r=1+Noise()*2;
                Oval(36+Noise()*64,208+Noise()*62,r,r,0x9ee7f1);
            }
            for(int i=0;i<16;i++){
                float x=81+Noise()*215,y=327+23*Sin(x*.019f)+Noise()*26;
                float r=3+Noise()*6;
                Oval(x,y,r,r*.48f,0xffc87e);
                Start(x-r*.6f,y);Line(x-r*1.6f,y-r*.67f);Line(x-r*1.6f,y+r*.67f);Fill(0xffc87e);
            }
            for(int k=0;k<2;k++){
                Start(0,H);
                for(int x=0;x<=W;x+=3)
                    Line(x,339+k*28+43*Sin(x*.011f)+10*Cos(x*.06f+k)-Pow(Abs(x-150)/150f,3)*54);
                Line(W,H);Fill(k==0?0x14446a:ink);
                for(int i=0;i<18;i++){
                    float x=i<9?Noise()*59:W-Noise()*39;
                    float y=363+k*28,h=82+Noise()*69;
                    Start(x,y);Bend(x+11,y-40,x-28,y-h*.7f,x+1,y-h);
                    Bend(x-13,y-h*.74f,x+24,y-40,x+8,y);Fill(k==0?0x19647c:ink);
                }
            }
        }
        void Mountains()
        {
            const int stars=0xffd494;
            Sky(0x15203f,0xe18b94);
            for(int i=0;i<102;i++){
                float x=Noise()*W,y=Noise()*185,r=Noise()*1.35f+.55f;
                Oval(x,y,r,r,stars);
                if(i%11==0){Oval(x,y,.9f,5,stars);Oval(x,y,4,1,stars);}
            }
            Oval(171,134,62,62,0xfbb36c);Oval(171,131,58,58,stars);
            for(int i=0;i<3;i++){
                Start(0,H);
                for(int x=0;x<=W;x+=2){
                    float baseY=193+i*35+24*Sin(.024f*x+2.25f*i);
                    Line(x,baseY+11*Cos(.067f*x+i)-Abs(x-160)*.36f+5*Noise());
                }
                Line(W,H);Fill(i==0?0x805e91:i==1?0x454774:0x253157);
            }
            Sky(0xdf8292,0x29376b,276);
            for(int i=0;i<112;i++){
                float y=277+Noise()*121;
                Oval(172+(Noise()-.5f)*(y-210)*.55f,y,4+Noise()*26,.7f+1.2f*Noise(),stars);
            }
            for(int k=0;k<=1;k++){
                for(int i=0;i<30;i++){
                    float x=Noise()*100,h=(112-x)*(.28f+.6f*Noise()),y=315-x*.27f;
                    if(k==1)x=W-x;
                    for(int j=0;j<6;j++){
                        float b=y-.74f*h+.15f*h*j,half=h*(.076f+.013f*j);
                        Start(x-half,b);Line(x,b-.34f*h);Line(x+half,b);Fill(0x17223c);
                    }
                }
                float edge=k==0?0:W;
                Start(edge,294);Line(k==0?129:174,335);Line(edge,365);Fill(0x17223c);
            }
        }
        internal Texture2D Draw(bool whale)
        {
            if(whale)Sea();else Mountains();
            for(int i=0;i<sheet.Length;i++){
                int d=(int)(Noise()*13)-6;
                Color32 c=sheet[i];
                c.r=(byte)Clamp(c.r+d,0,255);c.g=(byte)Clamp(c.g+d,0,255);c.b=(byte)Clamp(c.b+d,0,255);
                sheet[i]=c;
            }
            var tex=new Texture2D(W,H,TextureFormat.RGB24,true){name=whale?"Blue depths":"Moon lake",
                wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear,anisoLevel=4};
            tex.SetPixels32(sheet);tex.Apply(true,true);return tex;
        }
    }
}
