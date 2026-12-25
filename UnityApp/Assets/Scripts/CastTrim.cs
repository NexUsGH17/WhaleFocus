using System.Collections.Generic;
using UnityEngine;

namespace WhaleFocus
{
    // Small raised settings fitted over the corresponding painted ornaments.
    // Coordinates are millimetres in the original, upright mesh. The backing
    // and the bevel share the local skin weights of the underlying garment.
    internal sealed partial class CastTrim
    {
        readonly List<Vector3> points=new();
        readonly List<Vector4> finish=new();
        readonly List<BoneWeight> skin=new();
        readonly List<int> indices=new();
        const int Brass=0xe4b672,Silver=0xd3ddf2,Ink=0x292448,White=0xeee4da;
        const int Metal=2,Glass=3,Enamel=4;
        const int Sides=32;
        enum Cut { Round, Square, Star }
        readonly Vector3[] pos;
        readonly BoneWeight[] weights;
        readonly List<int> patch=new();
        readonly List<int> crown=new();

        internal CastTrim(Vector3[] vertices,BoneWeight[] binding,int[] triangles)
        {
            pos=vertices;
            IndexHair(triangles);
            weights=binding;
            for(int i=0;i<triangles.Length;i+=3){
                int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                bool Outside(Vector3 p)=>Mathf.Abs(p.x)>.095f||p.y<.85f||p.y>1.25f||p.z<-.01f;
                var o=pos[a];
                if(o.y>1.15f && o.y<1.46f && Mathf.Abs(o.x)<.116f && o.z>.028f){
                    crown.Add(a);crown.Add(b);crown.Add(c);
                }
                if(Outside(pos[a])&&Outside(pos[b])&&Outside(pos[c]))continue;
                patch.Add(a);patch.Add(b);patch.Add(c);
            }
        }

        // The auto-rig assigns part of the collar to the head. Remove this
        // pull locally; a nod must not shear the bow under its metal setting.
        internal static void FitCollar(string id,Transform[] bones,Vector3[] pos,BoneWeight[] weights)
        {
            int head=System.Array.FindIndex(bones,b=>b.name=="mixamorig:Head");
            int body=System.Array.FindIndex(bones,b=>b.name=="mixamorig:Spine2");
            int neck=System.Array.FindIndex(bones,b=>b.name=="mixamorig:Neck");
            if(head<0||neck<0||body<0)return;
            for(int i=0;i<pos.Length;i++){
                var p=pos[i];
                var w=weights[i];
                float h=w.boneIndex0==head?w.weight0:w.boneIndex1==head?w.weight1:
                    w.boneIndex2==head?w.weight2:w.boneIndex3==head?w.weight3:0;
                if(h<=0)continue;

                var (hold,neckShare)=FocusMotion.Collar(id,p.x,p.y,p.z);
                // Keep the forward underside with the skull. The neck bends
                // behind it. Both meet the garment at its stationary upper edge.
                if(id=="deepseek" && p.y>1.142f && p.y<1.203f && p.z>.006f && Mathf.Abs(p.x)<.056f){
                    float Ease(float v,float lo,float hi)=>FocusMotion.Ease(v,lo,hi);
                    float middle=(1-Ease(Mathf.Abs(p.x),.031f,.056f))*Ease(p.z,.006f,.027f)
                        *(1-Ease(p.y,1.182f,1.203f));
                    float forward=Ease(p.z,.052f,.078f);
                    float lower=Ease(p.y,1.145f,1.184f);
                    float chin=Ease(p.y,1.144f,1.152f)*forward;
                    float share=Mathf.Lerp(lower,1,chin);
                    hold=Mathf.Lerp(hold,1-share,middle);
                    neckShare=Mathf.Lerp(neckShare,.78f*Ease(p.y,1.14f,1.16f),middle);
                }
                if(hold<=0)continue;
                // Preserve all arm/spine shares even on four-way seams.
                bool hasChest=w.boneIndex0==body||w.boneIndex1==body||
                    w.boneIndex2==body||w.boneIndex3==body;
                if(w.weight3>0 && !hasChest){
                    if(hold<.5f)continue;
                    hold=1;
                }
                if(w.weight3>0 || (w.weight2>0 && !hasChest))neckShare=0;
                float removed=h*hold;
                float chest=removed*(1-neckShare);
                BoneWeight fit=default;
                Keep(w.boneIndex0,w.weight0);
                Keep(w.boneIndex1,w.weight1);
                Keep(w.boneIndex2,w.weight2);
                Keep(w.boneIndex3,w.weight3);
                Add(body,chest);
                Add(neck,removed*neckShare);
                Add(head,h-removed);
                weights[i]=fit;

                void Keep(int index,float weight){
                    if(index==body)chest+=weight;
                    else if(index!=head)Add(index,weight);
                }
                // Keep the largest influence first, as expected by sleeve fitting.
                void Add(int index,float weight){
                    if(weight<=0)return;
                    if(weight>fit.weight0){
                        (index,fit.boneIndex0)=(fit.boneIndex0,index);
                        (weight,fit.weight0)=(fit.weight0,weight);
                    }
                    if(weight>fit.weight1){
                        (index,fit.boneIndex1)=(fit.boneIndex1,index);
                        (weight,fit.weight1)=(fit.weight1,weight);
                    }
                    if(weight>fit.weight2){
                        (index,fit.boneIndex2)=(fit.boneIndex2,index);
                        (weight,fit.weight2)=(fit.weight2,weight);
                    }
                    if(weight>fit.weight3){fit.boneIndex3=index;fit.weight3=weight;}
                }
            }
        }

        // Locate the front of the ribbon instead of attaching to the neck.
        float Front(float x,float y,out int nearest)
        {
            float top=0;
            nearest=-1;
            for(int i=0;i<patch.Count;i+=3){
                int a=patch[i],b=patch[i+1],c=patch[i+2];
                var p=pos[a];
                if((y<p.y && y<pos[b].y && y<pos[c].y)||(y>p.y && y>pos[b].y && y>pos[c].y))continue;
                var u=pos[b]-p;var v=pos[c]-p;
                float det=u.x*v.y-u.y*v.x;
                if(Mathf.Abs(det)<1e-10f)continue;
                float j=((x-p.x)*v.y-(y-p.y)*v.x)/det;
                float k=((y-p.y)*u.x-(x-p.x)*u.y)/det;
                if(j<0||k<0||j+k>1)continue;
                float depth=p.z+u.z*j+v.z*k;
                if(depth<=top)continue;
                top=depth;
                nearest=1-j-k>Mathf.Max(j,k)?a:j>k?b:c;
            }
            return top;
        }

        static Vector4 Surface(int rgb,float value,int type)=>
            new Vector4((rgb>>16)*value/255f,((rgb>>8)&255)*value/255f,(rgb&255)*value/255f,type);

        void Set(float mmX,float mmY,float size,int rim,int stone,Cut cut=Cut.Round,int type=Glass,float lift=0)
        {
            float x=.001f*mmX,y=.001f*mmY,r=.001f*size;
            float depth=Front(x,y,out int anchor);
            if(anchor<0)return;
            float h=.67f*r;
            float dx=Mathf.Clamp((Front(x+h,y,out _)-Front(x-h,y,out _))/(2*h),-.38f,.38f);
            float dy=Mathf.Clamp((Front(x,y+h,out _)-Front(x,y-h,out _))/(2*h),-1.1f,.55f);
            var normal=new Vector3(-dx,-dy,1).normalized;
            var origin=new Vector3(x,y,depth)+normal*(r*.034f)+Vector3.forward*lift;
            float relief=cut==Cut.Round?.88f:.55f;
            // Sample the curved backing once per spoke, then interpolate the
            // remaining rings so a star's four tips lie flush against the cloth.
            var backing=new float[Sides];
            for(int i=0;i<Sides;i++){
                float angle=i*(2*Mathf.PI/Sides);
                float cs=Mathf.Cos(angle),sn=Mathf.Sin(angle);
                float u=r*cs*Outline(cs,sn),v=r*sn*Outline(cs,sn);
                float projection=Front(x+u,y+v,out int vertex);
                float residual=projection-depth-u*dx-v*dy;
                if(vertex>=0)backing[i]=Mathf.Clamp(residual,-.50f*r,.28f*r);
            }
            float Outline(float cs,float sn){
                if(cut==Cut.Round)return 1;
                float d=Mathf.Abs(cs)+Mathf.Abs(sn);
                float diagonal=Mathf.Abs(cs*sn)*2;
                return (cut==Cut.Star?1-.34f*diagonal:1)/d;
            }
            void Panel(int outer,int inner){
                for(int i=0;i<Sides;i++){
                    int j=(i+1)%Sides;
                    indices.Add(outer+i);indices.Add(outer+j);indices.Add(inner+i);
                    indices.Add(inner+i);indices.Add(outer+j);indices.Add(inner+j);
                }
            }
            int last=-1;
            void Ring(float radius,float height,int rgb,float brightness,int material,bool start=false){
                int index=points.Count;
                for(int i=0;i<Sides;i++){
                    float a=i*(2*Mathf.PI/Sides),cs=Mathf.Cos(a),sn=Mathf.Sin(a);
                    float distance=r*radius*Outline(cs,sn);
                    float u=cs*distance,v=sn*distance;
                    float z=u*dx+v*dy+backing[i]*radius*radius*.89f;
                    points.Add(origin+new Vector3(u,v,z)+normal*(height*r*relief));
                    finish.Add(Surface(rgb,brightness,material));
                    skin.Add(weights[anchor]);
                }
                if(!start && last>=0)Panel(last,index);
                last=index;
            }
            // Rolled edge, highlight ridge and dark inner rebate. Lettered
            // plaques retain an open centre so their original art stays visible.
            Ring(1,-.56f,rim,.36f,Metal);
            Ring(1,.002f,rim,.69f,Metal);
            Ring(.94f,.10f,rim,1.10f,Metal);
            Ring(.85f,.126f,rim,1,Metal);
            Ring(.785f,.05f,rim,.60f,Metal);
            if(stone==0){
                Ring(.775f,-.30f,rim,.36f,Metal);
                return;
            }
            Ring(.785f,.05f,stone,.50f,type,true);
            Ring(.715f,.155f,stone,.80f,type);
            Ring(.545f,.255f,stone,1.02f,type);
            Ring(.30f,.315f,stone,1.08f,type);
            int centre=points.Count;
            points.Add(origin+normal*(r*.332f*relief));
            finish.Add(Surface(stone,1.08f,type));
            skin.Add(weights[anchor]);
            for(int i=0;i<Sides;i++){
                indices.Add(last+i);indices.Add(last+(i+1)%Sides);indices.Add(centre);
            }
        }

        internal Mesh Build(string id,Transform rig,Transform[] bones,Matrix4x4[] bind,Material material,Vector2[] uv,Vector3[] normals,Texture2D paint,Vector4[] field)
        {
            if(id!="deepseek")IndexBinding(bones,field);
            FramingLocks(id,bones);
            switch(id){
                case "deepseek":
                    WhaleRibbon();
                    Set(2,1104,10.6f,Brass,0x26bfdc,lift:.0118f);
                    foreach(float y in new[]{1024,996.5f,963})Set(-1.75f,y,5.1f,Ink,0x27284c,Cut.Round,Enamel);
                    Set(34.6f,931,6.4f,Brass,Brass,Cut.Round,Metal);
                    Set(-35,931,6.4f,Brass,Brass,Cut.Round,Metal);
                    Set(31.5f,895.5f,6.15f,Brass,Brass,Cut.Round,Metal);
                    Set(-31.5f,895.5f,6.15f,Brass,Brass,Cut.Round,Metal);
                    break;
                case "kimi":
                    Set(-11,1125,17.1f,Silver,0);
                    Set(-10.4f,1062,5.1f,Ink,Ink,Cut.Round,Enamel);
                    Set(-11,1011,4.9f,Ink,Ink,Cut.Round,Enamel);
                    Set(30,957,7.7f,Silver,White);Set(-47,957,7.7f,Silver,White);
                    break;
                case "claude":
                    Set(1,1146,9,0xd78045,0xffb869);
                    Set(45,921,6,Brass,Brass,Cut.Round,Metal);
                    Set(-41,921,6,Brass,Brass,Cut.Round,Metal);
                    break;
                case "glm":
                    Set(6,1115,20.5f,Silver,0,Cut.Square);
                    foreach(float y in new[]{1057,1019,992,959})Set(6.6f,y,3.9f,Silver,Ink,Cut.Round,Enamel);
                    break;
                case "openai":
                    Set(1,1119,10,Silver,0xc6d8f6,Cut.Square);
                    Set(1,1095,9,Silver,0xbdd3f2,Cut.Square);
                    break;
                case "qwen":
                    Set(1.6f,1134,7,Brass,0x6494ec);
                    Set(1,1082,13,Brass,0x4886ee,Cut.Square);
                    break;
                case "gemini":
                    Set(-1.5f,1080,23.8f,Brass,0x9c76f1,Cut.Star);
                    Set(-1,1031,23.4f,Brass,0x72a3fa,Cut.Star);
                    break;
                case "xai":
                    Set(0,1064,18.1f,Brass,0);
                    Set(0,1026,9,Brass,0xfcaf74,Cut.Square);
                    break;
            }
            Tailor(id);
            int layerStart=points.Count;
            if(id=="deepseek")WhaleLayers(bones);else PortraitLayers(id,bones);
            if(points.Count==0)return null;
            var mesh=new Mesh{name="Cast garment settings"};
            mesh.SetVertices(points);mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();
            var shaped=mesh.normals;
            var pigment=new Vector4[points.Count];
            var fields=new Vector4[points.Count];
            var strands=flow.Count==0?null:new Vector2[points.Count];
            for(int i=0;i<points.Count;i++){
                if(i>=layerStart){
                    int j=i-layerStart;
                    var colour=finish[i];var point=points[i];
                    pigment[i]=new Vector4(colour.x,colour.y,colour.z,0);
                    shaped[i]=layerNormals[j];
                    if(cutGuide!=null && point.z>.055f && point.y>cutGuide.eye*.001f+.027f && flow[j].y<.51f)
                        pigment[i]=MergeRoot(point,colour,ref shaped[i],uv,normals,paint);
                    fields[i]=bend[j];
                    finish[i]=new Vector4(point.x,point.y,point.z,HairLayer);
                    strands[i]=flow[j];
                    continue;
                }
                if(finish[i].w!=Fringe)continue;
                var p=points[i];
                pigment[i]=MergeRoot(p,finish[i],ref shaped[i],uv,normals,paint);
                finish[i]=new Vector4(p.x,p.y,p.z,Fringe);
                fields[i].z=FocusMotion.Ease(-p.y,-1.325f,-1.240f)*(Mathf.Abs(p.x)>.041f?.19f:.61f);
            }
            if(strands!=null)mesh.SetUVs(0,strands);
            mesh.SetUVs(1,pigment);mesh.SetUVs(2,finish);
            // This renderer shares the portrait material with the animated hair.
            // Supply an explicit zero hair mask instead of a missing UV stream.
            mesh.SetUVs(3,fields);
            mesh.bindposes=bind;mesh.boneWeights=skin.ToArray();
            mesh.normals=shaped;mesh.RecalculateBounds();
            var go=new GameObject("Garment settings");
            go.transform.SetParent(rig,false);
            var renderer=go.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh=mesh;renderer.bones=bones;renderer.rootBone=bones[0];
            renderer.sharedMaterial=material;
            renderer.updateWhenOffscreen=true;
            return mesh;
        }
    }
}
