using System.Collections.Generic;
using UnityEngine;

namespace WhaleFocus
{
    // All visuals belong to this character instance. The camera is a miniature prop.
    internal sealed class CastAccessories : MonoBehaviour
    {
        Transform prop,lightDot;
        readonly Dictionary<int,Material> palette=new Dictionary<int,Material>();
        Mesh cheeks;
        Material rose;
        Texture2D tint;
        MeshRenderer flush;

        void OnDestroy()
        {
            foreach(var material in palette.Values)Destroy(material);
            if(cheeks)Destroy(cheeks);
            if(rose)Destroy(rose);
            if(tint)Destroy(tint);
        }
        public void HideProp(){if(prop)prop.gameObject.SetActive(false);}
        public void Place(string id,Vector3 hand,Vector3 front,Vector3 side,CastGesture.Pose gesture)
        {
            bool tea=id=="qwen";
            if(!prop){
                prop=new GameObject(tea?"Pearl milk tea":"Pocket camera").transform;
                prop.SetParent(transform,false);
                if(tea)Tea();else CameraBody();
            }
            float size=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.18f,.62f,gesture.hand));
            prop.gameObject.SetActive(size>.001f);
            prop.localScale=Vector3.one*size;
            prop.position=hand+size*(front*.056f-side*(tea?.055f:.065f)+Vector3.up*(tea?.06f:.048f));
            prop.rotation=Quaternion.LookRotation(front,Vector3.up)*Quaternion.Euler(0,0,tea?0:-5);
            if(lightDot)lightDot.localScale=Vector3.one*(.004f+.008f*gesture.shutter);
        }

        Transform Piece(string label,PrimitiveType shape,int rgb,Vector3 position,Vector3 size,float tilt=0)
        {
            var obj=GameObject.CreatePrimitive(shape);
            obj.name=label;obj.layer=gameObject.layer;
            var collider=obj.GetComponent<Collider>();
            if(collider){collider.enabled=false;Destroy(collider);}
            var t=obj.transform;t.SetParent(prop,false);t.localPosition=position;t.localScale=size;
            t.localRotation=Quaternion.Euler(tilt,0,0);
            if(!palette.TryGetValue(rgb,out var mat)){
                mat=new Material(Shader.Find("Standard")??Shader.Find("Unlit/Color"));
                mat.color=new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
                if(mat.HasProperty("_Glossiness"))mat.SetFloat("_Glossiness",.31f);
                palette.Add(rgb,mat);
            }
            obj.GetComponent<Renderer>().sharedMaterial=mat;
            return t;
        }

        void Tea()
        {
            Piece("Oolong",PrimitiveType.Cylinder,0xe8b47d,Vector3.zero,new Vector3(.081f,.061f,.081f));
            Piece("Sleeve",PrimitiveType.Cylinder,0xf8ebca,new Vector3(0,.008f,0),new Vector3(.083f,.021f,.083f));
            Piece("Lid",PrimitiveType.Cylinder,0xfff6e4,new Vector3(0,.064f,0),new Vector3(.09f,.005f,.09f));
            Piece("Straw",PrimitiveType.Cylinder,0x8865b9,new Vector3(.009f,.098f,0),new Vector3(.009f,.034f,.009f),-11);
            Piece("Seal",PrimitiveType.Sphere,0x9168a9,new Vector3(0,.008f,.041f),new Vector3(.024f,.024f,.004f));
            for(int i=0;i<15;i++){
                float a=i*2.4f;
                Piece("Pearl",PrimitiveType.Sphere,0x412738,new Vector3(.037f*Mathf.Sin(a),-.052f+.012f*(i%3),.037f*Mathf.Cos(a)),Vector3.one*.012f);
            }
        }
        void CameraBody()
        {
            Piece("Body",PrimitiveType.Cube,0x262332,Vector3.zero,new Vector3(.128f,.076f,.042f));
            Piece("Top",PrimitiveType.Cube,0xb9adc4,new Vector3(0,.034f,0),new Vector3(.129f,.013f,.043f));
            Piece("Button",PrimitiveType.Cylinder,0xca586e,new Vector3(-.042f,.043f,0),new Vector3(.015f,.003f,.015f));
            Piece("Rim",PrimitiveType.Cylinder,0xcac7d5,new Vector3(0,0,.03f),new Vector3(.065f,.013f,.065f),90);
            Piece("Lens",PrimitiveType.Cylinder,0x131528,new Vector3(0,0,.044f),new Vector3(.055f,.006f,.055f),90);
            Piece("Glass",PrimitiveType.Sphere,0x38467d,new Vector3(0,0,.05f),new Vector3(.04f,.04f,.012f));
            lightDot=Piece("Shutter",PrimitiveType.Sphere,0xffb4a4,new Vector3(.049f,.019f,.022f),Vector3.one*.004f);
        }

        public void Blush(float amount)
        {
            if(amount<=0){if(flush)flush.enabled=false;return;}
            if(!flush)MakeCheeks();
            if(!flush)return;
            flush.enabled=true;
            rose.color=new Color(1,.24f,.31f,.48f*amount);
        }

        // Reuse only the triangles under Claude's eyes, with a soft radial alpha.
        void MakeCheeks()
        {
            var skins=GetComponentsInChildren<SkinnedMeshRenderer>();
            var skin=System.Array.Find(skins,r=>r.sharedMesh && r.sharedMesh.name=="claude");
            var shader=Shader.Find("Sprites/Default");
            if(!skin||!shader)return;
            var head=System.Array.Find(skin.bones,b=>b.name=="mixamorig:Head");
            if(!head)return;
            var source=skin.sharedMesh;
            var verts=source.vertices;var indices=source.triangles;
            var points=new List<Vector3>();var uv=new List<Vector2>();
            var origin=source.bindposes[System.Array.IndexOf(skin.bones,head)];
            for(int i=0;i<indices.Length;i+=3){
                var a=verts[indices[i]];var b=verts[indices[i+1]];var c=verts[indices[i+2]];
                var center=(a+b+c)/3;
                if(center.z<.073f||center.z>.108f||Mathf.Abs(center.y-1.262f)>.036f||
                    Mathf.Abs(Mathf.Abs(center.x)-.044f)>.043f)continue;
                for(int j=0;j<3;j++){
                    var v=verts[indices[i+j]];
                    points.Add(origin.MultiplyPoint3x4(v+Vector3.forward*.00085f));
                    uv.Add(new Vector2(.5f+(v.x-Mathf.Sign(center.x)*.044f)/.056f,.5f+(v.y-1.262f)/.027f));
                }
            }
            cheeks=new Mesh{name="Claude warm cheeks"};
            cheeks.SetVertices(points);cheeks.SetUVs(0,uv);
            int[] triangles=new int[points.Count];
            for(int i=0;i<triangles.Length;i++)triangles[i]=i;
            cheeks.triangles=triangles;
            tint=new Texture2D(64,64,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            for(int y=0;y<64;y++)for(int x=0;x<64;x++){
                float r=new Vector2(x-31.5f,y-31.5f).sqrMagnitude/960;
                tint.SetPixel(x,y,new Color(1,1,1,Mathf.Pow(Mathf.Clamp01(1-r),2)));
            }
            tint.Apply(false,true);
            rose=new Material(shader){mainTexture=tint};
            var go=new GameObject("Blush"){layer=gameObject.layer};
            go.transform.SetParent(head,false);
            go.AddComponent<MeshFilter>().sharedMesh=cheeks;
            flush=go.AddComponent<MeshRenderer>();flush.sharedMaterial=rose;
            flush.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
