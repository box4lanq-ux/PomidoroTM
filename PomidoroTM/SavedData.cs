using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Xml.Serialization;

namespace PomidoroTM
{
    /// <summary>
    /// One task in the task list, with the number of pomodoros spent on it.
    /// </summary>
    public class TaskItem : INotifyPropertyChanged
    {
        private string _name;
        private int _pomodoros;

        public string Name
        {
            get { return _name; }
            set
            {
                _name = value;
                OnPropertyChanged("Name");
            }
        }

        public int Pomodoros
        {
            get { return _pomodoros; }
            set
            {
                _pomodoros = value;
                OnPropertyChanged("Pomodoros");
                OnPropertyChanged("PomodorosText");
            }
        }

        /// <summary>Text shown in the list, e.g. "3 pomodoros".</summary>
        [XmlIgnore]
        public string PomodorosText
        {
            get { return _pomodoros == 1 ? "1 pomodoro" : _pomodoros + " pomodoros"; }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        private void OnPropertyChanged(string propertyName)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null)
            {
                handler(this, new PropertyChangedEventArgs(propertyName));
            }
        }

        public override string ToString()
        {
            return Name;
        }
    }

    /// <summary>
    /// Everything the app remembers between runs.
    /// </summary>
    public class SavedData
    {
        public List<TaskItem> Tasks = new List<TaskItem>();
        public int SelectedTaskIndex = -1;

        // Today's completed pomodoros. The count starts again when the date changes.
        public DateTime CounterDate = DateTime.Today;
        public int CompletedToday;

        // Settings, kept as text exactly as the user typed them.
        public string WorkMinutes = "25";
        public string ShortBreakMinutes = "5";
        public string ShortBreakCount = "2";
        public string LongBreakMinutes = "20";
    }

    /// <summary>
    /// Loads and saves <see cref="SavedData"/> as XML in %AppData%\PomidoroTM\data.xml.
    /// </summary>
    public static class DataStore
    {
        public static string FilePath
        {
            get
            {
                string folder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PomidoroTM");
                return Path.Combine(folder, "data.xml");
            }
        }

        /// <summary>Returns the saved data, or defaults if there is no file or it can't be read.</summary>
        public static SavedData Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    XmlSerializer serializer = new XmlSerializer(typeof(SavedData));
                    using (StreamReader reader = new StreamReader(FilePath))
                    {
                        SavedData data = (SavedData)serializer.Deserialize(reader);
                        if (data != null)
                        {
                            return data;
                        }
                    }
                }
            }
            catch (Exception)
            {
                // A damaged file shouldn't stop the app from starting; fall back to defaults.
            }
            return new SavedData();
        }

        /// <summary>Saves the data. Returns null on success, or the error message.</summary>
        public static string Save(SavedData data)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                XmlSerializer serializer = new XmlSerializer(typeof(SavedData));
                using (StreamWriter writer = new StreamWriter(FilePath))
                {
                    serializer.Serialize(writer, data);
                }
                return null;
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }
    }
}
