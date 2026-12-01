using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using Burmidoro.Audio;
using Burmidoro.Core;
using Burmidoro.Sys;
using Burmidoro.UI;

namespace Burmidoro
{
    public class AppController
    {
        public AppSettings S { get; private set; }
        public TimerEngine Engine { get; private set; }
        public SoundEngine Sound { get; private set; }
        public StatsStore Stats { get; private set; }
        public TaskStore Tasks { get; private set; }
        public FocusSilencer Silencer { get; private set; }
        public TrayIcon Tray { get; private set; }
        public MainWindow Main { get; private set; }
        public MiniWindow Mini { get; private set; }
        public HotkeyManager Hotkeys { get; private set; }

        DispatcherTimer _idleTimer, _hoursTimer;
        readonly HashSet<string> _hoursFired = new HashSet<string>();
        bool _exiting;

        public event EventHandler TasksOrStatsChanged;

        public void Start(bool minimized)
        {
            S = SettingsStore.Load();
            AnimClock.Enabled = S.Animations;
            Stats = new StatsStore();
            Tasks = new TaskStore();
            Sound = new SoundEngine();
            Silencer = new FocusSilencer(S);
            Engine = new TimerEngine(S);

            Engine.StateChanged += (s, e) => { ApplyFocusEffects(); RefreshViews(); };
            Engine.Tick += (s, e) => RefreshViews(tickOnly: true);
            Engine.PhaseEnded += OnPhaseEnded;
            Stats.Changed += (s, e) => TasksOrStatsChanged?.Invoke(this, EventArgs.Empty);
            Tasks.Changed += (s, e) => TasksOrStatsChanged?.Invoke(this, EventArgs.Empty);

            Main = new MainWindow();
            Tray = new TrayIcon(this);
            Hotkeys = new HotkeyManager(this);
            Main.SourceReady += (s, e) => { if (S.Hotkeys) Hotkeys.Register(Main.Handle); };
            Main.EnsureHandle();

            _idleTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            _idleTimer.Tick += (s, e) => CheckIdle();
            _idleTimer.Start();

            _hoursTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
            _hoursTimer.Tick += (s, e) => CheckHours();
            _hoursTimer.Start();

            Sound.Warmup(new[] { S.WorkEndSound, S.BreakEndSound });
            Autostart.Apply(S.StartWithWindows);
            RefreshViews();

            // con --minimized (arranque con Windows) se queda en la bandeja si así se eligió
            if (!minimized || !S.StartMinimized) ShowMain();
        }

        // ------------------------------------------------------------------ ventanas

        public void ShowMain()
        {
            if (Mini != null && Mini.IsVisible) Mini.Hide();
            Main.ShowFromTray();
        }

        public void HideMain(bool fromClose = false)
        {
            Main.Hide();
            if (fromClose && !S.TrayHintShown)
            {
                S.TrayHintShown = true; SettingsStore.Save();
                Toast("Burmidoro sigue aquí", "Quedó junto al reloj, en la bandeja. Clic para abrirlo; clic derecho para el menú.", null, Palette.Gold);
            }
        }

        public void ToggleMain()
        {
            if (Main.IsVisible && Main.WindowState != WindowState.Minimized) HideMain(); else ShowMain();
        }

        public void ShowMini()
        {
            Mini ??= new MiniWindow(this);
            Main.Hide();
            Mini.ShowMini();
        }

        public void ToggleMini()
        {
            if (Mini != null && Mini.IsVisible) ShowMain(); else ShowMini();
        }

        public void RefreshViews(bool tickOnly = false)
        {
            Main?.UpdateView(tickOnly);
            if (Mini != null && Mini.IsVisible) Mini.UpdateView();
            Tray?.Update();
        }

        public void Toast(string title, string body, string footer, System.Windows.Media.Color accent)
        {
            if (!S.ShowToasts) return;
            ToastWindow.ShowToast(title, body, footer, accent, () => ShowMain());
        }

        // ------------------------------------------------------------------ lógica de fases

        public TaskItem ActiveTask => Tasks.Find(S.ActiveTaskId) is TaskItem t && !t.Completed ? t : null;

        void OnPhaseEnded(object sender, PhaseEndedArgs a)
        {
            var task = ActiveTask;
            if (a.Elapsed.TotalSeconds >= 20 || a.Completed)
            {
                double scale = 60.0 / TimerEngine.SecondsPerMinute; // en modo rápido se registra el tiempo "simulado"
                Stats.Add(new SessionRecord
                {
                    Start = a.StartedAt,
                    End = DateTime.Now,
                    Phase = a.Phase.ToString(),
                    PlannedSec = (int)(a.Planned.TotalSeconds * scale),
                    Seconds = (int)(a.Elapsed.TotalSeconds * scale),
                    Completed = a.Completed,
                    Method = a.MethodId,
                    TaskId = a.Phase == Phase.Work ? task?.Id : null,
                    TaskTitle = a.Phase == Phase.Work ? task?.Title : null,
                });
            }
            if (a.Phase == Phase.Work && a.Completed && task != null)
            {
                task.Done++;
                Tasks.Save();
            }
            if (!a.Completed) return;

            // el motor carga la fase siguiente justo después de este evento
            Main.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (a.Phase == Phase.Work)
                {
                    Sound.Play(S.WorkEndSound, S.Volume);
                    var mins = Math.Round(Engine.Duration.TotalSeconds / TimerEngine.SecondsPerMinute);
                    var q = Quotes.RandomLatin();
                    var today = Stats.Day(DateTime.Today).Pomodoros;
                    Toast(Engine.Phase == Phase.LongBreak ? "Quies · descanso largo" : "Requiesce",
                        $"{mins} minutos de descanso. {Quotes.RandomTip()}",
                        $"{q.Latin} — {q.Spanish} · hoy: {today}", Palette.PhaseAccent(Engine.Phase));
                }
                else
                {
                    Sound.Play(S.BreakEndSound, S.Volume);
                    var t = ActiveTask;
                    Toast("Labora", t != null ? $"De vuelta a: {t.Title}" : "De vuelta al trabajo.",
                        Engine.State == RunState.Running ? null : "Tocá ▶ para empezar.", Palette.PhaseAccent(Phase.Work));
                }
            }), DispatcherPriority.Background);
        }

        bool InFocus => Engine.Phase == Phase.Work && Engine.State == RunState.Running;

        public void ApplyFocusEffects()
        {
            bool running = Engine.State == RunState.Running;
            if (S.Ambient != "none" && (InFocus || (S.AmbientInBreaks && running)))
                Sound.StartAmbient(S.Ambient, S.AmbientVolume);
            else Sound.StopAmbient();

            if (S.SilenceDuringFocus && InFocus) Silencer.Enable(); else Silencer.Disable();
        }

        void CheckIdle()
        {
            if (!S.IdlePause || !InFocus) return;
            var idle = Native.IdleTime();
            if (idle.TotalMinutes >= S.IdleMinutes)
            {
                Engine.PauseAndRewind(idle);
                Toast("En pausa", $"No hubo actividad durante {Math.Round(idle.TotalMinutes)} minutos: pausé el reloj y desconté ese tiempo.", null, Palette.Gold);
            }
        }

        // ------------------------------------------------------------------ horas canónicas

        void CheckHours()
        {
            var now = DateTime.Now;
            var due = new List<HourDef>();
            foreach (var h in S.Hours.Where(h => h.Enabled))
            {
                if (!CanonicalHours.TryParseTime(h.Time, out var t)) continue;
                if (t.Hours != now.Hour || t.Minutes != now.Minute) continue;
                var key = $"{now:yyyyMMdd}-{h.Id}";
                if (!_hoursFired.Add(key)) continue;
                var def = CanonicalHours.Def(h.Id);
                if (def != null) due.Add(def);
            }
            for (int i = 0; i < due.Count; i++)
            {
                var def = due[i];
                var delay = TimeSpan.FromSeconds(i * 70);
                var timer = new DispatcherTimer { Interval = delay + TimeSpan.FromMilliseconds(50) };
                timer.Tick += (s, e) => { timer.Stop(); RingHour(def, false); };
                timer.Start();
            }
        }

        public void RingHour(HourDef def, bool test)
        {
            bool mute = !test && !S.HoursDuringFocus && InFocus;
            if (!mute) Sound.Play(def.Sound, S.HoursVolume * S.Volume, preview: test);
            if (!test && S.HoursShowPrayer)
            {
                var (name, prayer) = CanonicalHours.Display(def, DateTime.Now);
                Toast(name, prayer, DateTime.Now.ToString("HH:mm") + (mute ? " · campana silenciada durante el foco" : ""), Palette.Gold);
            }
        }

        // ------------------------------------------------------------------ salida

        public void Exit()
        {
            if (_exiting) return;
            _exiting = true;
            if (Engine.State != RunState.Idle && Engine.Phase == Phase.Work) Engine.Reset(); // registra el bloque parcial
            Silencer.Disable();
            Sound.StopAmbient();
            Hotkeys.Unregister();
            Main.SavePosition();
            Mini?.SavePosition();
            SettingsStore.SaveNow();
            Tray.Dispose();
            Sound.Dispose();
            Application.Current.Shutdown();
        }
    }
}
