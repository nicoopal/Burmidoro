using System;
using System.Windows.Threading;

namespace Burmidoro.Core
{
    public enum RunState { Idle, Running, Paused }

    public class PhaseEndedArgs : EventArgs
    {
        public Phase Phase;
        public bool Completed;       // terminó su tiempo (o, en Flowtime, el usuario cerró el bloque)
        public TimeSpan Elapsed;
        public TimeSpan Planned;
        public DateTime StartedAt;
        public string MethodId;
    }

    /// <summary>
    /// Máquina de estados del temporizador. Se basa en el reloj real (no en contar ticks),
    /// así que no se atrasa si la PC está ocupada.
    /// </summary>
    public class TimerEngine
    {
        readonly AppSettings _s;
        readonly DispatcherTimer _timer;
        DateTime _segmentStart;
        TimeSpan _accumulated;

        /// <summary>Para pruebas: cuántos segundos reales dura un "minuto" (60 normal).</summary>
        public static double SecondsPerMinute = 60;

        public Phase Phase { get; private set; } = Phase.Work;
        public RunState State { get; private set; } = RunState.Idle;
        public TimeSpan Duration { get; private set; }
        public DateTime PhaseStartedAt { get; private set; }
        public int CycleIndex { get; private set; }  // pomodoros cumplidos en el ciclo actual
        public MethodDef Method => Methods.Get(_s.Method);
        public bool OpenEnded => Method.OpenEnded && Phase == Phase.Work;

        public event EventHandler Tick;
        public event EventHandler StateChanged;
        public event EventHandler<PhaseEndedArgs> PhaseEnded;
        public event EventHandler PhaseStarted;   // al arrancar (o reanudar) el reloj de una fase

        public TimerEngine(AppSettings s)
        {
            _s = s;
            _timer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(200) };
            _timer.Tick += OnTick;
            LoadPhase(Phase.Work);
        }

        public TimeSpan Elapsed => _accumulated + (State == RunState.Running ? DateTime.Now - _segmentStart : TimeSpan.Zero);

        public TimeSpan Remaining
        {
            get
            {
                if (OpenEnded) return TimeSpan.Zero;
                var r = Duration - Elapsed;
                return r < TimeSpan.Zero ? TimeSpan.Zero : r;
            }
        }

        /// <summary>Progreso 0..1. En Flowtime da una vuelta cada 25 minutos.</summary>
        public double Progress
        {
            get
            {
                if (OpenEnded)
                {
                    var lap = TimeSpan.FromSeconds(25 * SecondsPerMinute);
                    return (Elapsed.TotalSeconds % lap.TotalSeconds) / lap.TotalSeconds;
                }
                if (Duration.TotalSeconds <= 0) return 0;
                return Math.Min(1.0, Elapsed.TotalSeconds / Duration.TotalSeconds);
            }
        }

        /// <summary>Texto mm:ss (o h:mm:ss) para mostrar: restante, o transcurrido en Flowtime.</summary>
        public string DisplayTime
        {
            get
            {
                var t = OpenEnded ? Elapsed : Remaining;
                if (!OpenEnded && State != RunState.Idle) t = TimeSpan.FromSeconds(Math.Ceiling(t.TotalSeconds - 0.001));
                var mins = t.TotalSeconds / SecondsPerMinute;
                var totalSec = (int)Math.Floor(mins * 60 + 0.0001);
                int h = totalSec / 3600, m = (totalSec / 60) % 60, sec = totalSec % 60;
                return h > 0 ? $"{h}:{m:00}:{sec:00}" : $"{m:00}:{sec:00}";
            }
        }

        public int LongEvery => Method.LongEvery(_s);

        TimeSpan Minutes(double m) => TimeSpan.FromSeconds(m * SecondsPerMinute);

        void LoadPhase(Phase p, double workedMinutes = 0)
        {
            Phase = p;
            var m = Method;
            Duration = p switch
            {
                Phase.Work => Minutes(m.WorkMin(_s)),
                Phase.ShortBreak => Minutes(m.ShortMin(_s, workedMinutes)),
                _ => Minutes(m.LongMin(_s, workedMinutes))
            };
            _accumulated = TimeSpan.Zero;
            State = RunState.Idle;
        }

        public void Start()
        {
            if (State == RunState.Running) return;
            if (State == RunState.Idle) PhaseStartedAt = DateTime.Now;
            _segmentStart = DateTime.Now;
            State = RunState.Running;
            _timer.Start();
            PhaseStarted?.Invoke(this, EventArgs.Empty);
            StateChanged?.Invoke(this, EventArgs.Empty);
            Tick?.Invoke(this, EventArgs.Empty);
        }

        public void Pause()
        {
            if (State != RunState.Running) return;
            _accumulated += DateTime.Now - _segmentStart;
            State = RunState.Paused;
            _timer.Stop();
            StateChanged?.Invoke(this, EventArgs.Empty);
            Tick?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Pausa y descuenta un tiempo (por ejemplo, el que la PC estuvo inactiva).</summary>
        public void PauseAndRewind(TimeSpan rewind)
        {
            if (State != RunState.Running) return;
            Pause();
            _accumulated -= rewind;
            if (_accumulated < TimeSpan.Zero) _accumulated = TimeSpan.Zero;
            Tick?.Invoke(this, EventArgs.Empty);
        }

        public void Toggle()
        {
            if (State == RunState.Running) Pause(); else Start();
        }

        /// <summary>Termina la fase actual y pasa a la siguiente. En Flowtime, cerrar el trabajo cuenta como completo.</summary>
        public void Skip()
        {
            bool completed = OpenEnded && Elapsed.TotalSeconds >= SecondsPerMinute;
            Finish(completed);
        }

        /// <summary>Vuelve la fase actual a cero, sin pasar a la siguiente.</summary>
        public void Reset()
        {
            var wasActive = State != RunState.Idle;
            if (wasActive) RaiseEnded(false);
            _timer.Stop();
            LoadPhase(Phase);
            StateChanged?.Invoke(this, EventArgs.Empty);
            Tick?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Reinicia todo el ciclo: vuelve al primer bloque de trabajo.</summary>
        public void ResetCycle()
        {
            if (State != RunState.Idle) RaiseEnded(false);
            _timer.Stop();
            CycleIndex = 0;
            LoadPhase(Phase.Work);
            StateChanged?.Invoke(this, EventArgs.Empty);
            Tick?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Se llama cuando cambia el método o los tiempos: si no arrancó, recalcula la duración.</summary>
        public void MethodChanged()
        {
            if (State == RunState.Idle)
            {
                if (LongEvery == 0 && Phase == Phase.LongBreak) Phase = Phase.ShortBreak;
                if (CycleIndex >= Math.Max(1, LongEvery)) CycleIndex = 0;
                LoadPhase(Phase);
            }
            StateChanged?.Invoke(this, EventArgs.Empty);
            Tick?.Invoke(this, EventArgs.Empty);
        }

        void OnTick(object sender, EventArgs e)
        {
            if (State == RunState.Running && !OpenEnded && Elapsed >= Duration)
            {
                Finish(true);
                return;
            }
            Tick?.Invoke(this, EventArgs.Empty);
        }

        void RaiseEnded(bool completed)
        {
            var elapsed = Elapsed;
            if (!OpenEnded && elapsed > Duration) elapsed = Duration;
            PhaseEnded?.Invoke(this, new PhaseEndedArgs
            {
                Phase = Phase,
                Completed = completed,
                Elapsed = elapsed,
                Planned = Duration,
                StartedAt = PhaseStartedAt == default ? DateTime.Now - elapsed : PhaseStartedAt,
                MethodId = Method.Id
            });
        }

        void Finish(bool completed)
        {
            var finished = Phase;
            var workedMin = Elapsed.TotalSeconds / SecondsPerMinute;
            if (State != RunState.Idle || completed) RaiseEnded(completed);
            _timer.Stop();

            Phase next;
            if (finished == Phase.Work)
            {
                if (completed) CycleIndex++;
                var every = LongEvery;
                if (every > 0 && CycleIndex >= every) { next = Phase.LongBreak; CycleIndex = 0; }
                else next = Phase.ShortBreak;
            }
            else next = Phase.Work;

            LoadPhase(next, finished == Phase.Work ? workedMin : 0);
            StateChanged?.Invoke(this, EventArgs.Empty);

            bool auto = next == Phase.Work ? _s.AutoStartWork : _s.AutoStartBreaks;
            if (auto && completed) Start();
            else Tick?.Invoke(this, EventArgs.Empty);
        }
    }
}
