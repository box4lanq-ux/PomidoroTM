using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Timers;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.Timers;

namespace PomidoroTM
{
    /// <summary>
    /// Interaction logic for Window1.xaml
    /// </summary>
    public partial class Window1 : Window
    {
        //private Timer _basicWorkTimer = new Timer();
        public Window1()
        {
            InitializeComponent();
            _basicWorkTimer = new System.Windows.Threading.DispatcherTimer();
            _basicWorkTimer.Interval = TimeSpan.FromSeconds(1);
            _basicWorkTimer.Tick += _basicWorkTimer_Tick;
        }

        

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            //_basicWorkTimer.Elapsed += new ElapsedEventHandler(_basicWorkTimer_Elapsed);
            //_basicWorkTimer.Interval = 1000;
            //_basicWorkTimer.Enabled = true;
        }

        void _basicWorkTimer_Elapsed(object sender, ElapsedEventArgs e)
        {
            _basicWorkTimer = new System.Windows.Threading.DispatcherTimer();
            _basicWorkTimer.Interval = TimeSpan.FromSeconds(1); // adjust as needed
            _basicWorkTimer.Tick += _basicWorkTimer_Tick;
            _basicWorkTimer.Start();

            // Change from System.Timers.Timer to System.Windows.Threading.DispatcherTimer
            textBox1.Text = DateTime.Now.TimeOfDay.ToString();

        }

        private System.Windows.Threading.DispatcherTimer _basicWorkTimer;

        // In your initialization code:
        

// Rename the event handler (or keep the same name)
void _basicWorkTimer_Tick(object sender, EventArgs e)
        {
            textBox1.Text = DateTime.Now.TimeOfDay.ToString(); // Now safe - runs on UI thread
        }
        

        private void button1_Click(object sender, RoutedEventArgs e)
        {
            _basicWorkTimer.Start();
            
        }

        private void button2_Click(object sender, RoutedEventArgs e)
        {
            _basicWorkTimer.Stop();
        }
    }
}
