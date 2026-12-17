// Run alongside StudyLight.cs and EveningSurfaces.cs with .NET 8, no player required.
using System;
using WhaleFocus;

class CheckStudyLight
{
    static int checks;
    static void Check(bool ok, string test)
    {
        if (!ok) throw new InvalidOperationException(test);
        checks++;
    }

    static bool Unit(float x) => x>=0 && x<=1;
    static void Main()
    {
        var day=StudyLight.Portrait(.9f,0,0,false);
        var night=StudyLight.Portrait(0,0,0,false);
        var wet=StudyLight.Portrait(0,1,0,false);
        var focus=StudyLight.Portrait(0,1,1,false);
        var pale=StudyLight.Portrait(0,1,1,true);
        Check(day.r<night.r && night.r>wet.r && night.b<wet.b,"weather fill");
        Check(focus.b>wet.b && focus.b<.2f && pale.b<focus.b,"monitor and silver hair");
        var center=StudyLight.Face(0,-.24f,0);
        Check(center.g>.98f,"central face");
        Check(StudyLight.Face(0,.28f,0).g<center.g,"fringe");
        Check(StudyLight.Face(.49f,0,0).g<center.g,"socket");
        Check(StudyLight.Face(0,-.94f,0).g<center.g,"jaw");
        Check(StudyLight.Face(.85f,.4f,-.65f).g==1,"back of head");
        for(int j=-128;j<=128;j++)
        for(int i=-128;i<=128;i++)
        {
            float x=i/128f,y=j/128f;
            var face=StudyLight.Face(x,y,0);
            Check(face.g>=.715f && face.g<=face.r && face.r<=face.b && face.b<=1,"skin bounds");
            Check(face==StudyLight.Face(-x,y,0),"bilateral occlusion");
            var hair=StudyLight.Hair(x,y);
            Check(Unit(hair.r) && Unit(hair.g) && Unit(hair.b),"hair bounds");
            Check(Unit(StudyLight.Drop(x,y,true)) && Unit(StudyLight.Drop(x,y,false)),"water alpha");
            var bounce=StudyLight.Bounce(x-1.4f,y+1.4f);
            Check(Unit(bounce.blue) && bounce.amber>=0 && bounce.amber<1.01f,"desk");
        }
        var lamp=StudyLight.Hair(-.84f,.36f);
        var sky=StudyLight.Hair(.89f,.21f);
        Check(lamp.r>lamp.b && sky.b>sky.r,"light directions");
        foreach(int? code in new int?[]{null,0,1,2,3,45,48,71,73,75,77,85,86})
            Check(StudyLight.Rain(code)==0,"dry window");
        foreach(int code in new[]{51,53,55,56,57,61,63,65,66,67,80,81,82,95,96,99})
            Check(StudyLight.Rain(code)>0 && Unit(StudyLight.Rain(code)),"wet window");
        Check(StudyLight.Rain(51)<StudyLight.Rain(61) && StudyLight.Rain(61)<StudyLight.Rain(65),"rain ordering");
        for(int s=0;s<=64;s++)
        {
            float last=-1;
            for(int i=0;i<=2048;i++)
            {
                var d=StudyLight.Slide(i/2048f,s/64f);
                Check(d.progress>=last && d.progress>=-.000001 && d.progress<=1.000001,"gravity");
                Check(Math.Abs(d.offset)<=.00601 && Unit(d.fade),"pane bounds");
                if(i==0 || i==2048) Check(d.fade==0,"loop seam");
                last=d.progress;
            }
        }
        const int width=3072,height=248,top=392,step=112,origin=31;
        var written=new bool[width*height];
        var paths=new bool[1+(width-1-origin)/step];
        EveningSurfaces.River((x,y,u,v,sparkle,glint)=>{
            Check(x>=0 && y>=0 && x<width && y<height,"shore bounds");
            written[y*width+x]=true;
            Check(Unit(sparkle) && Unit(glint),"reflection range");
            Check(u>=0&&v>=0&&u<width&&v<top,"bank sample");
            if(y<16&&glint>.1f){
                int i=(u-origin+step/2)/step;
                Check(i>=0&&i<paths.Length&&Math.Abs(origin+step*i-x)<12,"reflection under lamp");
                paths[i]=true;
            }
        },width,height,top,step,origin);
        Check(Array.TrueForAll(paths,lit=>lit),"every lamp reflected");
        Check(Array.TrueForAll(written,filled=>filled),"water coverage");
        for(int i=0;i<768;i++) for(int j=0;j<640;j++)
        {
            var floor=EveningSurfaces.Floor(7*(i+.5f)/768-3.5f,6*(j+.5f)/640-2.8f);
            Check(Unit(floor.r) && Unit(floor.g) && Unit(floor.b),"wood bounds");
        }
        Console.WriteLine($"PASS {checks} profile assertions");
    }
}
