using UnityEngine;

namespace WhaleFocus
{
    // Camera-facing ribbons, rising from inside the cup. Sample the same
    // disturbance at increasing delays along each ribbon, like a rising plume.
    public sealed class TeaSteam : MonoBehaviour
    {
        const int Rings=19;
        const int Strands=2;
        readonly Vector3[] vertices=new Vector3[Rings*Strands*2];
        Mesh ribbon;
        Material mist;
        float elapsed;

        internal void Setup(Material material)
        {
            mist=material;
            ribbon=new Mesh{name="Tea vapour"};
            ribbon.MarkDynamic();
            var uv=new Vector2[vertices.Length];
            var color=new Color[vertices.Length];
            var triangles=new int[(Rings-1)*Strands*6];
            int n=0;
            for(int k=0;k<Strands;k++)
                for(int j=0;j<Rings;j++)
                {
                    float t=j/(float)(Rings-1);
                    int i=(k*Rings+j)*2;
                    uv[i]=new Vector2(0,t);
                    uv[i+1]=new Vector2(1,t);
                    color[i]=color[i+1]=new Color(1,.82f,.69f,.115f-.043f*k);
                    if(j==0)continue;
                    triangles[n++]=i-2;triangles[n++]=i;triangles[n++]=i-1;
                    triangles[n++]=i-1;triangles[n++]=i;triangles[n++]=i+1;
                }
            Layout(0);
            ribbon.uv=uv;
            ribbon.colors=color;
            ribbon.triangles=triangles;
            ribbon.bounds=new Bounds(Vector3.up*.09f,new Vector3(.23f,.25f,.23f));
            gameObject.AddComponent<MeshFilter>().sharedMesh=ribbon;
            var r=gameObject.AddComponent<MeshRenderer>();
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows=false;
            r.sharedMaterial=mist;
        }

        void Layout(float time)
        {
            for(int k=0;k<Strands;k++)
                for(int j=0;j<Rings;j++)
                {
                    float t=j/(float)(Rings-1);
                    float phase=time*1.14f-t*6.2f+2.9f*k;
                    float drift=.009f*Mathf.Sin(phase)+.0045f*Mathf.Sin(phase*1.74f+t);
                    float x=(k-.5f)*.017f+drift*(.4f+t)+.011f*t*t;
                    var mid=new Vector3(x,t*(.163f+.023f*Mathf.Sin(time*.7f+k)),0);
                    float w=(.008f+.027f*t)*(1+.14f*Mathf.Cos(phase));
                    int i=(k*Rings+j)*2;
                    vertices[i]=mid-Vector3.right*w;
                    vertices[i+1]=mid+Vector3.right*w;
                }
            ribbon.vertices=vertices;
        }

        void Update()
        {
            elapsed+=Time.unscaledDeltaTime;
            if(!ribbon || elapsed<1f/24f)return;
            Layout(Time.unscaledTime);
            elapsed=0;
        }

        void OnDestroy()
        {
            if(Application.isPlaying)
            {
                Destroy(ribbon);
                if(mist){Destroy(mist.mainTexture); Destroy(mist);}
            }
            else
            {
                DestroyImmediate(ribbon);
                if(mist){DestroyImmediate(mist.mainTexture); DestroyImmediate(mist);}
            }
        }
    }
}
