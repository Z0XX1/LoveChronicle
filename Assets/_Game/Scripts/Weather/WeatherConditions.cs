using System;
using UnityEngine;

namespace LoveChronicle.Weather
{
    public enum WeatherKind
    {
        Sunny,
        PartlyCloudy,
        Cloudy,
        Fog,
        Drizzle,
        Rain,
        HeavyRain,
        Snow,
        HeavySnow,
        Thunderstorm,
        ClearNight
    }

    [Serializable]
    public sealed class WeatherObservation
    {
        public string time;
        public int weather_code = -1;
        public int is_day = -1;
        public float cloud_cover;
        public float temperature_2m;
        public float wind_speed_10m;
        public float wind_direction_10m;

        public bool IsValid => !string.IsNullOrEmpty(time) && (is_day == 0 || is_day == 1) &&
                               WeatherConditions.IsKnownCode(weather_code);
    }

    public readonly struct WeatherLook
    {
        // Shader channels: rain, snow, fog, cloud cover.
        public readonly Vector4 Conditions;
        // Shader channels: sunlight, night, thunderstorm, horizontal wind.
        public readonly Vector4 Lighting;

        public WeatherLook(Vector4 conditions, Vector4 lighting)
        {
            Conditions = conditions;
            Lighting = lighting;
        }
    }

    public static class WeatherConditions
    {
        public static bool IsKnownCode(int code)
        {
            return code switch
            {
                0 or 1 or 2 or 3 or 45 or 48 or 51 or 53 or 55 or 56 or 57 or
                61 or 63 or 65 or 66 or 67 or 71 or 73 or 75 or 77 or
                80 or 81 or 82 or 85 or 86 or 95 or 96 or 97 or 99 => true,
                _ => false
            };
        }

        public static WeatherKind GetKind(WeatherObservation observation)
        {
            return observation.weather_code switch
            {
                0 or 1 => observation.is_day == 0 ? WeatherKind.ClearNight : WeatherKind.Sunny,
                2 => WeatherKind.PartlyCloudy,
                3 => WeatherKind.Cloudy,
                45 or 48 => WeatherKind.Fog,
                51 or 53 or 55 or 56 or 57 => WeatherKind.Drizzle,
                61 or 63 or 66 or 80 or 81 => WeatherKind.Rain,
                65 or 67 or 82 => WeatherKind.HeavyRain,
                71 or 73 or 77 or 85 => WeatherKind.Snow,
                75 or 86 => WeatherKind.HeavySnow,
                95 or 96 or 97 or 99 => WeatherKind.Thunderstorm,
                _ => WeatherKind.Cloudy
            };
        }

        public static WeatherLook GetLook(WeatherObservation observation)
        {
            return GetLook(observation, observation.is_day == 0);
        }

        public static WeatherLook GetLook(WeatherObservation observation, bool isNight)
        {
            var kind = GetKind(observation);
            var look = GetLook(kind, isNight);
            var cloud = Mathf.Max(look.Conditions.w, Mathf.Clamp01(observation.cloud_cover / 100f));
            var wind = -Mathf.Sin(observation.wind_direction_10m * Mathf.Deg2Rad) *
                       Mathf.Clamp01(observation.wind_speed_10m / 45f);

            return new WeatherLook(new Vector4(look.Conditions.x, look.Conditions.y, look.Conditions.z, cloud),
                new Vector4(look.Lighting.x, look.Lighting.y, look.Lighting.z, wind));
        }

        public static WeatherLook GetLook(WeatherKind kind, bool isNight)
        {
            var look = GetLook(kind == WeatherKind.ClearNight ? WeatherKind.Sunny : kind);
            var lighting = look.Lighting;
            lighting.x = isNight ? 0f : lighting.x;
            lighting.y = isNight ? 1f : 0f;
            return new WeatherLook(look.Conditions, lighting);
        }

        public static WeatherLook GetLook(WeatherKind kind)
        {
            return kind switch
            {
                WeatherKind.Sunny => Look(0f, 0f, 0f, 0f, sun: 1f),
                WeatherKind.PartlyCloudy => Look(0f, 0f, 0f, 0.48f, sun: 0.45f),
                WeatherKind.Cloudy => Look(0f, 0f, 0f, 1f),
                WeatherKind.Fog => Look(0f, 0f, 1f, 0.45f),
                WeatherKind.Drizzle => Look(0.28f, 0f, 0.08f, 0.72f, wind: 0.15f),
                WeatherKind.Rain => Look(0.62f, 0f, 0.12f, 0.85f, wind: 0.25f),
                WeatherKind.HeavyRain => Look(1f, 0f, 0.2f, 1f, wind: 0.55f),
                WeatherKind.Snow => Look(0f, 0.58f, 0.06f, 0.67f, wind: 0.12f),
                WeatherKind.HeavySnow => Look(0f, 1f, 0.25f, 0.95f, wind: 0.5f),
                WeatherKind.Thunderstorm => Look(1f, 0f, 0.17f, 1f, storm: 1f, wind: 0.75f),
                WeatherKind.ClearNight => Look(0f, 0f, 0f, 0f, night: 1f),
                _ => Look(0f, 0f, 0f, 0f)
            };
        }

        private static WeatherLook Look(float rain, float snow, float fog, float clouds,
            float sun = 0f, float night = 0f, float storm = 0f, float wind = 0f)
        {
            return new WeatherLook(new Vector4(rain, snow, fog, clouds), new Vector4(sun, night, storm, wind));
        }

        public static string GetLabel(WeatherKind kind)
        {
            return kind switch
            {
                WeatherKind.Sunny => "Солнечно",
                WeatherKind.PartlyCloudy => "Малооблачно",
                WeatherKind.Cloudy => "Пасмурно",
                WeatherKind.Fog => "Туман",
                WeatherKind.Drizzle => "Морось",
                WeatherKind.Rain => "Дождь",
                WeatherKind.HeavyRain => "Ливень",
                WeatherKind.Snow => "Снег",
                WeatherKind.HeavySnow => "Снегопад",
                WeatherKind.Thunderstorm => "Гроза",
                WeatherKind.ClearNight => "Ясная ночь",
                _ => kind.ToString()
            };
        }
    }
}
