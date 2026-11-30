using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace PomidoroTM
{
    /// <summary>
    /// Main window: a Pomodoro timer that cycles between work sessions,
    /// short breaks and long breaks, using the values from the Settings panel,
    /// plus a task list. Tasks, today's count and settings are saved between runs.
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
        private const int DefaultWorkMinutes = 25;        

        // Two Esc presses within this time close the app straight away.
        private const int DoubleEscapeMilliseconds = 500;

        // The title shows seconds for this long after the timer starts, and again in the last minute.
        // In between it only shows whole minutes, so it changes once a minute.
        private static readonly TimeSpan DetailedTitlePeriod = TimeSpan.FromSeconds(15);

        private static readonly Brush InvalidBackground = new SolidColorBrush(Color.FromRgb(255, 220, 220));

        // DispatcherTimer raises Tick on the UI thread, so it is safe to update controls there.
        private readonly DispatcherTimer _timer;

        // Waits briefly after the first Esc to see whether a second one follows.
        private readonly DispatcherTimer _escapeTimer;

        // Window/taskbar icons for each state (the .exe icon is always the work tomato).
        private readonly ImageSource _workIcon;
        private readonly ImageSource _breakIcon;
        private readonly ImageSource _pausedIcon;

        // Settings captured when the cycle starts, so editing the boxes later doesn't affect a running cycle.
        private TimeSpan _workDuration;
        private TimeSpan _shortBreakDuration;
        private TimeSpan _longBreakDuration;
        private int _shortBreaksBeforeLong;

        // Cycle state.
        private bool _cycleActive;        // true from Start until Reset
        private bool _paused;             // true after Stop/Ctrl+P until Start/Resume
        private Phase _phase = Phase.Work;
        private int _shortBreaksTaken;    // short breaks since the last long break
        private int _completedPomodoros;  // completed today
        private DateTime _counterDate = DateTime.Today;

        // Task list shown on the right. ObservableCollection updates the ListBox automatically.
        private readonly ObservableCollection<TaskItem> _tasks = new ObservableCollection<TaskItem>();
        private bool _saveErrorShown;

        // Countdown state.
        private DateTime _detailedTitleUntil; // title shows mm:ss until this moment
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

            _escapeTimer = new DispatcherTimer();
            _escapeTimer.Interval = TimeSpan.FromMilliseconds(DoubleEscapeMilliseconds);
            _escapeTimer.Tick += EscapeTimer_Tick;

            _workIcon = LoadIcon("tomato.ico");
            _breakIcon = LoadIcon("tomato-break.ico");
            _pausedIcon = LoadIcon("tomato-paused.ico");

            LoadData();

            _initialized = true;
            ValidateSettings();
            ShowIdleState();
            UpdateTaskControls();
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
                SaveData();
                _cycleActive = true;
                _phase = Phase.Work;
                _shortBreaksTaken = 0;
                _remaining = DurationOf(_phase);
                ShowPhase();
            }

            // Work out the end time from what is left, so pausing and resuming stays accurate.
            _endTime = DateTime.Now + _remaining;
            _paused = false;
            _detailedTitleUntil = DateTime.Now + DetailedTitlePeriod;
            _timer.Start();
            UpdateControls();
        }

        private void StopButton_Click(object sender, RoutedEventArgs e)
        {
            _timer.Stop();
            _paused = true;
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
            StopCycle();
        }

        /// <summary>Stops the timer and ends the current cycle, ready for a new Start.</summary>
        private void StopCycle()
        {
            _timer.Stop();
            _cycleActive = false;
            _paused = false;
            ShowIdleState();
        }

        // ---------- Keyboard shortcuts ----------
        // Ctrl+S: start (or resume). Ctrl+P: pause.
        // Esc once: if a cycle is in progress, ask to stop it; otherwise ask to close the app.
        // Esc twice quickly: close the app without asking.

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (Keyboard.Modifiers == ModifierKeys.Control && (e.Key == Key.S || e.Key == Key.P))
            {
                e.Handled = true;
                // Only act when the matching button could be clicked right now.
                if (e.Key == Key.S && StartButton.IsEnabled)
                {
                    StartButton_Click(StartButton, new RoutedEventArgs());
                }
                else if (e.Key == Key.P && StopButton.IsEnabled)
                {
                    StopButton_Click(StopButton, new RoutedEventArgs());
                }
                return;
            }

            if (e.Key != Key.Escape)
            {
                return;
            }
            e.Handled = true;

            // Ignore auto-repeat from holding the key down.
            if (e.IsRepeat)
            {
                return;
            }

            if (_escapeTimer.IsEnabled)
            {
                // Second press in time: close straight away.
                _escapeTimer.Stop();
                Close();
                return;
            }

            // First press: wait a moment before asking, in case a second press follows.
            _escapeTimer.Start();
        }

        private void EscapeTimer_Tick(object sender, EventArgs e)
        {
            _escapeTimer.Stop();

            if (_cycleActive)
            {
                MessageBoxResult answer = MessageBox.Show(this,
                    "Stop the current Pomodoro cycle?", "PomidoroTM",
                    MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (answer == MessageBoxResult.Yes)
                {
                    StopCycle();
                }
            }
            else
            {
                MessageBoxResult answer = MessageBox.Show(this,
                    "Close PomidoroTM?", "PomidoroTM",
                    MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (answer == MessageBoxResult.Yes)
                {
                    Close();
                }
            }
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
                RollCounterOverIfNewDay();
                _completedPomodoros++;

                // Credit the pomodoro to the task that is selected right now.
                TaskItem task = TaskList.SelectedItem as TaskItem;
                if (task != null)
                {
                    task.Pomodoros++;
                }
                SaveData();

                MoveToNextPhase();
                message = _phase == Phase.ShortBreak
                    ? string.Format("Work session done! Take a {0} min break.", _shortBreakDuration.TotalMinutes)
                    : string.Format("Great work! Time for a long {0} min break.", _longBreakDuration.TotalMinutes);
            }
            else
            {
                MoveToNextPhase();
                message = "Break is over. Time to focus!";
            }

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
                _detailedTitleUntil = DateTime.Now + DetailedTitlePeriod;
                _timer.Start();
                UpdateControls();
            }
        }

        /// <summary>
        /// Switches to the phase that follows the current one (work, then a short or long break,
        /// then work again) and shows its full time. Does not start or stop the timer.
        /// </summary>
        private void MoveToNextPhase()
        {
            if (_phase == Phase.Work)
            {
                if (_shortBreaksTaken < _shortBreaksBeforeLong)
                {
                    _shortBreaksTaken++;
                    _phase = Phase.ShortBreak;
                }
                else
                {
                    _shortBreaksTaken = 0;
                    _phase = Phase.LongBreak;
                }
            }
            else
            {
                _phase = Phase.Work;
            }

            _remaining = DurationOf(_phase);
            ShowPhase();
            ShowTime(_remaining);
            UpdateControls();
        }

        /// <summary>
        /// Skip: ends the current phase early and moves to the next one, with no sound or popup.
        /// A skipped work session doesn't count as a completed pomodoro.
        /// If the timer was running, the next phase starts straight away; if paused, it stays paused.
        /// </summary>
        private void SkipButton_Click(object sender, RoutedEventArgs e)
        {
            if (!_cycleActive)
            {
                return;
            }

            bool wasRunning = _timer.IsEnabled;
            _timer.Stop();

            MoveToNextPhase();

            if (wasRunning)
            {
                _endTime = DateTime.Now + _remaining;
                _detailedTitleUntil = DateTime.Now + DetailedTitlePeriod;
                _timer.Start();
            }
            UpdateControls();
            UpdateTitle();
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
            CounterText.Text = "Completed today: " + _completedPomodoros;
        }

        private void ShowTime(TimeSpan time)
        {
            // Round up, so the display reads 25:00 at the start and 00:01 in the last second.
            int totalSeconds = (int)Math.Ceiling(time.TotalSeconds);
            TimeText.Text = string.Format("{0:00}:{1:00}", totalSeconds / 60, totalSeconds % 60);
            UpdateTitle();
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
            SkipButton.IsEnabled = _cycleActive;
            StartButton.Content = (_cycleActive && !running) ? "Resume" : "Start";

            // Settings can only be edited when no cycle is in progress. Press Reset to change them.
            SettingsGroup.IsEnabled = !_cycleActive;

            UpdateIcon();
        }

        /// <summary>Shows the paused, break or work tomato in the title bar and taskbar.</summary>
        private void UpdateIcon()
        {
            ImageSource icon;
            if (_cycleActive && _paused)
            {
                icon = _pausedIcon;
            }
            else if (_cycleActive && _phase != Phase.Work)
            {
                icon = _breakIcon;
            }
            else
            {
                icon = _workIcon;
            }

            if (icon != null && Icon != icon)
            {
                Icon = icon;
            }
        }

        /// <summary>Loads an .ico file that is built into the app as a Resource.</summary>
        private static ImageSource LoadIcon(string fileName)
        {
            try
            {
                return BitmapFrame.Create(new Uri("pack://application:,,,/" + fileName, UriKind.Absolute));
            }
            catch (Exception)
            {
                // A missing icon shouldn't stop the app; the window just keeps its current icon.
                return null;
            }
        }

        // ---------- Task list ----------

        private void AddTaskButton_Click(object sender, RoutedEventArgs e)
        {
            AddTask();
        }

        private void NewTaskBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                AddTask();
                e.Handled = true;
            }
        }

        private void NewTaskBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!_initialized)
            {
                return;
            }
            UpdateTaskControls();
        }

        private void AddTask()
        {
            string name = NewTaskBox.Text.Trim();
            if (name.Length == 0)
            {
                return;
            }

            TaskItem task = new TaskItem();
            task.Name = name;
            _tasks.Add(task);
            NewTaskBox.Clear();

            // Select the new task if nothing is selected yet, so it is ready to work on.
            if (TaskList.SelectedItem == null)
            {
                TaskList.SelectedItem = task;
            }
            SaveData();
            UpdateTaskControls();
        }

        private void RemoveTaskButton_Click(object sender, RoutedEventArgs e)
        {
            TaskItem task = TaskList.SelectedItem as TaskItem;
            if (task == null)
            {
                return;
            }

            MessageBoxResult answer = MessageBox.Show(this,
                string.Format("Remove the task \"{0}\"?", task.Name), "PomidoroTM",
                MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes)
            {
                return;
            }

            _tasks.Remove(task);
            SaveData();
            UpdateTaskControls();
        }

        private void TaskList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_initialized)
            {
                return;
            }
            SaveData();
            UpdateTaskControls();
        }

        private void UpdateTaskControls()
        {
            TaskItem task = TaskList.SelectedItem as TaskItem;
            CurrentTaskText.Text = task != null ? "Task: " + task.Name : "No task selected";
            RemoveTaskButton.IsEnabled = task != null;
            AddTaskButton.IsEnabled = NewTaskBox.Text.Trim().Length > 0;
            UpdateTitle();
        }

        /// <summary>
        /// While a cycle is in progress the title shows the time left and the current task,
        /// e.g. "12:34 Write report" (just "12:34" when no task is selected).
        /// Before the cycle starts it shows the app name.
        /// </summary>
        private void UpdateTitle()
        {
            if (!_cycleActive)
            {
                Title = "PomidoroTM";
                return;
            }

            // Seconds are shown when paused, in the first 15 seconds after (re)starting,
            // and in the last minute. Otherwise only whole minutes, e.g. "24 min".
            string timePart = TimeText.Text;
            if (_timer.IsEnabled && DateTime.Now >= _detailedTitleUntil)
            {
                TimeSpan left = _endTime - DateTime.Now;
                if (left.TotalSeconds > 60)
                {
                    int minutes = (int)Math.Ceiling(left.TotalMinutes);
                    timePart = minutes + " min";
                }
            }

            TaskItem task = TaskList.SelectedItem as TaskItem;
            string taskName = task != null && task.Name != null ? task.Name.Trim() : string.Empty;
            string title = taskName.Length > 0 ? timePart + " " + taskName : timePart;

            // Only touch the title when its text actually changes.
            if (Title != title)
            {
                Title = title;
            }
        }

        // ---------- Saving and loading ----------

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            SaveData();
        }

        private void LoadData()
        {
            SavedData data = DataStore.Load();

            // Settings (TextChanged is ignored here because _initialized is still false).
            WorkMinutesBox.Text = data.WorkMinutes;
            ShortBreakMinutesBox.Text = data.ShortBreakMinutes;
            ShortBreakCountBox.Text = data.ShortBreakCount;
            LongBreakMinutesBox.Text = data.LongBreakMinutes;

            // Tasks.
            foreach (TaskItem task in data.Tasks)
            {
                _tasks.Add(task);
            }
            TaskList.ItemsSource = _tasks;
            if (data.SelectedTaskIndex >= 0 && data.SelectedTaskIndex < _tasks.Count)
            {
                TaskList.SelectedIndex = data.SelectedTaskIndex;
            }

            // Today's count only carries over if it was saved today.
            _counterDate = data.CounterDate.Date;
            _completedPomodoros = data.CompletedToday;
            RollCounterOverIfNewDay();
        }

        private void SaveData()
        {
            SavedData data = new SavedData();
            data.Tasks.AddRange(_tasks);
            data.SelectedTaskIndex = TaskList.SelectedIndex;
            data.CounterDate = _counterDate;
            data.CompletedToday = _completedPomodoros;
            data.WorkMinutes = DefaultWorkMinutes.ToString(); // WorkMinutesBox.Text;
            data.ShortBreakMinutes = ShortBreakMinutesBox.Text;
            data.ShortBreakCount = ShortBreakCountBox.Text;
            data.LongBreakMinutes = LongBreakMinutesBox.Text;

            string error = DataStore.Save(data);
            if (error != null && !_saveErrorShown)
            {
                // Show the problem once, rather than on every save.
                _saveErrorShown = true;
                MessageBox.Show(this, "Could not save your data to " + DataStore.FilePath + ":\n" + error,
                    "PomidoroTM", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        /// <summary>Starts today's count again from 0 once the date has changed.</summary>
        private void RollCounterOverIfNewDay()
        {
            if (_counterDate != DateTime.Today)
            {
                _counterDate = DateTime.Today;
                _completedPomodoros = 0;
            }
        }
    }
}
