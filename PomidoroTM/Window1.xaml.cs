using System;
using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace PomidoroTM
{
    /// <summary>
    /// Main window: a Pomodoro timer that cycles between work sessions,
    /// short breaks and long breaks, using the values from the Settings panel.
    /// </summary>
    public partial class Window1 : Window
    {
        private enum Phase
        {
            Work,
            ShortBreak,
            LongBreak
        }

        // Allowed ranges for the settings.
        private const int MinMinutes = 1;
        private const int MaxMinutes = 180;
        private const int MinShortBreaks = 0;
        private const int MaxShortBreaks = 20;

        private static readonly Brush InvalidBackground = new SolidColorBrush(Color.FromRgb(255, 220, 220));

        // DispatcherTimer raises Tick on the UI thread, so it is safe to update controls there.
        private readonly DispatcherTimer _timer;

        // Settings captured when the cycle starts, so editing the boxes later doesn't affect a running cycle.
        private TimeSpan _workDuration;
        private TimeSpan _shortBreakDuration;
        private TimeSpan _longBreakDuration;
        private int _shortBreaksBeforeLong;

        // Cycle state.
        private bool _cycleActive;        // true from Start until Reset
        private Phase _phase = Phase.Work;
        private int _shortBreaksTaken;    // short breaks since the last long break
        private int _completedPomodoros;

        // Countdown state.
        private DateTime _endTime;        // when the current phase reaches zero (while running)
        private TimeSpan _remaining;      // time left while paused

        private bool _settingsValid;
        private bool _initialized;

        public Window1()
        {
            InitializeComponent();

            _timer = new DispatcherTimer();
            _timer.Interval = TimeSpan.FromMilliseconds(250);
            _timer.Tick += Timer_Tick;

            _initialized = true;
            ValidateSettings();
            ShowIdleState();
        }

        // ---------- Buttons ----------

        private void StartButton_Click(object sender, RoutedEventArgs e)
        {
            if (!_cycleActive)
            {
                // A new cycle: read and lock in the settings.
                if (!ValidateSettings())
                {
                    return;
                }
                ApplySettings();
                _cycleActive = true;
                _phase = Phase.Work;
                _shortBreaksTaken = 0;
                _remaining = DurationOf(_phase);
                ShowPhase();
            }

            // Work out the end time from what is left, so pausing and resuming stays accurate.
            _endTime = DateTime.Now + _remaining;
            _timer.Start();
            UpdateControls();
        }

        private void StopButton_Click(object sender, RoutedEventArgs e)
        {
            _timer.Stop();
            _remaining = _endTime - DateTime.Now;
            if (_remaining < TimeSpan.Zero)
            {
                _remaining = TimeSpan.Zero;
            }
            ShowTime(_remaining);
            UpdateControls();
        }

        private void ResetButton_Click(object sender, RoutedEventArgs e)
        {
            _timer.Stop();
            _cycleActive = false;
            ShowIdleState();
        }

        // ---------- Timer ----------

        private void Timer_Tick(object sender, EventArgs e)
        {
            TimeSpan left = _endTime - DateTime.Now;
            if (left <= TimeSpan.Zero)
            {
                _timer.Stop();
                OnPhaseFinished();
                return;
            }
            ShowTime(left);
        }

        private void OnPhaseFinished()
        {
            string message;
            if (_phase == Phase.Work)
            {
                _completedPomodoros++;
                if (_shortBreaksTaken < _shortBreaksBeforeLong)
                {
                    _shortBreaksTaken++;
                    _phase = Phase.ShortBreak;
                    message = string.Format("Work session done! Take a {0} min break.", _shortBreakDuration.TotalMinutes);
                }
                else
                {
                    _shortBreaksTaken = 0;
                    _phase = Phase.LongBreak;
                    message = string.Format("Great work! Time for a long {0} min break.", _longBreakDuration.TotalMinutes);
                }
            }
            else
            {
                _phase = Phase.Work;
                message = "Break is over. Time to focus!";
            }

            _remaining = DurationOf(_phase);
            ShowPhase();
            ShowTime(_remaining);
            UpdateControls();

            SystemSounds.Exclamation.Play();

            // Bring the window to the front so the alert is noticed.
            if (WindowState == WindowState.Minimized)
            {
                WindowState = WindowState.Normal;
            }
            Activate();
            MessageBox.Show(this, message, "PomidoroTM", MessageBoxButton.OK, MessageBoxImage.Information);

            // The next phase starts once the alert is closed (unless Reset was pressed meanwhile).
            if (_cycleActive)
            {
                _endTime = DateTime.Now + _remaining;
                _timer.Start();
                UpdateControls();
            }
        }

        // ---------- Settings and validation ----------

        private void Settings_TextChanged(object sender, TextChangedEventArgs e)
        {
            // TextChanged fires while the window is still being built; ignore it until then.
            if (!_initialized)
            {
                return;
            }
            ValidateSettings();
            if (!_cycleActive)
            {
                ShowIdleState();
            }
        }

        /// <summary>
        /// Checks every settings box, highlights invalid ones and shows the first error.
        /// Returns true when all values are valid.
        /// </summary>
        private bool ValidateSettings()
        {
            string firstError = null;
            int value;

            ValidateBox(WorkMinutesBox, "Timer", MinMinutes, MaxMinutes, out value, ref firstError);
            ValidateBox(ShortBreakMinutesBox, "Break", MinMinutes, MaxMinutes, out value, ref firstError);
            ValidateBox(ShortBreakCountBox, "Short breaks", MinShortBreaks, MaxShortBreaks, out value, ref firstError);
            ValidateBox(LongBreakMinutesBox, "Long break", MinMinutes, MaxMinutes, out value, ref firstError);

            _settingsValid = firstError == null;
            ErrorText.Text = firstError ?? string.Empty;
            UpdateControls();
            return _settingsValid;
        }

        private static bool ValidateBox(TextBox box, string name, int min, int max, out int value, ref string firstError)
        {
            string error = null;
            if (!int.TryParse(box.Text.Trim(), out value))
            {
                error = string.Format("{0} must be a whole number.", name);
            }
            else if (value < min || value > max)
            {
                error = string.Format("{0} must be between {1} and {2}.", name, min, max);
            }

            if (error == null)
            {
                box.ClearValue(TextBox.BackgroundProperty);
                box.ToolTip = null;
                return true;
            }

            box.Background = InvalidBackground;
            box.ToolTip = error;
            if (firstError == null)
            {
                firstError = error;
            }
            return false;
        }

        /// <summary>Copies the (already validated) values from the boxes into the cycle settings.</summary>
        private void ApplySettings()
        {
            _workDuration = TimeSpan.FromMinutes(int.Parse(WorkMinutesBox.Text.Trim()));
            _shortBreakDuration = TimeSpan.FromMinutes(int.Parse(ShortBreakMinutesBox.Text.Trim()));
            _shortBreaksBeforeLong = int.Parse(ShortBreakCountBox.Text.Trim());
            _longBreakDuration = TimeSpan.FromMinutes(int.Parse(LongBreakMinutesBox.Text.Trim()));
        }

        private TimeSpan DurationOf(Phase phase)
        {
            switch (phase)
            {
                case Phase.ShortBreak:
                    return _shortBreakDuration;
                case Phase.LongBreak:
                    return _longBreakDuration;
                default:
                    return _workDuration;
            }
        }

        // ---------- Display ----------

        /// <summary>Shows the work time from the settings, ready for a new cycle.</summary>
        private void ShowIdleState()
        {
            _phase = Phase.Work;
            ShowPhase();
            int minutes;
            if (_settingsValid && int.TryParse(WorkMinutesBox.Text.Trim(), out minutes))
            {
                _remaining = TimeSpan.FromMinutes(minutes);
                ShowTime(_remaining);
            }
            else
            {
                _remaining = TimeSpan.Zero;
                TimeText.Text = "--:--";
                Title = "PomidoroTM";
            }
            UpdateControls();
        }

        private void ShowPhase()
        {
            switch (_phase)
            {
                case Phase.ShortBreak:
                    PhaseText.Text = "Short break";
                    break;
                case Phase.LongBreak:
                    PhaseText.Text = "Long break";
                    break;
                default:
                    PhaseText.Text = "Work";
                    break;
            }
            CounterText.Text = "Completed pomodoros: " + _completedPomodoros;
        }

        private void ShowTime(TimeSpan time)
        {
            // Round up, so the display reads 25:00 at the start and 00:01 in the last second.
            int totalSeconds = (int)Math.Ceiling(time.TotalSeconds);
            TimeText.Text = string.Format("{0:00}:{1:00}", totalSeconds / 60, totalSeconds % 60);
            Title = TimeText.Text + " " + PhaseText.Text + " - PomidoroTM";
        }

        private void UpdateControls()
        {
            if (!_initialized)
            {
                return;
            }
            bool running = _timer.IsEnabled;
            StartButton.IsEnabled = !running && (_cycleActive ? _remaining > TimeSpan.Zero : _settingsValid);
            StopButton.IsEnabled = running;
            StartButton.Content = (_cycleActive && !running) ? "Resume" : "Start";

            // Settings can only be edited when no cycle is in progress. Press Reset to change them.
            SettingsGroup.IsEnabled = !_cycleActive;
        }
    }
}
