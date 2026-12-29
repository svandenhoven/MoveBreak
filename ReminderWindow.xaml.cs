using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace MoveBreak
{
    public enum BreakResult { Skipped, Snoozed, Completed }

    public partial class ReminderWindow : Window
    {
        private enum Phase { Prompt, Running, Done }

        private readonly Routine _routine;
        private readonly AppSettings _settings;
        private readonly Func<int> _onCompleted;
        private readonly DispatcherTimer _timer;
        private readonly Stopwatch _stepClock = new();
        private readonly List<(Border Chip, TextBlock Text)> _chips = new();
        private readonly Color _accent;
        private readonly SolidColorBrush _accentBrush;

        private Phase _phase = Phase.Prompt;
        private int _index;
        private bool _paused;

        public BreakResult Result { get; private set; } = BreakResult.Skipped;

        public ReminderWindow(Routine routine, AppSettings settings, Func<int> onCompleted)
        {
            InitializeComponent();
            Icon = App.WindowIcon;

            _routine = routine;
            _settings = settings;
            _onCompleted = onCompleted;

            _accent = (Color)ColorConverter.ConvertFromString(routine.Accent);
            _accentBrush = new SolidColorBrush(_accent);
            Figure.Accent = _accent;
            Ring.Accent = _accent;
            ExerciseName.Foreground = _accentBrush;
            OverallFill.Background = _accentBrush;
            PrimaryButton.Background = _accentBrush;
            Glow.Fill = new RadialGradientBrush(Color.FromArgb(90, _accent.R, _accent.G, _accent.B),
                                                Color.FromArgb(0, _accent.R, _accent.G, _accent.B));

            BuildChips();

            _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(100) };
            _timer.Tick += (_, _) => OnTick();

            ShowPrompt();

            Loaded += (_, _) => AnimateIn();
            Closed += (_, _) => _timer.Stop();
            PreviewKeyDown += OnKey;
        }

        // ---- Phases ----------------------------------------------------------------------------

        private void ShowPrompt()
        {
            _phase = Phase.Prompt;
            var first = _routine.Exercises[0];

            Eyebrow.Text = $"TIME TO MOVE · {_routine.Type.ToString().ToUpperInvariant()}";
            RoutineTitle.Text = _routine.Name;
            RoutineMeta.Text = $"{FormatDuration(_routine.TotalSeconds)} · {_routine.Exercises.Count} moves · {_routine.Description}";
            ExerciseName.Text = "Up first: " + first.Name;
            Instructions.Text = _routine.Type switch
            {
                ExerciseType.Desktop => "Stay seated with both feet flat. Follow the coach as each move switches automatically.",
                ExerciseType.Training => "Get into position on the floor before starting. Follow the coach and pause for rest as needed.",
                _ => "Stand up behind your desk. Follow the coach as each move switches automatically."
            };
            Countdown.Text = FormatClock(_routine.TotalSeconds);
            UpNext.Text = "";
            Ring.Progress = 0;
            Figure.Current = first;
            SetFill(0);

            SetButtons("Let's go", $"Snooze {_settings.SnoozeMinutes} min", "Skip");
            HighlightChips(-1);
        }

        private void StartRoutine()
        {
            _phase = Phase.Running;
            _index = 0;
            _paused = false;
            Figure.IsPaused = false;
            SetButtons("Pause", "Next move", "End break");
            StartStep();
            _timer.Start();
        }

        private void StartStep()
        {
            var ex = _routine.Exercises[_index];
            Figure.Current = ex;
            Eyebrow.Text = $"MOVE {_index + 1} OF {_routine.Exercises.Count}";
            ExerciseName.Text = ex.Name;
            Instructions.Text = ex.Instructions;
            UpNext.Text = _index + 1 < _routine.Exercises.Count
                ? "Up next: " + _routine.Exercises[_index + 1].Name
                : "Last one!";
            HighlightChips(_index);
            FadeIn(ExercisePanel);
            _stepClock.Restart();
            if (_paused) _stepClock.Stop();
            OnTick();
        }

        private void Advance()
        {
            _index++;
            if (_index >= _routine.Exercises.Count)
            {
                Finish();
                return;
            }
            if (_settings.PlaySound) SystemSounds.Asterisk.Play();
            StartStep();
        }

        private void Finish()
        {
            _phase = Phase.Done;
            _timer.Stop();
            Result = BreakResult.Completed;
            int today = _onCompleted();

            Figure.IsPaused = false;
            Figure.Current = ExerciseLibrary.Celebrate;
            Ring.Progress = 1;
            SetFill(1);
            HighlightChips(_routine.Exercises.Count);

            Eyebrow.Text = "BREAK COMPLETE";
            RoutineTitle.Text = "Nice work!";
            RoutineMeta.Text = $"You moved for {FormatDuration(_routine.TotalSeconds)}.";
            ExerciseName.Text = today == 1 ? "First break of the day done" : $"{today} breaks done today";
            Instructions.Text = "Your back, hips and focus say thanks. Grab some water and I'll nudge you again in " +
                                App.FormatInterval(_settings.IntervalMinutes) + ".";
            Countdown.Text = "0:00";
            UpNext.Text = "";
            FadeIn(ExercisePanel);
            SetButtons("Back to work", null, null);
            if (_settings.PlaySound) SystemSounds.Exclamation.Play();
        }

        private void TogglePause()
        {
            _paused = !_paused;
            Figure.IsPaused = _paused;
            if (_paused) _stepClock.Stop(); else _stepClock.Start();
            PrimaryButton.Content = _paused ? "Resume" : "Pause";
            Eyebrow.Text = _paused ? "PAUSED" : $"MOVE {_index + 1} OF {_routine.Exercises.Count}";
        }

        private void OnTick()
        {
            if (_phase != Phase.Running) return;

            var ex = _routine.Exercises[_index];
            double elapsed = _stepClock.Elapsed.TotalSeconds;
            if (elapsed >= ex.Seconds)
            {
                Advance();
                return;
            }

            Countdown.Text = FormatClock((int)Math.Ceiling(ex.Seconds - elapsed));
            Ring.Progress = elapsed / ex.Seconds;

            double before = _routine.Exercises.Take(_index).Sum(e => e.Seconds);
            SetFill((before + elapsed) / _routine.TotalSeconds);
        }

        // ---- Buttons ---------------------------------------------------------------------------

        private void OnPrimary(object sender, RoutedEventArgs e)
        {
            switch (_phase)
            {
                case Phase.Prompt: StartRoutine(); break;
                case Phase.Running: TogglePause(); break;
                case Phase.Done: Close(); break;
            }
        }

        private void OnSecondary(object sender, RoutedEventArgs e)
        {
            if (_phase == Phase.Prompt)
            {
                Result = BreakResult.Snoozed;
                Close();
            }
            else if (_phase == Phase.Running)
            {
                Advance();
            }
        }

        private void OnTertiary(object sender, RoutedEventArgs e)
        {
            Result = BreakResult.Skipped;
            Close();
        }

        private void OnClose(object sender, RoutedEventArgs e) => Close();

        private void OnKey(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                Close();
                e.Handled = true;
            }
        }

        private void OnDragArea(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed) DragMove();
        }

        private void SetButtons(string primary, string? secondary, string? tertiary)
        {
            PrimaryButton.Content = primary;
            SecondaryButton.Content = secondary;
            SecondaryButton.Visibility = secondary == null ? Visibility.Collapsed : Visibility.Visible;
            TertiaryButton.Content = tertiary;
            TertiaryButton.Visibility = tertiary == null ? Visibility.Collapsed : Visibility.Visible;
            PrimaryButton.Focus();
        }

        // ---- Visual helpers --------------------------------------------------------------------

        private void BuildChips()
        {
            foreach (var ex in _routine.Exercises)
            {
                var text = new TextBlock { Text = $"{ex.Name} · {ex.Seconds}s", FontSize = 12.5 };
                var chip = new Border
                {
                    CornerRadius = new CornerRadius(11),
                    Padding = new Thickness(11, 5, 11, 5),
                    Margin = new Thickness(0, 0, 7, 7),
                    Child = text,
                };
                StepsPanel.Children.Add(chip);
                _chips.Add((chip, text));
            }
        }

        private void HighlightChips(int current)
        {
            var idle = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255));
            var dark = new SolidColorBrush(Color.FromRgb(0x1E, 0x1B, 0x4B));
            for (int i = 0; i < _chips.Count; i++)
            {
                var (chip, text) = _chips[i];
                var name = _routine.Exercises[i].Name;
                var secs = _routine.Exercises[i].Seconds;
                if (i == current)
                {
                    chip.Background = _accentBrush;
                    text.Foreground = dark;
                    text.FontWeight = FontWeights.SemiBold;
                    chip.Opacity = 1;
                    text.Text = $"{name} · {secs}s";
                }
                else
                {
                    chip.Background = idle;
                    text.Foreground = Brushes.White;
                    text.FontWeight = FontWeights.Normal;
                    bool done = current >= 0 && i < current;
                    chip.Opacity = done ? 0.55 : 1;
                    text.Text = done ? $"\u2713 {name}" : $"{name} · {secs}s";
                }
            }
        }

        private void SetFill(double fraction)
        {
            double width = OverallTrack.ActualWidth;
            if (width <= 0)
            {
                // Not measured yet: try again after layout.
                Dispatcher.InvokeAsync(() => OverallFill.Width = Math.Clamp(fraction, 0, 1) * OverallTrack.ActualWidth,
                                       DispatcherPriority.Loaded);
                return;
            }
            OverallFill.Width = Math.Clamp(fraction, 0, 1) * width;
        }

        private void AnimateIn()
        {
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            Root.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(380)) { EasingFunction = ease });
            RootShift.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(24, 0, TimeSpan.FromMilliseconds(480)) { EasingFunction = ease });
        }

        private static void FadeIn(UIElement element)
        {
            element.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(400))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            });
        }

        private static string FormatClock(int seconds) => $"{seconds / 60}:{seconds % 60:00}";

        private static string FormatDuration(int seconds)
        {
            if (seconds < 60) return $"{seconds} sec";
            double minutes = Math.Round(seconds / 60.0 * 2, MidpointRounding.AwayFromZero) / 2;
            return minutes % 1 == 0 ? $"{minutes:0} min" : $"{minutes:0.0} min";
        }
    }
}
