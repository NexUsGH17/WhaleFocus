using UnityEngine;

namespace WhaleFocus
{
    // Add to the root of a Tidepin instance, then assign a hair socket.
    // Socket +Z points out of the head, +Y points up. The FBX faces local -Z.
    public sealed class TidepinMount : MonoBehaviour
    {
        public Transform socket;
        public Vector3 offsetMeters;
        public Vector3 rotationDegrees=new Vector3(0,180,0);
        [Range(.1f,2f)] public float size=1;
        public bool animate=true;
        Transform tail,fin,charm;
        Quaternion startTail,startFin,startCharm;
        SkinnedMeshRenderer skin;
        int blink=-1;
        Vector3 scale;

        void Awake()
        {
            scale=transform.localScale;
            foreach(var t in GetComponentsInChildren<Transform>(true))
            {
                if(t.name=="Tail"){tail=t;startTail=t.localRotation;}
                if(t.name=="Fin"){fin=t;startFin=t.localRotation;}
                if(t.name=="Charm"){charm=t;startCharm=t.localRotation;}
            }
            skin=GetComponentInChildren<SkinnedMeshRenderer>();
            if(skin && skin.sharedMesh)
                for(int i=0;i<skin.sharedMesh.blendShapeCount;i++)
                    if(skin.sharedMesh.GetBlendShapeName(i).EndsWith("Blink")){blink=i;break;}
            if(socket && socket!=transform && !socket.IsChildOf(transform))
                transform.SetParent(socket,false);
        }

        void LateUpdate()
        {
            if(socket && transform.parent==socket)
            {
                transform.localRotation=Quaternion.Euler(rotationDegrees);
                transform.position=socket.position+socket.rotation*offsetMeters;
                var s=socket.lossyScale;
                transform.localScale=Vector3.Scale(scale*size,new Vector3(
                    1/Mathf.Max(.0001f,Mathf.Abs(s.x)),1/Mathf.Max(.0001f,Mathf.Abs(s.y)),1/Mathf.Max(.0001f,Mathf.Abs(s.z))));
            }
            if(!animate)return;
            float t=Time.unscaledTime;
            if(tail)tail.localRotation=startTail*Quaternion.AngleAxis(6*Mathf.Sin(t*2.1f),Vector3.forward);
            if(fin)fin.localRotation=startFin*Quaternion.AngleAxis(4*Mathf.Sin(t*2.1f+.4f),Vector3.forward);
            if(charm)charm.localRotation=startCharm*Quaternion.AngleAxis(7*Mathf.Sin(t*2.6f),Vector3.forward);
            if(skin && blink>=0)
            {
                float u=Mathf.Abs(Mathf.Repeat(t+.24f,4.9f)-.11f)/.11f;
                skin.SetBlendShapeWeight(blink,Mathf.SmoothStep(100,0,Mathf.Clamp01(u)));
            }
        }

        void OnDisable()
        {
            if(tail)tail.localRotation=startTail;
            if(fin)fin.localRotation=startFin;
            if(charm)charm.localRotation=startCharm;
            if(skin && blink>=0)skin.SetBlendShapeWeight(blink,0);
        }
    }
}
