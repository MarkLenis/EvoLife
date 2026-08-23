using System.Globalization;
using EvoLife.Common;

namespace EvoLife.UI
{
    public sealed class WorldClockModel
    {
        public int DayNumber;
        public string DayLabel;
        public string PhaseLabel;
        public string TimeOfDayLabel;
        public bool IsNight;
        public float NormalizedTimeOfDay;
        public bool HasDayNight;
        public float TimeScale;
        public bool IsPaused;
        public string SpeedLabel;
    }

    /// <summary>
    /// View-model for the day counter and speed readout. Reads day/night and clock
    /// contracts only; never advances time itself.
    /// </summary>
    public static class WorldClockPresenter
    {
        public const string UnknownDay = "Day —";

        public static WorldClockModel Build(IReadOnlyDayNightState dayNight, ISimulationClock clock)
        {
            var paused = clock != null && clock.IsPaused;
            var scale = clock != null ? clock.TimeScale : 1f;
            if (dayNight == null)
            {
                return new WorldClockModel
                {
                    DayNumber = 0,
                    DayLabel = UnknownDay,
                    PhaseLabel = DashboardPresenter.Unavailable,
                    TimeOfDayLabel = "--:--",
                    HasDayNight = false,
                    TimeScale = scale,
                    IsPaused = paused,
                    SpeedLabel = FormatSpeedLabel(scale, paused)
                };
            }

            var day = dayNight.DayNumber < 1 ? 1 : dayNight.DayNumber;
            var normalized = Clamp01(dayNight.NormalizedTimeOfDay);
            return new WorldClockModel
            {
                DayNumber = day,
                DayLabel = "Day " + day.ToString(CultureInfo.InvariantCulture),
                PhaseLabel = dayNight.IsNight ? "Night" : "Day",
                TimeOfDayLabel = FormatTimeOfDay(normalized),
                IsNight = dayNight.IsNight,
                NormalizedTimeOfDay = normalized,
                HasDayNight = true,
                TimeScale = scale,
                IsPaused = paused,
                SpeedLabel = FormatSpeedLabel(scale, paused)
            };
        }

        /// <summary>
        /// Normalized time 0 is sunrise, not midnight: the lighting curve peaks a quarter
        /// of the way through the cycle and the night phase starts halfway. Shifting the
        /// clock face by six hours puts sunrise at 06:00, solar noon at 12:00, dusk at
        /// 18:00 and midnight at 00:00, so the readout agrees with the sky.
        /// </summary>
        public const float SunriseHourOffset = 0.25f;

        /// <summary>Maps a normalized day fraction onto a 24-hour clock face.</summary>
        public static string FormatTimeOfDay(float normalizedTimeOfDay)
        {
            var shifted = Clamp01(normalizedTimeOfDay) + SunriseHourOffset;
            if (shifted >= 1f)
            {
                shifted -= 1f;
            }

            var minutesOfDay = (int)(shifted * 1440f);
            if (minutesOfDay >= 1440)
            {
                minutesOfDay = 1439;
            }

            var hours = minutesOfDay / 60;
            var minutes = minutesOfDay % 60;
            return hours.ToString("00", CultureInfo.InvariantCulture)
                + ":"
                + minutes.ToString("00", CultureInfo.InvariantCulture);
        }

        public static string FormatSpeedLabel(float timeScale, bool paused) =>
            paused ? "Paused" : SimulationControlPresenter.FormatSpeed(timeScale);

        /// <summary>
        /// True when a speed button should read as the active one. Pausing leaves the
        /// last chosen scale selected so resuming returns to it.
        /// </summary>
        public static bool IsSpeedSelected(float timeScale, float buttonScale) =>
            timeScale > buttonScale - 0.01f && timeScale < buttonScale + 0.01f;

        static float Clamp01(float value) => value < 0f ? 0f : value > 1f ? 1f : value;
    }
}
