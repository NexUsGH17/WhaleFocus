using System;
using System.IO;
using System.Text;
using WhaleFocus.Ai;
class CheckWorkspace
{
    static int n;
    static void Verify(bool ok,string name)
    {
        if(!ok)throw new Exception(name);
        n++;
    }
    static void Deny(Action a,string name)
    {
        try{a();}catch(IOException){n++;return;}
        throw new Exception("not rejected: "+name);
    }
    static void Main()
    {
        var root=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"whale-"+Guid.NewGuid().ToString("N"))).FullName;
        string file=Path.Combine(root,"item.cs");
        string created=Path.Combine(root,"note.md");
        var f=new AgentWorkspace(root);
        try
        {
            foreach (var start in new[] {"sk-ms-", "sk-sp-H.", "xai-", "AQ.", "AIza", new string('a',32)+"."})
                Verify(AgentWorkspace.SensitiveText("value "+start+new string('X',45)), "credential filter");
            File.WriteAllText(file,"alpha\r\nbeta\r\nalpha\r\n",new UTF8Encoding(true));
            File.WriteAllText(Path.Combine(root,".env"),"hidden");
            File.WriteAllText(Path.Combine(root,"sample.json"),"{\"password\":\"abcdefghijk\"}");
            Verify(f.List(".").Contains("item.cs") && !f.List(".").Contains(".env"),"list");
            Verify(f.Search(".","BETA").Contains("item.cs:2"),"search");
            Verify(!f.Search(".","abcdefghijk").Contains("abcdefghijk"),"redaction");
            foreach(var name in new[]{"WhaleFocus.Keys.json","whalefocus.save.json","whale-thread-123.txt"}){
                File.WriteAllText(Path.Combine(root,name),"private-whale-fixture");
                Deny(()=>f.Read(name),"local WhaleFocus data");
            }
            Verify(!f.Search(".","private-whale-fixture").Contains("private-whale-fixture"),"private search");
            Deny(()=>f.Read("../escape.md"),"relative");
            Deny(()=>f.Read(file),"absolute");
            Deny(()=>f.Read(".env"),"hidden");
            Deny(()=>f.Read("sample.json"),"secret");
            Deny(()=>f.Read("item.cs:stream"),"ADS");
            Deny(()=>f.Propose("item.cs","alpha","z",false),"unread");
            Verify(f.Read("item.cs",2).StartsWith("2 | beta"),"read from");
            Deny(()=>f.Propose("item.cs","alpha","z",false),"ambiguous");
            var p=f.Propose("item.cs","beta","gamma",false);
            Verify(p.Preview.Contains("- beta") && p.Preview.Contains("+ gamma"),"diff");
            Verify(File.ReadAllText(file).Contains("beta"),"no implicit write");
            File.AppendAllText(file,"external");
            Deny(()=>f.Apply(p),"stale");
            Verify(File.ReadAllText(file).EndsWith("external"),"preserve");
            f.Read("item.cs");
            Deny(()=>f.Propose("item.cs","missing","ok",false),"missing text");
            var change=f.Propose("item.cs","beta\nalpha","ok\nchanged",false);
            f.Apply(change);
            Verify(File.ReadAllText(file).Contains("ok\r\nchanged"),"CRLF");
            Verify(File.ReadAllBytes(file)[0]==239,"BOM");
            var inverse=f.Revert(change);
            File.AppendAllText(file,"newer");
            Deny(()=>f.Apply(inverse),"stale undo");
            Deny(()=>f.Revert(change),"stale undo preview");
            Deny(()=>f.Propose("item.cs","ok","test",false),"stale read");
            var q=f.Propose("note.md","","新文件",true);
            Verify(!File.Exists(created),"wait");
            f.Apply(q);
            Verify(File.ReadAllText(created)=="新文件","new");
            Deny(()=>f.Propose("note.md","","z",true),"overwrite");
            Deny(()=>f.Propose("bad.exe","","z",true),"extension");
            Deny(()=>f.Propose("nul.cs","","z",true),"device");
            Deny(()=>f.Propose("../bad.md","","z",true),"create outside");
            Console.WriteLine("Workspace PASS "+n);
        }
        finally
        {
            File.Delete(file); File.Delete(created);
            File.Delete(Path.Combine(root,".env")); File.Delete(Path.Combine(root,"sample.json"));
            foreach(var name in new[]{"WhaleFocus.Keys.json","whalefocus.save.json","whale-thread-123.txt"})
                File.Delete(Path.Combine(root,name));
            Directory.Delete(root);
        }
    }
}
