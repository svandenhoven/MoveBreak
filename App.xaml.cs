using System;
using System.Media;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace MoveBreak
{
    public partial class App : Application
    {
        private const string MutexName = @"Local\MoveBreak.SingleInstance";
#if MOVEBREAK_SETUP
        internal const string UpdateExitEvent = @"Local\MoveBreak.ExitForUpdate";
        private EventWaitHandle? _updateExit;
        private RegisteredWaitHandle? _updateWait;
#endif

        private Mutex? _mutex;
        private Forms.NotifyIcon? _tray;
        private Forms.ToolStripMenuItem? _statusItem, _pauseMenu, _resumeItem;
        private DispatcherTimer? _timer;
        private AppSettings _settings = new();
        private DateTime _nextDue;
        private DateTime? _pausedUntil;
        private bool _pausedIndefinitely;
        private DateTime? _lockedAt;
        private ReminderWindow? _reminder;
        private SettingsWindow? _settingsWindow;

        public static ImageSource? WindowIcon { get; private set; }
        internal static string AppVersion => typeof(App).Assembly.GetName().Version!.ToString(3);

        protected override void OnStartup(StartupEventArgs e)
        {
#if MOVEBREAK_SETUP
            if (!Installation.IsInstalledCopy || Array.IndexOf(e.Args, "--uninstall") >= 0)
            {
                base.OnStartup(e);
                Installation.RunSetup(MutexName);
                Shutdown();
                return;
            }
#endif
            _mutex = new Mutex(true, MutexName, out bool isFirstInstance);
            if (!isFirstInstance)
            {
                MessageBox.Show("MoveBreak is already running. Look for it in the system tray.", "MoveBreak",
                                MessageBoxButton.OK, MessageBoxImage.Information);
                _mutex.Dispose();
                _mutex = null;
                Shutdown();
                return;
            }

            base.OnStartup(e);

            _settings = AppSettings.Load();
            _settings.RollStats();
            ApplyStartupRegistration();
            _settings.Save();

            BuildTray();
            ScheduleNext(_settings.IntervalMinutes);

            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
            _timer.Tick += OnTick;
            _timer.Start();

            SystemEvents.SessionSwitch += OnSessionSwitch;
            SystemEvents.PowerModeChanged += OnPowerModeChanged;

#if MOVEBREAK_SETUP
            _updateExit = new EventWaitHandle(false, EventResetMode.AutoReset, UpdateExitEvent);
            _updateWait = ThreadPool.RegisterWaitForSingleObject(_updateExit,
                (_, _) => Dispatcher.InvokeAsync(ExitApp), null, Timeout.Infinite, executeOnlyOnce: true);
#endif

            bool launchedAtSignIn = Array.IndexOf(e.Args, "--startup") >= 0;
            if (!launchedAtSignIn)
            {
                _tray!.ShowBalloonTip(5000, "MoveBreak is running",
                    $"I'll remind you to move every {FormatInterval(_settings.IntervalMinutes)}. " +
                    "Double-click the tray icon to take a break now.", Forms.ToolTipIcon.Info);
            }
        }

        // ---- Tray -----------------------------------------------------------------------------

        private void BuildTray()
        {
            var icon = TrayIconFactory.Create(32);
            WindowIcon = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty,
                                                             BitmapSizeOptions.FromEmptyOptions());

            var menu = new Forms.ContextMenuStrip { ShowImageMargin = false, Font = new System.Drawing.Font("Segoe UI", 9.5f) };

            _statusItem = new Forms.ToolStripMenuItem("…") { Enabled = false };
            menu.Items.Add(_statusItem);
            menu.Items.Add(new Forms.ToolStripSeparator());

            var breakNow = new Forms.ToolStripMenuItem("Take a break now");
            breakNow.Font = new System.Drawing.Font(menu.Font, System.Drawing.FontStyle.Bold);
            breakNow.Click += (_, _) => ShowReminder();
            menu.Items.Add(breakNow);

            _pauseMenu = new Forms.ToolStripMenuItem("Pause reminders");
            _pauseMenu.DropDownItems.Add("For 30 minutes", null, (_, _) => PauseFor(30));
            _pauseMenu.DropDownItems.Add("For 1 hour", null, (_, _) => PauseFor(60));
            _pauseMenu.DropDownItems.Add("For 2 hours", null, (_, _) => PauseFor(120));
            _pauseMenu.DropDownItems.Add("Until I resume", null, (_, _) => PauseIndefinitely());
            menu.Items.Add(_pauseMenu);

            _resumeItem = new Forms.ToolStripMenuItem("Resume reminders") { Visible = false };
            _resumeItem.Click += (_, _) => Resume();
            menu.Items.Add(_resumeItem);

            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("Settings…", null, (_, _) => ShowSettings());
            menu.Items.Add("Exit", null, (_, _) => ExitApp());
            menu.Opening += (_, _) => UpdateStatus();

            _tray = new Forms.NotifyIcon
            {
                Icon = icon,
                Text = "MoveBreak",
                ContextMenuStrip = menu,
                Visible = true,
            };
            _tray.DoubleClick += (_, _) => ShowReminder();
            _tray.BalloonTipClicked += (_, _) => ShowSettings();
            UpdateStatus();
        }

        private void UpdateStatus()
        {
            if (_tray == null || _statusItem == null) return;

            string status;
            if (_pausedIndefinitely) status = "Paused";
            else if (_pausedUntil is DateTime until) status = $"Paused until {until:HH:mm}";
            else if (!_settings.IsWithinWorkHours(DateTime.Now)) status = "Outside work hours";
            else
            {
                int mins = Math.Max(0, (int)Math.Ceiling((_nextDue - DateTime.Now).TotalMinutes));
                status = mins <= 0 ? "Break is due now" : $"Next break in {mins} min ({_nextDue:HH:mm})";
            }

            _statusItem.Text = status;
            _statusItem.Text += $"   ·   {_settings.CompletedToday} done today";
            string tip = "MoveBreak · " + status;
            _tray.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;

            bool paused = _pausedIndefinitely || _pausedUntil != null;
            if (_pauseMenu != null) _pauseMenu.Visible = !paused;
            if (_resumeItem != null) _resumeItem.Visible = paused;
        }

        // ---- Scheduling -----------------------------------------------------------------------

        private void ScheduleNext(int minutes) => _nextDue = DateTime.Now.AddMinutes(minutes);

        private void OnTick(object? sender, EventArgs e)
        {
            _settings.RollStats();
            var now = DateTime.Now;

            if (_pausedUntil is DateTime until && now >= until)
            {
                _pausedUntil = null;
                ScheduleNext(_settings.IntervalMinutes);
            }

            UpdateStatus();

            if (_reminder != null || _lockedAt != null) return;   // already showing / PC locked
            if (_pausedIndefinitely || _pausedUntil != null) return;
            if (now < _nextDue) return;

            if (!_settings.IsWithinWorkHours(now))
            {
                // Keep the clock rolling so you don't get a reminder the second work hours start.
                ScheduleNext(_settings.IntervalMinutes);
                return;
            }

            ShowReminder();
        }

        private void PauseFor(int minutes)
        {
            _pausedIndefinitely = false;
            _pausedUntil = DateTime.Now.AddMinutes(minutes);
            UpdateStatus();
        }

        private void PauseIndefinitely()
        {
            _pausedUntil = null;
            _pausedIndefinitely = true;
            UpdateStatus();
        }

        private void Resume()
        {
            _pausedUntil = null;
            _pausedIndefinitely = false;
            ScheduleNext(_settings.IntervalMinutes);
            UpdateStatus();
        }

        private void OnSessionSwitch(object? sender, SessionSwitchEventArgs e)
        {
            Dispatcher.InvokeAsync(() =>
            {
                if (e.Reason == SessionSwitchReason.SessionLock)
                {
                    _lockedAt = DateTime.Now;
                }
                else if (e.Reason == SessionSwitchReason.SessionUnlock)
                {
                    // Away from the PC for 5+ minutes counts as a break.
                    if (_lockedAt is DateTime t && DateTime.Now - t >= TimeSpan.FromMinutes(5))
                        ScheduleNext(_settings.IntervalMinutes);
                    _lockedAt = null;
                }
            });
        }

        private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume)
                Dispatcher.InvokeAsync(() => ScheduleNext(_settings.IntervalMinutes));
        }

        // ---- Windows --------------------------------------------------------------------------

        private void ShowReminder() =>
            ShowReminder(_settings.IncludedTypes, _settings.BreakDurationMinutes, _settings.ExercisesPerBreak);

        private void ShowReminder(ExerciseType types, int minutes, int count)
        {
            if (_reminder != null)
            {
                _reminder.Activate();
                return;
            }

            var routine = ExerciseLibrary.GetRoutine(types, _settings.NextRoutineIndex, minutes, count);
            _settings.NextRoutineIndex = _settings.NextRoutineIndex == int.MaxValue ? 0 : _settings.NextRoutineIndex + 1;
            _settings.Save();

            var window = new ReminderWindow(routine, _settings, OnBreakCompleted);
            window.Closed += (_, _) =>
            {
                _reminder = null;
                ScheduleNext(window.Result == BreakResult.Snoozed ? _settings.SnoozeMinutes : _settings.IntervalMinutes);
                UpdateStatus();
            };
            _reminder = window;

            if (_settings.PlaySound) SystemSounds.Asterisk.Play();
            window.Show();
            window.Activate();
        }

        private int OnBreakCompleted()
        {
            _settings.RollStats();
            _settings.CompletedToday++;
            _settings.CompletedTotal++;
            _settings.Save();
            UpdateStatus();
            return _settings.CompletedToday;
        }

        private void ShowSettings()
        {
            if (_settingsWindow != null)
            {
                _settingsWindow.Activate();
                return;
            }

            int oldInterval = _settings.IntervalMinutes;
            var window = new SettingsWindow(_settings,
                onSaved: () =>
                {
                    ApplyStartupRegistration();
                    _settings.Save();
                    if (_settings.IntervalMinutes != oldInterval) ScheduleNext(_settings.IntervalMinutes);
                    UpdateStatus();
                },
                onPreview: ShowReminder);
            window.Closed += (_, _) => _settingsWindow = null;
            _settingsWindow = window;
            window.Show();
            window.Activate();
        }

        private void ApplyStartupRegistration()
        {
            try
            {
                StartupManager.Apply(_settings.StartWithWindows);
            }
            catch (Exception ex)
            {
                _tray?.ShowBalloonTip(5000, "MoveBreak", "Couldn't update the Windows startup setting: " + ex.Message,
                                      Forms.ToolTipIcon.Warning);
            }
        }

        internal static string FormatInterval(int minutes)
        {
            if (minutes < 60) return $"{minutes} minutes";
            int h = minutes / 60, m = minutes % 60;
            string hours = h == 1 ? "1 hour" : $"{h} hours";
            return m == 0 ? hours : $"{hours} {m} min";
        }

        // ---- Shutdown -------------------------------------------------------------------------

        private void ExitApp()
        {
            _reminder?.Close();
            _settingsWindow?.Close();
            Shutdown();
        }

        protected override void OnExit(ExitEventArgs e)
        {
#if MOVEBREAK_SETUP
            _updateWait?.Unregister(null);
            _updateExit?.Dispose();
#endif
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            _timer?.Stop();
            if (_tray != null)
            {
                _tray.Visible = false;
                _tray.Dispose();
            }
            if (_mutex != null)
            {
                _mutex.ReleaseMutex();
                _mutex.Dispose();
            }
            base.OnExit(e);
        }
    }
}
