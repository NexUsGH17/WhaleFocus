using UnityEngine;

namespace WhaleFocus
{
    // A sleeping window must still process tray commands, audio and timer ticks.
    internal static class DesktopQuality
    {
        const string Pref = "wf.desktop.quality";
        static int level = -1;
        internal static int Level
        {
            get
            {
                if (level < 0) level = Application.isBatchMode ? 1 : Mathf.Clamp(PlayerPrefs.GetInt(Pref,1),0,2);
                return level;
            }
        }
        internal static int FrameLimit(int profile, bool visible, bool focused)
        {
            if (!visible) return 10;
            if (!focused) return profile==0 ? 12 : profile==1 ? 24 : 30;
            return profile==0 ? 30 : profile==1 ? 45 : 60;
        }
        internal static void Set(int choice)
        {
            level = Mathf.Clamp(choice,0,2);
            if (Application.isBatchMode) return;
            PlayerPrefs.SetInt(Pref,level);
            PlayerPrefs.Save();
        }
    }
}
