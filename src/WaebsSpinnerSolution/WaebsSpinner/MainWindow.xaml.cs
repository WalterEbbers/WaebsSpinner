using System.Windows;
using System.Windows.Controls;

namespace WaebsSpinner
{
    public partial class MainWindow : Window
    {
        private int _wheelCount;

        public MainWindow()
        {
            InitializeComponent();
            AddWheelTab();
        }

        private void AddWheelButton_Click(object sender, RoutedEventArgs e) => AddWheelTab();

        private void AddWheelTab()
        {
            _wheelCount++;
            var wheel = new WheelSpinnerControl();
            wheel.Visibility = Visibility.Collapsed;
            WheelContentHost.Children.Add(wheel);
            WheelsListBox.Items.Add($"Wheel {_wheelCount}");
            WheelsListBox.SelectedIndex = WheelsListBox.Items.Count - 1;
            TabCountText.Text = $"{_wheelCount} Tabs";
        }

        private void WheelsListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            for (var index = 0; index < WheelContentHost.Children.Count; index++)
            {
                WheelContentHost.Children[index].Visibility = index == WheelsListBox.SelectedIndex
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
        }
    }
}
