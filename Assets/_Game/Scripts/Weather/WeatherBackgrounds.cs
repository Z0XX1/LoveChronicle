using System;
using LoveChronicle.Calendar;
using UnityEngine;

namespace LoveChronicle.Weather
{
    public enum WeatherSeason
    {
        Winter,
        Summer
    }

    public enum WeatherSeasonMode
    {
        Automatic,
        Winter,
        Summer
    }

    public enum WeatherTimeOfDay
    {
        Any,
        Day,
        Night
    }

    [Serializable]
    public sealed class SeasonalBackgrounds
    {
        public Sprite mainDefault;
        public Sprite bookDefault;
    }

    [Serializable]
    public sealed class WeatherBackgroundVariant
    {
        public WeatherSeason season;
        public WeatherTimeOfDay timeOfDay;
        public bool anyWeather = true;
        public WeatherKind weather;
        public Sprite mainBackground;
        public Sprite bookBackground;
        public bool bookAlreadyNight;
    }

    public static class WeatherBackgrounds
    {
        public static WeatherSeason GetSeason(DateTimeOffset utcNow, int summerMonth, int summerDay,
            int winterMonth, int winterDay)
        {
            var local = utcNow.ToOffset(TimeSpan.FromHours(GameDayClock.YekaterinburgUtcOffsetHours))
                .AddHours(-GameDayClock.DailyResetHour);
            var year = local.Year;
            var summerStart = GetDate(year, summerMonth, summerDay);
            var winterStart = GetDate(year, winterMonth, winterDay);
            var date = local.Date;
            var summer = summerStart < winterStart
                ? date >= summerStart && date < winterStart
                : date >= summerStart || date < winterStart;
            return summer ? WeatherSeason.Summer : WeatherSeason.Winter;
        }

        private static DateTime GetDate(int year, int month, int day)
        {
            month = Mathf.Clamp(month, 1, 12);
            day = Mathf.Clamp(day, 1, DateTime.DaysInMonth(year, month));
            return new DateTime(year, month, day);
        }

        public static void Resolve(SeasonalBackgrounds defaults, WeatherBackgroundVariant[] variants,
            WeatherSeason season, WeatherKind weather, bool night, out Sprite main, out Sprite book)
        {
            Resolve(defaults, variants, season, weather, night, out main, out book, out _);
        }

        public static void Resolve(SeasonalBackgrounds defaults, WeatherBackgroundVariant[] variants,
            WeatherSeason season, WeatherKind weather, bool night, out Sprite main, out Sprite book, out bool bookAlreadyNight)
        {
            main = defaults?.mainDefault;
            book = defaults?.bookDefault;
            bookAlreadyNight = false;
            var mainPriority = 0;
            var bookPriority = 0;
            var time = night ? WeatherTimeOfDay.Night : WeatherTimeOfDay.Day;

            if (variants == null)
            {
                return;
            }

            foreach (var variant in variants)
            {
                if (variant == null || variant.season != season ||
                    (variant.timeOfDay != WeatherTimeOfDay.Any && variant.timeOfDay != time) ||
                    (!variant.anyWeather && variant.weather != weather))
                {
                    continue;
                }

                var priority = 1 + (variant.timeOfDay != WeatherTimeOfDay.Any ? 1 : 0) +
                               (!variant.anyWeather ? 2 : 0);
                if (variant.mainBackground != null && priority >= mainPriority)
                {
                    main = variant.mainBackground;
                    mainPriority = priority;
                }
                if (variant.bookBackground != null && priority >= bookPriority)
                {
                    book = variant.bookBackground;
                    bookAlreadyNight = variant.bookAlreadyNight;
                    bookPriority = priority;
                }
            }
        }
    }
}
