using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace WhaleFocus.Ai
{
    // No shell. All paths in the model protocol are relative to the selected folder.
    public sealed class AgentWorkspace
    {
        const int MaxBytes=256*1024;
        static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
        static readonly HashSet<string> Extensions=new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".cs",".h",".c",".hpp",".cpp",".cc",".rs",".go",".java",".kt",".py",".js",".ts",".jsx",".tsx",
            ".css",".html",".vue",".lua",".md",".txt",".json",".xml",".asmdef",".shader",".hlsl",".cginc",".toml",".yml",".yaml",".csproj"
        };
        static readonly HashSet<string> Ignored=new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "bin","obj","Library","Temp","Logs","Build","Builds","UserSettings","node_modules","target","dist",
            "vendor","__pycache__","AppData","Windows","Program Files","Program Files (x86)","ProgramData"
        };
        static readonly Regex Sensitive=new Regex(@"(?:secret|credential|password|api[_-]?key|token|^keys?\.|^id_rsa|^appsettings|^launchsettings|^auth\.|^config\.local)",RegexOptions.IgnoreCase);
        static readonly Regex PrivateText=new Regex(@"-----BEGIN [A-Z ]*PRIVATE KEY|(?:sk-|xai-|AQ\.|AIza)[A-Za-z0-9_.-]{18,}|[0-9a-f]{32}\.[A-Za-z0-9_-]{16,}|gh[pousr]_[A-Za-z0-9_]{20,}|(?:password|api[_-]?key|access[_-]?token|client[_-]?secret)[""']?\s*[:=]\s*[""']?[\w+/.=-]{8,}",RegexOptions.IgnoreCase);
        static readonly Regex Device=new Regex(@"^(?:CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])(?:\.|$)",RegexOptions.IgnoreCase);
        public string Root {get;}
        readonly Dictionary<string,string> read=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        public static bool SensitiveText(string value)=>PrivateText.IsMatch(value??"");

        public AgentWorkspace(string root)
        {
            root=(root??"").Trim().Trim('"');
            if(root.Length<4 || !Regex.IsMatch(root,@"^[A-Za-z]:[\\/]") || root.IndexOf(':',2)>=0)
                throw new IOException("请填写本机项目文件夹的完整路径");
            Root=Path.GetFullPath(root).TrimEnd('\\','/');
            if(!Directory.Exists(Root) || Root.Length<=3 ||
               string.Equals(Root,Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),StringComparison.OrdinalIgnoreCase))
                throw new IOException("请选择具体的项目目录");
            CheckRoot();
        }

        void CheckRoot()
        {
            for(var d=new DirectoryInfo(Root);d!=null;d=d.Parent)
                if((d.Attributes & FileAttributes.ReparsePoint)!=0)
                    throw new IOException("不支持链接或目录联接");
        }

        static void ValidateName(string part)
        {
            if(string.IsNullOrWhiteSpace(part) || part[0]=='.' || part.Trim()!=part || part.EndsWith(".") ||
               part.IndexOfAny(Path.GetInvalidFileNameChars())>=0 || part.Contains(":") ||
               part.StartsWith("whalefocus.keys.",StringComparison.OrdinalIgnoreCase) ||
               part.StartsWith("whalefocus.save.",StringComparison.OrdinalIgnoreCase) ||
               part.StartsWith("whale-thread-",StringComparison.OrdinalIgnoreCase) ||
               Ignored.Contains(part) || Device.IsMatch(part) || Sensitive.IsMatch(part))
                throw new IOException("路径被排除");
        }

        string Resolve(string name,bool directory=false,bool create=false)
        {
            CheckRoot();
            if(directory && (string.IsNullOrEmpty(name) || name=="."))return Root;
            if(string.IsNullOrWhiteSpace(name) || Path.IsPathRooted(name))throw new IOException("只允许相对路径");
            string path=Root;
            string[] parts=name.Split('/','\\');
            for(int i=0;i<parts.Length;i++)
            {
                ValidateName(parts[i]);
                path=Path.Combine(path,parts[i]);
                bool last=i==parts.Length-1;
                if(last && create && !File.Exists(path) && !Directory.Exists(path))continue;
                var attr=File.GetAttributes(path);
                if((attr&(FileAttributes.ReparsePoint|FileAttributes.Hidden|FileAttributes.System))!=0)
                    throw new IOException("不读取链接、隐藏或系统文件");
                if(((attr&FileAttributes.Directory)!=0)!=(!last || directory))throw new IOException("路径类型不符");
            }
            if(!directory && !Extensions.Contains(Path.GetExtension(path)))throw new IOException("不支持此文件类型");
            return path;
        }

        string Relative(string path)=>path.Substring(Root.Length+1).Replace('\\','/');
        public string List(string folder)
        {
            var result=new StringBuilder();
            int count=0;
            foreach(var path in Directory.EnumerateFileSystemEntries(Resolve(folder,true)))
            {
                if(++count>320 || result.Length>3600){result.AppendLine("…已截断");break;}
                try
                {
                    string rel=Relative(path);
                    bool dir=Directory.Exists(path);
                    Resolve(rel,dir);
                    result.AppendLine(rel+(dir?"/":""));
                }
                catch(IOException){}catch(UnauthorizedAccessException){}
            }
            return result.Length==0?"没有可读条目":result.ToString();
        }

        static string Load(string path,out bool bom)
        {
            using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                if(file.Length>MaxBytes) throw new IOException("文件超过 256 KiB");
                var bytes=new byte[(int)file.Length];
                int n=0;
                while(n<bytes.Length)
                {
                    int step=file.Read(bytes,n,bytes.Length-n);
                    if(step==0)throw new EndOfStreamException();
                    n+=step;
                }
                bom=n>=3 && bytes[0]==239 && bytes[1]==187 && bytes[2]==191;
                var text=Utf8.GetString(bytes,bom?3:0,n-(bom?3:0));
                if(text.IndexOf('\0')>=0 || PrivateText.IsMatch(text))throw new IOException("二进制或疑似含有密钥");
                return text;
            }
        }

        public string Read(string name,int start=1)
        {
            string path=Resolve(name);
            string snapshot=Load(path,out _);
            string[] lines=snapshot.Replace("\r\n","\n").Split('\n');
            start=Math.Max(1,start);
            if(start>lines.Length)throw new IOException("超出行号");
            var result=new StringBuilder();
            for(int i=start-1;i<lines.Length;i++)
            {
                if(result.Length>4600 || i-start>=118){result.AppendLine("…下次从 "+(i+1)+" 行读取");break;}
                var line=lines[i];
                result.AppendLine((i+1)+" | "+(line.Length>1000?line.Substring(0,1000)+"…":line));
            }
            read[path]=snapshot;
            return result.ToString();
        }

        public string Search(string folder,string term)
        {
            if(string.IsNullOrWhiteSpace(term) || term.Length>120)throw new IOException("搜索词需为 1–120 字");
            var queue=new Queue<string>();
            queue.Enqueue(Resolve(folder,true));
            var result=new StringBuilder();
            int files=0,entries=0,hits=0;
            long total=0;
            while(queue.Count>0)
            {
                var dir=queue.Dequeue();
                foreach(var item in Directory.EnumerateFileSystemEntries(dir))
                {
                    if(++entries>3000 || files>=300 || total>6*1024*1024 || hits>=24 || result.Length>3900)
                        return result+"…搜索已截断，可缩小目录";
                    try
                    {
                        var rel=Relative(item);
                        if(Directory.Exists(item)){queue.Enqueue(Resolve(rel,true));continue;}
                        string path=Resolve(rel);
                        files++;
                        var data=Load(path,out _);
                        total+=data.Length;
                        int line=0;
                        using(var reader=new StringReader(data))
                        {
                            string t;
                            while((t=reader.ReadLine())!=null)
                            {
                                line++;
                                int idx=t.IndexOf(term,StringComparison.OrdinalIgnoreCase);
                                if(idx<0)continue;
                                int first=Math.Max(0,idx-40);
                                result.AppendLine(rel+":"+line+" "+t.Substring(first,Math.Min(t.Length-first,155)));
                                if(++hits>=24)break;
                            }
                        }
                    }
                    catch(IOException){}catch(UnauthorizedAccessException){}catch(DecoderFallbackException){}
                }
            }
            return hits==0?"没有匹配项":result.ToString();
        }

        public sealed class Proposal
        {
            internal string path,original,updated,removed,added;
            internal int line;
            internal bool bom;
            public string Preview {get;internal set;}
        }

        public Proposal Propose(string name,string before,string after,bool create)
        {
            string path=Resolve(name,false,create);
            if(after==null || after.Length>4000 || after.IndexOf('\0')>=0 || (before?.Length??0)>4000)
                throw new IOException("单次改动过长或无效");
            var p=new Proposal{path=path};
            int line=1;
            if(create)
            {
                if(File.Exists(path) || Directory.Exists(path) || string.IsNullOrWhiteSpace(after))
                    throw new IOException("创建仅适用于不存在的非空文件");
                before="";p.updated=after;
            }
            else
            {
                if(!read.ContainsKey(path) || string.IsNullOrEmpty(before)) throw new IOException("请先读取文件并给出准确的原文");
                p.original=Load(path,out p.bom);
                if(read[path]!=p.original)throw new IOException("文件在读取后已变化，请重新读取");
                string nl=p.original.Contains("\r\n")?"\r\n":"\n";
                before=before.Replace("\r\n","\n").Replace("\n",nl);
                after=after.Replace("\r\n","\n").Replace("\n",nl);
                int at=p.original.IndexOf(before,StringComparison.Ordinal);
                if(at<0 || p.original.IndexOf(before,at+1,StringComparison.Ordinal)>=0 || before==after)
                    throw new IOException("原文需唯一匹配，修改内容不能相同");
                for(int i=0;i<at;i++)if(p.original[i]=='\n')line++;
                p.updated=p.original.Substring(0,at)+after+p.original.Substring(at+before.Length);
            }
            if(PrivateText.IsMatch(p.updated) || Utf8.GetByteCount(p.updated)>MaxBytes)throw new IOException("改动疑似含有密钥或文件过大");
            p.removed=before;p.added=after;p.line=line;
            p.Preview=(create?"新建 ":"修改 ")+Relative(path)+"  第 "+line+" 行\n- "+before.Replace("\n","\n- ")+"\n+ "+after.Replace("\n","\n+ ");
            return p;
        }

        public Proposal Revert(Proposal p)
        {
            if(p==null || p.original==null)throw new IOException("仅能撤销上一次对已有文件的修改");
            string path=Resolve(Relative(p.path));
            if(path!=p.path || Load(path,out bool bom)!=p.updated || bom!=p.bom)
                throw new IOException("文件在写入后已变化，已保留外部修改");
            return new Proposal{path=path,original=p.updated,updated=p.original,bom=p.bom,
                removed=p.added,added=p.removed,line=p.line,
                Preview="撤销 "+Relative(path)+"  第 "+p.line+" 行\n- "+p.added.Replace("\n","\n- ")+"\n+ "+p.removed.Replace("\n","\n+ ")};
        }

        public void Apply(Proposal p)
        {
            bool create=p.original==null;
            string path=Resolve(Relative(p.path),false,create);
            if(path!=p.path)throw new IOException("项目已更改");
            var encoding=new UTF8Encoding(p.bom,true);
            string tmp=Path.Combine(Path.GetDirectoryName(path),".wf-"+Guid.NewGuid().ToString("N")+".tmp");
            try
            {
                using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                using(var writer=new StreamWriter(stream,encoding))writer.Write(p.updated);
                if(create)File.Move(tmp,path);
                else
                {
                    if(Load(path,out bool bom)!=p.original || bom!=p.bom)throw new IOException("文件已变化，请重新生成修改");
                    File.Replace(tmp,path,null);
                }
                read.Remove(path);
            }
            finally{if(File.Exists(tmp))File.Delete(tmp);}
        }
    }
}
