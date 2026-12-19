using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace WhaleFocus
{
    /// <summary>
    /// 存档里只放「用户的东西」：番茄数、专注时长、时长设置。
    /// 称呼是用户主动设置的共用偏好。角色的对话和关系仍然独立。
    /// </summary>
    [Serializable]
    public class SaveData
    {
        public string date = "";
        public int completedFocus = 0;
        public int totalFocusSeconds = 0;
        public int dailyGoal = 8;

        public string quickTask = "";
        public int focusMinutes = 25;
        public int shortBreakMinutes = 5;
        public int longBreakMinutes = 15;
        public int roundsBeforeLongBreak = 4;

        // 退出时正在跑的那一段：重开显示为「已暂停」，不会白送时间也不会吞时间。
        public int phase = 0;
        public float remaining = 0f;
        public float duration;
        public bool waitAfterBreak, waiting;

        // 设置面板选中的陪伴模型（只记 id，不记对话）
        public string providerId = "deepseek";
        public List<Ai.ModelChoice> models = new List<Ai.ModelChoice>();
        public string preferredName = Ai.UserAddress.Default;

        // 今日待办（最多 4 条，TodoPanel 管）；勾选完成不联动番茄数
        public List<TodoItem> todos = new List<TodoItem>();

        // 专注统计（StatsPanel 读）；跨天不清零
        public int lifetimeFocusSeconds = 0;
        public int streakDays = 0;
        public string lastFocusDate = "";
    }

    [Serializable] public class TodoItem { public string text = ""; public bool done; public int focusDone; }

    /// <summary>
    /// 极简 JSON 存档。位置：Application.persistentDataPath/whalefocus.save.json
    /// 写入走 tmp + Replace，避免半截文件。
    /// </summary>
    public class PomodoroStore
    {
        public readonly string dir;
        public SaveData Data = new SaveData();

        public PomodoroStore(string dir = null)
        {
            this.dir = string.IsNullOrEmpty(dir) ? Application.persistentDataPath : dir;
        }

        public string FilePath => Path.Combine(dir, "whalefocus.save.json");

        /// <summary>本地日期，跟着系统时区走。</summary>
        public static string Today => DateTime.Now.ToString("yyyy-MM-dd");

        public bool Recovered {get;private set;}
        public bool NoValidSave {get;private set;}
        public bool WriteFailed {get;private set;}
        bool preservePrimary;

        static SaveData Read(string path)
        {
            if(!File.Exists(path))return null;
            try{
                var json=File.ReadAllText(path,new UTF8Encoding(false,true)).Trim();
                if(!json.StartsWith("{")||!json.EndsWith("}")||(!json.Contains("\"date\"") && !json.Contains("\"dailyGoal\"")))
                    throw new InvalidDataException();
                var d=JsonUtility.FromJson<SaveData>(json);
                if(d==null || d.phase<0 || d.phase>(int)Phase.LongBreak ||
                    d.completedFocus<0 || d.completedFocus>100000 || d.lifetimeFocusSeconds<0 ||
                    d.totalFocusSeconds<0 || float.IsNaN(d.remaining)||float.IsInfinity(d.remaining) ||
                    float.IsNaN(d.duration)||float.IsInfinity(d.duration))
                    throw new InvalidDataException();
                if(d.todos==null)d.todos=new List<TodoItem>();
                d.todos.RemoveAll(item=>item==null);
                if(d.focusMinutes<1||d.focusMinutes>180)d.focusMinutes=25;
                if(d.shortBreakMinutes<1||d.shortBreakMinutes>60)d.shortBreakMinutes=5;
                if(d.longBreakMinutes<1||d.longBreakMinutes>60)d.longBreakMinutes=15;
                if(d.roundsBeforeLongBreak<1)d.roundsBeforeLongBreak=4;
                if(d.dailyGoal<1||d.dailyGoal>32)d.dailyGoal=8;
                if(string.IsNullOrEmpty(d.providerId))d.providerId="deepseek";
                d.preferredName=Ai.UserAddress.Normalize(d.preferredName);
            if (d.models == null) d.models = new List<Ai.ModelChoice>();
                return d;
            }catch(Exception e){
                Debug.LogWarning("[WhaleFocus] 存档不可读 "+e.GetType().Name);
                return null;
            }
        }

        public SaveData Load()
        {
            var loaded=Read(FilePath);
            preservePrimary=loaded==null && File.Exists(FilePath);
            Recovered=false;
            if(loaded==null){
                loaded=Read(FilePath+".tmp")??Read(FilePath+".bak");
                Recovered=loaded!=null;
            }
            NoValidSave=loaded==null && (preservePrimary || File.Exists(FilePath+".bak") || File.Exists(FilePath+".tmp"));
            Data=loaded??new SaveData();
            if(Data.date!=Today){
                Data.date=Today;
                Data.completedFocus=Data.totalFocusSeconds=0;
            }
            return Data;
        }

        public string SaveQuick(PomodoroCore timer,string focus,string rest,string task)
        {
            if(!int.TryParse(focus,out int f)||f<1||f>180)return "专注时长请输入 1–180 分钟";
            if(!int.TryParse(rest,out int r)||r<1||r>60)return "休息时长请输入 1–60 分钟";
            var old=(Data.focusMinutes,Data.shortBreakMinutes,Data.quickTask);
            Data.focusMinutes=f;
            Data.shortBreakMinutes=r;
            Data.quickTask=(task??"").Trim();
            if(!TrySave()){
                (Data.focusMinutes,Data.shortBreakMinutes,Data.quickTask)=old;
                return "保存失败，请检查磁盘空间";
            }
            timer.SetPreset(f,r,timer.longBreakMinutes);
            return null;
        }

        public void Save()=>TrySave();
        public bool TrySave()
        {
            try{
                Directory.CreateDirectory(dir);
                if(string.IsNullOrEmpty(Data.date))Data.date=Today;
                var tmp=FilePath+".tmp";
                // Keep a recovered tmp intact until the new snapshot has been flushed.
                var stage=FilePath+".writing";
                var bytes=Encoding.UTF8.GetBytes(JsonUtility.ToJson(Data,true));
                using(var f=new FileStream(stage,FileMode.Create,FileAccess.Write,FileShare.None)){
                    f.Write(bytes,0,bytes.Length);
                    f.Flush(true);
                }
                if(File.Exists(tmp))File.Replace(stage,tmp,null);
                else File.Move(stage,tmp);
                if(File.Exists(FilePath)){
                    var backup=preservePrimary?FilePath+".invalid-"+Guid.NewGuid().ToString("N"):FilePath+".bak";
                    // A short Windows sharing conflict can prevent the final rename
                    // when settings are saved in quick succession. Retry the same
                    // flushed snapshot only while both original paths still exist.
                    for(int attempt=0;;attempt++){
                        try{
                            File.Replace(tmp,FilePath,backup);
                            break;
                        }catch(IOException e) when(attempt<3 &&
                            (e.HResult==unchecked((int)0x80070497) || e.HResult==unchecked((int)0x80070020)) &&
                            File.Exists(tmp) && File.Exists(FilePath)){
                            System.Threading.Thread.Sleep(5<<attempt);
                        }
                    }
                }else File.Move(tmp,FilePath);
                preservePrimary=WriteFailed=false;
                return true;
            }catch(Exception e){
                if(!WriteFailed)Debug.LogWarning("[WhaleFocus] 存档写入失败 "+e.GetType().Name);
                WriteFailed=true;
                return false;
            }
        }

        public void Delete()
        {
            foreach(string suffix in new[]{".writing",".tmp",".bak",""}){
                try{File.Delete(FilePath+suffix);}
                catch(Exception e){Debug.LogWarning("[WhaleFocus] 存档删除失败 "+e.GetType().Name);}
            }
        }
    }
}
