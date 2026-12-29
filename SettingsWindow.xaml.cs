using System;
using System.Linq;
using System.Windows;
using System.Windows.Input;

namespace MoveBreak
{
    public partial class SettingsWindow : Window
    {
        private readonly AppSettings _settings;
        private readonly Action _onSaved;
        private readonly Action<ExerciseType, int, int> _onPreview;

        public SettingsWindow(AppSettings settings, Action onSaved, Action<ExerciseType, int, int> onPreview)
        {
            InitializeComponent();
            MaxHeight = SystemParameters.WorkArea.Height;
            Icon = App.WindowIcon;
            VersionLabel.Text = $"v{App.AppVersion}";
            _settings = settings;
            _onSaved = onSaved;
            _onPreview = onPreview;

            IntervalSlider.Value = Math.Clamp(settings.IntervalMinutes, 15, 180);
            IntervalSlider.ValueChanged += (_, _) => UpdateIntervalLabel();
            UpdateIntervalLabel();

            foreach (var m in new[] { 5, 10, 15, 20, 30 }) SnoozeCombo.Items.Add(m);
            SnoozeCombo.SelectedItem = settings.SnoozeMinutes;
            if (SnoozeCombo.SelectedIndex < 0) SnoozeCombo.SelectedIndex = 1;

            for (int m = 1; m <= 5; m++) BreakDurationCombo.Items.Add(m);
            BreakDurationCombo.SelectedItem = Math.Clamp(settings.BreakDurationMinutes, 1, 5);
            for (int count = 1; count <= 4; count++) ExerciseCountCombo.Items.Add(count);
            ExerciseCountCombo.SelectedItem = Math.Clamp(settings.ExercisesPerBreak, 1, 4);
            DesktopCheck.IsChecked = settings.IncludedTypes.HasFlag(ExerciseType.Desktop);
            StandingCheck.IsChecked = settings.IncludedTypes.HasFlag(ExerciseType.Standing);
            TrainingCheck.IsChecked = settings.IncludedTypes.HasFlag(ExerciseType.Training);
            CatalogText.Text = string.Join("\n\n", ExerciseLibrary.Catalog.GroupBy(e => e.Type)
                .OrderBy(group => group.Key)
                .Select(group => $"{group.Key}: {string.Join(", ", group.Select(e => e.Name))}"));

            for (int h = 0; h < 24; h++)
            {
                StartHourCombo.Items.Add(h);
                EndHourCombo.Items.Add(h);
            }
            StartHourCombo.SelectedItem = Math.Clamp(settings.WorkStartHour, 0, 23);
            EndHourCombo.SelectedItem = Math.Clamp(settings.WorkEndHour, 0, 23);

            StartupCheck.IsChecked = settings.StartWithWindows;
            SoundCheck.IsChecked = settings.PlaySound;
            WorkHoursCheck.IsChecked = settings.WorkHoursOnly;
            WeekendCheck.IsChecked = settings.SkipWeekends;
            WorkHoursCheck.Checked += (_, _) => UpdateWorkHoursEnabled();
            WorkHoursCheck.Unchecked += (_, _) => UpdateWorkHoursEnabled();
            UpdateWorkHoursEnabled();

            settings.RollStats();
            StatsText.Text = $"Breaks completed today: {settings.CompletedToday}     ·     All time: {settings.CompletedTotal}";
        }

        private void UpdateIntervalLabel()
        {
            IntervalLabel.Text = App.FormatInterval((int)IntervalSlider.Value);
        }

        private void UpdateWorkHoursEnabled()
        {
            bool on = WorkHoursCheck.IsChecked == true;
            WorkHoursPanel.IsEnabled = on;
            WorkHoursPanel.Opacity = on ? 1 : 0.45;
        }

        private bool TryGetBreak(out ExerciseType types, out int duration, out int exerciseCount)
        {
            types = ExerciseType.None;
            if (DesktopCheck.IsChecked == true) types |= ExerciseType.Desktop;
            if (StandingCheck.IsChecked == true) types |= ExerciseType.Standing;
            if (TrainingCheck.IsChecked == true) types |= ExerciseType.Training;
            duration = BreakDurationCombo.SelectedItem is int minutes ? minutes : 0;
            exerciseCount = ExerciseCountCombo.SelectedItem is int count ? count : 0;
            if (types == ExerciseType.None)
            {
                MessageBox.Show(this, "Choose at least one exercise type.", "MoveBreak",
                                MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
            if (duration == 0 || exerciseCount == 0)
            {
                MessageBox.Show(this, "Choose a break duration and number of exercises.", "MoveBreak",
                                MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
            return true;
        }

        private void OnSave(object sender, RoutedEventArgs e)
        {
            if (!TryGetBreak(out var types, out int duration, out int exerciseCount)) return;

            int start = StartHourCombo.SelectedItem is int s ? s : 8;
            int end = EndHourCombo.SelectedItem is int en ? en : 18;
            if (WorkHoursCheck.IsChecked == true && start == end)
            {
                MessageBox.Show(this, "Work hours need a different start and end time.", "MoveBreak",
                                MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            _settings.IntervalMinutes = (int)IntervalSlider.Value;
            _settings.SnoozeMinutes = SnoozeCombo.SelectedItem is int snooze ? snooze : 10;
            _settings.BreakDurationMinutes = duration;
            _settings.ExercisesPerBreak = exerciseCount;
            _settings.IncludedTypes = types;
            _settings.StartWithWindows = StartupCheck.IsChecked == true;
            _settings.PlaySound = SoundCheck.IsChecked == true;
            _settings.WorkHoursOnly = WorkHoursCheck.IsChecked == true;
            _settings.WorkStartHour = start;
            _settings.WorkEndHour = end;
            _settings.SkipWeekends = WeekendCheck.IsChecked == true;

            _onSaved();
            Close();
        }

        private void OnCancel(object sender, RoutedEventArgs e) => Close();

        private void OnPreview(object sender, RoutedEventArgs e)
        {
            if (TryGetBreak(out var types, out int minutes, out int count))
                _onPreview(types, minutes, count);
        }

        private void OnDragArea(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed) DragMove();
        }
    }
}
