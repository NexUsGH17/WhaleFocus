using System;
using System.Collections;
using UnityEngine;

namespace WhaleFocus
{
    /// <summary>天气验收：全部使用注入 JSON 与假时钟，不联网。</summary>
    public static class TestWeather
    {
        const string IpApiJson = "{\"city\":\"Shanghai\",\"region\":\"Shanghai\",\"country_name\":\"China\",\"latitude\":31.2304,\"longitude\":121.4737}";
        const string IpApiFallbackJson = "{\"city\":\"Paris\",\"regionName\":\"Ile-de-France\",\"country\":\"France\",\"lat\":48.8566,\"lon\":2.3522}";
        const string OpenMeteoJson = "{\"current\":{\"temperature_2m\":23.4,\"weather_code\":61,\"is_day\":1}}";

        static int passed;

        static void Check(string name, bool ok)
        {
            if (!ok) throw new Exception("WEATHER FAIL " + name);
            passed++;
            Debug.Log("PASS weather " + name);
        }

        static bool Near(double a, double b) => Math.Abs(a - b) < 0.0001;

        static void Pump(IEnumerator routine)
        {
            if (routine == null) return;
            while (routine.MoveNext()) { }
        }

        public static void Run()
        {
            passed = 0;
            var location = WeatherService.ParseLocation(IpApiJson);
            Check("ipapi city/lat/lon", location != null && location.City == "Shanghai" &&
                Near(location.Latitude, 31.2304) && Near(location.Longitude, 121.4737));

            var fallback = WeatherService.ParseLocation(IpApiFallbackJson);
            Check("ip-api fallback", fallback != null && fallback.City == "Paris" &&
                Near(fallback.Latitude, 48.8566) && Near(fallback.Longitude, 2.3522));

            var weather = WeatherService.ParseWeather(OpenMeteoJson, location);
            Check("open-meteo temperature/code", weather != null && Near(weather.TemperatureC, 23.4) &&
                weather.WeatherCode == 61 && weather.IsDay && weather.City == "Shanghai");

            Check("WMO 0 clear", WeatherService.DescriptionFor(0) == "晴");
            Check("WMO 3 overcast", WeatherService.DescriptionFor(3) == "阴");
            Check("WMO 61 light rain", WeatherService.DescriptionFor(61) == "小雨");
            Check("WMO 95 thunderstorm", WeatherService.DescriptionFor(95) == "雷暴");

            var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            int requests = 0;
            string forecastJson = OpenMeteoJson;
            var service = new WeatherService
            {
                Clock = () => now,
                Transport = url =>
                {
                    requests++;
                    if (url == WeatherService.PrimaryLocationUrl) return IpApiJson;
                    if (url.StartsWith("https://api.open-meteo.com/", StringComparison.Ordinal)) return forecastJson;
                    return null;
                }
            };

            Pump(service.Refresh());
            Check("city shows live location", WeatherView.CityLabel(service) == service.Current.City);
            Check("initial location + forecast", requests == 2 && service.Current != null && !service.Offline);
            Pump(service.Refresh());
            now = now.AddMinutes(14);
            Pump(service.Refresh());
            Check("cache suppresses requests for 15 minutes", requests == 2);
            now = now.AddMinutes(1);
            Pump(service.Refresh());
            Check("cache expires at 15 minutes", requests == 4);

            var cached = service.Current;
            forecastJson = "not json";
            now = now.AddMinutes(15);
            Pump(service.Refresh());
            Check("failure keeps last success and marks offline", requests == 6 &&
                ReferenceEquals(service.Current, cached) && service.Offline);

            Check("cached city marked offline", WeatherView.CityLabel(service) == cached.City + " · 离线");
            Check("bad location JSON returns null", WeatherService.ParseLocation("{") == null);
            Check("bad weather JSON returns null", WeatherService.ParseWeather("{", location) == null);
            Check("missing weather payload returns null", WeatherService.ParseWeather("{}", location) == null);

            var failing = new WeatherService { Transport = _ => "not json" };
            Check("city pending", WeatherView.CityLabel(failing) == "定位中…");
            Pump(failing.Refresh());
            Check("no cached city offline", WeatherView.CityLabel(failing) == "天气离线");
            Check("refresh parse failure does not throw", failing.Current == null && failing.Offline);

            var places=WeatherService.Cities("{\"results\":[{\"name\":\"上海\",\"latitude\":31.23,\"longitude\":121.47,\"country\":\"中国\"}]}");
            Check("Chinese place search",places.Length==1&&places[0].City=="上海");
            Check("invalid coordinates",WeatherLocation.Point("200,100")==null&&WeatherLocation.Point("NaN,20")==null);
            Check("Chinese separator",WeatherLocation.Point("31.23，121.47").Valid);
            Check("null coordinates",WeatherService.ParseLocation("{\"city\":\"Test\",\"latitude\":null,\"longitude\":0}")==null);
            Check("null data",WeatherService.ParseWeather("{\"current\":{\"temperature_2m\":null,\"weather_code\":61,\"is_day\":0}}",location)==null);
            Check("bad IP response",WeatherService.ParseLocation("{\"success\":false,\"city\":\"Test\",\"latitude\":0,\"longitude\":0}")==null);
            var raw="{\"utc_offset_seconds\":28800,\"current\":{\"temperature_2m\":-2,\"weather_code\":75,\"is_day\":0,\"wind_speed_10m\":15,\"cloud_cover\":84},\"daily\":{\"sunrise\":[\"2026-01-01T07:24\"],\"sunset\":[\"2026-01-01T17:05\"]}}";
            int direct=0;
            service.Transport=url=>{if(url.StartsWith("https://api.open-meteo.com/"))direct++;return raw;};
            service.Select(places[0]);
            Check("old city cleared",service.Current==null&&!service.Automatic);
            Pump(service.Refresh());
            var snow=service.Current;
            Check("pin bypasses IP",direct==1&&snow.City=="上海");
            Check("weather fields",snow.WeatherCode==75&&snow.Wind==15&&snow.Cloud>.83f);
            var noon=new DateTime(2026,1,1,4,0,0,DateTimeKind.Utc);
            Check("daylight window",snow.SolarHour(noon)>8&&snow.SolarHour(noon)<16);
            Check("dusk in city",snow.SolarHour(noon.AddHours(5))>16&&snow.SolarHour(noon.AddHours(5))<18);
            Check("night in city",snow.SolarHour(noon.AddHours(8))==0);
            now=now.AddHours(3);
            Check("stale data expires for scene",service.Recent==null);
            service.Select(null,true);
            Check("paused weather",service.Refresh(true)==null&&service.Current==null);
            Check("clear noon",WindowSky.PickName(12,0,.08f)=="blue_sky");
            Check("partly cloudy noon",WindowSky.PickName(12,2,.57f)=="day_fair");
            Check("clear midnight",WindowSky.PickName(0,0,.01f)=="clear_night");
            Check("cloudy night",WindowSky.PickName(22,2,.55f)=="night_full_moon");
            Check("heavy cover at night",WindowSky.PickName(23,2,.89f)=="overcast_night");
            Check("dawn",WindowSky.PickName(5.5f,0)=="sunset_orange");
            Check("sunset",WindowSky.PickName(17,0)=="sunset_orange");
            foreach(int code in new[]{3,45,48,51,53,55,56,57,61,63,65,66,67,71,73,75,77,80,81,82,85,86,95,96,99}){
                Check("overcast at dusk "+code,WindowSky.PickName(17,code)=="overcast_grey");
                Check("moon hidden "+code,WindowSky.PickName(23,code)=="overcast_night");
            }
            Debug.Log($"WEATHER TEST pass={passed} fail=0");
        }
    }
}
