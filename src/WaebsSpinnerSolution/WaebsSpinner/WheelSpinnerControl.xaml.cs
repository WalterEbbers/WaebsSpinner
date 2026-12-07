using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace WaebsSpinner
{
    public partial class WheelSpinnerControl : UserControl
    {
        private const double Center = 250;
        private const double Radius = 244;
        private readonly DispatcherTimer _animationTimer;
        private readonly Stopwatch _stopwatch = new();
        private readonly List<WheelOption> _allOptions = new();
        private double _startRotation;
        private double _rotationDelta;
        private double _durationSeconds;
        private WheelOption? _pendingWinner;
        private bool _isSpinning;

        private sealed class WheelOption(string text, Brush color)
        {
            public string Text { get; } = text;
            public Brush Color { get; } = color;

            public override string ToString() => Text;
        }

        public WheelSpinnerControl(bool loadSampleOptions)
        {
            InitializeComponent();
            var sampleOptions = new[]
            {
                "Lose", "Lose", "Lose", "Win", "Lose", "Lose", "Superjackpot", "Lose",
                "Win", "Lose", "Lose", "Lose", "Lose", "Win", "Jackpot", "Lose"
            };
            if (loadSampleOptions)
            {
                for (var index = 0; index < sampleOptions.Length; index++)
                {
                    _allOptions.Add(new WheelOption(sampleOptions[index], CreateRainbowBrush(index, sampleOptions.Length)));
                }
            }

            SetOptions(_allOptions.ToList());
            _animationTimer = new DispatcherTimer(DispatcherPriority.Render)
            {
                Interval = TimeSpan.FromMilliseconds(16)
            };
            _animationTimer.Tick += AnimationTimer_Tick;
            DrawWheel();
            Unloaded += WheelSpinnerControl_Unloaded;
        }

        private void AddOption_Click(object sender, RoutedEventArgs e)
        {
            var option = NewOptionTextBox.Text.Trim();
            if (option.Length == 0)
            {
                ValidationText.Text = "Enter an option to add it.";
                NewOptionTextBox.Focus();
                return;
            }

            var options = GetOptions();
            var wheelOption = new WheelOption(option, CreateRainbowBrush(_allOptions.Count, Math.Max(6, _allOptions.Count + 1)));
            options.Add(wheelOption);
            _allOptions.Add(wheelOption);
            SetOptions(options);
            NewOptionTextBox.Clear();
            ValidationText.Text = string.Empty;
        }

        private void ImportWheelButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isSpinning)
            {
                return;
            }

            if (!TryParseWheelDecideUrl(WheelDecideUrlTextBox.Text.Trim(), out var importedOptions, out var importedDuration, out var error))
            {
                ValidationText.Text = error;
                return;
            }

            _allOptions.Clear();
            for (var index = 0; index < importedOptions.Count; index++)
            {
                _allOptions.Add(new WheelOption(importedOptions[index], CreateRainbowBrush(index, importedOptions.Count)));
            }

            _pendingWinner = null;
            GetRotation().Angle = 0;
            SetOptions(_allOptions.ToList());
            if (importedDuration.HasValue)
            {
                DurationTextBox.Text = importedDuration.Value.ToString("0.###", CultureInfo.CurrentCulture);
            }

            WinnerText.Text = $"Imported {importedOptions.Count} options!";
            ValidationText.Text = string.Empty;
        }

        private static bool TryParseWheelDecideUrl(
            string urlText,
            out List<string> options,
            out double? duration,
            out string error)
        {
            options = new List<string>();
            duration = null;
            error = string.Empty;

            if (!Uri.TryCreate(urlText, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
                || !uri.Host.Equals("wheeldecide.com", StringComparison.OrdinalIgnoreCase)
                    && !uri.Host.Equals("www.wheeldecide.com", StringComparison.OrdinalIgnoreCase))
            {
                error = "Paste a valid http(s) URL from wheeldecide.com.";
                return false;
            }

            var slices = new SortedDictionary<int, string>();
            var sawDuration = false;
            foreach (var parameter in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var separator = parameter.IndexOf('=');
                var key = DecodeQueryComponent(separator < 0 ? parameter : parameter[..separator]);
                var value = DecodeQueryComponent(separator < 0 ? string.Empty : parameter[(separator + 1)..]);

                if (key.Equals("time", StringComparison.OrdinalIgnoreCase))
                {
                    if (sawDuration
                        || !double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds)
                        || !double.IsFinite(seconds)
                        || seconds <= 0
                        || seconds > 600)
                    {
                        error = "The URL timer must be a number greater than 0 and no more than 600 seconds.";
                        return false;
                    }

                    duration = seconds;
                    sawDuration = true;
                    continue;
                }

                if (key.Length < 2 || key[0] != 'c'
                    || !int.TryParse(key.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var sliceNumber)
                    || sliceNumber <= 0)
                {
                    continue;
                }

                if (value.Length == 0 || !slices.TryAdd(sliceNumber, value))
                {
                    error = "Each numbered slice must have a value and a unique cN parameter.";
                    return false;
                }
            }

            if (slices.Count == 0)
            {
                error = "The URL does not contain any wheel slices (c1, c2, and so on).";
                return false;
            }

            options = slices.Values.ToList();
            return true;
        }

        private static string DecodeQueryComponent(string value) =>
            Uri.UnescapeDataString(value.Replace('+', ' '));

        private void RemoveOption_Click(object sender, RoutedEventArgs e)
        {
            if (OptionsList.SelectedIndex < 0)
            {
                ValidationText.Text = "Select an option to remove it.";
                return;
            }

            var options = GetOptions();
            var removedOption = options[OptionsList.SelectedIndex];
            options.RemoveAt(OptionsList.SelectedIndex);
            _allOptions.Remove(removedOption);
            if (ReferenceEquals(_pendingWinner, removedOption))
            {
                _pendingWinner = null;
            }

            SetOptions(options);
            ValidationText.Text = string.Empty;
        }

        private void ResetWheel_Click(object sender, RoutedEventArgs e)
        {
            if (_isSpinning)
            {
                return;
            }

            _pendingWinner = null;
            SetOptions(_allOptions.ToList());
            WinnerText.Text = _allOptions.Count == 0 ? "Add your options and spin!" : "Wheel reset!";
            ValidationText.Text = string.Empty;
        }

        private void WheelArea_MouseLeftButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            SpinButton_Click(sender, e);
            e.Handled = true;
        }

        private void SpinButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isSpinning)
            {
                return;
            }

            var options = GetOptions();
            if (_pendingWinner is not null)
            {
                RemovePendingWinner(options);
                _pendingWinner = null;
                SetOptions(options);
            }

            if (options.Count < 2)
            {
                ValidationText.Text = "At least two options are needed to spin. Reset the wheel or add another option.";
                return;
            }

            if (!double.TryParse(DurationTextBox.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out _durationSeconds)
                || !double.IsFinite(_durationSeconds)
                || _durationSeconds <= 0
                || _durationSeconds > 600)
            {
                ValidationText.Text = "Enter a duration greater than 0 and no more than 600 seconds.";
                DurationTextBox.Focus();
                DurationTextBox.SelectAll();
                return;
            }

            ValidationText.Text = string.Empty;
            WinnerOverlay.Visibility = Visibility.Collapsed;
            var winningIndex = Random.Shared.Next(options.Count);
            var sliceAngle = 360.0 / options.Count;
            var currentRotation = GetRotation().Angle;
            var desiredRotation = NormalizeAngle(270 - winningIndex * sliceAngle);
            var alignment = NormalizeAngle(desiredRotation - NormalizeAngle(currentRotation));
            _startRotation = currentRotation;
            const double averageAngularSpeed = (720 + 36) / 2.0;
            var fullRotations = Math.Max(1, Math.Round(_durationSeconds * averageAngularSpeed / 360));
            _rotationDelta = fullRotations * 360 + alignment;
            WinnerText.Text = "Good luck!";
            _isSpinning = true;
            SpinButton.IsEnabled = false;
            ResetWheelButton.IsEnabled = false;
            OptionsList.IsEnabled = false;
            NewOptionTextBox.IsEnabled = false;
            AddOptionButton.IsEnabled = false;
            RemoveOptionButton.IsEnabled = false;
            ImportWheelButton.IsEnabled = false;
            WheelDecideUrlTextBox.IsEnabled = false;
            DurationTextBox.IsEnabled = false;
            CountdownText.Text = _durationSeconds.ToString("0.0", CultureInfo.CurrentCulture);
            _stopwatch.Restart();
            _animationTimer.Start();
        }

        private void AnimationTimer_Tick(object? sender, EventArgs e)
        {
            var elapsed = _stopwatch.Elapsed.TotalSeconds;
            var progress = Math.Min(elapsed / _durationSeconds, 1.0);
            var remaining = Math.Max(0, _durationSeconds - elapsed);
            CountdownText.Text = remaining.ToString("0.0", CultureInfo.CurrentCulture);

            const double startingAngularSpeed = 720;
            const double endingAngularSpeed = 36;
            var deceleratedProgress = (2 * startingAngularSpeed * progress
                + (endingAngularSpeed - startingAngularSpeed) * progress * progress)
                / (startingAngularSpeed + endingAngularSpeed);
            GetRotation().Angle = _startRotation + _rotationDelta * deceleratedProgress;
            PositionOptionLabels(GetRotation().Angle);
            if (progress < 1)
            {
                return;
            }

            _animationTimer.Stop();
            _stopwatch.Stop();
            _isSpinning = false;
            SpinButton.IsEnabled = GetOptions().Count > 1;
            ResetWheelButton.IsEnabled = _allOptions.Count > 0;
            OptionsList.IsEnabled = true;
            NewOptionTextBox.IsEnabled = true;
            AddOptionButton.IsEnabled = true;
            RemoveOptionButton.IsEnabled = true;
            ImportWheelButton.IsEnabled = true;
            WheelDecideUrlTextBox.IsEnabled = true;
            DurationTextBox.IsEnabled = true;
            CountdownText.Text = "0.0";
            var options = GetOptions();
            var winnerIndex = FindWinningIndex(options, GetRotation().Angle);
            _pendingWinner = options[winnerIndex];
            WinnerText.Text = _pendingWinner.Text;
            WheelWinnerText.Text = _pendingWinner.Text;
            WinnerOverlay.Visibility = Visibility.Visible;
            SpinButton.IsEnabled = options.Count > 1;
            ResetWheelButton.IsEnabled = _allOptions.Count > 0;
        }

        private void RemovePendingWinner(List<WheelOption> options)
        {
            var winnerIndex = options.IndexOf(_pendingWinner!);
            if (winnerIndex < 0)
            {
                return;
            }

            var oldCount = options.Count;
            var oldRotation = GetRotation().Angle;
            options.RemoveAt(winnerIndex);

            if (options.Count > 0)
            {
                var oldSliceAngle = 360.0 / oldCount;
                var newSliceAngle = 360.0 / options.Count;
                GetRotation().Angle = oldRotation + (newSliceAngle - oldSliceAngle) / 2;
            }
        }

        private static int FindWinningIndex(IReadOnlyList<WheelOption> options, double rotation)
        {
            var sliceAngle = 360.0 / options.Count;
            return (int)Math.Round(NormalizeAngle(270 - rotation) / sliceAngle, MidpointRounding.AwayFromZero) % options.Count;
        }

        private void DrawWheel()
        {
            WheelCanvas.Children.Clear();
            LabelsCanvas.Children.Clear();
            var options = GetOptions();
            if (options.Count == 0)
            {
                return;
            }

            var rotation = GetRotation();
            rotation.CenterX = Center;
            rotation.CenterY = Center;
            if (options.Count == 1)
            {
                var singleSlice = new Ellipse
                {
                    Width = Radius * 2,
                    Height = Radius * 2,
                    Fill = options[0].Color,
                    Stroke = Brushes.White,
                    StrokeThickness = 1.5
                };
                Canvas.SetLeft(singleSlice, Center - Radius);
                Canvas.SetTop(singleSlice, Center - Radius);
                WheelCanvas.Children.Add(singleSlice);
                var singleLabel = new TextBlock
                {
                    Text = options[0].Text,
                    Width = 180,
                    Height = 26,
                    TextAlignment = TextAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Foreground = Brushes.White,
                    FontSize = 16,
                    FontWeight = FontWeights.Bold,
                    Effect = new System.Windows.Media.Effects.DropShadowEffect
                    {
                        Color = Colors.Black,
                        BlurRadius = 4,
                        ShadowDepth = 1,
                        Opacity = 0.95
                    }
                };
                LabelsCanvas.Children.Add(singleLabel);
                PositionOptionLabels(rotation.Angle);
                return;
            }

            var sliceAngle = 360.0 / options.Count;
            var startAngle = -90 - sliceAngle / 2;
            for (var index = 0; index < options.Count; index++)
            {
                var start = startAngle + index * sliceAngle;
                var end = start + sliceAngle;
                var segment = new Path
                {
                    Data = CreateWedge(start, end, sliceAngle),
                    Fill = options[index].Color,
                    Stroke = new SolidColorBrush(Color.FromArgb(210, 255, 255, 255)),
                    StrokeThickness = 1.5
                };
                WheelCanvas.Children.Add(segment);

                const double labelWidth = 128;
                var baseFontSize = options.Count > 24 ? 11 : options.Count > 16 ? 13 : 15;
                var readableFontSize = Math.Clamp(138 / (options[index].Text.Length * 0.62), 9, baseFontSize);
                var label = new TextBlock
                {
                    Text = options[index].Text,
                    Width = labelWidth,
                    Height = 22,
                    TextAlignment = TextAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    TextWrapping = TextWrapping.NoWrap,
                    Foreground = Brushes.White,
                    FontSize = readableFontSize,
                    FontWeight = FontWeights.Bold,
                    Effect = new System.Windows.Media.Effects.DropShadowEffect
                    {
                        Color = Colors.Black,
                        BlurRadius = 3,
                        ShadowDepth = 1,
                        Opacity = 0.9
                    }
                };
                label.RenderTransform = new RotateTransform
                {
                    CenterX = labelWidth / 2,
                    CenterY = 11
                };
                LabelsCanvas.Children.Add(label);
            }

            PositionOptionLabels(rotation.Angle);
        }

        private void PositionOptionLabels(double rotationAngle)
        {
            var options = GetOptions();
            if (options.Count == 0 || LabelsCanvas.Children.Count == 0)
            {
                return;
            }

            if (options.Count == 1)
            {
                var singleLabel = (TextBlock)LabelsCanvas.Children[0];
                Canvas.SetLeft(singleLabel, Center - singleLabel.Width / 2);
                Canvas.SetTop(singleLabel, Center - 88);
                return;
            }

            var sliceAngle = 360.0 / options.Count;
            for (var index = 0; index < LabelsCanvas.Children.Count; index++)
            {
                var label = (TextBlock)LabelsCanvas.Children[index];
                var middleAngle = -90 + index * sliceAngle + rotationAngle;
                var radians = middleAngle * Math.PI / 180;
                var labelRadius = Radius * 0.78;
                var readableAngle = NormalizeAngle(middleAngle);
                if (readableAngle > 90 && readableAngle < 270)
                {
                    readableAngle -= 180;
                }
                else if (readableAngle >= 270)
                {
                    readableAngle -= 360;
                }

                ((RotateTransform)label.RenderTransform).Angle = readableAngle;
                Canvas.SetLeft(label, Center + Math.Cos(radians) * labelRadius - label.Width / 2);
                Canvas.SetTop(label, Center + Math.Sin(radians) * labelRadius - label.Height / 2);
            }
        }

        private static Geometry CreateWedge(double startAngle, double endAngle, double sliceAngle)
        {
            var start = PointOnCircle(startAngle);
            var end = PointOnCircle(endAngle);
            var geometry = new StreamGeometry();
            using (var context = geometry.Open())
            {
                context.BeginFigure(new Point(Center, Center), true, true);
                context.LineTo(start, true, false);
                context.ArcTo(end, new Size(Radius, Radius), 0, sliceAngle > 180, SweepDirection.Clockwise, true, false);
            }

            geometry.Freeze();
            return geometry;
        }

        private static Point PointOnCircle(double angle)
        {
            var radians = angle * Math.PI / 180;
            return new Point(Center + Radius * Math.Cos(radians), Center + Radius * Math.Sin(radians));
        }

        private static Brush CreateRainbowGradientBrush()
        {
            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1)
            };
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(230, 57, 70), 0));
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(255, 159, 28), 0.17));
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(255, 209, 102), 0.34));
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(46, 196, 182), 0.51));
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(58, 134, 255), 0.68));
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(131, 56, 236), 0.85));
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(230, 57, 70), 1));
            brush.Freeze();
            return brush;
        }

        private static Brush CreateRainbowBrush(int index, int count)
        {
            var hue = index * 360.0 / count;
            var chroma = 0.58;
            var secondary = chroma * (1 - Math.Abs(hue / 60 % 2 - 1));
            var (red, green, blue) = hue switch
            {
                < 60 => (chroma, secondary, 0.0),
                < 120 => (secondary, chroma, 0.0),
                < 180 => (0.0, chroma, secondary),
                < 240 => (0.0, secondary, chroma),
                < 300 => (secondary, 0.0, chroma),
                _ => (chroma, 0.0, secondary)
            };
            const double match = 0.08;
            var brush = new SolidColorBrush(Color.FromRgb(
                (byte)Math.Round((red + match) * 255),
                (byte)Math.Round((green + match) * 255),
                (byte)Math.Round((blue + match) * 255)));
            brush.Freeze();
            return brush;
        }

        private List<WheelOption> GetOptions() => OptionsList.Items.Cast<WheelOption>().ToList();

        private void SetOptions(List<WheelOption> options)
        {
            WinnerOverlay.Visibility = Visibility.Collapsed;
            OptionsList.ItemsSource = options;
            DrawWheel();
            WinnerText.Text = options.Count > 0
                ? "Ready when you are!"
                : _allOptions.Count > 0 ? "No options left — reset the wheel!" : "Add your options and spin!";
            CountdownText.Text = "READY";
            SpinButton.IsEnabled = options.Count > 1 && !_isSpinning;
            ResetWheelButton.IsEnabled = _allOptions.Count > 0 && !_isSpinning;
        }

        private RotateTransform GetRotation()
        {
            if (WheelCanvas.RenderTransform is RotateTransform rotation)
            {
                return rotation;
            }

            rotation = new RotateTransform();
            WheelCanvas.RenderTransform = rotation;
            return rotation;
        }

        private static double NormalizeAngle(double angle) => (angle % 360 + 360) % 360;

        private bool _preserveAnimationOnUnload;

        public void PrepareForReparent() => _preserveAnimationOnUnload = true;

        private void WheelSpinnerControl_Unloaded(object sender, RoutedEventArgs e)
        {
            if (_preserveAnimationOnUnload)
            {
                _preserveAnimationOnUnload = false;
                return;
            }

            _animationTimer.Stop();
            _stopwatch.Stop();
            _isSpinning = false;
            SpinButton.IsEnabled = GetOptions().Count > 1;
            ResetWheelButton.IsEnabled = _allOptions.Count > 0;
            OptionsList.IsEnabled = true;
            NewOptionTextBox.IsEnabled = true;
            AddOptionButton.IsEnabled = true;
            RemoveOptionButton.IsEnabled = true;
            ImportWheelButton.IsEnabled = true;
            WheelDecideUrlTextBox.IsEnabled = true;
            DurationTextBox.IsEnabled = true;
        }
    }
}
