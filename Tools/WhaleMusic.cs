// Out-of-process WinRT adapter for the Windows player. One request, one UTF-8
// JSON line. No shell, network, media history or input emulation.
using System;
using System.Text;
using System.Runtime.InteropServices;
using System.IO;
using System.Threading;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using Windows.Foundation;
using Windows.Media.Control;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Manager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using Status = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

internal static class WhaleMusic
{
    sealed class View
    {
        public string source="", title="", artist="", error="";
        public int token, index, count;
        public bool playing, canPlay, canPause, previous, next, seek;
        public long elapsed, duration;
    }
    static Manager manager;
    static Session selected;
    static int token;

    // This thread belongs to the helper. A hung player must never stall Unity.
    static T Finish<T>(IAsyncOperation<T> operation)
    {
        var timer = System.Diagnostics.Stopwatch.StartNew();
        while(operation.Status == AsyncStatus.Started) {
            if(timer.ElapsedMilliseconds > 1800) {
                operation.Cancel();
                throw new TimeoutException();
            }
            Thread.Sleep(12);
        }
        return operation.GetResults();
    }

    static string Clean(string value)
    {
        var s = new StringBuilder();
        foreach(char c in value ?? "") {
            if (s.Length >= 160) break;
            if (!char.IsControl(c) && c!='\u2028' && c!='\u2029') s.Append(c);
        }
        if(s.Length>0 && char.IsHighSurrogate(s[s.Length-1])) s.Length--;
        return s.ToString().Trim();
    }
    static string Name(Session item)
    {
        string id=item.SourceAppUserModelId ?? "";
        string lower=id.ToLowerInvariant();
        if (lower.Contains("cloudmusic") || lower.Contains("neteasemusic")) return "网易云音乐";
        if (lower.Contains("qqmusic")) return "QQ 音乐";
        if (lower.Contains("kugou")) return "酷狗音乐";
        if (lower.Contains("kuwo")) return "酷我音乐";
        if (lower.Contains("spotify")) return "Spotify";
        if (lower.Contains("applemusic")) return "Apple Music";
        if (lower.Contains("zunemusic")) return "媒体播放器";
        if (lower.Contains("msedge")) return "Edge";
        if (lower.Contains("chrome")) return "Chrome";
        if (lower.Contains("firefox")) return "Firefox";
        id=id.Substring(Math.Max(id.LastIndexOf('\\'),id.LastIndexOf('/'))+1);
        if(id.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)) id=id.Substring(0,id.Length-4);
        if(id.Contains("!")) id=id.Split('!')[0].Split('_')[0];
        id=Clean(id);
        return id.Length==0?"桌面媒体":id;
    }
    static bool IsMusic(Session s)
    {
        var name=Name(s);
        return name=="网易云音乐" || name=="QQ 音乐" || name=="酷狗音乐" ||
            name=="酷我音乐" || name=="Spotify" || name=="Apple Music" || name=="媒体播放器";
    }
    static int Rank(Session s,Session current)
    {
        return (s.GetPlaybackInfo().PlaybackStatus==Status.Playing?4:0)
             + (IsMusic(s)?2:0) + (s==current?1:0);
    }

    static bool Control(string command,string[] parts,Session session)
    {
        var p=session.GetPlaybackInfo();
        var c=p.Controls;
        switch(command) {
            case "play":
                if(p.PlaybackStatus==Status.Playing)return true;
                if(c.IsPlayEnabled)return Finish(session.TryPlayAsync());
                return c.IsPlayPauseToggleEnabled && Finish(session.TryTogglePlayPauseAsync());
            case "pause":
                if(p.PlaybackStatus!=Status.Playing)return true;
                if(c.IsPauseEnabled)return Finish(session.TryPauseAsync());
                return c.IsPlayPauseToggleEnabled && Finish(session.TryTogglePlayPauseAsync());
            case "next": return c.IsNextEnabled && Finish(session.TrySkipNextAsync());
            case "prev": return c.IsPreviousEnabled && Finish(session.TrySkipPreviousAsync());
            case "seek":
                long ms;
                if(!c.IsPlaybackPositionEnabled || parts.Length!=3 || !long.TryParse(parts[2],out ms)) return false;
                var timeline=session.GetTimelineProperties();
                if(ms<0 || ms>(timeline.EndTime-timeline.StartTime).TotalMilliseconds) return false;
                TimeSpan target=timeline.StartTime+TimeSpan.FromMilliseconds(ms);
                if(timeline.MaxSeekTime>timeline.MinSeekTime &&
                   (target<timeline.MinSeekTime || target>timeline.MaxSeekTime)) return false;
                return Finish(session.TryChangePlaybackPositionAsync(target.Ticks));
            default: return false;
        }
    }
    static View Process(string line)
    {
        if(manager==null) manager=Finish(Manager.RequestAsync());
        var parts=line.Split(' ');
        var command=parts[0];
        int expected;
        bool known=parts.Length>=2 && int.TryParse(parts[1],out expected) && expected==token;
        var current=manager.GetCurrentSession();
        var list=new List<Session>();
        foreach(var s in manager.GetSessions()) {
            try{if(s.GetPlaybackInfo().PlaybackStatus!=Status.Closed)list.Add(s);}catch{}
        }
        var view=new View { count=list.Count };
        if(list.Count==0) {
            if(selected!=null)token++;
            selected=null;
            return view;
        }
        // Pin the actual session, not the system default which changes on every
        // browser play. Never forward a pending click to a replacement session.
        int pos=list.IndexOf(selected);
        if(pos<0) {
            known=false;
            pos=0;
            for(int i=1;i<list.Count;i++) if(Rank(list[i],current)>Rank(list[pos],current))pos=i;
            selected=list[pos];
            token++;
        }
        if(command=="status"){
            view.playing=selected.GetPlaybackInfo().PlaybackStatus==Status.Playing;
            return view;
        }
        if(command!="poll") {
            if(!known) view.error="changed";
            else if(command=="source") {
                pos=(pos+1)%list.Count;
                selected=list[pos];
                token++;
            } else {
                try{if(!Control(command,parts,selected))view.error="refused";}
                catch{view.error="refused";}
            }
        }
        var state=selected.GetPlaybackInfo();
        view.index=pos+1;
        view.source=Name(selected);
        view.token=token;
        view.playing=state.PlaybackStatus==Status.Playing;
        view.canPause=state.Controls.IsPauseEnabled || state.Controls.IsPlayPauseToggleEnabled;
        view.canPlay=state.Controls.IsPlayEnabled || state.Controls.IsPlayPauseToggleEnabled;
        view.previous=state.Controls.IsPreviousEnabled;
        view.next=state.Controls.IsNextEnabled;
        try{
            var time=selected.GetTimelineProperties();
            long total=(long)(time.EndTime-time.StartTime).TotalMilliseconds;
            if(total>0 && total<604800000) {
                view.duration=total;
                double posMs=(time.Position-time.StartTime).TotalMilliseconds;
                // Some players only update the timeline on a seek or status change.
                if(view.playing && time.LastUpdatedTime!=default(DateTimeOffset)) {
                    double age=(DateTimeOffset.UtcNow-time.LastUpdatedTime).TotalMilliseconds;
                    if(age>0 && age<total) posMs+=age*(state.PlaybackRate ?? 1.0);
                }
                view.elapsed=Math.Min(total,Math.Max(0,(long)posMs));
                view.seek=state.Controls.IsPlaybackPositionEnabled;
            }
        }catch{}
        try{
            var media=Finish(selected.TryGetMediaPropertiesAsync());
            view.title=Clean(media.Title);
            view.artist=Clean(String.IsNullOrWhiteSpace(media.Artist)? media.AlbumArtist:media.Artist);
        }catch{}
        return view;
    }
    // Windows exposes the default render device's scalar peak. No sound buffers are captured.
    [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Endpoints {}
    [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevices {
        void Skip();
        void GetDefaultAudioEndpoint(int flow,int role,out IDevice device);
    }
    [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice {
        void Activate(ref Guid iid,uint context,IntPtr args,[MarshalAs(UnmanagedType.IUnknown)]out object result);
    }
    [ComImport,Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMeter { void GetPeakValue(out float peak); }
    static IMeter meter;
    static DateTime refreshMeter;
    static int Peak(){
        try{
            if(DateTime.UtcNow>=refreshMeter){
                refreshMeter=DateTime.UtcNow.AddSeconds(8);
                if(meter!=null)Marshal.ReleaseComObject(meter);
                meter=null;
                IDevices devices=(IDevices)new Endpoints();
                IDevice output=null;
                try{
                    devices.GetDefaultAudioEndpoint(0,1,out output);
                    var iid=typeof(IMeter).GUID;
                    object obj;
                    output.Activate(ref iid,23,IntPtr.Zero,out obj);
                    meter=(IMeter)obj;
                }finally{
                    if(output!=null)Marshal.ReleaseComObject(output);
                    Marshal.ReleaseComObject(devices);
                }
            }
            float value;
            if(meter!=null){meter.GetPeakValue(out value);return (int)(1000*value);}
        }catch{ }
        return 0;
    }

    [MTAThread]
    static int Main()
    {
        Console.OutputEncoding=new UTF8Encoding(false);
        var serializer=new JavaScriptSerializer();
        string line;
        while((line=Console.ReadLine())!=null) {
            if(line=="quit")break;
            if(line=="meter"){
                Console.WriteLine("~"+Peak());
                Console.Out.Flush();
                continue;
            }
            View view;
            try{view=Process(line);}
            catch{
                view=new View {error="unavailable"};
                manager=null; selected=null; token++;
            }
            Console.WriteLine(serializer.Serialize(view));
            Console.Out.Flush();
        }
        return 0;
    }
}
