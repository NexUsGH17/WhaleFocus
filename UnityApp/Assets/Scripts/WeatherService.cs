using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

namespace WhaleFocus
{
    [Serializable]
    public sealed class WeatherLocation
    {
        public string City, Region, Country;
        public double Latitude, Longitude;
        public WeatherLocation(string city,string region,string country,double latitude,double longitude)
        {
            City=city; Region=region; Country=country; Latitude=latitude; Longitude=longitude;
        }
        public bool Valid=>!string.IsNullOrWhiteSpace(City)&&Math.Abs(Latitude)<=90&&Math.Abs(Longitude)<=180;
        public string Label=>City+(!string.IsNullOrEmpty(Region)&&Region!=City&&Region!=City+"市"?" · "+Region:"")+
            (!string.IsNullOrEmpty(Country)?" · "+Country:"");
        public static WeatherLocation Point(string text)
        {
            var parts=text.Replace('，',',').Split(',');
            if(parts.Length!=2||!double.TryParse(parts[0],NumberStyles.Float,CultureInfo.InvariantCulture,out var lat)
                ||!double.TryParse(parts[1],NumberStyles.Float,CultureInfo.InvariantCulture,out var lon)
                ||!(Math.Abs(lat)<=90&&Math.Abs(lon)<=180))return null;
            return new WeatherLocation("自定坐标","", "",Math.Round(lat,2),Math.Round(lon,2));
        }
    }

    public sealed class WeatherSnapshot
    {
        public string City {get;}
        public double TemperatureC {get;}
        public int WeatherCode {get;}
        public bool IsDay {get;}
        internal int? Offset;
        internal string[] Dawn,Dusk;
        internal string Stamp;
        internal float Cloud,Precipitation,Wind,Direction;
        public WeatherSnapshot(string city,double temperatureC,int weatherCode,bool isDay)
        {
            City=city;TemperatureC=temperatureC;WeatherCode=weatherCode;IsDay=isDay;
        }

        // Local solar time only drives the scene. Timers and the user's log keep device time.
        internal DateTime Local(DateTime utc)=>Offset.HasValue?utc.AddSeconds(Offset.Value):utc.ToLocalTime();
        internal bool SolarTimes(DateTime local,out DateTime up,out DateTime down)
        {
            up=down=default;
            if(Dawn==null||Dusk==null)return false;
            for(int i=0;i<Math.Min(Dawn.Length,Dusk.Length);i++)
                if(DateTime.TryParseExact(Dawn[i],"yyyy-MM-dd'T'HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out up)
                  &&up.Date==local.Date&&DateTime.TryParseExact(Dusk[i],"yyyy-MM-dd'T'HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out down)
                  &&down>up&&down.Date==local.Date)return true;
            return false;
        }
        internal float SolarHour(DateTime utc)
        {
            var now=Local(utc);
            if(!SolarTimes(now,out var up,out var down))return IsDay?12f:0f;
            double span=(down-up).TotalMinutes,t=(now-up).TotalMinutes;
            if(t>=0&&t<span){
                double edge=Math.Min(65,span*.22);
                if(t<edge)return (float)(6+2*t/edge);
                if(t>span-edge)return (float)(16+2*(t-span+edge)/edge);
                return (float)(8+8*(t-edge)/(span-2*edge));
            }
            double untilRise=t<0?-t:1440-t;
            double afterSet=t<0?1440+t-span:t-span;
            if(untilRise<40 && untilRise<afterSet)return (float)(6-untilRise/40);
            if(afterSet<50)return (float)(18+2*afterSet/50);
            return 0;
        }
    }

    public sealed class WeatherService
    {
        public const string PrimaryLocationUrl="https://ipwho.is/?fields=success,city,region,country,latitude,longitude&lang=zh-CN";
        public const string FallbackLocationUrl="https://free.freeipapi.com/api/json";
        public static readonly TimeSpan CacheDuration=TimeSpan.FromMinutes(15);
        public Func<string,string> Transport;
        public Func<DateTime> Clock=()=>DateTime.UtcNow;
        public WeatherSnapshot Current {get;private set;}
        public WeatherLocation Place {get;private set;}
        public bool Offline {get;private set;}
        public bool IsRefreshing {get;private set;}
        public bool Paused {get;private set;}
        public bool Automatic=>!Paused&&pin==null;
        public event Action Changed;
        WeatherLocation pin;
        DateTime lastSuccessUtc;
        int generation;
        internal WeatherSnapshot Recent=>Current!=null&&Clock()-lastSuccessUtc<TimeSpan.FromHours(2)?Current:null;
        internal string Error {get;private set;}

        public void Select(WeatherLocation place,bool paused=false)
        {
            ++generation;
            pin=Place=place;
            Current=null;
            Paused=paused;
            IsRefreshing=Offline=false;
            Error=null;
            Changed?.Invoke();
        }
        public IEnumerator Refresh(bool force=false)
        {
            var age=Clock()-lastSuccessUtc;
            if(Paused||IsRefreshing||(!force&&!Offline&&Current!=null&&age>=TimeSpan.Zero&&age<CacheDuration))return null;
            IsRefreshing=true;
            return Fetch(generation);
        }
        IEnumerator Fetch(int ticket)
        {
            try{
                if(ticket!=generation)yield break;
                var loc=pin;
                string json=null;
                if(loc==null){
                    foreach(var url in new[]{PrimaryLocationUrl,FallbackLocationUrl}){
                        var request=Get(url,s=>json=s);
                        while(request.MoveNext())yield return request.Current;
                        if(ticket!=generation)yield break;
                        loc=ParseLocation(json);
                        if(loc!=null)break;
                    }
                }
                bool noLocation=loc==null;
                loc=loc??Place;
                WeatherSnapshot data=null;
                if(loc!=null){
                    if(Place!=null&&(Place.City!=loc.City||Math.Abs(Place.Latitude-loc.Latitude)>.1||
                        Math.Abs(Place.Longitude-loc.Longitude)>.1))Current=null;
                    Place=loc;
                    var request=Get(ForecastUrl(loc),s=>json=s);
                    while(request.MoveNext())yield return request.Current;
                    if(ticket!=generation)yield break;
                    data=ParseWeather(json,loc);
                }
                Offline=data==null;
                Error=noLocation?(loc==null?"无法定位，请搜索城市":"定位失败，沿用上次地点"):Offline?"天气暂不可用，稍后重试":null;
                if(data!=null){Current=data;lastSuccessUtc=Clock();}
            }finally{
                if(ticket==generation){IsRefreshing=false;Changed?.Invoke();}
            }
        }

        internal IEnumerator Get(string url,Action<string> completed)
        {
            if(Transport!=null){
                string json=null;
                try{json=Transport(url);}catch{}
                completed(json);
                yield break;
            }
            using(var req=UnityWebRequest.Get(url)){
                req.timeout=9;
                yield return req.SendWebRequest();
                completed(req.result==UnityWebRequest.Result.Success?req.downloadHandler.text:null);
            }
        }

        public static string ForecastUrl(WeatherLocation location)
        {
            if(location==null||!location.Valid)return null;
            return string.Format(CultureInfo.InvariantCulture,
                "https://api.open-meteo.com/v1/forecast?latitude={0:0.00}&longitude={1:0.00}"+
                "&current=temperature_2m,weather_code,is_day,cloud_cover,precipitation,wind_speed_10m,wind_direction_10m"+
                "&daily=sunrise,sunset&timezone=auto&forecast_days=2",location.Latitude,location.Longitude);
        }
        internal static string CityUrl(string query)=>
            "https://geocoding-api.open-meteo.com/v1/search?name="+Uri.EscapeDataString(query)+"&count=5&language=zh&format=json";

        internal static WeatherLocation[] Cities(string json)
        {
            if(string.IsNullOrWhiteSpace(json))return null;
            try{
                var response=JsonUtility.FromJson<Matches>(json);
                if(response==null||response.error)return null;
                var list=new List<WeatherLocation>();
                if(response.results!=null)foreach(var r in response.results){
                    if(r==null)continue;
                    var place=new WeatherLocation(r.name,r.admin1,r.country,r.latitude,r.longitude);
                    if(place.Valid)list.Add(place);
                }
                return list.ToArray();
            }catch{return null;}
        }

        static bool Number(string json,string key)=>Regex.IsMatch(json,"\""+key+"\"\\s*:\\s*-?[0-9]");
        public static WeatherLocation ParseLocation(string json)
        {
            if(string.IsNullOrWhiteSpace(json))return null;
            try{
                var d=JsonUtility.FromJson<LocationPayload>(json);
                if(d==null||d.error||(json.Contains("\"success\"")&&!d.success))return null;
                bool full=Number(json,"latitude")&&Number(json,"longitude");
                if(!full&&(!Number(json,"lat")||!Number(json,"lon")))return null;
                var p=new WeatherLocation((string.IsNullOrEmpty(d.city)?d.cityName:d.city)?.Trim(),
                    string.IsNullOrEmpty(d.region)?d.regionName:d.region,string.IsNullOrEmpty(d.country_name)?
                    (string.IsNullOrEmpty(d.country)?d.countryName:d.country):d.country_name,
                    full?d.latitude:d.lat,full?d.longitude:d.lon);
                return p.Valid?p:null;
            }catch{return null;}
        }

        public static WeatherSnapshot ParseWeather(string json,WeatherLocation location)
        {
            if(location==null||string.IsNullOrWhiteSpace(json))return null;
            try{
                var data=JsonUtility.FromJson<WeatherPayload>(json);
                var c=data?.current;
                if(c==null||!Number(json,"temperature_2m")||!Number(json,"weather_code")||!Number(json,"is_day")
                    ||!(Math.Abs(c.temperature_2m)<120)||c.is_day<0||c.is_day>1||
                    c.weather_code<0||c.weather_code>99)return null;
                return new WeatherSnapshot(location.City,c.temperature_2m,c.weather_code,c.is_day==1){
                    Offset=Number(json,"utc_offset_seconds")&&Math.Abs(data.utc_offset_seconds)<=50400?(int?)data.utc_offset_seconds:null,
                    Dawn=data.daily?.sunrise,Dusk=data.daily?.sunset,Stamp=c.time,
                    Wind=Mathf.Clamp(c.wind_speed_10m,0,250),Direction=c.wind_direction_10m,
                    Cloud=Mathf.Clamp01(c.cloud_cover*.01f),Precipitation=Mathf.Max(0,c.precipitation)
                };
            }catch{return null;}
        }
        public static string DescriptionFor(int code)
        {
            switch (code)
            {
                case 0: return "晴";
                case 1: return "大部晴朗";
                case 2: return "局部多云";
                case 3: return "阴";
                case 45: return "雾";
                case 48: return "雾凇";
                case 51: return "小毛毛雨";
                case 53: return "毛毛雨";
                case 55: return "大毛毛雨";
                case 56: return "轻微冻毛毛雨";
                case 57: return "强冻毛毛雨";
                case 61: return "小雨";
                case 63: return "中雨";
                case 65: return "大雨";
                case 66: return "小冻雨";
                case 67: return "大冻雨";
                case 71: return "小雪";
                case 73: return "中雪";
                case 75: return "大雪";
                case 77: return "雪粒";
                case 80: return "小阵雨";
                case 81: return "阵雨";
                case 82: return "强阵雨";
                case 85: return "小阵雪";
                case 86: return "大阵雪";
                case 95: return "雷暴";
                case 96: return "雷暴伴小冰雹";
                case 99: return "雷暴伴大冰雹";
                default: return "未知天气";
            }
        }


        [Serializable] sealed class Matches{public bool error;public LocationPayload[] results;}
        [Serializable] sealed class LocationPayload{
            public bool error,success;
            public string city,region,country_name,regionName,country,cityName,countryName,name,admin1;
            public double latitude,longitude,lat,lon;
        }
        [Serializable] sealed class WeatherPayload{public int utc_offset_seconds;public CurrentPayload current;public Daily daily;}
        [Serializable] sealed class Daily{public string[] sunrise,sunset;}
        [Serializable] sealed class CurrentPayload{
            public double temperature_2m;
            public string time;
            public int weather_code,is_day;
            public float wind_speed_10m,wind_direction_10m,cloud_cover,precipitation;
        }
    }
}
