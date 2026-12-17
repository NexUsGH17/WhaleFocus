using UnityEngine;

namespace WhaleFocus
{
    // Each generated panel owns its mesh. Keep the curtain rod and leaf
    // attachments fixed, animate only the unsupported cloth and blade tips.
    [RequireComponent(typeof(MeshFilter))]
    public sealed class RoomBreeze : MonoBehaviour
    {
        Mesh mesh;
        Vector3[] rest, animated;
        float[] flex;
        WindowSky sky;
        bool cloth;
        float phase, next, strength;

        internal void Setup(bool curtain, float offset)
        {
            cloth=curtain;
            phase=offset*4.17f;
            mesh=GetComponent<MeshFilter>().sharedMesh;
            mesh.MarkDynamic();
            rest=mesh.vertices;
            animated=new Vector3[rest.Length];
            flex=new float[rest.Length];
            for(int i=0;i<rest.Length;i++)
            {
                float t=cloth?Mathf.Clamp01((SceneFactory.CurtainTop-rest[i].y)/SceneFactory.CurtainLength)
                             :((i%21)/3)/6f; // Seven rows of three vertices per leaf.
                flex[i]=t*t;
            }
            var bounds=mesh.bounds;
            bounds.Expand(cloth?.12f:.032f);
            mesh.bounds=bounds;
        }

        void Start() => sky=FindAnyObjectByType<WindowSky>();

        void Update()
        {
            if(!mesh || Time.unscaledTime<next)return;
            if(!Application.isBatchMode && Application.platform==RuntimePlatform.WindowsPlayer && !WindowChrome.OnDesktop)return;
            int hz=DesktopQuality.Level==0?10:DesktopQuality.Level==1?20:30;
            float t=Time.unscaledTime;
            next=t+1f/hz;
            strength=Mathf.MoveTowards(strength,sky?sky.Breeze:0,1f/(hz*3f));
            float gust=.5f+.5f*Mathf.Sin(.42f*t+phase);
            float amplitude=(.64f+.36f*gust)*(1+.65f*strength);
            if(cloth)
            {
                for(int i=0;i<rest.Length;i++){
                    var p=rest[i];
                    float wave=t*.72f+phase+p.x*6.5f-2f*flex[i];
                    p.z+=flex[i]*amplitude*(.021f*Mathf.Sin(wave)+.005f*Mathf.Sin(2.4f*wave));
                    p.x+=flex[i]*amplitude*.009f*Mathf.Sin(wave*.83f);
                    animated[i]=p;
                }
            }
            else
            {
                for(int i=0;i<rest.Length;i+=21){
                    float wave=t*1.23f+phase+i*.078f;
                    var deflect=new Vector3(.003f*Mathf.Sin(wave),.005f*Mathf.Sin(wave*1.2f),.002f*Mathf.Cos(wave))*amplitude;
                    for(int k=i;k<Mathf.Min(rest.Length,i+21);k++)animated[k]=rest[k]+deflect*flex[k];
                }
            }
            mesh.SetVertices(animated,0,animated.Length,UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
        }
    }
}
