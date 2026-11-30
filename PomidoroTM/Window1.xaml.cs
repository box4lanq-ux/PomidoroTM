using System;
using System.Media;
using System.Windows;
using System.Windows.Threading;

namespace PomidoroTM
{
    /// <summary>
    /// Main window: a countdown timer for one Pomodoro work session.
    /// </summary>
    public partial class Window1 : Window
    {
        // Length of one work session.
        private static readonly TimeSpan WorkDuration = TimeSpan.FromMinutes(25);

        // DispatcherTimer raises Tick on the UI thread, so it is safe to update controls there.
        private readonly DispatcherTimer _timer;

        // The moment the current countdown will reach zero (only meaningful while running).
        private DateTime _endTime;

        // Time left when the timer is stopped/paused.
        private TimeSpan _remaining;

        public Window1()
        {
            InitializeComponent();

            _timer = new DispatcherTimer();
            _timer.Interval = TimeSpan.FromMilliseconds(250);
            _timer.Tick += Timer_Tick;

            ResetCountdown();
        }

        private void StartButton_Click(object sender, RoutedEventArgs e)
        {
            // Work out the end time from what is left, so pausing and resuming stays accurate.
            _endTime = DateTime.Now + _remaining;
            _timer.Start();
            UpdateButtons();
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
            UpdateButtons();
        }

        private void ResetButton_Click(object sender, RoutedEventArgs e)
        {
            _timer.Stop();
            ResetCountdown();
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            TimeSpan left = _endTime - DateTime.Now;
            if (left <= TimeSpan.Zero)
            {
                _timer.Stop();
                _remaining = TimeSpan.Zero;
                ShowTime(_remaining);
                UpdateButtons();
                OnTimeUp();
                return;
            }
            ShowTime(left);
        }

        private void OnTimeUp()
        {
            SystemSounds.Exclamation.Play();

            // Bring the window to the front so the alert is noticed.
            if (WindowState == WindowState.Minimized)
            {
                WindowState = WindowState.Normal;
            }
            Activate();

            MessageBox.Show(this, "Time is up! Take a break.", "PomidoroTM",
                MessageBoxButton.OK, MessageBoxImage.Information);

            ResetCountdown();
        }

        private void ResetCountdown()
        {
            _remaining = WorkDuration;
            ShowTime(_remaining);
            UpdateButtons();
        }

        private void ShowTime(TimeSpan time)
        {
            // Round up, so the display reads 25:00 at the start and 00:01 in the last second.
            int totalSeconds = (int)Math.Ceiling(time.TotalSeconds);
            int minutes = totalSeconds / 60;
            int seconds = totalSeconds % 60;
            TimeText.Text = string.Format("{0:00}:{1:00}", minutes, seconds);
            Title = TimeText.Text + " - PomidoroTM";
        }

        private void UpdateButtons()
        {
            bool running = _timer.IsEnabled;
            StartButton.IsEnabled = !running && _remaining > TimeSpan.Zero;
            StopButton.IsEnabled = running;
            StartButton.Content = (!running && _remaining < WorkDuration) ? "Resume" : "Start";
        }
    }
}
