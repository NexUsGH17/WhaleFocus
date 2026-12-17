using System;
using System.Globalization;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace WhaleFocus
{
    public sealed class WeatherView : MonoBehaviour
    {
        const string PlaceKey="weather.pin.v1", PauseKey="weather.off.v1";
        public WeatherService Service {get;}=new WeatherService();
        Text detailsText,dayNightText,cityText;
        DateTime nextRefresh;
        int searchId;
        internal Action OpenPanel,Status;
        internal Action<WeatherLocation[],string> Results;
        int lastMinute=-1;

        public void Initialize(Text details,Text dayNight)
        {
            detailsText=details;dayNightText=dayNight;
            Service.Changed+=Updated;
            Render();
        }

        void Start()
        {
            if(Application.isBatchMode || AppBootstrap.HasArg("-wfSmoke")){enabled=false;return;}
            WeatherLocation pin=null;
            if(PlayerPrefs.HasKey(PlaceKey)){
                try{pin=JsonUtility.FromJson<WeatherLocation>(PlayerPrefs.GetString(PlaceKey));}catch{}
                if(pin!=null&&!pin.Valid)pin=null;
            }
            // Never infer consent to IP lookup from an empty profile.
            Service.Select(pin, PlayerPrefs.GetInt(PauseKey, pin == null ? 1 : 0) == 1);
            Reload();
        }

        void Update()
        {
            if(Application.isBatchMode)return;
            var time=Service.Clock();
            if(!Service.Paused&&!Service.IsRefreshing&&(time>=nextRefresh||time.AddMinutes(16)<nextRefresh))Reload();
            if(time.Minute!=lastMinute){lastMinute=time.Minute;Render();}
        }

        internal void Reload()
        {
            var routine=Service.Refresh(true);
            if(routine==null)return;
            Render();
            StartCoroutine(routine);
        }
        internal void Choose(WeatherLocation selected,bool pause=false)
        {
            ++searchId;
            StopAllCoroutines();
            if(selected!=null)selected=new WeatherLocation(selected.City,selected.Region,selected.Country,
                Math.Round(selected.Latitude,2),Math.Round(selected.Longitude,2));
            if(!Application.isBatchMode){
                if(selected!=null)PlayerPrefs.SetString(PlaceKey,JsonUtility.ToJson(selected));
                else PlayerPrefs.DeleteKey(PlaceKey);
                PlayerPrefs.SetInt(PauseKey,pause?1:0);
                PlayerPrefs.Save();
            }
            Service.Select(selected,pause);
            Reload();
        }
        internal void CancelSearch()=>++searchId;
        internal void Search(string text)
        {
            int id=++searchId;
            string query=text.Trim();
            var point=WeatherLocation.Point(query);
            if(point!=null){Choose(point);Results?.Invoke(null,"已使用自定坐标");return;}
            if(query.Length<2){Results?.Invoke(null,"请输入至少两个字的地名，或输入纬度,经度");return;}
            if(query.Contains(",")||query.Contains("，")){
                if(char.IsDigit(query[0])||query[0]=='-'||query[0]=='+'){Results?.Invoke(null,"请按纬度、经度的顺序输入有效坐标");return;}
            }
            Results?.Invoke(null,"正在查找地点…");
            StartCoroutine(FindCity(query,id));
        }
        IEnumerator FindCity(string text,int id)
        {
            string json=null;
            var get=Service.Get(WeatherService.CityUrl(text),s=>json=s);
            while(get.MoveNext())yield return get.Current;
            if(id!=searchId)yield break;
            var list=WeatherService.Cities(json);
            if(list!=null&&list.Length==0&&text.Length>2&&text.EndsWith("市")){
                get=Service.Get(WeatherService.CityUrl(text.Substring(0,text.Length-1)),s=>json=s);
                while(get.MoveNext())yield return get.Current;
                if(id!=searchId)yield break;
                list=WeatherService.Cities(json);
            }
            Results?.Invoke(list,list==null?"搜索服务暂不可用，可直接输入坐标":list.Length==0?
                "没找到匹配地点，试试城市名或拼音":"选择一个地点，窗景会同步更新");
        }

        public void BindCity(Text field){cityText=field;Render();}
        public static string CityLabel(WeatherService service)
        {
            if(service.Paused)return "天气已关闭";
            if(service.Place==null)return service.Offline?"天气离线":"定位中…";
            return service.Place.City+(service.Offline?" · 离线":"");
        }
        void Updated()
        {
            nextRefresh=Service.Clock().Add(Service.Offline?TimeSpan.FromMinutes(3):WeatherService.CacheDuration);
            Render();
        }
        void Render()
        {
            Status?.Invoke();
            if(cityText)cityText.text=CityLabel(Service);
            if(!detailsText||!dayNightText)return;
            var data=Service.Recent;
            if(data==null){
                detailsText.text=Service.Paused?"天气已关闭":Service.Offline?"离线 · 选择地点":Service.Place!=null?"正在更新…":"定位中…";
                dayNightText.text="";
                return;
            }
            detailsText.text=data.City+" "+data.TemperatureC.ToString("0.#",CultureInfo.InvariantCulture)+
                "°C "+WeatherService.DescriptionFor(data.WeatherCode)+(Service.Offline?" · 离线":"");
            float hour=data.SolarHour(Service.Clock());
            dayNightText.text=hour>=6&&hour<18?"☀":"☾";
        }
        void OnDestroy(){Service.Changed-=Updated;}
    }
}
