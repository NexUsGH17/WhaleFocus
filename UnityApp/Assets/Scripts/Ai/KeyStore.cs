using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Runtime.InteropServices;
using System.ComponentModel;
using UnityEngine;

namespace WhaleFocus.Ai
{
    // Version 1 is read-only. Version 2 uses Windows user-scope DPAPI.
    public class KeyStore
    {
        [DataContract]
        sealed class KeyFile
        {
            [DataMember(Name = "version", Order = 0, IsRequired = true)]
            public int Version;
            [DataMember(Name = "keys", Order = 1, IsRequired = true)]
            public Dictionary<string, string> Keys;
        }

        static readonly byte[] Salt = Encoding.UTF8.GetBytes("WhaleFocus.keys.v1");
        static readonly Encoding Utf8 = new UTF8Encoding(false, true);
        Dictionary<string, string> keys = new Dictionary<string, string>();

        public string FilePath { get; }
        public KeyStore(string dir = null)
        {
            FilePath = Path.Combine(dir ?? Application.persistentDataPath, "whalefocus.keys.json");
        }

        public string Get(string providerId) => keys.TryGetValue(providerId, out var value) ? value : "";
        public void Set(string providerId, string apiKey) => keys[providerId] = apiKey ?? "";
        public void Remove(string providerId) => keys.Remove(providerId);
        public bool Has(string providerId) => keys.ContainsKey(providerId);

        static byte[] Xor(byte[] bytes)
        {
            for (int i = 0; i < bytes.Length; i++) bytes[i] ^= Salt[i % Salt.Length];
            return bytes;
        }

        static string Deobfuscate(string value) =>
            Utf8.GetString(Xor(Convert.FromBase64String(value)));

        static DataContractJsonSerializer Serializer() => new DataContractJsonSerializer(
            typeof(KeyFile), new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true });

        public bool ReadFailed {get;private set;}
        public bool Legacy {get;private set;}

        [StructLayout(LayoutKind.Sequential)]
        struct Blob { public int size; public IntPtr bytes; }
        [DllImport("crypt32.dll", SetLastError=true, ExactSpelling=true)]
        static extern bool CryptProtectData(ref Blob input, IntPtr description, IntPtr entropy,
            IntPtr reserved, IntPtr prompt, int flags, out Blob output);
        [DllImport("crypt32.dll", SetLastError=true, ExactSpelling=true)]
        static extern bool CryptUnprotectData(ref Blob input, IntPtr description, IntPtr entropy,
            IntPtr reserved, IntPtr prompt, int flags, out Blob output);
        [DllImport("kernel32.dll", ExactSpelling=true)]
        static extern IntPtr LocalFree(IntPtr memory);

        internal static string Transform(string value,bool protect)
        {
            if(value=="")return "";
            var bytes=protect?Utf8.GetBytes(value):Convert.FromBase64String(value);
            var handle=GCHandle.Alloc(bytes,GCHandleType.Pinned);
            var output=new Blob();
            byte[] result=null;
            try{
                var input=new Blob{size=bytes.Length,bytes=handle.AddrOfPinnedObject()};
                var nil=IntPtr.Zero;
                const int noUI=1;
                bool ok=protect?CryptProtectData(ref input,nil,nil,nil,nil,noUI,out output)
                    :CryptUnprotectData(ref input,nil,nil,nil,nil,noUI,out output);
                if(!ok)throw new Win32Exception(Marshal.GetLastWin32Error());
                result=new byte[output.size];
                Marshal.Copy(output.bytes,result,0,result.Length);
                return protect?Convert.ToBase64String(result):Utf8.GetString(result);
            }finally{
                Array.Clear(bytes,0,bytes.Length);
                handle.Free();
                if(result!=null)Array.Clear(result,0,result.Length);
                if(output.bytes!=IntPtr.Zero){
                    if(!protect && result!=null)Marshal.Copy(result,0,output.bytes,result.Length);
                    LocalFree(output.bytes);
                }
            }
        }

        public void Save()=>Write(keys);

        public void Apply(Dictionary<string,string> changes)
        {
            var next=new Dictionary<string,string>(keys);
            bool dirty=Legacy;
            foreach(var entry in changes){
                string value=(entry.Value??"").Trim();
                if(Get(entry.Key)==value)continue;
                dirty=true;
                if(value.Length==0)next.Remove(entry.Key);
                else next[entry.Key]=value;
            }
            if(!dirty)return;
            Write(next);
            keys=next;
        }

        void Write(Dictionary<string,string> values)
        {
            if(ReadFailed)throw new InvalidDataException("Key file unavailable");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(FilePath)));
            var encoded = new Dictionary<string, string>();
            foreach (var entry in values) encoded.Add(entry.Key, Transform(entry.Value,true));
            var data = new KeyFile { Version = 2, Keys = encoded };
            string tmp = FilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var file = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    Serializer().WriteObject(file, data);
                    file.Flush(true);
                }
                // 首次保存用同目录重命名；已有文件则整体替换。
                if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null);
                else
                {
                    try { File.Move(tmp, FilePath); }
                    catch (IOException) when (File.Exists(FilePath)) { File.Replace(tmp, FilePath, null); }
                }
            }
            finally { File.Delete(tmp); }
            Legacy=false;
        }

        public void Load()
        {
            ReadFailed=Legacy=false;
            // 首次运行没有文件是正常状态，不报警告
            if (!File.Exists(FilePath))
            {
                keys.Clear();
                return;
            }
            try
            {
                var decoded = new Dictionary<string, string>();
                using (var file = File.OpenRead(FilePath))
                {
                    var data = (KeyFile)Serializer().ReadObject(file);
                    if (data == null || (data.Version != 1 && data.Version != 2) || data.Keys == null)
                        throw new SerializationException("密钥文件格式错误");
                    foreach (var entry in data.Keys)
                        decoded.Add(entry.Key,data.Version==1?Deobfuscate(entry.Value):Transform(entry.Value,false));
                    Legacy=data.Version==1;
                }
                keys = decoded;
            }
            catch (Exception ex)
            {
                keys.Clear();
                ReadFailed=true;
                // 只记录异常类型，避免将密钥或文件内容写进日志。
                Debug.LogWarning("KeyStore 读取失败：" + ex.GetType().Name);
            }
        }
    }
}
