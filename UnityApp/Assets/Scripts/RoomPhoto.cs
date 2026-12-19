using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace WhaleFocus
{
    // Only a square thumbnail is stored with the outfit. No file path or metadata.
    internal static class RoomPhoto
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct OpenFile
        {
            public int size;
            public IntPtr owner,instance;
            public string filter;
            public IntPtr custom;
            public int maxCustom,index;
            public IntPtr file;
            public int capacity;
            public IntPtr fileTitle;
            public int titleCapacity;
            public IntPtr initialDir;
            public string title;
            public int flags;
            public short offset,extension;
            public IntPtr defExt,data,hook,template,reserved;
            public int reserved2,flagsEx;
        }
        [DllImport("comdlg32.dll",CharSet=CharSet.Unicode)]
        static extern bool GetOpenFileNameW(ref OpenFile input);
        [DllImport("user32.dll")] static extern IntPtr GetActiveWindow();
#endif
        internal static bool Pick(out string image,out string feedback)
        {
            image=null;feedback="";
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            const int capacity=32768;
            var buf=Marshal.AllocHGlobal(capacity*2);
            try{
                Marshal.WriteInt16(buf,0);
                var request=new OpenFile{
                    size=Marshal.SizeOf(typeof(OpenFile)),owner=GetActiveWindow(),
                    filter="照片 (PNG / JPG)\0*.png;*.jpg;*.jpeg\0\0",index=1,
                    title="选择房间照片",file=buf,capacity=capacity,flags=0x81808
                };
                if(!GetOpenFileNameW(ref request))return false;
                image=Read(Marshal.PtrToStringUni(buf));
            }catch(Exception){feedback="请选择 16 MB 以内的 PNG 或 JPG";return false;}
            finally{Marshal.FreeHGlobal(buf);}
            feedback="照片已预览，保存后生效";
            return true;
#else
            feedback="请在 Windows 版中选择照片";
            return false;
#endif
        }
        static int U16(byte[] b,int i)=>b[i]*256+b[i+1];
        static bool SafeSize(byte[] b,int limit)
        {
            if(b.Length<24)return false;
            if(b[0]==137 && b[1]==80 && b[2]==78 && b[3]==71)
                return U16(b,16)==0 && U16(b,20)==0 && U16(b,18)<=limit && U16(b,22)<=limit;
            if(b[0]!=255 || b[1]!=216)return false;
            for(int i=2;i+9<b.Length && b[i]==255;){
                int tag=b[i+1];
                if(tag==255){i++;continue;}
                if(tag==192 || tag==193 || tag==194)return U16(b,i+5)<=limit && U16(b,i+7)<=limit;
                int n=U16(b,i+2);
                if(n<2 || tag==218)return false;
                i+=n+2;
            }
            return false;
        }
        internal static string Read(string path)
        {
            if(new FileInfo(path).Length>16*1024*1024)throw new InvalidDataException();
            var bytes=File.ReadAllBytes(path);
            if(!SafeSize(bytes,6144))throw new InvalidDataException();
            var src=new Texture2D(2,2,TextureFormat.RGB24,false);
            var dst=new Texture2D(320,320,TextureFormat.RGB24,false);
            var previous=RenderTexture.active;
            var target=RenderTexture.GetTemporary(320,320,0,RenderTextureFormat.ARGB32);
            try{
                if(!ImageConversion.LoadImage(src,bytes,true))throw new InvalidDataException();
                float edge=Mathf.Min(src.width,src.height);
                var scale=new Vector2(edge/src.width,edge/src.height);
                Graphics.Blit(src,target,scale,(Vector2.one-scale)*.5f);
                RenderTexture.active=target;
                dst.ReadPixels(new Rect(0,0,320,320),0,0);
                return Convert.ToBase64String(ImageConversion.EncodeToJPG(dst,87));
            }finally{
                RenderTexture.active=previous;
                RenderTexture.ReleaseTemporary(target);
                WindowSky.Release(src);WindowSky.Release(dst);
            }
        }
        internal static Texture2D Decode(string value)
        {
            if(string.IsNullOrEmpty(value) || value.Length>300000)return null;
            Texture2D tex=null;
            try{
                var bytes=Convert.FromBase64String(value);
                if(!SafeSize(bytes,320))return null;
                tex=new Texture2D(2,2,TextureFormat.RGB24,true);
                if(ImageConversion.LoadImage(tex,bytes,true))return tex;
            }catch(Exception){ }
            if(tex)WindowSky.Release(tex);
            return null;
        }
    }
}
