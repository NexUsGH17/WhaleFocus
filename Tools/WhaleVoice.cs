// Compile with the Windows .NET Framework compiler. No audio leaves this process.
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Speech.Recognition;
using System.Speech.Synthesis;

class WhaleVoice
{
    static RecognizerInfo Chinese()
    {
        return SpeechRecognitionEngine.InstalledRecognizers().FirstOrDefault(
            r=>r.Culture.Name.Equals("zh-CN",StringComparison.OrdinalIgnoreCase));
    }

    [STAThread]
    static int Main(string[] args)
    {
        if(args.Length!=1)return 2;
        try
        {
            if(args[0]=="listen")
            {
                var info=Chinese();
                if(info==null)return 3;
                using(var engine=new SpeechRecognitionEngine(info))
                {
                    engine.LoadGrammar(new DictationGrammar());
                    engine.SetInputToDefaultAudioDevice();
                    var result=engine.Recognize(TimeSpan.FromSeconds(6));
                    if(result==null || string.IsNullOrWhiteSpace(result.Text))return 4;
                    Console.WriteLine(Convert.ToBase64String(Encoding.UTF8.GetBytes(result.Text)));
                }
                return 0;
            }
            using(var voice=new SpeechSynthesizer())
            {
                var zh=voice.GetInstalledVoices().FirstOrDefault(v=>v.Enabled && v.VoiceInfo.Culture.Name=="zh-CN");
                if(args[0]=="check")
                {
                    Console.WriteLine("zh-CN recognition: "+(Chinese()!=null)+"; speech: "+(zh!=null));
                    return 0;
                }
                if(zh==null)return 5;
                voice.SelectVoice(zh.VoiceInfo.Name);
                if(args[0]=="sample")
                {
                    voice.SetOutputToWaveFile(Path.Combine(Environment.CurrentDirectory,"WhaleVoice-Test.wav"));
                    voice.Speak("窗外的雨小了。要不要休息一下？");
                    return 0;
                }
                if(args[0]!="say")return 2;
                string line=Console.ReadLine();
                if(string.IsNullOrEmpty(line) || line.Length>8192)return 2;
                string text=Encoding.UTF8.GetString(Convert.FromBase64String(line));
                voice.SetOutputToDefaultAudioDevice();
                voice.Speak(text);
                return 0;
            }
        }
        catch(Exception){return 6;}
    }
}