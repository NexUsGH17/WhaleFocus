using System;
using System.Collections.Generic;

namespace WhaleFocus
{
    // For the baked whale only. Below the seam at the upper sleeve the hair,
    // tail and left arm form separate connected components. Weld UV duplicates
    // for the flood fill only, leaving the original UVs and normals untouched.
    internal sealed class WhaleSleeve
    {
        readonly int[] parent;
        readonly int arm;
        int Root(int i){
            while(i!=parent[i]){parent[i]=parent[parent[i]];i=parent[i];}
            return i;
        }
        public WhaleSleeve(int n,int[] triangles,Func<int,(float x,float y,float z)> point)
        {
            parent=new int[n];
            var weld=new Dictionary<(float,float,float),int>();
            int seed=-1;
            float nearest=.001f;
            for(int i=0;i<n;i++){
                var p=point(i);
                if(p.y>.947f||p.x>=0){parent[i]=-1;continue;}
                if(!weld.TryGetValue(p,out int first))weld[p]=first=i;
                parent[i]=first;
                float x=p.x+.395f,y=p.y-.58f,z=p.z-.045f;
                float distance=x*x+y*y+z*z;
                if(distance<nearest){nearest=distance;seed=i;}
            }
            for(int i=0;i<triangles.Length;i+=3){
                int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                if(parent[a]<0||parent[b]<0||parent[c]<0)continue;
                int r=Root(a);parent[Root(b)]=r;parent[Root(c)]=r;
            }
            if(seed<0)throw new InvalidOperationException("Whale hand not found");
            arm=Root(seed);
        }
        static float Ramp(float x)=>x<=0?0:x>=1?1:x*x*(3-2*x);

        public bool Rebind(int i,float x,float y,float z,out float upper,out float hand)
        {
            upper=hand=0;
            if(parent[i]<0||Root(i)!=arm)return false;
            upper=Ramp((y-.79f)/.111f);
            float along=-(x+.314f)*.52f-(y-.679f)*.835f+(z-.053f)*.18f;
            hand=Ramp((along+.006f)/.042f);
            return true;
        }
        public static float Influence(float x,float y)
            =>Ramp((.947f-y)/.063f)*Ramp((-x-.055f)/.055f);
    }
}
