// Optional integration check on a Windows interactive desktop. A silent SMTC
// fixture receives commands. Never send transport commands to other players.
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using Windows.Media;
using Windows.Media.Playback;

internal static class CheckMusic
{
    static readonly string prefix="WhaleFocus-"+Guid.NewGuid().ToString("N")+"-";
    static readonly JavaScriptSerializer json=new JavaScriptSerializer();
    static int number=1;
    static SystemMediaTransportControls controls;
    static Process adapter;
#pragma warning disable 0649
    sealed class State {
        public string title,artist,error;
        public int count,token;
        public bool playing,seek;
        public long elapsed;
    }
#pragma warning restore 0649

    static void SetTitle()
    {
        var updater=controls.DisplayUpdater;
        updater.Type=MediaPlaybackType.Music;
        updater.MusicProperties.Title=prefix+number;
        updater.MusicProperties.Artist="本机测试";
        updater.Update();
    }

    static void SetTime(TimeSpan pos)
    {
        var end=TimeSpan.FromSeconds(200);
        controls.UpdateTimelineProperties(new SystemMediaTransportControlsTimelineProperties {
            StartTime=TimeSpan.Zero,EndTime=end,MinSeekTime=TimeSpan.Zero,MaxSeekTime=end,Position=pos
        });
    }

    static void Setup(MediaPlayer player)
    {
        player.IsMuted=true;
        player.CommandManager.IsEnabled=false;
        controls=player.SystemMediaTransportControls;
        controls.IsPlayEnabled=controls.IsPauseEnabled=controls.IsPreviousEnabled=controls.IsNextEnabled=true;
        controls.ButtonPressed+=(sender,args)=>{
            switch(args.Button){
                case SystemMediaTransportControlsButton.Pause: controls.PlaybackStatus=MediaPlaybackStatus.Paused;break;
                case SystemMediaTransportControlsButton.Play: controls.PlaybackStatus=MediaPlaybackStatus.Playing;break;
                case SystemMediaTransportControlsButton.Next: number++;SetTitle();break;
                case SystemMediaTransportControlsButton.Previous: number--;SetTitle();break;
            }
        };
        controls.PlaybackPositionChangeRequested+=(sender,args)=>SetTime(args.RequestedPlaybackPosition);
        controls.IsEnabled=true;
        controls.PlaybackStatus=MediaPlaybackStatus.Paused;
        SetTitle();
        SetTime(TimeSpan.FromSeconds(45));
        Thread.Sleep(700);
    }

    static State Send(string command)
    {
        adapter.StandardInput.WriteLine(command);
        var read=adapter.StandardOutput.ReadLineAsync();
        if(!read.Wait(5000) || read.Result==null)throw new Exception("No response");
        return json.Deserialize<State>(read.Result);
    }

    static bool Fixture(State s)
    {
        return s.token>0 && s.title!=null && s.title.StartsWith(prefix,StringComparison.Ordinal) && s.artist=="本机测试";
    }

    static void Check(int token,string command,Predicate<State> expect)
    {
        var state=Send("poll");
        if(!Fixture(state) || state.token!=token)throw new Exception("Fixture lost");
        state=Send(command+" "+token+(command=="seek"?" 92000":""));
        for(int i=0;i<16;i++){
            if(!Fixture(state) || state.token!=token || !String.IsNullOrEmpty(state.error))break;
            if(expect(state)){Console.WriteLine("Music PASS "+command);return;}
            Thread.Sleep(125);
            state=Send("poll");
        }
        throw new Exception("Failed "+command);
    }

    [MTAThread]
    static void Main()
    {
        using(var player=new MediaPlayer()) {
            Setup(player);
            var path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"WhaleMusic.exe");
            using(adapter=Process.Start(new ProcessStartInfo(path){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,
                RedirectStandardOutput=true,StandardOutputEncoding=new UTF8Encoding(false)
            })) {
                try {
                    var state=Send("poll");
                    int remaining=state.count;
                    while(!Fixture(state) && remaining-->0)state=Send("source "+state.token);
                    if(!Fixture(state))throw new Exception("No silent test session. Run on an interactive desktop.");
                    int id=state.token;
                    if(Send("source 0").error!="changed")throw new Exception("Stale token accepted");
                    Check(id,"play",s=>s.playing);
                    var background=Send("status");
                    if(!background.playing || !String.IsNullOrEmpty(background.artist) ||
                        !String.IsNullOrEmpty(background.title))throw new Exception("Background status");
                    adapter.StandardInput.WriteLine("meter");
                    var peak=adapter.StandardOutput.ReadLineAsync();
                    int value;
                    if(!peak.Wait(5000) || peak.Result==null || !peak.Result.StartsWith("~") ||
                        !int.TryParse(peak.Result.Substring(1),out value) || value<0 || value>1000)
                        throw new Exception("Audio peak");
                    Console.WriteLine("PASS playback status without metadata and output meter");
                    Check(id,"next",s=>s.title==prefix+"2");
                    Check(id,"prev",s=>s.title==prefix+"1");
                    Check(id,"seek",s=>s.seek && s.elapsed>=92000 && s.elapsed<94500);
                    Check(id,"pause",s=>!s.playing);
                    if(Send("status").playing)throw new Exception("Background pause");
                    controls.PlaybackStatus=MediaPlaybackStatus.Closed;
                    controls.IsEnabled=false;
                    Thread.Sleep(500);
                    if(Send("poll").token==id)throw new Exception("Closed source retained");
                    Console.WriteLine("Music PASS disconnect");
                } finally {
                    adapter.StandardInput.Close();
                    if(!adapter.WaitForExit(2000))adapter.Kill();
                }
            }
        }
    }
}
