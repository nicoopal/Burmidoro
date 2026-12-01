using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Burmidoro.Audio;
using Burmidoro.Core;
using Burmidoro.Sys;

namespace Burmidoro.UI
{
    public abstract class PanelPage : StackPanel
    {
        protected AppController C => App.Ctl;
        protected AppSettings S => App.Ctl.S;
        public abstract string Title { get; }
        public abstract string Subtitle { get; }
        public virtual void Refresh() { }
    }

    // =====================================================================================
    public class TasksPage : PanelPage
    {
        public override string Title => "Opus Diei";
        public override string Subtitle => "La obra del día: elegí en qué trabajar";
        readonly StackPanel _list = new StackPanel();
        readonly TextBox _input;
        int _estimate = 1;
        readonly TextBlock _estText;

        public TasksPage()
        {
            var add = new Grid { Margin = new Thickness(0, 6, 0, 6) };
            add.ColumnDefinitions.Add(new ColumnDefinition());
            add.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            add.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _input = new TextBox { Style = K.Style("Field"), ToolTip = "Escribí la tarea y apretá Enter" };
            var ph = K.Body("Nueva tarea…", 16, K.Brush("Muted"), true);
            ph.IsHitTestVisible = false; ph.Margin = new Thickness(9, 0, 0, 0);
            _input.TextChanged += (s, e) => ph.Visibility = _input.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            _input.KeyDown += (s, e) => { if (e.Key == Key.Enter) AddTask(); };
            add.Children.Add(_input); add.Children.Add(ph);

            var est = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 4, 0), ToolTip = "Pomodoros estimados" };
            est.Children.Add(K.IconButton(Icons.Left, 10, null, () => SetEstimate(_estimate - 1), true, 3));
            _estText = K.Caps("1", 12, K.Brush("Ivory"), false);
            _estText.MinWidth = 26; _estText.TextAlignment = TextAlignment.Center;
            est.Children.Add(_estText);
            est.Children.Add(K.IconButton(Icons.Right, 10, null, () => SetEstimate(_estimate + 1), true, 3));
            Grid.SetColumn(est, 1); add.Children.Add(est);
            var plus = K.IconButton(Icons.Plus, 16, "Agregar", AddTask, true, 5);
            Grid.SetColumn(plus, 2); add.Children.Add(plus);

            Children.Add(K.Body("Escribí la tarea, estimá cuántos pomodoros te va a llevar y elegila con un clic. Cada bloque de trabajo completo se le suma.", 14.5, K.Brush("Muted"), true));
            Children.Add(add);
            Children.Add(_list);
            var clear = K.GoldButton("Quitar terminadas", () => { C.Tasks.ClearCompleted(); Refresh(); });
            clear.HorizontalAlignment = HorizontalAlignment.Right; clear.Margin = new Thickness(0, 14, 0, 0);
            Children.Add(clear);
            Refresh();
        }

        void SetEstimate(int v) { _estimate = Math.Max(1, Math.Min(16, v)); _estText.Text = _estimate.ToString(); }

        void AddTask()
        {
            var t = _input.Text.Trim();
            if (t.Length == 0) return;
            var task = C.Tasks.Add(t, _estimate);
            if (C.ActiveTask == null) { S.ActiveTaskId = task.Id; SettingsStore.Save(); }
            _input.Text = ""; SetEstimate(1);
            Refresh(); C.RefreshViews();
        }

        public override void Refresh()
        {
            _list.Children.Clear();
            var items = C.Tasks.Items.OrderBy(t => t.Completed).ThenBy(t => t.Created).ToList();
            if (items.Count == 0)
            {
                _list.Children.Add(K.Body("Todavía no hay tareas. Age quod agis: hacé lo que estás haciendo.", 15, K.Brush("Muted"), true));
                return;
            }
            foreach (var t in items) _list.Children.Add(BuildRow(t));
        }

        FrameworkElement BuildRow(TaskItem t)
        {
            bool active = S.ActiveTaskId == t.Id && !t.Completed;
            var g = new Grid { Margin = new Thickness(0, 2, 0, 2), Background = Brushes.Transparent, Cursor = Cursors.Hand };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var mark = new Path { Data = Geometry.Parse(active ? Icons.Cross : "M 12,8 A 4,4 0 1 0 12,16 A 4,4 0 1 0 12,8 Z"), Fill = active ? K.Brush("GoldBright") : null, Stroke = active ? null : K.Brush("GoldDim"), StrokeThickness = 1.2, Width = 16, Height = 16, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center };
            g.Children.Add(mark);

            var title = K.Body(t.Title, 16.5, t.Completed ? K.Brush("Muted") : (active ? K.Brush("GoldBright") : K.Brush("Ivory")));
            if (t.Completed) title.TextDecorations = TextDecorations.Strikethrough;
            title.Margin = new Thickness(4, 0, 6, 0);
            Grid.SetColumn(title, 1); g.Children.Add(title);

            // pomodoros: rombos llenos (hechos) y vacíos (estimados)
            var dots = new WrapPanel { VerticalAlignment = VerticalAlignment.Center, MaxWidth = 90, ToolTip = $"{t.Done} hechos de {t.Estimate} estimados" };
            int total = Math.Max(t.Estimate, t.Done);
            for (int i = 0; i < Math.Min(total, 12); i++)
            {
                bool done = i < t.Done, over = i >= t.Estimate;
                dots.Children.Add(new Path
                {
                    Data = Geometry.Parse("M 4,0 L 8,4 L 4,8 L 0,4 Z"), Width = 8, Height = 8, Margin = new Thickness(1.5),
                    Fill = done ? (over ? K.Brush("CrimsonBright") : K.Brush("Gold")) : null,
                    Stroke = K.Brush("GoldDim"), StrokeThickness = 0.8
                });
            }
            if (total > 12) dots.Children.Add(K.Caps($"+{total - 12}", 9, K.Brush("Muted"), false));
            Grid.SetColumn(dots, 2); g.Children.Add(dots);

            var check = K.IconButton(Icons.Check, 14, t.Completed ? "Marcar como pendiente" : "Marcar como terminada", () =>
            {
                t.Completed = !t.Completed; t.CompletedAt = t.Completed ? DateTime.Now : (DateTime?)null;
                if (t.Completed && S.ActiveTaskId == t.Id) S.ActiveTaskId = null;
                C.Tasks.Save(); SettingsStore.Save(); Refresh(); C.RefreshViews();
            }, true, 4);
            if (t.Completed) check.Foreground = K.Brush("GoldBright");
            Grid.SetColumn(check, 3); g.Children.Add(check);
            var del = K.IconButton(Icons.Trash, 14, "Borrar", () =>
            {
                if (S.ActiveTaskId == t.Id) S.ActiveTaskId = null;
                C.Tasks.Remove(t); Refresh(); C.RefreshViews();
            }, true, 4);
            del.Foreground = K.Brush("Muted");
            Grid.SetColumn(del, 4); g.Children.Add(del);

            g.MouseLeftButtonUp += (s, e) =>
            {
                if (e.OriginalSource is DependencyObject d && FindParent<Button>(d) != null) return;
                if (t.Completed) return;
                S.ActiveTaskId = active ? null : t.Id;
                SettingsStore.Save(); Refresh(); C.RefreshViews();
            };
            var border = new Border { Child = g, BorderBrush = new SolidColorBrush(Color.FromArgb(50, 138, 107, 56)), BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(2, 5, 0, 5) };
            if (active) border.Background = new SolidColorBrush(Color.FromArgb(40, 176, 23, 47));
            return border;
        }

        static T FindParent<T>(DependencyObject d) where T : DependencyObject
        {
            while (d != null && d is not T) d = VisualTreeHelper.GetParent(d);
            return d as T;
        }
    }

    // =====================================================================================
    public class StatsPage : PanelPage
    {
        public override string Title => "Libro de Horas";
        public override string Subtitle => "Lo trabajado, día por día";

        public override void Refresh()
        {
            Children.Clear();
            var st = C.Stats;
            var today = st.Day(DateTime.Today);

            // tres sellos
            var tiles = new UniformGrid3();
            tiles.Add(Tile("Hoy", today.Pomodoros.ToString(), $"{Fmt(today.FocusMinutes)} de foco"));
            tiles.Add(Tile("Racha", st.CurrentStreak.ToString(), st.CurrentStreak == 1 ? "día · mejor " + st.BestStreak : "días · mejor " + st.BestStreak));
            tiles.Add(Tile("Total", st.TotalHours.ToString("0.#", CultureInfo.InvariantCulture).Replace('.', ','), $"horas · {st.TotalPomodoros} " + (st.TotalPomodoros == 1 ? "pomodoro" : "pomodoros")));
            Children.Add(tiles);

            // meta diaria
            Children.Add(K.Section("Meta del día"));
            var goal = Math.Max(1, S.DailyGoal);
            var bar = new Grid { Height = 14, Margin = new Thickness(0, 2, 0, 0) };
            bar.Children.Add(new Border { Background = new SolidColorBrush(Color.FromArgb(255, 30, 22, 23)), BorderBrush = K.Brush("GoldDim"), BorderThickness = new Thickness(1) });
            double frac = Math.Min(1, today.Pomodoros / (double)goal);
            var fill = new Border { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(2), Background = new LinearGradientBrush(Palette.C("#701024"), Palette.C("#DC2F4B"), 0) };
            bar.SizeChanged += (s, e) => fill.Width = Math.Max(0, (bar.ActualWidth - 4) * frac);
            bar.Children.Add(fill);
            Children.Add(bar);
            Children.Add(K.Body(today.Pomodoros >= goal ? $"Cumplida: {today.Pomodoros} de {goal}. Deo gratias." : $"{today.Pomodoros} de {goal} " + (goal == 1 ? "pomodoro" : "pomodoros"), 14.5, K.Brush("Muted"), true));

            // semana
            Children.Add(K.Section("Últimos siete días"));
            var days = st.LastDays(7);
            Children.Add(Bars(days.Select(d => d.FocusMinutes).ToArray(),
                days.Select(d => CultureInfo.GetCultureInfo("es-AR").DateTimeFormat.GetAbbreviatedDayName(d.Day.DayOfWeek).Substring(0, 2).ToUpper()).ToArray(),
                days.Select(d => d.Pomodoros > 0 ? d.Pomodoros.ToString() : "").ToArray(), 90, true));

            // horas del día
            Children.Add(K.Section("Tus horas más fecundas"));
            var hours = st.ByHourOfDay();
            Children.Add(Bars(hours, Enumerable.Range(0, 24).Select(h => h % 6 == 0 ? h.ToString() : "").ToArray(), null, 56, false));
            Children.Add(K.Body("Minutos de foco según la hora, en los últimos 30 días.", 13.5, K.Brush("Muted"), true));

            // calendario
            Children.Add(K.Section("Calendario"));
            Children.Add(Heatmap(st));

            // tareas
            var tasks = st.TasksSince(DateTime.Today.AddDays(-6));
            if (tasks.Count > 0)
            {
                Children.Add(K.Section("Tareas de la semana"));
                foreach (var (title, pomos, mins) in tasks.Take(6))
                {
                    var g = new Grid { Margin = new Thickness(0, 2, 0, 2) };
                    g.ColumnDefinitions.Add(new ColumnDefinition());
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    var tt = K.Body(title, 15.5); tt.TextTrimming = TextTrimming.CharacterEllipsis; tt.TextWrapping = TextWrapping.NoWrap;
                    g.Children.Add(tt);
                    var right = K.Caps($"{pomos} · {Fmt(mins)}", 10, K.Brush("Gold"), false);
                    Grid.SetColumn(right, 1); g.Children.Add(right);
                    Children.Add(g);
                }
            }

            var q = Quotes.RandomLatin();
            var quote = K.Body($"{q.Latin}\n{q.Spanish}", 15, K.Brush("GoldDim"), true);
            quote.TextAlignment = TextAlignment.Center; quote.Margin = new Thickness(0, 22, 0, 4);
            Children.Add(quote);
        }

        static string Fmt(double minutes)
        {
            if (minutes < 60) return $"{Math.Round(minutes)} min";
            return $"{(int)(minutes / 60)} h {Math.Round(minutes % 60):00}";
        }

        class UniformGrid3 : Grid
        {
            public UniformGrid3() { for (int i = 0; i < 3; i++) ColumnDefinitions.Add(new ColumnDefinition()); Margin = new Thickness(0, 4, 0, 0); }
            public void Add(FrameworkElement e) { Grid.SetColumn(e, Children.Count); e.Margin = new Thickness(Children.Count == 0 ? 0 : 4, 0, Children.Count == 2 ? 0 : 4, 0); Children.Add(e); }
        }

        static FrameworkElement Tile(string label, string big, string small)
        {
            var sp = new StackPanel();
            var l = K.Caps(label.ToUpper(), 9.5, K.Brush("Gold")); l.HorizontalAlignment = HorizontalAlignment.Center;
            var b = new TextBlock { Text = big, FontFamily = K.Font("FontCaps"), FontSize = 30, Foreground = K.Brush("Ivory"), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 0) };
            var s = K.Body(small, 13, K.Brush("Muted"), true); s.TextAlignment = TextAlignment.Center;
            sp.Children.Add(l); sp.Children.Add(b); sp.Children.Add(s);
            return K.Card(sp, 8);
        }

        static FrameworkElement Bars(double[] values, string[] labels, string[] tops, double height, bool wide)
        {
            var g = new Grid { Height = height + 34 };
            double max = Math.Max(1, values.Max());
            for (int i = 0; i < values.Length; i++)
            {
                g.ColumnDefinitions.Add(new ColumnDefinition());
                var col = new Grid();
                col.RowDefinitions.Add(new RowDefinition { Height = new GridLength(16) });
                col.RowDefinitions.Add(new RowDefinition());
                col.RowDefinitions.Add(new RowDefinition { Height = new GridLength(18) });
                if (tops != null)
                {
                    var t = K.Caps(tops[i], 9.5, K.Brush("Parch"), false); t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Bottom;
                    col.Children.Add(t);
                }
                double h = values[i] / max * height;
                var bar = new Border
                {
                    Height = Math.Max(values[i] > 0 ? 2 : 1, h), VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(wide ? 7 : 1.2, 0, wide ? 7 : 1.2, 0),
                    Background = values[i] > 0 ? new LinearGradientBrush(Palette.C("#EBCB7A"), Palette.C("#8A6B38"), 90) : new SolidColorBrush(Palette.Line),
                    ToolTip = $"{Math.Round(values[i])} min",
                };
                Grid.SetRow(bar, 1); col.Children.Add(bar);
                var lb = K.Caps(labels[i], 9, K.Brush("Muted"), false); lb.HorizontalAlignment = HorizontalAlignment.Center;
                Grid.SetRow(lb, 2); col.Children.Add(lb);
                Grid.SetColumn(col, i); g.Children.Add(col);
            }
            return g;
        }

        static FrameworkElement Heatmap(StatsStore st)
        {
            const int weeks = 17;
            var wrap = new StackPanel();
            var grid = new Grid { HorizontalAlignment = HorizontalAlignment.Center };
            for (int c = 0; c < weeks; c++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(17) });
            for (int r = 0; r < 7; r++) grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(17) });
            // la última columna es la semana actual (lunes a domingo)
            int dow = ((int)DateTime.Today.DayOfWeek + 6) % 7;
            var start = DateTime.Today.AddDays(-dow - (weeks - 1) * 7);
            var data = new Dictionary<DateTime, double>();
            double max = 1;
            for (var d = start; d <= DateTime.Today; d = d.AddDays(1)) { var m = st.Day(d).FocusMinutes; data[d] = m; max = Math.Max(max, m); }
            for (int c = 0; c < weeks; c++)
                for (int r = 0; r < 7; r++)
                {
                    var d = start.AddDays(c * 7 + r);
                    if (d > DateTime.Today) continue;
                    var m = data[d];
                    double k = m <= 0 ? 0 : 0.25 + 0.75 * Math.Sqrt(m / max);
                    var cell = new Border
                    {
                        Margin = new Thickness(1.5), CornerRadius = new CornerRadius(1.5),
                        Background = m <= 0 ? new SolidColorBrush(Color.FromArgb(255, 30, 22, 23)) : new SolidColorBrush(Color.FromArgb((byte)(60 + 195 * k), 220, 47, 75)),
                        BorderBrush = d == DateTime.Today ? K.Brush("GoldBright") : null, BorderThickness = new Thickness(d == DateTime.Today ? 1 : 0),
                        ToolTip = $"{d:dddd d 'de' MMMM}: {Math.Round(m)} min",
                    };
                    Grid.SetColumn(cell, c); Grid.SetRow(cell, r); grid.Children.Add(cell);
                }
            wrap.Children.Add(grid);
            var legend = K.Body($"Últimas {weeks} semanas · cada columna es una semana (lunes arriba)", 13, K.Brush("Muted"), true);
            legend.TextAlignment = TextAlignment.Center; legend.Margin = new Thickness(0, 4, 0, 0);
            wrap.Children.Add(legend);
            return wrap;
        }
    }

    // =====================================================================================
    public class HoursPage : PanelPage
    {
        public override string Title => "Horas Canónicas";
        public override string Subtitle => "Campanas a lo largo del día";

        public HoursPage()
        {
            Children.Add(K.Body("Activá las que quieras escuchar. Cada una suena a su hora mientras Burmidoro esté abierto (también en la bandeja). Podés cambiar la hora tocándola.", 14.5, K.Brush("Muted"), true));
            if (CanonicalHours.IsEasterTide(DateTime.Today))
                Children.Add(K.Body("Tiempo pascual: el Ángelus se reemplaza por el Regina Caeli.", 14.5, K.Brush("GoldBright"), true));

            foreach (var h in S.Hours)
            {
                var def = CanonicalHours.Def(h.Id);
                if (def == null) continue;
                Children.Add(BuildRow(h, def));
            }

            Children.Add(K.Section("Opciones"));
            Children.Add(K.Row("Volumen de las campanas", null, K.Slider(0.1, 1, S.HoursVolume, 0.05, v => $"{Math.Round(v * 100)}%", v => { S.HoursVolume = v; SettingsStore.Save(); }, 120)));
            Children.Add(K.Row("Sonar durante el foco", "Si está apagado, solo aparece el aviso", K.Toggle(S.HoursDuringFocus, v => { S.HoursDuringFocus = v; SettingsStore.Save(); })));
            Children.Add(K.Row("Mostrar la oración", "Aviso breve con el texto de cada hora", K.Toggle(S.HoursShowPrayer, v => { S.HoursShowPrayer = v; SettingsStore.Save(); })));
            var note = K.Body("Del Domingo de Pascua a Pentecostés, el Ángelus se reemplaza automáticamente por el Regina Caeli.", 13.5, K.Brush("Muted"), true);
            note.Margin = new Thickness(0, 10, 0, 0);
            Children.Add(note);
        }

        FrameworkElement BuildRow(HourSetting h, HourDef def)
        {
            var g = new Grid { Margin = new Thickness(0, 4, 0, 4) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var tog = K.Toggle(h.Enabled, v => { h.Enabled = v; SettingsStore.Save(); });
            tog.Margin = new Thickness(0, 0, 10, 0);
            g.Children.Add(tog);

            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(K.Caps(def.Name, 11.5, K.Brush("GoldBright"), false));
            sp.Children.Add(K.Body(def.Description, 13.5, K.Brush("Muted"), true));
            Grid.SetColumn(sp, 1); g.Children.Add(sp);

            var time = new TextBox { Text = h.Time, Width = 58, Style = K.Style("Field"), FontFamily = K.Font("FontCaps"), FontSize = 13, HorizontalContentAlignment = HorizontalAlignment.Center, ToolTip = "Hora (HH:mm)" };
            void Commit()
            {
                if (CanonicalHours.TryParseTime(time.Text, out var t)) { h.Time = $"{t.Hours:00}:{t.Minutes:00}"; SettingsStore.Save(); }
                time.Text = h.Time;
            }
            time.LostKeyboardFocus += (s, e) => Commit();
            time.KeyDown += (s, e) => { if (e.Key == Key.Enter) { Commit(); Keyboard.ClearFocus(); } };
            Grid.SetColumn(time, 2); g.Children.Add(time);

            var test = K.IconButton(Icons.Bell, 15, "Escuchar", () => C.RingHour(def, true), false, 5);
            Grid.SetColumn(test, 3); g.Children.Add(test);
            return g;
        }
    }

    // =====================================================================================
    public class SettingsPage : PanelPage
    {
        public override string Title => "Ajustes";
        public override string Subtitle => "Tiempos, campanas, silencio y costumbres";

        public SettingsPage() { Build(); }

        void Save() => SettingsStore.Save();

        void Build()
        {
            Children.Clear();
            var c = C;

            // ---------------- Tiempos
            Children.Add(K.Section("Tiempos"));
            Children.Add(K.Row("Empezar los descansos solo", null, K.Toggle(S.AutoStartBreaks, v => { S.AutoStartBreaks = v; Save(); })));
            Children.Add(K.Row("Volver al trabajo solo", "Si está apagado, espera a que toques ▶", K.Toggle(S.AutoStartWork, v => { S.AutoStartWork = v; Save(); })));
            Children.Add(K.Row("Descanso largo cada", "Pomodoro y método propio", K.Slider(2, 8, S.LongBreakEvery, 1, v => $"{v:0}", v => { S.LongBreakEvery = (int)v; Save(); c.Engine.MethodChanged(); }, 110)));
            Children.Add(K.Row("Descansos manuales (Propio)", "Si no, se calculan: un quinto del trabajo", K.Toggle(S.CustomManualBreaks, v => { S.CustomManualBreaks = v; Save(); c.Engine.MethodChanged(); Build(); })));
            if (S.CustomManualBreaks)
            {
                Children.Add(K.Row("Descanso corto", null, K.Slider(1, 45, S.CustomShortMin, 1, v => $"{v:0} min", v => { S.CustomShortMin = (int)v; Save(); c.Engine.MethodChanged(); }, 120)));
                Children.Add(K.Row("Descanso largo", null, K.Slider(5, 90, S.CustomLongMin, 1, v => $"{v:0} min", v => { S.CustomLongMin = (int)v; Save(); c.Engine.MethodChanged(); }, 120)));
            }
            Children.Add(K.Row("Meta diaria", "Pomodoros por día", K.Slider(1, 20, S.DailyGoal, 1, v => $"{v:0}", v => { S.DailyGoal = (int)v; Save(); }, 120)));

            // ---------------- Sonidos
            Children.Add(K.Section("Campanas y sonidos"));
            var sounds = c.Sound.Catalog.Select(d => (d.Id, $"{d.Name}")).ToList();
            Children.Add(SoundRow("Al terminar el trabajo", S.WorkEndSound, sounds, id => { S.WorkEndSound = id; Save(); }));
            Children.Add(SoundRow("Al terminar el descanso", S.BreakEndSound, sounds, id => { S.BreakEndSound = id; Save(); }));
            Children.Add(K.Row("Volumen", null, K.Slider(0, 1, S.Volume, 0.05, v => $"{Math.Round(v * 100)}%", v => { S.Volume = v; Save(); }, 130)));

            var amb = new Choice(c.Sound.Ambients, S.Ambient, 170);
            amb.Changed += id => { S.Ambient = id; Save(); c.ApplyFocusEffects(); };
            Children.Add(K.Row("Ambiente durante el foco", "Suena mientras trabajás", amb));
            Children.Add(K.Row("Volumen del ambiente", null, K.Slider(0.05, 1, S.AmbientVolume, 0.05, v => $"{Math.Round(v * 100)}%", v => { S.AmbientVolume = v; Save(); c.Sound.SetAmbientVolume(v); }, 130)));
            Children.Add(K.Row("Ambiente también en descansos", null, K.Toggle(S.AmbientInBreaks, v => { S.AmbientInBreaks = v; Save(); c.ApplyFocusEffects(); })));

            // ---------------- Silencio
            Children.Add(K.Section("Modo silencio"));
            Children.Add(K.Body("Durante el foco silencia el sonido de las demás aplicaciones y los sonidos de Windows (incluido el de las notificaciones). Al terminar o pausar, todo vuelve como estaba.", 14, K.Brush("Muted"), true));
            Children.Add(K.Row("Silenciar durante el foco", null, K.Toggle(S.SilenceDuringFocus, v => { S.SilenceDuringFocus = v; Save(); c.ApplyFocusEffects(); c.RefreshViews(); })));
            Children.Add(K.Row("Dejar sonar Spotify", null, K.Toggle(S.SilenceAllow.Contains("spotify"), v => { SetAllow("spotify", v); })));
            Children.Add(K.Row("Dejar sonar el navegador", "Para YouTube. Windows no separa pestañas: pasa todo el navegador", K.Toggle(S.SilenceAllow.Contains("navegador"), v => { SetAllow("navegador", v); })));
            var others = new TextBox { Style = K.Style("Field"), Width = 170, Text = string.Join(", ", S.SilenceAllow.Where(a => a != "spotify" && a != "navegador")), ToolTip = "Nombres de proceso separados por coma (por ejemplo: vlc, foobar2000)" };
            others.LostKeyboardFocus += (s, e) =>
            {
                var keep = S.SilenceAllow.Where(a => a == "spotify" || a == "navegador").ToList();
                keep.AddRange(others.Text.Split(',', ';').Select(x => x.Trim().ToLowerInvariant()).Where(x => x.Length > 0));
                S.SilenceAllow = keep.Distinct().ToList(); Save();
            };
            Children.Add(K.Row("Otras apps permitidas", "Separadas por coma", others));
            var detect = K.GoldButton("Ver apps con sonido ahora", () =>
            {
                var apps = FocusSilencer.CurrentAudioApps();
                c.Toast("Apps con sonido", apps.Count == 0 ? "Ninguna está usando el audio en este momento." : string.Join(", ", apps), "Escribí sus nombres en «Otras apps permitidas».", Palette.Gold);
            });
            detect.HorizontalAlignment = HorizontalAlignment.Right; detect.Margin = new Thickness(0, 4, 0, 4);
            Children.Add(detect);
            Children.Add(K.Row("Activar «No molestar» de Windows", "Experimental: oculta los carteles de notificación", K.Toggle(S.TryWindowsDnd, v => { S.TryWindowsDnd = v; Save(); })));
            var dnd = K.GoldButton("Abrir notificaciones de Windows", WindowsDnd.OpenSettings);
            dnd.HorizontalAlignment = HorizontalAlignment.Right; dnd.Margin = new Thickness(0, 4, 0, 0);
            Children.Add(dnd);

            // ---------------- Costumbres
            Children.Add(K.Section("Costumbres"));
            Children.Add(K.Row("Iniciar con Windows", null, K.Toggle(S.StartWithWindows, v => { S.StartWithWindows = v; Save(); Autostart.Apply(v); })));
            Children.Add(K.Row("…y empezar en la bandeja", null, K.Toggle(S.StartMinimized, v => { S.StartMinimized = v; Save(); })));
            Children.Add(K.Row("Cerrar manda a la bandeja", "La ✕ no cierra: Salir está en el menú", K.Toggle(S.CloseToTray, v => { S.CloseToTray = v; Save(); })));
            Children.Add(K.Row("Avisos en pantalla", "Al terminar cada bloque", K.Toggle(S.ShowToasts, v => { S.ShowToasts = v; Save(); })));
            Children.Add(K.Row("Pausar si no hay actividad", "Útil si te levantás sin pausar", K.Toggle(S.IdlePause, v => { S.IdlePause = v; Save(); })));
            Children.Add(K.Row("Minutos sin actividad", null, K.Slider(2, 30, S.IdleMinutes, 1, v => $"{v:0} min", v => { S.IdleMinutes = (int)v; Save(); }, 110)));
            Children.Add(K.Row("Animaciones", "Velas, incienso y brillo del vitral", K.Toggle(S.Animations, v => { S.Animations = v; Save(); AnimClock.Enabled = v; AnimClock.Update(); c.Main.AnimationsChanged(); })));
            Children.Add(K.Row("Mini rosetón siempre visible", null, K.Toggle(S.MiniTopmost, v => { S.MiniTopmost = v; Save(); if (c.Mini != null) c.Mini.Topmost = v; })));

            // ---------------- Atajos
            Children.Add(K.Section("Atajos de teclado"));
            Children.Add(K.Row("Atajos globales", "Funcionan desde cualquier aplicación", K.Toggle(S.Hotkeys, v =>
            {
                S.Hotkeys = v; Save();
                if (v) c.Hotkeys.Register(c.Main.Handle); else c.Hotkeys.Unregister();
            })));
            foreach (var (_, _, keys, what) in HotkeyManager.Map)
            {
                var g = new Grid { Margin = new Thickness(0, 2, 0, 2) };
                g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.Children.Add(K.Body(what, 15));
                var k = K.Caps(keys, 10.5, K.Brush("GoldBright"), false); Grid.SetColumn(k, 1); g.Children.Add(k);
                Children.Add(g);
            }
            if (!string.IsNullOrEmpty(c.Hotkeys.Failed))
                Children.Add(K.Body($"No se pudieron registrar (otra app los usa): {c.Hotkeys.Failed}", 13.5, K.Brush("CrimsonBright"), true));

            var about = K.Body("Burmidoro 1.0 · Ora et labora\nCampanas grabadas: Wikimedia Commons (ver CREDITS.md). Tipografías: Cinzel, Cormorant Garamond y UnifrakturMaguntia (SIL OFL).", 13, K.Brush("GoldDim"), true);
            about.TextAlignment = TextAlignment.Center; about.Margin = new Thickness(0, 24, 0, 6);
            Children.Add(about);
        }

        void SetAllow(string key, bool v)
        {
            S.SilenceAllow.Remove(key);
            if (v) S.SilenceAllow.Add(key);
            Save();
        }

        FrameworkElement SoundRow(string label, string current, List<(string, string)> items, Action<string> changed)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            var ch = new Choice(items, current, 180);
            ch.Changed += id => { changed(id); C.Sound.Play(id, S.Volume, preview: true); };
            sp.Children.Add(ch);
            sp.Children.Add(K.IconButton(Icons.Play, 12, "Escuchar", () => C.Sound.Play(ch.Selected, S.Volume, preview: true), false, 5));
            return K.Row(label, null, sp);
        }
    }
}
