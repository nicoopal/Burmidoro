using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Burmidoro.Core;
using Burmidoro.Sys;

namespace Burmidoro.UI
{
    /// <summary>Mini rosetón flotante: se arrastra, queda siempre visible y muestra el tiempo.</summary>
    public class MiniWindow : Window
    {
        readonly AppController _c;
        readonly RoseWindow _rose;
        readonly TextBlock _time, _phase;
        readonly StackPanel _hover;
        readonly Button _play;
        bool _animating;

        public MiniWindow(AppController c)
        {
            _c = c;
            Title = "Burmidoro · mini";
            Width = 184; Height = 184;
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = c.S.MiniTopmost;
            Icon = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/Assets/burmidoro.ico"));
            UseLayoutRounding = true;
            System.Windows.Documents.Typography.SetNumeralStyle(this, FontNumeralStyle.Lining);

            var root = new Grid { Margin = new Thickness(8) };
            var disk = new System.Windows.Shapes.Ellipse { Fill = new SolidColorBrush(Color.FromArgb(235, 11, 8, 9)), Effect = new DropShadowEffect { BlurRadius = 10, ShadowDepth = 1, Opacity = 0.7 } };
            root.Children.Add(disk);
            _rose = new RoseWindow { Width = 168, Height = 168, Simplified = true };
            root.Children.Add(_rose);

            var center = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
            _time = new TextBlock { FontFamily = K.Font("FontCaps"), FontSize = 21, Foreground = K.Brush("Ivory"), HorizontalAlignment = HorizontalAlignment.Center };
            _phase = new TextBlock { FontFamily = K.Font("FontCaps"), FontSize = 7.5, HorizontalAlignment = HorizontalAlignment.Center };
            center.Children.Add(_time); center.Children.Add(_phase);
            root.Children.Add(center);

            _hover = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 14), Opacity = 0 };
            _play = K.IconButton(Icons.Play, 13, "Comenzar / pausar", () => _c.Engine.Toggle(), false, 4);
            _hover.Children.Add(_play);
            _hover.Children.Add(K.IconButton(Icons.Skip, 13, "Saltar", () => _c.Engine.Skip(), false, 4));
            _hover.Children.Add(K.IconButton(Icons.Expand, 12, "Volver a la ventana", () => _c.ShowMain(), true, 4));
            foreach (Button b in _hover.Children) { b.Background = new SolidColorBrush(Color.FromArgb(200, 16, 11, 12)); b.Foreground = K.Brush("GoldBright"); }
            root.Children.Add(_hover);
            Content = root;

            MouseEnter += (s, e) => _hover.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(150)));
            MouseLeave += (s, e) => _hover.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(300)));
            MouseLeftButtonDown += (s, e) =>
            {
                if (e.ClickCount == 2) { _c.ShowMain(); return; }
                try { DragMove(); } catch { }
                SavePosition();
            };
            MouseRightButtonUp += (s, e) => _c.Tray.ShowMenuAtCursor();
            IsVisibleChanged += (s, e) => UpdateAnimations();

            var st = c.S;
            if (!double.IsNaN(st.MiniLeft)) { Left = st.MiniLeft; Top = st.MiniTop; }
            else { var wa = SystemParameters.WorkArea; Left = wa.Right - Width - 20; Top = wa.Bottom - Height - 20; }
        }

        public void ShowMini()
        {
            var vs = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
            if (!vs.Contains(new Point(Left + 90, Top + 90))) { var wa = SystemParameters.WorkArea; Left = wa.Right - Width - 20; Top = wa.Bottom - Height - 20; }
            Topmost = _c.S.MiniTopmost;
            Show();
            UpdateView();
        }

        public void UpdateView()
        {
            var e = _c.Engine;
            _rose.Set(e.Progress, e.Phase, e.State);
            _time.Text = e.DisplayTime;
            _phase.Text = K.Spaced(e.State == RunState.Paused ? "PAUSA" : Methods.PhaseLatin(e.Phase));
            _phase.Foreground = new SolidColorBrush(Palette.PhaseAccent(e.Phase));
            _play.Content = K.Icon(e.State == RunState.Running ? Icons.Pause : Icons.Play, 13);
        }

        void UpdateAnimations()
        {
            bool want = _c.S.Animations && IsVisible;
            if (want == _animating) return;
            _animating = want;
            if (want) AnimClock.Subscribe(OnFrame); else AnimClock.Unsubscribe(OnFrame);
        }

        void OnFrame(double t, double dt)
        {
            if (_c.Engine.State != RunState.Running) return;
            _rose.Pulse = 0.5 + 0.5 * Math.Sin(t * 2 * Math.PI / 6.0);
            _rose.InvalidateVisual();
        }

        public void SavePosition()
        {
            _c.S.MiniLeft = Left; _c.S.MiniTop = Top;
            SettingsStore.Save();
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            e.Cancel = true;
            _c.ShowMain();
        }
    }

    /// <summary>Aviso propio (no depende de las notificaciones de Windows, que el modo silencio puede ocultar).</summary>
    public class ToastWindow : Window
    {
        static ToastWindow _current;
        readonly DispatcherTimer _life;
        bool _closing;

        public static void ShowToast(string title, string body, string footer, Color accent, Action onClick)
        {
            _current?.FadeOut();
            _current = new ToastWindow(title, body, footer, accent, onClick);
            _current.Show();
        }

        ToastWindow(string title, string body, string footer, Color accent, Action onClick)
        {
            Width = 360; SizeToContent = SizeToContent.Height;
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; ShowActivated = false;
            UseLayoutRounding = true; Opacity = 0;
            System.Windows.Documents.Typography.SetNumeralStyle(this, FontNumeralStyle.Lining);

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.Children.Add(new Border { Background = new SolidColorBrush(accent) });
            var sp = new StackPanel { Margin = new Thickness(14, 10, 14, 12) };
            var head = new StackPanel { Orientation = Orientation.Horizontal };
            head.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse(Icons.Cross), Fill = K.Brush("GoldBright"), Width = 11, Height = 14, Stretch = Stretch.Uniform, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center });
            head.Children.Add(new TextBlock { Text = K.Spaced(title.ToUpper()), FontFamily = K.Font("FontCaps"), FontSize = 13, Foreground = K.Brush("GoldBright"), VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(head);
            sp.Children.Add(new TextBlock { Text = body, FontFamily = K.Font("FontBody"), FontSize = 16.5, Foreground = K.Brush("Ivory"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 5, 0, 0) });
            if (!string.IsNullOrEmpty(footer))
                sp.Children.Add(new TextBlock { Text = footer, FontFamily = K.Font("FontBody"), FontStyle = FontStyles.Italic, FontSize = 14, Foreground = K.Brush("Muted"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) });
            Grid.SetColumn(sp, 1);
            grid.Children.Add(sp);

            Content = new Border
            {
                Margin = new Thickness(10),
                Background = new LinearGradientBrush(Color.FromArgb(250, 30, 21, 22), Color.FromArgb(250, 14, 10, 11), 90),
                BorderBrush = new SolidColorBrush(Color.FromArgb(200, 138, 107, 56)),
                BorderThickness = new Thickness(1),
                Child = grid,
                Effect = new DropShadowEffect { BlurRadius = 12, ShadowDepth = 2, Opacity = 0.6 },
                Cursor = Cursors.Hand,
            };

            MouseLeftButtonUp += (s, e) => { onClick?.Invoke(); FadeOut(); };
            MouseEnter += (s, e) => _life.Stop();
            MouseLeave += (s, e) => _life.Start();

            _life = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };
            _life.Tick += (s, e) => FadeOut();

            Loaded += (s, e) =>
            {
                var wa = SystemParameters.WorkArea;
                Left = wa.Right - ActualWidth - 6;
                Top = wa.Bottom - ActualHeight - 6;
                BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)));
                _life.Start();
            };
        }

        void FadeOut()
        {
            if (_closing) return;
            _closing = true;
            _life.Stop();
            var a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(400));
            a.Completed += (s, e) => Close();
            BeginAnimation(OpacityProperty, a);
            if (_current == this) _current = null;
        }
    }
}
