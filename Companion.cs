using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

sealed class Companion : Window
{
    const string StartupKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string SettingsKey = @"Software\DesktopCompanion";
    const string AppName = "Desktop Companion";
    const double ArtWidth = 182;
    const double HeaderSpace = 26;
    const double ArtHeight = 220 + HeaderSpace;
    readonly Canvas stage = new Canvas();
    readonly Canvas figure = new Canvas();
    readonly TranslateTransform motion = new TranslateTransform();
    readonly DispatcherTimer timer = new DispatcherTimer();
    readonly Stopwatch reaction = new Stopwatch();
    readonly Stopwatch doze = new Stopwatch();
    readonly Stopwatch stroll = new Stopwatch();
    readonly Random random = new Random();
    readonly Forms.NotifyIcon tray = new Forms.NotifyIcon();
    readonly TextBlock line = new TextBlock { FontSize = 15, FontWeight = FontWeights.SemiBold };
    readonly Border bubble;
    readonly Border nameLabel;
    Geometry hairSilhouette;
    Path neck;
    Transform headPose;
    double collarHeight;
    Point previousNeckAnchor;
    FrameworkElement eyes, eyelids;
    FrameworkElement blush, eyeCatchlights, fairyGlints;
    readonly Ellipse pebble;
    readonly RotateTransform sway = new RotateTransform(0, 91, 201);
    readonly RotateTransform leftStep = new RotateTransform(0, 81, 161);
    readonly RotateTransform rightStep = new RotateTransform(0, 99, 161);
    readonly RotateTransform sleepyTilt = new RotateTransform(0, 91, 125);
    readonly TranslateTransform sleepyDrop = new TranslateTransform();
    Point press;
    bool dragging, locked, missesNext, strollNext;
    string activeLine;

    [STAThread]
    static void Main()
    {
        bool first;
        using (var instance = new Mutex(true, @"Local\CherryDesktopCompanion", out first))
        {
            if (first) new Application().Run(new Companion());
        }
    }

    Companion()
    {
        Title = AppName;
        Width = 132;
        Height = ArtHeight * Width / ArtWidth;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowActivated = false;
        ShowInTaskbar = false;
        stage.Width = ArtWidth;
        stage.Height = ArtHeight;
        Content = new Viewbox { Child = stage };
        var bodyMotion = new TransformGroup();
        bodyMotion.Children.Add(sway);
        bodyMotion.Children.Add(motion);
        figure.RenderTransform = bodyMotion;
        Canvas.SetTop(figure, HeaderSpace);
        stage.Children.Add(figure);
        nameLabel = new Border {
            Background = Paint("#FFF4E7"), BorderBrush = Paint("#6C403D"),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8),
            Padding = new Thickness(7, 1, 7, 1), IsHitTestVisible = false,
            Child = new TextBlock {
                Text = "Garima", FontSize = 13, FontWeight = FontWeights.SemiBold,
                Foreground = Paint("#6C3044")
            }
        };
        nameLabel.Measure(new Size(Double.PositiveInfinity, Double.PositiveInfinity));
        Canvas.SetLeft(nameLabel, (ArtWidth - nameLabel.DesiredSize.Width) / 2);
        nameLabel.RenderTransform = new TranslateTransform();
        System.Windows.Data.BindingOperations.SetBinding((TranslateTransform)nameLabel.RenderTransform,
            TranslateTransform.XProperty, new System.Windows.Data.Binding("X") { Source = motion });
        stage.Children.Add(nameLabel);
        pebble = new Ellipse {
            Width = 7, Height = 4, Fill = Paint("#928085"), Stroke = Paint("#55464D"),
            StrokeThickness = 1, Visibility = Visibility.Collapsed, IsHitTestVisible = false
        };
        stage.Children.Add(pebble);
        bubble = new Border {
            Background = Paint("#FFF4E7"), BorderBrush = Paint("#6C403D"),
            BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(13),
            Padding = new Thickness(11, 5, 11, 5), Child = line,
            Visibility = Visibility.Collapsed, IsHitTestVisible = false
        };
        Canvas.SetTop(bubble, 3);
        stage.Children.Add(bubble);
        DrawCharacter(null);
        RestorePosition();

        var menu = new Forms.ContextMenuStrip();
        var toggle = menu.Items.Add("Hide / Show", null, delegate { ToggleVisibility(); });
        var startup = (Forms.ToolStripMenuItem)menu.Items.Add("Start with Windows", null, delegate { ToggleStartup(); });
        menu.Items.Add("Quit", null, delegate { Close(); });
        menu.Opening += delegate {
            toggle.Text = IsVisible ? "Hide" : "Show";
            startup.Checked = StartsWithWindows();
        };
        tray.Icon = System.Drawing.SystemIcons.Information;
        tray.Text = AppName;
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += delegate { ToggleVisibility(); };
        tray.Visible = true;

        MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs args) {
            press = args.GetPosition(this);
            dragging = false;
            CaptureMouse();
        };
        MouseMove += delegate(object sender, MouseEventArgs args) {
            if (args.LeftButton != MouseButtonState.Pressed || !IsMouseCaptured) return;
            var offset = args.GetPosition(this) - press;
            if (!dragging && offset.Length < 5) return;
            dragging = true;
            Left += offset.X;
            Top += offset.Y;
        };
        MouseLeftButtonUp += delegate {
            if (!IsMouseCaptured) return;
            ReleaseMouseCapture();
            if (dragging) SavePosition();
            else React();
        };
        var context = new ContextMenu();
        var startupItem = new MenuItem { Header = "Start with Windows", IsCheckable = true };
        startupItem.Click += delegate { ToggleStartup(); };
        context.Opened += delegate { startupItem.IsChecked = StartsWithWindows(); };
        context.Items.Add(startupItem);
        AddMenuItem(context, "Hide", ToggleVisibility);
        AddMenuItem(context, "Quit", Close);
        ContextMenu = context;
        IsVisibleChanged += delegate { ResetAnimation(); };
        timer.Tick += delegate {
            Tick();
            PositionNameLabel();
        };
        SystemEvents.SessionSwitch += SessionChanged;
        Closed += delegate {
            timer.Stop();
            SystemEvents.SessionSwitch -= SessionChanged;
            tray.Dispose();
            menu.Dispose();
        };
    }

    static void AddMenuItem(ContextMenu menu, string label, Action action)
    {
        var item = new MenuItem { Header = label };
        item.Click += delegate { action(); };
        menu.Items.Add(item);
    }

    void ToggleVisibility()
    {
        if (IsVisible) Hide();
        else Show();
    }

    void SessionChanged(object sender, SessionSwitchEventArgs args)
    {
        if (args.Reason != SessionSwitchReason.SessionLock && args.Reason != SessionSwitchReason.SessionUnlock) return;
        Dispatcher.BeginInvoke(new Action(delegate {
            locked = args.Reason == SessionSwitchReason.SessionLock;
            ResetAnimation();
        }));
    }

    static string StartupCommand()
    {
        return "\"" + Assembly.GetExecutingAssembly().Location + "\"";
    }

    static bool StartsWithWindows()
    {
        using (var key = Registry.CurrentUser.OpenSubKey(StartupKey))
            return key != null && String.Equals(key.GetValue(AppName) as string, StartupCommand(), StringComparison.OrdinalIgnoreCase);
    }

    void ToggleStartup()
    {
        try
        {
            using (var key = Registry.CurrentUser.CreateSubKey(StartupKey))
            {
                if (StartsWithWindows()) key.DeleteValue(AppName, false);
                else key.SetValue(AppName, StartupCommand());
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Could not change startup");
        }
    }

    void RestorePosition()
    {
        var bounds = SystemParameters.WorkArea;
        Left = bounds.Right - Width - 20;
        Top = bounds.Bottom - Height - 12;
        using (var key = Registry.CurrentUser.OpenSubKey(SettingsKey))
        {
            if (key == null) return;
            var left = key.GetValue("Left");
            var top = key.GetValue("Top");
            if (!(left is int) || !(top is int)) return;
            if ((int)left + Width < SystemParameters.VirtualScreenLeft || (int)top + Height < SystemParameters.VirtualScreenTop ||
                (int)left >= SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth ||
                (int)top >= SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight) return;
            Left = (int)left;
            Top = (int)top;
        }
    }

    void SavePosition()
    {
        using (var key = Registry.CurrentUser.CreateSubKey(SettingsKey))
        {
            key.SetValue("Left", (int)Left);
            key.SetValue("Top", (int)Top);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct PowerStatus
    {
        public byte AC, Battery, Percent, Saver;
        public int Remaining, Full;
    }

    [DllImport("kernel32.dll")]
    static extern bool GetSystemPowerStatus(out PowerStatus status);

    static bool SavingPower()
    {
        PowerStatus status;
        return GetSystemPowerStatus(out status) && status.Saver == 1;
    }

    void Schedule(int milliseconds)
    {
        timer.Stop();
        timer.Interval = TimeSpan.FromMilliseconds(milliseconds);
        timer.Start();
    }

    void ResetAnimation()
    {
        timer.Stop();
        reaction.Reset();
        doze.Reset();
        stroll.Reset();
        activeLine = null;
        motion.X = motion.Y = sway.Angle = 0;
        pebble.Visibility = Visibility.Collapsed;
        bubble.Visibility = Visibility.Collapsed;
        if (!IsVisible || locked) return;
        DrawCharacter(null);
        Schedule(random.Next(2500, 4200));
    }

    void React()
    {
        stroll.Reset();
        doze.Reset();
        motion.X = motion.Y = sway.Angle = 0;
        pebble.Visibility = Visibility.Collapsed;
        activeLine = missesNext ? "I miss you." : "Yay!";
        missesNext = !missesNext;
        DrawCharacter(activeLine);
        line.Text = activeLine;
        bubble.Visibility = Visibility.Visible;
        bubble.Measure(new Size(Double.PositiveInfinity, Double.PositiveInfinity));
        Canvas.SetLeft(bubble, (ArtWidth - bubble.DesiredSize.Width) / 2);
        reaction.Restart();
        Schedule(40);
    }

    void Tick()
    {
        if (activeLine != null)
        {
            double elapsed = reaction.Elapsed.TotalMilliseconds;
            fairyGlints.Opacity = 0.3 + 0.7 * Math.Pow(Math.Sin(elapsed * Math.PI / 460), 2);
            double duration = activeLine == "Yay!" ? 2400 : 3900;
            if (elapsed >= duration) { ResetAnimation(); return; }
            if (activeLine == "I miss you.")
            {
                double fidget = Math.Sin(elapsed * Math.PI / 620);
                sway.Angle = 3 * fidget;
                motion.X = 1.7 * fidget;
                motion.Y = -1.7 * Math.Abs(fidget);
                blush.Opacity = Math.Min(0.88, 0.24 + elapsed / 1050);
                return;
            }
            if (elapsed < 800)
            {
                motion.Y = -16 * Math.Abs(Math.Sin(elapsed * Math.PI / 400));
            }
            else
            {
                motion.Y = 0;
                Schedule(Math.Max(1, (int)(duration - elapsed)));
            }
            return;
        }
        if (stroll.IsRunning)
        {
            if (SavingPower()) ResetAnimation();
            else UpdateStroll();
            return;
        }
        if (SavingPower())
        {
            SetDrowsiness(0);
            doze.Reset();
            Schedule(15000);
        }
        else if (!doze.IsRunning)
        {
            if (strollNext)
            {
                strollNext = false;
                DrawCharacter("Stroll");
                pebble.Visibility = Visibility.Visible;
                stroll.Start();
                UpdateStroll();
                Schedule(65);
                return;
            }
            doze.Start();
            Schedule(55);
        }
        else
        {
            double elapsed = doze.Elapsed.TotalMilliseconds;
            if (elapsed < 750)
            {
                SetDrowsiness(0.5 - 0.5 * Math.Cos(Math.PI * elapsed / 750));
            }
            else if (elapsed < 4550)
            {
                SetDrowsiness(1);
                double asleepFor = elapsed - 750;
                double breath = 0.5 - 0.5 * Math.Cos(2 * Math.PI * asleepFor / 1900);
                double twitchTime = (asleepFor - 2420) / 360;
                double twitch = twitchTime > 0 && twitchTime < 1 ? Math.Sin(Math.PI * twitchTime) : 0;
                sleepyDrop.Y += 1.8 * breath - 2.2 * twitch;
                sleepyTilt.Angle += 3.5 * twitch;
                Schedule(100);
            }
            else if (elapsed < 5050)
            {
                SetDrowsiness(0.5 + 0.5 * Math.Cos(Math.PI * (elapsed - 4550) / 500));
                Schedule(55);
            }
            else
            {
                SetDrowsiness(0);
                doze.Reset();
                strollNext = true;
                Schedule(random.Next(2500, 4200));
            }
        }
    }

    void UpdateStroll()
    {
        double elapsed = stroll.Elapsed.TotalMilliseconds;
        if (elapsed >= 3800) { ResetAnimation(); return; }
        double walking = Math.Sin(elapsed * Math.PI / 285);
        bool takingSteps = elapsed < 1850 || elapsed >= 2600;
        bool kicking = elapsed >= 1850 && elapsed < 2250;
        double kick = kicking ? Math.Sin(Math.PI * (elapsed - 1850) / 400) : 0;
        motion.X = elapsed < 1850 ? -20 + 42 * elapsed / 1850 :
            elapsed < 2600 ? 22 : 22 * (3800 - elapsed) / 1200;
        motion.Y = takingSteps ? -2 * Math.Abs(walking) : 0;
        fairyGlints.Opacity = 0.2 + 0.65 * Math.Abs(walking);
        sway.Angle = takingSteps ? 2 * walking : -4 * kick;
        leftStep.Angle = takingSteps ? 16 * walking : 0;
        rightStep.Angle = takingSteps ? -16 * walking : -31 * kick;
        double flight = Math.Max(0, Math.Min(1, (elapsed - 2030) / 460));
        Canvas.SetLeft(pebble, 150 + 23 * flight);
        Canvas.SetTop(pebble, HeaderSpace + 205 - 11 * Math.Sin(Math.PI * flight));
    }

    void SetDrowsiness(double amount)
    {
        sleepyTilt.Angle = -7 - 15 * amount;
        sleepyDrop.Y = 14 + 5 * amount;
        eyes.Opacity = 1 - amount;
        eyeCatchlights.Opacity = 1 - amount;
        eyelids.Opacity = amount;
        fairyGlints.Opacity = 0.22 + 0.62 * Math.Sin(Math.PI * amount);
    }

    void PositionNameLabel()
    {
        Canvas.SetTop(nameLabel, HeaderSpace + hairSilhouette.Bounds.Top - nameLabel.DesiredSize.Height - 3);
        Point left = headPose.Transform(new Point(85, 117));
        if (left == previousNeckAnchor) return;
        previousNeckAnchor = left;
        Point right = headPose.Transform(new Point(97, 117));
        var outline = new StreamGeometry();
        using (var drawing = outline.Open())
        {
            drawing.BeginFigure(left, true, true);
            drawing.LineTo(right, false, false);
            drawing.QuadraticBezierTo(new Point(96, collarHeight - 5), new Point(97, collarHeight), true, false);
            drawing.QuadraticBezierTo(new Point(91, collarHeight + 7), new Point(85, collarHeight), true, false);
            drawing.QuadraticBezierTo(new Point(86, collarHeight - 5), left, true, false);
        }
        neck.Data = outline;
    }

    static Brush Paint(string color)
    {
        return (Brush)new BrushConverter().ConvertFromString(color);
    }

    Path Path(string data, string fill, string stroke = "#472931", double weight = 2)
    {
        var shape = new Path {
            Data = Geometry.Parse(data), Fill = fill == null ? null : Paint(fill),
            Stroke = Paint(stroke), StrokeThickness = weight,
            StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        };
        figure.Children.Add(shape);
        return shape;
    }

    void DrawCharacter(string pose)
    {
        const string skin = "#FFDFC5";
        const string cherry = "#9C2849";
        const string olive = "#7C874C";
        const string denim = "#27252F";
        figure.Children.Clear();
        bool asleep = pose == null;
        bool walking = pose == "Stroll";
        if (asleep)
        {
            Path("M65,164 Q83,153 102,163 Q111,171 121,175 Q136,182 128,195 Q118,209 91,201 L61,200 Q44,196 49,183 Q54,172 65,164 Z", denim);
            Path("M115,186 Q122,184 124,189 Q126,198 114,202 L96,200 L100,191 Z", "#FFF9F1");
            Path("M120,180 Q112,176 101,180 Q84,186 72,193 L79,202 Q98,200 116,192 Q122,189 120,180 Z", "#34313C");
            Path("M57,178 Q65,172 75,178 L100,191 L94,202 Q76,205 58,195 Q49,188 57,178 Z", denim);
            Path("M60,181 Q68,178 77,184 L91,192 M106,185 L114,182 M58,191 Q68,198 78,199", null, "#797180", 1.2);
            Path("M93,192 Q101,191 106,198 Q109,204 100,206 L84,205 Q78,203 81,197 Z", "#FFF9F1");
            Path("M82,202 Q92,204 104,202 M92,195 L97,195 M89,197 L94,198 M110,198 L119,194", null, "#988D91", 1.15);
            Path("M94,201 Q98,198 103,200 M115,194 L120,192", null, "#D7C7BB", 1.15);
            Path("M65,143 Q81,136 97,141 Q94,154 102,163 Q88,173 65,167 Z", olive);
            Path("M68,149 L65,159 M74,163 Q85,166 94,161 M72,166 Q85,170 98,164", null, "#ABB570", 1.2);
            Path("M81,143 Q90,155 100,144", null, "#4F5935", 1.7);
            Path("M98,149 Q104,154 105,168 L97,179 Q93,184 88,180 Q85,178 90,174 L95,165 L91,154 Z", skin);
            Path("M69,151 L73,165 L85,176 Q89,180 85,183 Q81,185 77,181 L65,174 Q60,168 61,155 Z", skin);
            Path("M77,177 L81,179 M94,177 L97,174", null, "#CA8476", 1);
        }
        else
        {
            leftStep.Angle = rightStep.Angle = 0;
            if (walking)
            {
                Path("M88,154 L108,154 L109,178 L118,201 L97,201 L90,177 Z", denim).RenderTransform = rightStep;
                Path("M99,198 L116,197 Q125,200 126,206 Q125,210 117,210 L97,209 L96,201 Z", "#FFF9F1").RenderTransform = rightStep;
                Path("M99,205 Q114,208 123,205 M106,201 L111,200 M110,199 L115,198", null, "#A4989A", 1.15).RenderTransform = rightStep;
                Path("M74,154 L93,154 L91,177 L86,201 L63,201 L73,176 Z", denim).RenderTransform = leftStep;
                Path("M67,196 Q62,199 58,204 Q57,210 64,209 L85,209 L87,201 Z", "#FFF9F1").RenderTransform = leftStep;
                Path("M61,205 Q70,207 84,205 M68,200 L73,201 M72,198 L77,199", null, "#A4989A", 1.15).RenderTransform = leftStep;
            }
            else
            {
                Path("M74,153 L108,153 L109,176 L119,201 L96,201 L91,177 L86,201 L63,201 L73,176 Z", denim);
                Path("M67,196 Q62,199 58,204 Q57,210 64,209 L85,209 L87,201 Z M102,198 L116,197 Q125,200 126,206 Q125,210 117,210 L97,209 L96,201 Z", "#FFF9F1");
                Path("M76,165 Q79,170 83,170 M106,164 Q103,168 99,169 M76,175 L69,196 M106,175 L114,196", null, "#716877", 1.15);
                Path("M61,205 Q70,207 84,205 M99,205 Q114,208 123,205 M68,200 L73,201 M72,198 L77,199 M106,201 L111,200 M110,199 L115,198", null, "#A4989A", 1.15);
            }
            string arms = pose == "Yay!" ?
                "M76,130 Q60,131 51,119 L44,106 Q37,101 34,109 Q39,132 61,145 L76,146 Z M104,130 Q121,128 130,108 Q135,101 141,109 Q139,131 119,143 L104,146 Z" :
                walking ? "M70,137 L77,143 L70,163 Q67,170 62,167 Q60,166 62,161 Z M110,137 L116,137 L120,164 Q119,172 114,169 L109,149 Z" :
                "M75,132 Q63,139 66,153 Q68,161 77,161 L81,155 Q72,153 75,145 Z M105,132 Q117,138 116,152 Q114,161 105,161 L101,155 Q110,152 106,145 Z";
            Path(arms, skin);
            Path("M77,125 Q90,121 103,125 L117,137 L109,147 L104,143 L108,158 Q91,164 73,157 L77,143 L72,147 L64,137 Z", olive);
            Path("M78,129 Q91,139 104,129", null, "#525D36", 1.7);
            Path("M67,137 L72,142 M115,137 L109,143 M77,153 Q91,158 105,153", null, "#BFC687", 1.25);
        }
        collarHeight = asleep ? 144 : 131;
        previousNeckAnchor = new Point();
        neck = Path("M85,117 L97,117 L97,131 Q91,137 85,131 Z", "#F2BFA4", "#784450", 1.6);
        var headStart = figure.Children.Count;
        var crown = Path("M56,101 Q48,85 55,68 Q59,52 77,48 Q110,38 126,64 Q138,75 129,97 Q124,108 133,122 Q120,130 110,120 Q98,137 83,125 Q65,137 52,122 Q62,115 56,101 Z", cherry);
        Path("M69,85 Q76,77 83,68 Q95,80 115,83 L115,102 Q111,124 91,126 Q73,124 67,102 Z", skin);
        var fringe = Path("M57,89 Q54,59 78,51 Q102,44 119,62 Q126,71 124,91 Q108,87 95,77 Q89,72 84,65 Q77,81 63,93 Q60,101 65,113 Q53,106 57,89 Z", cherry);
        fringe.Fill = new LinearGradientBrush(
            (Color)ColorConverter.ConvertFromString("#DF4D72"),
            (Color)ColorConverter.ConvertFromString("#8E1C40"), 72);
        Path("M65,70 Q74,53 94,55 M111,61 Q122,70 122,80 M121,98 Q116,112 124,119", null, "#DD5873", 2.3);
        Path("M70,62 Q77,56 86,55 M62,80 L64,75 M120,71 L122,75", null, "#FF9CAF", 1.5);
        Path("M61,109 Q59,120 69,123 M71,120 Q74,125 79,122 M111,109 Q109,120 115,122 M69,70 Q73,60 81,57 M91,57 Q101,58 107,64", null, "#C64765", 1.3);
        Path("M108,69 L119,77", null, "#FFF0B0", 3.8);
        Path("M115,67 L115,75 M111,71 L119,71", null, "#FFFDF3", 1.4);
        Path("M75,91 Q79,89 83,91 M100,91 Q104,89 109,91", null, "#8C4951", 1.2);
        eyes = Path("M75,96 Q79,92 84,96 L84,99 Q81,104 77,101 Z M99,96 Q104,92 109,96 L109,99 Q106,104 101,101 Z",
            "#946044", "#48282C", 1.5);
        eyeCatchlights = Path("M78,96 L78.8,96 M82,100 L82.3,100 M102,96 L102.8,96 M106,100 L106.3,100",
            null, "#FFF9E3", 1.9);
        eyelids = Path("M75,99 Q79,104 84,100 M99,100 Q104,104 109,99 M76,101 L74,103 M108,101 L110,103", null, "#563524", 1.6);
        eyelids.Opacity = 0;
        Path("M72,105 L77,106 M108,106 L113,105", null, "#E89694", 2.5);
        blush = Path("M70,104 C70,99 83,100 83,106 C83,111 70,111 70,104 Z M101,106 C101,100 114,99 114,104 C114,111 101,111 101,106 Z",
            "#ED8292", "#ED8292", 0.5);
        blush.Opacity = pose == "I miss you." ? 0.24 : 0;
        Path("M72,108 L73,108 M76,109 L77,109 M108,109 L109,109 M112,108 L113,108 M91,101 L90,103 L92,104", null, "#C88174", 1);
        fairyGlints = Path("M42,68 L44,73 L49,75 L44,77 L42,82 L40,77 L35,75 L40,73 Z M139,80 L141,84 L145,86 L141,88 L139,92 L137,88 L133,86 L137,84 Z M48,102 L50,105 L53,107 L50,109 L48,112 L46,109 L43,107 L46,105 Z M132,58 L134,61 L137,63 L134,65 L132,68 L130,65 L127,63 L130,61 Z",
            "#FFF3BD", "#D69974", 0.9);
        fairyGlints.IsHitTestVisible = false;
        fairyGlints.Opacity = 0.35;
        bool smallSmile = asleep || walking || pose == "I miss you.";
        Path(smallSmile ? "M86,109 Q89,107 91,109 Q94,108 97,108 Q94,115 90,114 Q87,113 86,109 Z" :
            "M84,107 Q88,106 91,107 Q96,105 100,106 Q97,118 92,118 Q88,118 84,107 Z",
            "#BD4967", "#83384D", 1.1);
        Path(smallSmile ? "M90,111 Q92,112 94,110" : "M91,114 Q94,115 96,112", null, "#FFC8CD", 1.25);
        if (asleep)
        {
            var headMotion = new TransformGroup();
            headMotion.Children.Add(sleepyTilt);
            headMotion.Children.Add(sleepyDrop);
            for (int index = headStart; index < figure.Children.Count; index++)
                figure.Children[index].RenderTransform = headMotion;
            SetDrowsiness(0);
        }
        else
        {
            var lift = new TranslateTransform(0, -4);
            for (int index = headStart; index < figure.Children.Count; index++)
                figure.Children[index].RenderTransform = lift;
        }
        headPose = crown.RenderTransform;
        var hairMotion = new TransformGroup();
        hairMotion.Children.Add(crown.RenderTransform);
        hairMotion.Children.Add(figure.RenderTransform);
        hairSilhouette = crown.Data.Clone();
        hairSilhouette.Transform = hairMotion;
        PositionNameLabel();
    }
}
