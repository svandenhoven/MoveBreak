using System;
using System.IO;
using System.Text.Json;

namespace MoveBreak
{
    /// <summary>User settings, stored as JSON in %AppData%\MoveBreak\settings.json.</summary>
    public sealed class AppSettings
    {
        public int IntervalMinutes { get; set; } = 60;
        public int SnoozeMinutes { get; set; } = 10;
        public int BreakDurationMinutes { get; set; } = 3;
        public int ExercisesPerBreak { get; set; } = 4;
        /// <summary>Exercise types enabled for scheduled and manual breaks.</summary>
        public ExerciseType IncludedTypes { get; set; } = ExerciseType.Standing;
        public bool StartWithWindows { get; set; } = true;
        public bool PlaySound { get; set; } = true;
        public bool WorkHoursOnly { get; set; }
        public int WorkStartHour { get; set; } = 8;
        public int WorkEndHour { get; set; } = 18;
        public bool SkipWeekends { get; set; } = true;

        public int CompletedToday { get; set; }
        public int CompletedTotal { get; set; }
        public DateTime StatsDate { get; set; } = DateTime.Today;
        public int NextRoutineIndex { get; set; }

        private static string Folder =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MoveBreak");

        internal static string FilePath => Path.Combine(Folder, "settings.json");

        public static AppSettings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var loaded = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath));
                    if (loaded != null)
                    {
                        loaded.IntervalMinutes = Math.Clamp(loaded.IntervalMinutes, 5, 240);
                        loaded.SnoozeMinutes = Math.Clamp(loaded.SnoozeMinutes, 1, 60);
                        loaded.BreakDurationMinutes = Math.Clamp(loaded.BreakDurationMinutes, 1, 5);
                        loaded.ExercisesPerBreak = Math.Clamp(loaded.ExercisesPerBreak, 1, 4);
                        loaded.IncludedTypes &= ExerciseType.Desktop | ExerciseType.Standing | ExerciseType.Training;
                        if (loaded.IncludedTypes == ExerciseType.None)
                        {
                            System.Diagnostics.Trace.TraceWarning("No valid exercise types in settings. Using Standing.");
                            loaded.IncludedTypes = ExerciseType.Standing;
                        }
                        loaded.NextRoutineIndex = Math.Max(0, loaded.NextRoutineIndex);
                        return loaded;
                    }
                }
            }
            catch
            {
                // Corrupt or unreadable file: fall back to defaults.
            }
            return new AppSettings();
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch
            {
                // Saving settings must never crash the app.
            }
        }

        /// <summary>Resets the "today" counter when the date changes.</summary>
        public void RollStats()
        {
            if (StatsDate.Date != DateTime.Today)
            {
                StatsDate = DateTime.Today;
                CompletedToday = 0;
            }
        }

        public bool IsWithinWorkHours(DateTime now)
        {
            if (!WorkHoursOnly) return true;
            if (SkipWeekends && (now.DayOfWeek == DayOfWeek.Saturday || now.DayOfWeek == DayOfWeek.Sunday)) return false;
            if (WorkEndHour > WorkStartHour) return now.Hour >= WorkStartHour && now.Hour < WorkEndHour;
            // Overnight shift, e.g. 22:00 - 06:00
            return now.Hour >= WorkStartHour || now.Hour < WorkEndHour;
        }
    }
}
