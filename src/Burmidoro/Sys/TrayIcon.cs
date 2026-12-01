using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using Burmidoro.Core;
using WF = System.Windows.Forms;

namespace Burmidoro.Sys
{
    /// <summary>Ícono junto al reloj: muestra el progreso como un anillo y tiene el menú de control.</summary>
    public class TrayIcon : IDisposable
    {
        readonly AppController _c;
        readonly WF.NotifyIcon _icon;
        readonly WF.ContextMenuStrip _menu;
        IntPtr _hIcon;
        string _lastKey;
        DateTime _lastTip;
        static Font _menuFont, _menuFontBold;

        static readonly Color Bg = Color.FromArgb(21, 16, 17);
        static readonly Color Ivory = Color.FromArgb(237, 227, 207);
        static readonly Color Gold = Color.FromArgb(201, 162, 74);
        static readonly Color GoldBright = Color.FromArgb(235, 203, 122);

        public TrayIcon(AppController c)
        {
            _c = c;
            LoadMenuFont();
            _menu = new WF.ContextMenuStrip { Renderer = new GothicRenderer(), ShowImageMargin = false, ShowCheckMargin = true, BackColor = Bg, ForeColor = Ivory, Font = _menuFont };
            _menu.Opening += (s, e) => { BuildMenu(); e.Cancel = false; };
            BuildMenu();
            _icon = new WF.NotifyIcon { Visible = true, ContextMenuStrip = _menu, Text = "Burmidoro" };
            _icon.MouseClick += (s, e) => { if (e.Button == WF.MouseButtons.Left) _c.ToggleMain(); };
            Update();
        }

        public void ShowMenuAtCursor() => _menu.Show(WF.Cursor.Position);

        static void LoadMenuFont()
        {
            if (_menuFont != null) return;
            try
            {
                using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("font/CormorantGaramond-SemiBold.ttf");
                var data = new byte[s.Length]; s.ReadExactly(data);
                var ptr = Marshal.AllocCoTaskMem(data.Length);
                Marshal.Copy(data, 0, ptr, data.Length);
                Native.AddFontMemResourceEx(ptr, (uint)data.Length, IntPtr.Zero, out _);   // para que GDI (los menús) la vea
                var pfc = new PrivateFontCollection();
                pfc.AddMemoryFont(ptr, data.Length);
                _menuFont = new Font(pfc.Families[0], 11.5f, FontStyle.Regular);
                _menuFontBold = new Font(pfc.Families[0], 12.5f, FontStyle.Bold);
            }
            catch
            {
                _menuFont = new Font("Segoe UI", 9f);
                _menuFontBold = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            }
        }

        WF.ToolStripMenuItem Item(string text, Action click, bool check = false, bool enabled = true)
        {
            var it = new WF.ToolStripMenuItem(text) { Checked = check, Enabled = enabled, ForeColor = Ivory };
            it.Click += (s, e) => click();
            return it;
        }

        void BuildMenu()
        {
            var e = _c.Engine; var s = _c.S;
            if (e == null) return;
            _menu.Items.Clear();
            var head = new WF.ToolStripLabel($"{Methods.PhaseLatin(e.Phase)} · {e.DisplayTime}") { ForeColor = GoldBright, Font = _menuFontBold, Margin = new WF.Padding(8, 6, 8, 2) };
            _menu.Items.Add(head);
            var t = _c.ActiveTask;
            if (t != null) _menu.Items.Add(new WF.ToolStripLabel("✠ " + Trim(t.Title, 34)) { ForeColor = Color.FromArgb(205, 191, 163), Margin = new WF.Padding(8, 0, 8, 4) });
            _menu.Items.Add(new WF.ToolStripSeparator());

            _menu.Items.Add(Item(e.State == RunState.Running ? "Pausar" : (e.State == RunState.Paused ? "Reanudar" : "Comenzar"), () => e.Toggle()));
            _menu.Items.Add(Item(e.OpenEnded ? "Terminar y descansar" : "Saltar a lo siguiente", () => e.Skip()));
            _menu.Items.Add(Item("Reiniciar este bloque", () => e.Reset(), enabled: e.State != RunState.Idle));
            _menu.Items.Add(Item("Reiniciar el ciclo", () => e.ResetCycle()));
            _menu.Items.Add(new WF.ToolStripSeparator());

            var methods = new WF.ToolStripMenuItem("Método") { ForeColor = Ivory };
            foreach (var m in Methods.All)
            {
                var id = m.Id;
                var mi = Item(m.Name, () => { s.Method = id; SettingsStore.Save(); e.MethodChanged(); }, s.Method == id);
                methods.DropDownItems.Add(mi);
            }
            methods.DropDown.BackColor = Bg;
            ((WF.ToolStripDropDownMenu)methods.DropDown).ShowImageMargin = false;
            ((WF.ToolStripDropDownMenu)methods.DropDown).ShowCheckMargin = true;
            methods.DropDown.Renderer = _menu.Renderer;
            methods.DropDown.Font = _menuFont;
            _menu.Items.Add(methods);

            _menu.Items.Add(Item("Modo silencio en el foco", () => { s.SilenceDuringFocus = !s.SilenceDuringFocus; SettingsStore.Save(); _c.ApplyFocusEffects(); _c.RefreshViews(); }, s.SilenceDuringFocus));
            _menu.Items.Add(new WF.ToolStripSeparator());
            _menu.Items.Add(Item("Mini rosetón", () => _c.ToggleMini(), _c.Mini != null && _c.Mini.IsVisible));
            _menu.Items.Add(Item("Mostrar Burmidoro", () => _c.ShowMain()));
            _menu.Items.Add(new WF.ToolStripSeparator());
            _menu.Items.Add(Item("Salir", () => _c.Exit()));
        }

        static string Trim(string s, int n) => s.Length <= n ? s : s.Substring(0, n - 1) + "…";

        public void Update()
        {
            var e = _c.Engine;
            if (e == null || _icon == null) return;
            int bucket = e.State == RunState.Idle ? -1 : (int)(e.Progress * 48);
            var key = $"{e.Phase}|{e.State}|{bucket}";
            if (key != _lastKey)
            {
                _lastKey = key;
                SetIcon(Render(e.Progress, e.Phase, e.State));
            }
            if ((DateTime.Now - _lastTip).TotalMilliseconds > 900)
            {
                _lastTip = DateTime.Now;
                var state = e.State == RunState.Paused ? " (en pausa)" : e.State == RunState.Idle ? " (detenido)" : "";
                var task = _c.ActiveTask;
                var tip = $"Burmidoro · {Methods.PhaseSpanish(e.Phase)} {e.DisplayTime}{state}";
                if (task != null) tip += "\n" + task.Title;
                _icon.Text = tip.Length > 127 ? tip.Substring(0, 127) : tip;
            }
        }

        void SetIcon(Bitmap bmp)
        {
            var h = bmp.GetHicon();
            var ico = Icon.FromHandle(h);
            var old = _hIcon;
            _icon.Icon = ico;
            _hIcon = h;
            bmp.Dispose();
            if (old != IntPtr.Zero) Native.DestroyIcon(old);
        }

        static Bitmap Render(double progress, Phase phase, RunState state)
        {
            int s = Math.Max(16, WF.SystemInformation.SmallIconSize.Width) * 2;  // se dibuja al doble y Windows reduce
            var bmp = new Bitmap(s, s);
            using var g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            float pad = s * 0.06f, w = s * 0.15f;
            var rect = new RectangleF(pad + w / 2, pad + w / 2, s - 2 * pad - w, s - 2 * pad - w);

            var accent = phase switch
            {
                Phase.Work => Color.FromArgb(220, 47, 75),
                Phase.ShortBreak => Color.FromArgb(92, 134, 230),
                _ => Color.FromArgb(155, 111, 214),
            };
            using (var bg = new SolidBrush(Color.FromArgb(240, 16, 11, 12)))
                g.FillEllipse(bg, pad, pad, s - 2 * pad, s - 2 * pad);
            using (var track = new Pen(Color.FromArgb(90, 120, 95, 60), w))
                g.DrawEllipse(track, rect);
            if (state != RunState.Idle && progress > 0.001)
                using (var arc = new Pen(state == RunState.Paused ? Color.FromArgb(150, accent) : accent, w) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(arc, rect, -90, (float)(Math.Min(0.999, progress) * 360));

            // centro: cruz dorada (detenido / en marcha) o pausa
            var c = s / 2f;
            using var gold = new SolidBrush(state == RunState.Idle ? Gold : GoldBright);
            if (state == RunState.Paused)
            {
                g.FillRectangle(gold, c - s * 0.13f, c - s * 0.15f, s * 0.08f, s * 0.30f);
                g.FillRectangle(gold, c + s * 0.05f, c - s * 0.15f, s * 0.08f, s * 0.30f);
            }
            else
            {
                float bw = s * 0.075f;
                g.FillRectangle(gold, c - bw / 2, c - s * 0.20f, bw, s * 0.40f);
                g.FillRectangle(gold, c - s * 0.13f, c - s * 0.09f, s * 0.26f, bw);
            }
            return bmp;
        }

        public void Dispose()
        {
            _icon.Visible = false;
            _icon.Dispose();
            if (_hIcon != IntPtr.Zero) Native.DestroyIcon(_hIcon);
        }

        class GothicRenderer : WF.ToolStripProfessionalRenderer
        {
            public GothicRenderer() : base(new GothicColors()) { RoundedEdges = false; }

            protected override void OnRenderItemText(WF.ToolStripItemTextRenderEventArgs e)
            {
                if (e.Item.Enabled) e.TextColor = e.Item.Selected ? GoldBright : e.Item.ForeColor;
                else e.TextColor = Color.FromArgb(110, 100, 88);
                base.OnRenderItemText(e);
            }

            protected override void OnRenderItemCheck(WF.ToolStripItemImageRenderEventArgs e)
            {
                var r = e.ImageRectangle;
                using var b = new SolidBrush(GoldBright);
                var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
                float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f, d = Math.Min(r.Width, r.Height) * 0.28f;
                g.FillPolygon(b, new[] { new PointF(cx, cy - d), new PointF(cx + d, cy), new PointF(cx, cy + d), new PointF(cx - d, cy) });
            }

            protected override void OnRenderArrow(WF.ToolStripArrowRenderEventArgs e)
            {
                e.ArrowColor = Gold;
                base.OnRenderArrow(e);
            }

            protected override void OnRenderSeparator(WF.ToolStripSeparatorRenderEventArgs e)
            {
                var r = e.Item.ContentRectangle;
                using var p = new Pen(Color.FromArgb(70, 201, 162, 74));
                e.Graphics.DrawLine(p, r.Left + 8, r.Height / 2, r.Right - 8, r.Height / 2);
            }
        }

        class GothicColors : WF.ProfessionalColorTable
        {
            static readonly Color Hi = Color.FromArgb(58, 24, 30);
            public override Color ToolStripDropDownBackground => Bg;
            public override Color ImageMarginGradientBegin => Bg;
            public override Color ImageMarginGradientMiddle => Bg;
            public override Color ImageMarginGradientEnd => Bg;
            public override Color MenuBorder => Color.FromArgb(138, 107, 56);
            public override Color MenuItemBorder => Color.FromArgb(120, 201, 162, 74);
            public override Color MenuItemSelected => Hi;
            public override Color MenuItemSelectedGradientBegin => Hi;
            public override Color MenuItemSelectedGradientEnd => Hi;
            public override Color MenuItemPressedGradientBegin => Hi;
            public override Color MenuItemPressedGradientEnd => Hi;
            public override Color CheckBackground => Color.Transparent;
            public override Color CheckSelectedBackground => Color.Transparent;
            public override Color CheckPressedBackground => Color.Transparent;
            public override Color SeparatorDark => Color.FromArgb(70, 201, 162, 74);
            public override Color SeparatorLight => Bg;
        }
    }

    public class HotkeyManager
    {
        readonly AppController _c;
        IntPtr _hwnd;
        public string Failed { get; private set; } = "";

        public static readonly (int Id, uint Vk, string Keys, string What)[] Map =
        {
            (1, 0x50, "Ctrl + Alt + P", "Comenzar / pausar"),
            (2, 0x4E, "Ctrl + Alt + N", "Saltar a lo siguiente"),
            (3, 0x4D, "Ctrl + Alt + M", "Mini rosetón"),
            (4, 0x42, "Ctrl + Alt + B", "Mostrar u ocultar Burmidoro"),
        };

        public HotkeyManager(AppController c) { _c = c; }

        public void Register(IntPtr hwnd)
        {
            Unregister();
            _hwnd = hwnd;
            var failed = new System.Collections.Generic.List<string>();
            foreach (var (id, vk, keys, _) in Map)
                if (!Native.RegisterHotKey(hwnd, id, Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_NOREPEAT, vk)) failed.Add(keys);
            Failed = string.Join(", ", failed);
        }

        public void Unregister()
        {
            if (_hwnd == IntPtr.Zero) return;
            foreach (var (id, _, _, _) in Map) Native.UnregisterHotKey(_hwnd, id);
            _hwnd = IntPtr.Zero;
        }

        public void Handle(int id)
        {
            switch (id)
            {
                case 1: _c.Engine.Toggle(); break;
                case 2: _c.Engine.Skip(); break;
                case 3: _c.ToggleMini(); break;
                case 4: _c.ToggleMain(); break;
            }
        }
    }

    public static class Autostart
    {
        const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static void Apply(bool enable)
        {
            try
            {
                using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Key, true);
                if (k == null) return;
                if (enable) k.SetValue("Burmidoro", $"\"{Environment.ProcessPath}\" --minimized");
                else if (k.GetValue("Burmidoro") != null) k.DeleteValue("Burmidoro");
            }
            catch { }
        }
    }
}
