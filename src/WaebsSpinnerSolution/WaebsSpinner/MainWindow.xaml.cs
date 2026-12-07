using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace WaebsSpinner
{
    public partial class MainWindow : Window
    {
        private sealed class WheelTab(string title, WheelSpinnerControl wheel) : INotifyPropertyChanged
        {
            private string _title = title;
            private string _editTitle = title;
            private bool _isEditing;

            public string Title
            {
                get => _title;
                private set
                {
                    _title = value;
                    OnPropertyChanged();
                }
            }

            public string EditTitle
            {
                get => _editTitle;
                set
                {
                    _editTitle = value;
                    OnPropertyChanged();
                }
            }

            public bool IsEditing
            {
                get => _isEditing;
                private set
                {
                    _isEditing = value;
                    OnPropertyChanged();
                }
            }

            public WheelSpinnerControl Wheel { get; } = wheel;
            public Window? FloatingWindow { get; set; }
            public bool DockBackQueued { get; set; }
            public event PropertyChangedEventHandler? PropertyChanged;

            public void BeginRename()
            {
                EditTitle = Title;
                IsEditing = true;
            }

            public bool SaveRename()
            {
                var newTitle = EditTitle.Trim();
                if (newTitle.Length == 0)
                {
                    return false;
                }

                Title = newTitle;
                EditTitle = newTitle;
                IsEditing = false;
                return true;
            }

            public void CancelRename()
            {
                EditTitle = Title;
                IsEditing = false;
            }

            private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

            public override string ToString() => Title;
        }

        private int _wheelCount;
        private bool _isClosing;
        private bool _isDockingBack;

        public MainWindow()
        {
            InitializeComponent();
            AddWheelTab(loadSampleOptions: true);
        }

        private void AddWheelButton_Click(object sender, RoutedEventArgs e) => AddWheelTab(loadSampleOptions: false);

        private void AddWheelTab(bool loadSampleOptions)
        {
            _wheelCount++;
            var wheel = new WheelSpinnerControl(loadSampleOptions);
            var tab = new WheelTab($"Wheel {_wheelCount}", wheel);
            wheel.Visibility = Visibility.Collapsed;
            WheelContentHost.Children.Add(wheel);
            WheelsListBox.Items.Add(tab);
            WheelsListBox.SelectedItem = tab;
            TabCountText.Text = $"{_wheelCount} Tabs";
        }

        private void WheelsListBox_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateSelectedWheel();

        private void RenameTabButton_Click(object sender, RoutedEventArgs e)
        {
            if (GetWheelTab(sender) is not { } tab)
            {
                return;
            }

            WheelsListBox.SelectedItem = tab;
            tab.BeginRename();
            if (sender is Button button && VisualTreeHelper.GetParent(button) is Grid row)
            {
                var editor = row.Children.OfType<TextBox>().FirstOrDefault();
                editor?.Focus();
                editor?.SelectAll();
            }

            e.Handled = true;
        }

        private void SaveTabNameButton_Click(object sender, RoutedEventArgs e)
        {
            if (GetWheelTab(sender) is not { } tab)
            {
                return;
            }

            WheelsListBox.SelectedItem = tab;
            if (tab.SaveRename() && tab.FloatingWindow is not null)
            {
                tab.FloatingWindow.Title = $"{tab.Title} — Waebs Spinner";
            }

            e.Handled = true;
        }

        private void TabNameEditor_KeyDown(object sender, KeyEventArgs e)
        {
            if (sender is not TextBox editor || editor.DataContext is not WheelTab tab)
            {
                return;
            }

            if (e.Key == Key.Enter)
            {
                if (tab.SaveRename() && tab.FloatingWindow is not null)
                {
                    tab.FloatingWindow.Title = $"{tab.Title} — Waebs Spinner";
                }

                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                tab.CancelRename();
                e.Handled = true;
            }
        }

        private static WheelTab? GetWheelTab(object sender) =>
            (sender as FrameworkElement)?.DataContext as WheelTab;

        private void UpdateSelectedWheel()
        {
            foreach (var tab in WheelsListBox.Items.Cast<WheelTab>())
            {
                if (tab.FloatingWindow is null)
                {
                    tab.Wheel.Visibility = ReferenceEquals(WheelsListBox.SelectedItem, tab)
                        ? Visibility.Visible
                        : Visibility.Collapsed;
                }
            }

            var selectedTab = WheelsListBox.SelectedItem as WheelTab;
            DetachedWheelNotice.Visibility = selectedTab?.FloatingWindow is null
                ? Visibility.Collapsed
                : Visibility.Visible;
            UndockButton.Content = selectedTab?.FloatingWindow is null ? "↗" : "↙";
            UndockButton.ToolTip = selectedTab?.FloatingWindow is null ? "Undock selected wheel" : "Dock selected wheel back";
            UndockButton.IsEnabled = selectedTab is not null;
        }

        private void UndockButton_Click(object sender, RoutedEventArgs e)
        {
            if (WheelsListBox.SelectedItem is not WheelTab tab)
            {
                return;
            }

            if (tab.FloatingWindow is not null)
            {
                DockWheelBack(tab);
                return;
            }

            var floatingWheelHost = new Grid { Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(16, 19, 33)) };
            var floatingLayout = new DockPanel();
            var dockButton = new Button
            {
                Content = "Dock back to tabs",
                Padding = new Thickness(14, 8, 14, 8),
                Margin = new Thickness(12),
                HorizontalAlignment = HorizontalAlignment.Left,
                Foreground = System.Windows.Media.Brushes.White,
                Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(91, 99, 246)),
                BorderThickness = new Thickness(0),
                FontWeight = FontWeights.SemiBold,
                Cursor = System.Windows.Input.Cursors.Hand
            };
            dockButton.Click += (_, _) => DockWheelBack(tab);
            DockPanel.SetDock(dockButton, Dock.Top);
            floatingLayout.Children.Add(dockButton);
            floatingLayout.Children.Add(floatingWheelHost);

            var floatingWindow = new Window
            {
                Title = $"{tab.Title} — Waebs Spinner",
                Width = 1120,
                Height = 760,
                MinWidth = 900,
                MinHeight = 640,
                Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(16, 19, 33)),
                Owner = this,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Content = floatingLayout
            };
            floatingWindow.Closing += FloatingWindow_Closing;
            tab.FloatingWindow = floatingWindow;

            tab.Wheel.PrepareForReparent();
            WheelContentHost.Children.Remove(tab.Wheel);
            floatingWheelHost.Children.Add(tab.Wheel);
            floatingWindow.Show();
            UpdateSelectedWheel();
        }

        private void FloatingWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            if (_isClosing || _isDockingBack || sender is not Window window)
            {
                return;
            }

            var tab = WheelsListBox.Items.Cast<WheelTab>().FirstOrDefault(candidate => ReferenceEquals(candidate.FloatingWindow, window));
            if (tab is null)
            {
                return;
            }

            e.Cancel = true;
            if (tab.DockBackQueued)
            {
                return;
            }

            tab.DockBackQueued = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                tab.DockBackQueued = false;
                DockWheelBack(tab);
            }));
        }

        private void DockWheelBack(WheelTab tab)
        {
            var floatingWindow = tab.FloatingWindow;
            if (floatingWindow is null)
            {
                return;
            }

            _isDockingBack = true;
            tab.Wheel.PrepareForReparent();
            if (floatingWindow.Content is DockPanel layout && layout.Children.Count > 1 && layout.Children[1] is Grid wheelHost)
            {
                wheelHost.Children.Remove(tab.Wheel);
            }

            tab.FloatingWindow = null;
            WheelContentHost.Children.Add(tab.Wheel);
            floatingWindow.Close();
            _isDockingBack = false;
            WheelsListBox.SelectedItem = tab;
            UpdateSelectedWheel();
        }

        private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e) => _isClosing = true;
    }
}
