using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WhaleFocus
{
    public partial class HudView
    {
        RectTransform headphoneHit, headphoneHint, musicTail;
        Camera roomCamera;
        Canvas musicCanvas;
        Renderer[] headphoneParts;
        bool atHeadphones;

        void BindHeadphones(SceneFactory.Built scene)
        {
            var stand=scene.root.transform.Find("OriginalDesk/headset_on_stand");
            if (!stand || !scene.camera) return;
            var outfit=stand.parent.GetComponent<DeskWardrobe>();
            headphoneParts=(outfit?outfit.Headset:stand).GetComponentsInChildren<Renderer>();
            if (headphoneParts.Length==0) return;
            roomCamera=scene.camera;
            musicCanvas=scene.canvas;

            // Behind the normal UI, so overlapping controls always receive the click.
            var image=MakeImage("Headphones",transform,null,Color.clear);
            image.raycastTarget=true;
            headphoneHit=image.rectTransform;
            headphoneHit.SetAsFirstSibling();
            headphoneHit.pivot=Vector2.one*.5f;
            headphoneHit.anchorMin=headphoneHit.anchorMax=Vector2.up;
            var hit=image.gameObject.AddComponent<Button>();
            hit.targetGraphic=image;
            hit.navigation=new Navigation { mode=Navigation.Mode.None };
            hit.onClick.AddListener(()=>ToggleMusic(true));

            headphoneHint=MakeRect("Listen",headphoneHit);
            Place(headphoneHint,new Vector2(.5f,1),new Vector2(.5f,0),new Vector2(0,6),new Vector2(74,30));
            Skin(headphoneHint,UiTheme.Navy,15).raycastTarget=false;
            At(MakeLabel("Note",headphoneHint,IconFont(),14,UiTheme.Ice,TextAnchor.MiddleCenter),10,0,18,30).text="\uE8D6";
            At(MakeLabel("Music",headphoneHint,UiFont(),14,UiTheme.Body,TextAnchor.MiddleCenter),30,0,33,30).text="音乐";
            headphoneHint.gameObject.SetActive(false);
            var hover=image.gameObject.AddComponent<EventTrigger>();
            void Listen(EventTriggerType kind,bool show) {
                var entry=new EventTrigger.Entry {eventID=kind};
                entry.callback.AddListener(_=>headphoneHint.gameObject.SetActive(show && !atHeadphones));
                hover.triggers.Add(entry);
            }
            Listen(EventTriggerType.PointerEnter,true);
            Listen(EventTriggerType.PointerExit,false);

            musicTail=MakeImage("Pointer",musicMenu,null,UiTheme.Navy).rectTransform;
            musicTail.localRotation=Quaternion.Euler(0,0,45);
            musicTail.gameObject.SetActive(false);
            PositionHeadphones();
        }

        void ToggleMusic(bool onDesk)
        {
            bool alreadyOpen=musicMenu.gameObject.activeSelf;
            if (alreadyOpen && atHeadphones==onDesk) { CloseMusic(); return; }
            if (!alreadyOpen) ClosePopups();
            atHeadphones=onDesk;
            if (headphoneHint) headphoneHint.gameObject.SetActive(false);
            if (musicTail) musicTail.gameObject.SetActive(onDesk);
            if (onDesk) PositionHeadphones();
            else musicMenu.anchoredPosition=new Vector2(Edge,-Edge-62);
            musicMenu.gameObject.SetActive(true);
            SetRoomVisibility(onDesk?0:1);
            // Moving an open player to the desk keeps the selected session intact.
            if (!alreadyOpen && Application.isPlaying) ConnectMusic();
        }

        void LateUpdate()
        {
            if (!headphoneHit) return;
            PositionHeadphones();
            if (!atHeadphones || !Input.GetMouseButtonDown(0)) return;
            Vector2 p=Input.mousePosition;
            if (!RectTransformUtility.RectangleContainsScreenPoint(musicMenu,p) &&
                !RectTransformUtility.RectangleContainsScreenPoint(headphoneHit,p)) CloseMusic();
        }

        // Project all corners into canvas units, including after a resize or a
        // framing change. No desktop pixel coordinates or physics colliders.
        void PositionHeadphones()
        {
            bool available=!Dressing && roomCamera && roomCamera.gameObject.activeInHierarchy &&
                !SettingsPanel.IsOpen && !StatsPanel.IsOpen && !TodoPanel.IsOpen && !Ai.ProjectAgent.Open;
            Vector2 size=((RectTransform)transform).rect.size;
            Vector2 min=size, max=Vector2.zero;
            if (available) foreach(var part in headphoneParts) {
                if (!part || !part.enabled || !part.gameObject.activeInHierarchy) continue;
                var bounds=part.localBounds;
                for(int i=0;i<8;i++) {
                    var corner=new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1);
                    var world=part.transform.TransformPoint(bounds.center+Vector3.Scale(bounds.extents,corner));
                    var view=roomCamera.WorldToViewportPoint(world);
                    if (view.z<=roomCamera.nearClipPlane) continue;
                    var p=new Vector2(view.x*size.x,(1-view.y)*size.y);
                    min=Vector2.Min(min,p);
                    max=Vector2.Max(max,p);
                }
            }
            available=available && max.x>min.x && max.y>min.y;
            if (headphoneHit.gameObject.activeSelf!=available) headphoneHit.gameObject.SetActive(available);
            if (!available) {
                headphoneHint.gameObject.SetActive(false);
                if (atHeadphones) CloseMusic();
                return;
            }
            // Snap labels to whole display pixels even when the desk projects
            // to fractional coordinates in the reference canvas.
            float scale=Mathf.Max(.01f,musicCanvas.scaleFactor);
            float Snap(float coordinate)=>Mathf.Round(coordinate*scale)/scale;
            var center=(max+min)*.5f;
            // The headset is rounded. Inset the projected box to keep clicks
            // on the neighboring desk and wall from opening the player.
            var area=Vector2.Max(new Vector2(48,48),(max-min)*.82f);
            center.y-=area.y*.04f;
            headphoneHit.anchoredPosition=new Vector2(Snap(center.x),Snap(-center.y));
            headphoneHit.sizeDelta=area;
            if (!atHeadphones) return;
            var panel=musicMenu.sizeDelta;
            float x=Mathf.Clamp(center.x-78,Edge,size.x-panel.x-Edge);
            float y=Mathf.Clamp(center.y-area.y*.5f-panel.y-16,Edge,size.y-panel.y-Edge);
            musicMenu.anchoredPosition=new Vector2(Snap(x),Snap(-y));
            Place(musicTail,Vector2.zero,Vector2.one*.5f,new Vector2(Mathf.Clamp(center.x-x,21,panel.x-21),1),Vector2.one*14);
        }
    }
}
