using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shell;
using Burmidoro.Core;
using Burmidoro.Sys;
using Burmidoro.UI;

namespace Burmidoro
{
    public partial class MainWindow : Window
    {
        AppController C => App.Ctl;
        public IntPtr Handle { get; private set; }
        public event EventHandler SourceReady;

        readonly Dictionary<string, Button> _nav = new Dictionary<string, Button>();
        readonly Dictionary<string, TextBlock> _methodLabels = new Dictionary<string, TextBlock>();
        PanelPage _page; string _pageId;
        readonly Dictionary<string, PanelPage> _pages = new Dictionary<string, PanelPage>();
        ThumbButtonInfo _thumbPlay, _thumbSkip;
        ImageSource _imgPlay, _imgPause, _imgSkip;
        string _lastTime;
        bool _animating;
        bool _suppressSlider = true;

        public MainWindow()
        {
            InitializeComponent();
            Motto.Text = K.Spaced("ORA  ✠  ET  ✠  LABORA");

            ResetBtn.Content = K.Icon(Icons.Reset, 20);
            SkipBtn.Content = K.Icon(Icons.Skip, 20);
            MinBtn.Content = K.Icon(Icons.Minimize, 14, true);
            CloseBtn.Content = K.Icon(Icons.Close, 14, true);
            BackBtn.Content = K.Icon(Icons.Back, 16, true, 2);
            PlayBtn.Foreground = K.Brush("GoldBright");

            BuildMethodBar();
            BuildNav();
            BuildThumbButtons();

            Smoke.Sources.Add(new Point(220, 800));
            Smoke.Sources.Add(new Point(60, 800));
            Smoke.Sources.Add(new Point(380, 800));

            var s = App.Ctl.S;
            if (!double.IsNaN(s.MainLeft) && IsOnScreen(s.MainLeft, s.MainTop)) { Left = s.MainLeft; Top = s.MainTop; }
            else
            {
                var wa = SystemParameters.WorkArea;
                Left = wa.Right - Width - 24;
                Top = Math.Max(wa.Top, wa.Bottom - Height - 12);
            }
            CustomSlider.Value = s.CustomWorkMin;
            _suppressSlider = false;

            IsVisibleChanged += (a, b) => UpdateAnimations();
            StateChanged += (a, b) => UpdateAnimations();
            Closing += (a, e) =>
            {
                if (!C.S.CloseToTray) { e.Cancel = true; C.Exit(); return; }
                e.Cancel = true; C.HideMain(true);
            };
            LocationChanged += (a, b) => SavePositionLater();
            App.Ctl.TasksOrStatsChanged += (a, b) => { if (_page is StatsPage || _page is TasksPage) _page.Refresh(); };
        }

        static bool IsOnScreen(double left, double top)
        {
            var vs = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
            return vs.Contains(new Point(left + 100, top + 100));
        }

        public void EnsureHandle()
        {
            Handle = new WindowInteropHelper(this).EnsureHandle();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            Handle = new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(Handle)?.AddHook(WndProc);
            SourceReady?.Invoke(this, EventArgs.Empty);
        }

        IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == Native.WM_HOTKEY)
            {
                C.Hotkeys.Handle(wParam.ToInt32());
                handled = true;
            }
            return IntPtr.Zero;
        }

        // ------------------------------------------------------------------ construcción

        void BuildMethodBar()
        {
            MethodBar.Children.Clear();
            bool first = true;
            foreach (var m in Methods.All)
            {
                if (!first) MethodBar.Children.Add(new TextBlock { Text = "·", Foreground = K.Brush("GoldDim"), Margin = new Thickness(5, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center });
                first = false;
                var tb = K.Caps(m.Label.ToUpper(), 10.5, K.Brush("Muted"));
                var b = new Button { Content = tb, Style = K.Style("Ghost"), Padding = new Thickness(5, 3, 5, 3), ToolTip = m.Name + (m.Summary.Length > 0 ? ": " + m.Summary : "") };
                var id = m.Id;
                b.Click += (s, e) => { C.S.Method = id; SettingsStore.Save(); C.Engine.MethodChanged(); };
                _methodLabels[id] = tb;
                MethodBar.Children.Add(b);
            }
        }

        void BuildNav()
        {
            void Add(string id, string icon, string label, bool stroke, string tip)
            {
                var sp = new StackPanel();
                var ic = K.Icon(icon, 20, stroke, 1.6);
                ic.HorizontalAlignment = HorizontalAlignment.Center;
                sp.Children.Add(ic);
                var t = K.Caps(label, 8.5, null);
                t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 4, 0, 0);
                t.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("Foreground") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(Button), 1) });
                sp.Children.Add(t);
                var b = new Button { Content = sp, Style = K.Style("Ghost"), Padding = new Thickness(2, 6, 2, 4), ToolTip = tip, Foreground = K.Brush("Gold") };
                b.Click += (s, e) => { if (id == "mini") C.ShowMini(); else TogglePage(id); };
                _nav[id] = b;
                NavBar.Children.Add(b);
            }
            Add("tasks", Icons.Tasks, "TAREAS", false, "Tareas del día");
            Add("stats", Icons.Book, "LIBRO", true, "Libro de Horas: estadísticas");
            Add("hours", Icons.Bell, "HORAS", false, "Horas canónicas: Ángelus y otras");
            Add("settings", Icons.Gear, "AJUSTES", false, "Ajustes");
            Add("mini", Icons.Mini, "MINI", true, "Mini rosetón siempre visible  (Ctrl+Alt+M)");
        }

        static ImageSource IconImage(string data, Color color)
        {
            var g = new GeometryDrawing(new SolidColorBrush(color), null, Geometry.Parse(data));
            var bg = new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 24, 24)));
            var grp = new DrawingGroup(); grp.Children.Add(bg); grp.Children.Add(g);
            var img = new DrawingImage(grp); img.Freeze();
            return img;
        }

        void BuildThumbButtons()
        {
            var gold = Palette.GoldBright;
            _imgPlay = IconImage(Icons.Play, gold);
            _imgPause = IconImage(Icons.Pause, gold);
            _imgSkip = IconImage(Icons.Skip, gold);
            _thumbPlay = new ThumbButtonInfo { ImageSource = _imgPlay, Description = "Comenzar" };
            _thumbPlay.Click += (s, e) => C.Engine.Toggle();
            _thumbSkip = new ThumbButtonInfo { ImageSource = _imgSkip, Description = "Saltar" };
            _thumbSkip.Click += (s, e) => C.Engine.Skip();
            Taskbar.ThumbButtonInfos.Add(_thumbPlay);
            Taskbar.ThumbButtonInfos.Add(_thumbSkip);
        }

        // ------------------------------------------------------------------ vista

        public void UpdateView(bool tickOnly)
        {
            var e = C.Engine; var s = C.S;
            if (e == null) return;

            var time = e.DisplayTime;
            if (time != _lastTime) { TimeText.Text = time; _lastTime = time; }
            Rose.Set(e.Progress, e.Phase, e.State);

            // barra de tareas
            Taskbar.ProgressState = e.State == RunState.Idle ? TaskbarItemProgressState.None
                : e.State == RunState.Paused ? TaskbarItemProgressState.Paused
                : e.Phase == Phase.Work ? TaskbarItemProgressState.Error : TaskbarItemProgressState.Normal;
            Taskbar.ProgressValue = e.OpenEnded ? 1 : e.Progress;
            Taskbar.Description = $"{Methods.PhaseSpanish(e.Phase)} · {time}";
            Title = e.State == RunState.Idle ? "Burmidoro" : $"{time} · {Methods.PhaseSpanish(e.Phase)} — Burmidoro";

            if (tickOnly) return;

            var accent = Palette.PhaseAccent(e.Phase);
            PhaseText.Text = K.Spaced(e.State == RunState.Paused ? "PAUSA" : Methods.PhaseLatin(e.Phase));
            PhaseText.Foreground = new SolidColorBrush(accent);
            TimeGlow.Color = accent;
            TimeText.Opacity = e.State == RunState.Paused ? 0.6 : 1;

            bool running = e.State == RunState.Running;
            PlayBtn.Content = K.Icon(running ? Icons.Pause : Icons.Play, 24);
            _thumbPlay.ImageSource = running ? _imgPause : _imgPlay;
            _thumbPlay.Description = running ? "Pausar" : "Comenzar";
            SkipBtn.ToolTip = e.OpenEnded ? "Terminar y descansar  (Ctrl+Alt+N)" : "Saltar a lo siguiente  (Ctrl+Alt+N)";
            ResetBtn.IsEnabled = e.State != RunState.Idle;
            CloseBtn.ToolTip = s.CloseToTray ? "Cerrar (queda en la bandeja)" : "Salir";

            // ciclo: rombos por cada pomodoro hasta el descanso largo
            CycleDots.Children.Clear();
            int every = e.LongEvery;
            if (every > 0)
                for (int i = 0; i < every; i++)
                {
                    bool done = i < e.CycleIndex || e.Phase == Phase.LongBreak;
                    bool current = i == e.CycleIndex && e.Phase == Phase.Work;
                    CycleDots.Children.Add(new System.Windows.Shapes.Path
                    {
                        Data = Geometry.Parse("M 4,0 L 8,4 L 4,8 L 0,4 Z"), Width = 8, Height = 8, Margin = new Thickness(4, 0, 4, 0),
                        Fill = done ? K.Brush("Gold") : (current ? new SolidColorBrush(Color.FromArgb(120, accent.R, accent.G, accent.B)) : null),
                        Stroke = K.Brush("GoldDim"), StrokeThickness = 0.9,
                    });
                }

            // tarea
            var task = C.ActiveTask;
            TaskText.Text = task != null ? $"✠  {task.Title}  ·  {task.Done}/{task.Estimate}" : "Elegí una tarea…";
            TaskText.Foreground = task != null ? K.Brush("Parch") : K.Brush("Muted");

            // métodos
            foreach (var kv in _methodLabels)
                kv.Value.Foreground = kv.Key == s.Method ? K.Brush("GoldBright") : K.Brush("Muted");
            var m = Methods.Get(s.Method);
            bool custom = m.Id == "custom";
            CustomPanel.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
            MethodDetail.Visibility = custom ? Visibility.Collapsed : Visibility.Visible;
            MethodDetail.Text = Methods.Describe(m, s);
            CustomValue.Text = $"{s.CustomWorkMin} min";
            var every2 = m.LongEvery(s);
            CustomBreaks.Text = $"descanso {m.ShortMin(s, s.CustomWorkMin)} min" + (every2 > 0 ? $" · largo {m.LongMin(s, s.CustomWorkMin)} cada {every2}" : "") + (s.CustomManualBreaks ? " (manual)" : " (automático)");

            // silencio
            SilenceBtn.Content = K.Icon(s.SilenceDuringFocus ? Icons.Mute : Icons.Speaker, 16, true, 1.6);
            SilenceBtn.Foreground = s.SilenceDuringFocus ? K.Brush("CrimsonBright") : K.Brush("GoldDim");
            SilenceBtn.ToolTip = s.SilenceDuringFocus
                ? (C.Silencer.Active ? "Modo silencio: activo ahora (clic para desactivar)" : "Modo silencio: se activa al trabajar (clic para desactivar)")
                : "Modo silencio: apagado (clic para silenciar las demás apps durante el foco)";
        }

        // ------------------------------------------------------------------ animación

        public void AnimationsChanged() => UpdateAnimations();

        void UpdateAnimations()
        {
            bool want = C.S.Animations && IsVisible && WindowState != WindowState.Minimized;
            if (want == _animating) return;
            _animating = want;
            if (want) AnimClock.Subscribe(OnFrame); else AnimClock.Unsubscribe(OnFrame);
            Smoke.Visibility = want ? Visibility.Visible : Visibility.Hidden;
        }

        void OnFrame(double t, double dt)
        {
            CandleL.Animate(t);
            CandleR.Animate(t + 3.7);
            Smoke.Intensity = C.Engine.State == RunState.Running ? 1.0 : 0.55;
            Smoke.Step(t, dt);
            Rose.Pulse = 0.5 + 0.5 * Math.Sin(t * 2 * Math.PI / 6.0);
            if (C.Engine.State == RunState.Running) Rose.InvalidateVisual();
        }

        // ------------------------------------------------------------------ páginas

        void TogglePage(string id)
        {
            if (_pageId == id) { ClosePage(); return; }
            if (!_pages.TryGetValue(id, out var p))
            {
                p = id switch
                {
                    "tasks" => new TasksPage(),
                    "stats" => new StatsPage(),
                    "hours" => new HoursPage(),
                    _ => (PanelPage)new SettingsPage(),
                };
                _pages[id] = p;
            }
            p.Refresh();
            _page = p; _pageId = id;
            PageTitle.Text = p.Title;
            PageSubtitle.Text = p.Subtitle;
            PageContent.Content = p;
            PageScroll.ScrollToTop();
            PageHost.Visibility = Visibility.Visible;
            CandleL.Visibility = CandleR.Visibility = Visibility.Hidden;
            SilenceBtn.Visibility = Visibility.Hidden;
            var tr = new TranslateTransform(0, 14);
            PageHost.RenderTransform = tr;
            PageHost.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
            tr.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(260)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            foreach (var kv in _nav) kv.Value.Foreground = kv.Key == id ? K.Brush("GoldBright") : K.Brush("Gold");
            if (_pages.ContainsKey("settings") && id != "settings") _pages.Remove("settings"); // se reconstruye fresco
        }

        void ClosePage()
        {
            _page = null; _pageId = null;
            PageHost.Visibility = Visibility.Collapsed;
            CandleL.Visibility = CandleR.Visibility = Visibility.Visible;
            SilenceBtn.Visibility = Visibility.Visible;
            foreach (var kv in _nav) kv.Value.Foreground = K.Brush("Gold");
            if (_pages.ContainsKey("settings")) _pages.Remove("settings");
            Keyboard.ClearFocus();
        }

        void ClosePage_Click(object sender, RoutedEventArgs e) => ClosePage();

        public void OpenPage(string id) { if (id == null) ClosePage(); else if (_pageId != id) TogglePage(id); }

        /// <summary>Guarda una imagen de la ventana (para documentación y pruebas: --captura).</summary>
        public void CapturePng(string path)
        {
            PageHost.BeginAnimation(OpacityProperty, null); PageHost.Opacity = 1;
            (PageHost.RenderTransform as TranslateTransform)?.BeginAnimation(TranslateTransform.YProperty, null);
            PageHost.RenderTransform = null;
            UpdateLayout();
            var dpi = VisualTreeHelper.GetDpi(this);
            var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap((int)(ActualWidth * dpi.DpiScaleX), (int)(ActualHeight * dpi.DpiScaleY), dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(46, 46, 52)), null, new Rect(0, 0, ActualWidth, ActualHeight));
                dc.DrawRectangle(new VisualBrush(Root), null, new Rect(12, 12, Root.ActualWidth, Root.ActualHeight));
            }
            rtb.Render(dv);
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
            enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
            using var fs = System.IO.File.Create(path);
            enc.Save(fs);
        }

        // ------------------------------------------------------------------ eventos

        void Nave_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource is FrameworkElement fe && (fe is Grid || fe is System.Windows.Shapes.Rectangle || fe is Canvas || fe is TextBlock && fe.Parent is Grid g && g == MainBody))
            {
                if (e.ButtonState == MouseButtonState.Pressed) try { DragMove(); } catch { }
            }
        }

        void Rose_Click(object sender, MouseButtonEventArgs e) => C.Engine.Toggle();
        void Play_Click(object sender, RoutedEventArgs e) => C.Engine.Toggle();
        void Skip_Click(object sender, RoutedEventArgs e) => C.Engine.Skip();
        void Reset_Click(object sender, RoutedEventArgs e) => C.Engine.Reset();
        void TaskButton_Click(object sender, RoutedEventArgs e) => TogglePage("tasks");
        void Min_Click(object sender, RoutedEventArgs e) => C.HideMain();
        void Close_Click(object sender, RoutedEventArgs e) => Close();

        void Silence_Click(object sender, RoutedEventArgs e)
        {
            C.S.SilenceDuringFocus = !C.S.SilenceDuringFocus;
            SettingsStore.Save();
            C.ApplyFocusEffects();
            C.RefreshViews();
            C.Toast(C.S.SilenceDuringFocus ? "Modo silencio" : "Modo silencio apagado",
                C.S.SilenceDuringFocus ? "Mientras trabajes, las demás apps y los sonidos de Windows quedan en silencio" + (C.S.SilenceAllow.Count > 0 ? " (salvo: " + string.Join(", ", C.S.SilenceAllow) + ")." : ".") : "Las demás aplicaciones vuelven a sonar.",
                null, Palette.Gold);
        }

        void CustomSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_suppressSlider || C == null) return;
            C.S.CustomWorkMin = (int)CustomSlider.Value;
            SettingsStore.Save();
            C.Engine.MethodChanged();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (Keyboard.FocusedElement is TextBox) return;
            if (e.Key == Key.Space) { C.Engine.Toggle(); e.Handled = true; }
            else if (e.Key == Key.Escape) { if (_page != null) ClosePage(); else C.HideMain(); e.Handled = true; }
        }

        // ------------------------------------------------------------------ mostrar / ocultar

        public void ShowFromTray()
        {
            Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
            Topmost = true; Topmost = false;
            UpdateView(false);
        }

        System.Windows.Threading.DispatcherTimer _posTimer;
        void SavePositionLater()
        {
            _posTimer ??= new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _posTimer.Tick -= PosTick; _posTimer.Tick += PosTick;
            _posTimer.Stop(); _posTimer.Start();
        }
        void PosTick(object s, EventArgs e) { _posTimer.Stop(); SavePosition(); }

        public void SavePosition()
        {
            if (WindowState != WindowState.Normal) return;
            C.S.MainLeft = Left; C.S.MainTop = Top;
            SettingsStore.Save();
        }
    }
}
