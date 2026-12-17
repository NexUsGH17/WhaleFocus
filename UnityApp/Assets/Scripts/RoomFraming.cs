using UnityEngine;

namespace WhaleFocus
{
    // Keep the character and both hands clear of the fixed-height HUD when
    // resizing a desktop window. Wide windows can show more of the room.
    [RequireComponent(typeof(Camera))]
    public sealed class RoomFraming : MonoBehaviour
    {
        Camera view;
        float aspect;
        void LateUpdate()
        {
            if (!view || Mathf.Approximately(view.aspect, aspect)) return;
            // Alternate scenes temporarily own this camera and restore its
            // position when the room returns. Only then reapply framing.
            if (view.transform.position == SceneFactory.IdleCamPos) Fit(view);
        }

        public void Fit(Camera camera)
        {
            view = camera;
            aspect = camera.aspect;
            camera.fieldOfView=2f*Mathf.Atan(PortraitFrame.Height(aspect,Mode))*Mathf.Rad2Deg;
            camera.transform.rotation=Quaternion.Euler(PortraitFrame.Pitch,PortraitFrame.ViewYaw(aspect),0f);
        }

        const string Key="wf.camera.framing.v1";
        int Mode=>Mathf.Clamp(PlayerPrefs.GetInt(Key,0),0,2);
        internal string Label=>Mode==1?"远景":Mode==2?"近景":"标准";
        internal void Cycle()
        {
            PlayerPrefs.SetInt(Key,(Mode+1)%3);
            PlayerPrefs.Save();
            aspect=-1;
            if(view && view.transform.position==SceneFactory.IdleCamPos)Fit(view);
        }
    }
}
