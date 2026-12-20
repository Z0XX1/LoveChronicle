using System;
using System.Globalization;

namespace LoveChronicle.Calendar
{
    public static class GameDayClock
    {
        public const int YekaterinburgUtcOffsetHours = 5;
        public const int DailyResetHour = 6;

        public static string CurrentDayId
        {
            get { return GetDayId(DateTimeOffset.UtcNow); }
        }

        public static string GetDayId(DateTimeOffset utcNow)
        {
            // 06:00 in Yekaterinburg (UTC+5) is 01:00 UTC. Shifting UTC by one
            // hour backwards makes Date switch at exactly that instant.
            var gameDayClock = utcNow.ToUniversalTime().AddHours(
                YekaterinburgUtcOffsetHours - DailyResetHour);
            return gameDayClock.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        public static DateTimeOffset GetNextResetUtc(DateTimeOffset utcNow)
        {
            var normalizedUtc = utcNow.ToUniversalTime();
            var resetTodayUtc = new DateTimeOffset(
                normalizedUtc.Year,
                normalizedUtc.Month,
                normalizedUtc.Day,
                DailyResetHour - YekaterinburgUtcOffsetHours,
                0,
                0,
                TimeSpan.Zero);
            return normalizedUtc < resetTodayUtc ? resetTodayUtc : resetTodayUtc.AddDays(1);
        }
    }
}
