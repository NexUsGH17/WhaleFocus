using System;
using UnityEngine;
using UnityEngine.UI;

namespace WhaleFocus
{
    public partial class HudView
    {
        RectTransform weatherMenu;
        static void FitWeatherText(Text label,int min=10)
        {
            label.supportRichText=false;
            label.horizontalOverflow=HorizontalWrapMode.Wrap;
            label.verticalOverflow=VerticalWrapMode.Truncate;
            label.resizeTextForBestFit=true;
            label.resizeTextMinSize=min;label.resizeTextMaxSize=label.fontSize;
        }
        void WeatherLink(RectTransform rt)
        {
            var image=rt.GetComponent<Image>();
            image.raycastTarget=true;
            var hit=rt.gameObject.AddComponent<Button>();
            hit.targetGraphic=image;
            hit.onClick.AddListener(()=>weather.OpenPanel?.Invoke());
        }
        void BuildWeatherMenu(RectTransform strip,Font font)
        {
            strip.sizeDelta=new Vector2(598,54);
            var open=MakeButton(strip,"Weather",font,497,8,94,38,UiTheme.Track,null,out var badge,14);
            var menu=weatherMenu=MakeRect("LocationMenu",strip);
            At(menu,180,62,418,498);
            Skin(menu,UiTheme.Navy,18).raycastTarget=true;
            Text Label(string name,float x,float y,float w,float h,int size,Color color){
                var t=At(MakeLabel(name,menu,font,size,color,TextAnchor.MiddleLeft),x,y,w,h);
                FitWeatherText(t);return t;
            }
            Button ButtonAt(string name,string text,float x,float y,float w,float h,bool accent=false){
                Color bg=accent?UiTheme.Ice:UiTheme.Track;
                var btn=MakeButton(menu,name,font,x,y,w,h,bg,null,out var label,14);
                label.text=text;if(accent)label.color=UiTheme.OnColor(bg);
                FitWeatherText(label);
                return btn;
            }

            var title=Label("Place",18,12,311,31,19,UiTheme.Body);
            title.fontStyle=FontStyle.Bold;
            var close=ButtonAt("CloseWeather","关闭",338,12,62,31);
            var detail=Label("Conditions",18,46,382,25,15,UiTheme.Body);
            var light=Label("Daylight",18,72,382,22,13,UiTheme.Secondary);
            var update=Label("Sync",18,95,382,22,12,UiTheme.Secondary);
            var locate=ButtonAt("Locate","IP 自动定位",18,127,133,36);
            var refresh=ButtonAt("Refresh","刷新天气",159,127,111,36);
            var stop=ButtonAt("Disconnect","关闭天气",278,127,122,36);
            var field=MakeRect("PlaceSearch",menu);
            At(field,18,177,291,38);
            var bg=Skin(field,UiTheme.FieldBg,10);bg.raycastTarget=true;
            var input=field.gameObject.AddComponent<InputField>();
            input.targetGraphic=bg;
            Text Entry(string id,Color c){
                var t=At(MakeLabel(id,field,font,14,c,TextAnchor.MiddleLeft),11,1,270,36);
                t.supportRichText=false;
                return t;
            }
            input.textComponent=Entry("Value",UiTheme.Body);
            input.characterLimit=64;
            input.lineType=InputField.LineType.SingleLine;
            var hint=Entry("Placeholder",UiTheme.Secondary);
            hint.text="城市或坐标，例如 31.23, 121.47";
            input.placeholder=hint;
            var search=ButtonAt("Search","搜索",317,177,83,38,true);
            var prompt=Label("Hint",18,221,382,23,13,UiTheme.Secondary);
            var rows=new Button[5];
            WeatherLocation[] choices=null;
            var help=Label("Guide",20,245,378,113,13,UiTheme.Secondary);
            help.resizeTextForBestFit=false;help.lineSpacing=1.12f;
            help.text="IP 自动定位会向 ipwho.is 或 FreeIPAPI 查询城市。\n搜索地名和查询天气会连接 Open-Meteo。\n手选地点仅保存在本机，天气查询用两位小数坐标。\n关闭天气会清除地点并停用自动查询。\n计时和统计沿用电脑时间。";
            var credit=ButtonAt("Source","天气与地名  Open-Meteo / GeoNames    ·    每 15 分钟更新",18,452,382,31);
            credit.onClick.AddListener(()=>Application.OpenURL("https://open-meteo.com/"));
            var service=weather.Service;
            void Results(WeatherLocation[] list,string tip){
                choices=list;
                prompt.text=tip;
                int visible=list==null?0:Math.Min(rows.Length,list.Length);
                help.gameObject.SetActive(visible==0);
                float y=visible==0?362:252+40*visible;
                menu.sizeDelta=new Vector2(418,y+46);
                At(credit,18,y,382,31);
                for(int i=0;i<rows.Length;i++){
                    bool show=list!=null&&i<list.Length;
                    rows[i].gameObject.SetActive(show);
                    if(show){
                        var item=list[i];
                        rows[i].GetComponentInChildren<Text>().text=item.Label+
                            string.Format(System.Globalization.CultureInfo.InvariantCulture,"    {0:0.00}, {1:0.00}",item.Latitude,item.Longitude);
                    }
                }
            }
            void ResetSearch(){
                weather.CancelSearch();
                input.SetTextWithoutNotify("");
                Results(null,"输入地名后选择结果，输入坐标可直接使用");
            }
            for(int i=0;i<rows.Length;i++){
                int index=i;
                var b=rows[i]=ButtonAt("Place"+i,"",18,247+i*40,382,34);
                b.onClick.AddListener(()=>{
                    if(choices==null||index>=choices.Length)return;
                    var selected=choices[index];ResetSearch();weather.Choose(selected);
                });
            }
            weather.Results=Results;
            void Status(){
                UpdateClock(true);
                var data=service.Recent;
                var loc=service.Place;
                title.text=service.Paused?"本地天气已关闭":loc?.Label??"地点与天气";
                if(loc?.City=="自定坐标")title.text=string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "自定坐标   {0:0.00}, {1:0.00}",loc.Latitude,loc.Longitude);
                string wind=data==null?"":new[]{"北","东北","东","东南","南","西南","西","西北"}[Mathf.RoundToInt(Mathf.Repeat(data.Direction,360)/45)%8]+"风";
                string info=data==null?"":WeatherService.DescriptionFor(data.WeatherCode)+"  "+data.TemperatureC.ToString("0.#")+"°C";
                badge.text=data==null?"天气": "天气  "+data.TemperatureC.ToString("0")+"°";
                if(service.Offline)badge.text="天气 · 离线";
                detail.text=data==null?(service.Paused?"窗景按电脑时间变化":service.IsRefreshing?"正在同步地点和天气…":"暂无天气") :
                    info+"     云量 "+Mathf.RoundToInt(data.Cloud*100)+"%     "+wind+" "+data.Wind.ToString("0.#")+" km/h";
                light.text="";
                if(data!=null){
                    var now=data.Local(service.Clock());
                    light.text="当地 "+now.ToString("HH:mm")+(data.SolarTimes(now,out var up,out var down)?
                        "      日出 "+up.ToString("HH:mm")+"      日落 "+down.ToString("HH:mm"):"");
                }
                string source=service.Automatic?"IP 定位":"手选地点";
                var stamp=data?.Stamp;
                update.text=service.Paused?"选择地点或点击自动定位可重新联网":
                    source+"  ·  "+(service.IsRefreshing?"更新中…":service.Error??
                    (stamp!=null&&stamp.Length>=16?stamp.Substring(11,5)+" 数据  ·  窗景已同步":"窗景已同步"));
                refresh.interactable=!service.Paused&&!service.IsRefreshing;
                stop.interactable=!service.Paused;
            }
            weather.Status=Status;
            weather.OpenPanel=()=>{
                bool show=!menu.gameObject.activeSelf;
                ClosePopups();menu.gameObject.SetActive(show);
                if(show){ResetSearch();Status();menu.SetAsLastSibling();}
            };
            open.onClick.AddListener(()=>weather.OpenPanel());
            close.onClick.AddListener(()=>ClosePopups());
            refresh.onClick.AddListener(weather.Reload);
            locate.onClick.AddListener(()=>{ResetSearch();weather.Choose(null);});
            stop.onClick.AddListener(()=>{ResetSearch();weather.Choose(null,true);});
            search.onClick.AddListener(()=>weather.Search(input.text));
            input.onEndEdit.AddListener(t=>{
                if(Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter))weather.Search(t);
            });
            input.onValueChanged.AddListener(_=>{weather.CancelSearch();Results(null,"可输入中文地名、拼音或经纬度");});
            ResetSearch();Status();menu.gameObject.SetActive(false);
        }
    }
}
