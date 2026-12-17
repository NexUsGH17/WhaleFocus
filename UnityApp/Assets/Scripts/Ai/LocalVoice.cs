using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEngine;

namespace WhaleFocus.Ai
{
    // Windows desktop speech runs outside Unity's Mono profile. All modes are
    // local. Neither the speech text nor the transcript appears in command lines.
    internal sealed class LocalVoice : IDisposable
    {
        readonly string root=Path.GetDirectoryName(Application.dataPath);
        Process process;
        string wavePath;
        bool listening;
        float deadline;
        public bool Listening => listening && process!=null;
        public bool Busy => process!=null;
        public bool PiperReady =>
            File.Exists(Path.Combine(root,"Piper","piper.exe")) &&
            File.Exists(Path.Combine(root,"Piper","voice.onnx")) &&
            File.Exists(Path.Combine(root,"Piper","voice.onnx.json"));

        public string Begin(string text,bool piper)
        {
            Dispose();
            listening=text==null;
            if (piper && !PiperReady) return "请先安装本地 Piper 和中文音色";
            string file=piper?Path.Combine(root,"Piper","piper.exe"):Path.Combine(root,"WhaleVoice.exe");
            if(!File.Exists(file))return "找不到语音组件，请检查安装目录";
            try
            {
                if(piper)wavePath=Path.Combine(Application.temporaryCachePath,"wf-"+Guid.NewGuid().ToString("N")+".wav");
                var start=new ProcessStartInfo
                {
                    FileName=file,WorkingDirectory=Path.GetDirectoryName(file),
                    Arguments=piper?"--model voice.onnx --output_file \""+wavePath+"\"":listening?"listen":"say",
                    UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,
                    RedirectStandardInput=!listening,RedirectStandardOutput=listening
                };
                process=Process.Start(start);
                if(!listening)
                {
                    string line=text.Replace('\r',' ').Replace('\n',' ').Trim();
                    if(line.Length>350)line=line.Substring(0,char.IsHighSurrogate(line[349])?349:350);
                    var data=Encoding.UTF8.GetBytes(line);
                    if(!piper) data=Encoding.ASCII.GetBytes(Convert.ToBase64String(data));
                    var input=process.StandardInput.BaseStream;
                    input.Write(data,0,data.Length);
                    input.WriteByte(10);
                    process.StandardInput.Close();
                }
                deadline=Time.realtimeSinceStartup+(listening?10f:110f);
                return null;
            }
            catch(Exception){Dispose();return "语音组件无法启动";}
        }

        public void Poll(Action<string> draft,Action<string> notice,Action<string> play)
        {
            if(!Busy)return;
            try
            {
                if(!process.HasExited)
                {
                    if(Time.realtimeSinceStartup<deadline)return;
                    Dispose();notice("语音超时，已停止");return;
                }
                int code=process.ExitCode;
                if(code!=0)
                {
                    notice(wavePath!=null?"Piper 合成失败，请检查音色":code==3?"未找到 Windows 中文识别包":
                        code==4?"没听清，请再说一次":code==5?"未找到 Windows 中文音色":
                        listening?"听写失败，请检查麦克风权限和识别包":"朗读失败，请检查语音组件");
                }
                else if(listening)
                    draft(Encoding.UTF8.GetString(Convert.FromBase64String(process.StandardOutput.ReadToEnd().Trim())));
                else if(wavePath!=null)
                {
                    var path=wavePath;
                    wavePath=null;
                    play(path);
                }
            }
            catch(Exception){notice("语音处理失败");}
            finally {if(process!=null && process.HasExited) Dispose();}
        }

        public static void RemoveWave(string path)
        {
            if(path==null)return;
            try{File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}
        }

        public void Dispose()
        {
            if(process!=null)
            {
                try{if(!process.HasExited)process.Kill();}catch(Exception){}
                process.Dispose();
                process=null;
            }
            RemoveWave(wavePath);
            wavePath=null;
        }
    }
}
