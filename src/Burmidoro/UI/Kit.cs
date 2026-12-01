using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Burmidoro.UI
{
    /// <summary>Piezas de interfaz reutilizables, con el estilo de la app.</summary>
    public static class K
    {
        public static Style Style(string key) => (Style)Application.Current.FindResource(key);
        public static FontFamily Font(string key) => (FontFamily)Application.Current.FindResource(key);
        public static Brush Brush(string key) => (Brush)Application.Current.FindResource(key);

        /// <summary>WPF no tiene interletrado: se intercalan espacios finos entre letras.</summary>
        public static string Spaced(string s) => string.Join(" ", s.ToCharArray());

        public static TextBlock Caps(string text, double size = 11, Brush fg = null, bool spaced = true)
        {
            return new TextBlock
            {
                Text = spaced ? Spaced(text) : text,
                FontFamily = Font("FontCaps"),
                FontSize = size,
                Foreground = fg ?? Brush("Gold"),
                VerticalAlignment = VerticalAlignment.Center,
            };
        }

        public static TextBlock Body(string text, double size = 16, Brush fg = null, bool italic = false)
        {
            return new TextBlock
            {
                Text = text,
                FontFamily = Font("FontBody"),
                FontSize = size,
                Foreground = fg ?? Brush("Ivory"),
                FontStyle = italic ? FontStyles.Italic : FontStyles.Normal,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center,
            };
        }

        public static FrameworkElement Section(string title)
        {
            var g = new Grid { Margin = new Thickness(0, 18, 0, 8) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            var t = Caps(title, 11, Brush("GoldBright"));
            g.Children.Add(t);
            var line = new Rectangle { Height = 1, Fill = new LinearGradientBrush(Color.FromArgb(150, 201, 162, 74), Color.FromArgb(0, 201, 162, 74), 0), Margin = new Thickness(10, 1, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(line, 1);
            g.Children.Add(line);
            return g;
        }

        /// <summary>Fila: etiqueta (y aclaración) a la izquierda, control a la derecha.</summary>
        public static FrameworkElement Row(string label, string hint, UIElement control)
        {
            var g = new Grid { Margin = new Thickness(0, 5, 0, 5) };
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            sp.Children.Add(Body(label, 16.5));
            if (!string.IsNullOrEmpty(hint)) sp.Children.Add(Body(hint, 13.5, Brush("Muted"), true));
            g.Children.Add(sp);
            if (control is FrameworkElement fe) fe.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(control, 1);
            g.Children.Add(control);
            return g;
        }

        public static CheckBox Toggle(bool value, Action<bool> changed)
        {
            var cb = new CheckBox { IsChecked = value, Style = Style("Toggle") };
            cb.Checked += (s, e) => changed(true);
            cb.Unchecked += (s, e) => changed(false);
            return cb;
        }

        public static FrameworkElement Slider(double min, double max, double value, double step, Func<double, string> fmt, Action<double> changed, double width = 150)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            var sl = new Slider { Minimum = min, Maximum = max, Value = value, Width = width, Style = Style("GoldSlider"), TickFrequency = step, IsSnapToTickEnabled = true, SmallChange = step, LargeChange = step };
            var lbl = Caps(fmt(value), 11, Brush("Ivory"), false);
            lbl.MinWidth = 46; lbl.TextAlignment = TextAlignment.Right;
            sl.ValueChanged += (s, e) => { lbl.Text = fmt(sl.Value); changed(sl.Value); };
            sp.Children.Add(sl);
            sp.Children.Add(lbl);
            return sp;
        }

        public static Button GoldButton(string text, Action click)
        {
            var b = new Button { Content = Spaced(text), Style = Style("GoldButton") };
            b.Click += (s, e) => click();
            return b;
        }

        /// <summary>Ícono dibujado (caja 24×24) que toma el color del botón que lo contiene.</summary>
        public static FrameworkElement Icon(string data, double size, bool stroke = false, double thickness = 1.8)
        {
            var path = new Path { Data = Geometry.Parse(data), StrokeThickness = stroke ? thickness : 0, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            var bind = new Binding("Foreground") { RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Control), 1) };
            path.SetBinding(stroke ? Shape.StrokeProperty : Shape.FillProperty, bind);
            var canvas = new Canvas { Width = 24, Height = 24 };
            canvas.Children.Add(path);
            return new Viewbox { Width = size, Height = size, Child = canvas };
        }

        public static Button IconButton(string data, double size, string tip, Action click, bool stroke = false, double pad = 6)
        {
            var b = new Button { Content = Icon(data, size, stroke), Style = Style("Ghost"), Padding = new Thickness(pad), ToolTip = tip };
            b.Click += (s, e) => click();
            return b;
        }

        public static Border Card(UIElement child, double pad = 12)
        {
            return new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(120, 26, 19, 20)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(90, 138, 107, 56)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(2),
                Padding = new Thickness(pad),
                Child = child,
            };
        }
    }

    /// <summary>Selector "‹ valor ›" (más sobrio que un combo).</summary>
    public class Choice : Grid
    {
        readonly List<(string Id, string Name)> _items;
        readonly TextBlock _text;
        int _index;
        public event Action<string> Changed;
        public string Selected => _items.Count == 0 ? null : _items[_index].Id;

        public Choice(List<(string Id, string Name)> items, string selected, double width = 190)
        {
            _items = items;
            _index = Math.Max(0, items.FindIndex(i => i.Id == selected));
            Width = width;
            ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            ColumnDefinitions.Add(new ColumnDefinition());
            ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var l = K.IconButton(Icons.Left, 12, null, () => Move(-1), true, 4);
            var r = K.IconButton(Icons.Right, 12, null, () => Move(1), true, 4);
            _text = K.Body("", 15.5, K.Brush("Ivory"));
            _text.TextAlignment = TextAlignment.Center;
            _text.TextWrapping = TextWrapping.NoWrap;
            _text.TextTrimming = TextTrimming.CharacterEllipsis;
            Grid.SetColumn(_text, 1); Grid.SetColumn(r, 2);
            Children.Add(l); Children.Add(_text); Children.Add(r);
            Background = Brushes.Transparent;
            MouseWheel += (s, e) => Move(e.Delta > 0 ? -1 : 1);
            Show();
        }

        void Move(int d)
        {
            if (_items.Count == 0) return;
            _index = (_index + d + _items.Count) % _items.Count;
            Show();
            Changed?.Invoke(Selected);
        }

        void Show()
        {
            _text.Text = _items.Count == 0 ? "—" : _items[_index].Name;
            _text.ToolTip = _text.Text;
        }
    }
}
