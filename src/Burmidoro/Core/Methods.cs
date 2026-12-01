using System;
using System.Collections.Generic;
using System.Linq;

namespace Burmidoro.Core
{
    public enum Phase { Work, ShortBreak, LongBreak }

    public class MethodDef
    {
        public string Id;
        public string Name;
        public string Label;
        public string Summary;
        public bool OpenEnded;          // Flowtime: el trabajo no tiene duración fija
        public Func<AppSettings, double> WorkMin;
        public Func<AppSettings, double, double> ShortMin;   // (settings, minutos trabajados) -> minutos
        public Func<AppSettings, double, double> LongMin;
        public Func<AppSettings, int> LongEvery;              // 0 = sin descanso largo
    }

    public static class Methods
    {
        public static int Clamp(double v, int min, int max) => (int)Math.Max(min, Math.Min(max, Math.Round(v)));

        /// <summary>Descanso automático: un quinto del trabajo (como Flowtime y 52/17).</summary>
        public static int AutoShort(double workMin) => Clamp(workMin / 5.0, 2, 30);
        public static int AutoLong(double workMin) => Clamp(AutoShort(workMin) * 3, 10, 60);

        public static readonly List<MethodDef> All = new List<MethodDef>
        {
            new MethodDef
            {
                Id = "pomodoro", Name = "Pomodoro", Label = "Pomodoro",
                Summary = "25 de trabajo · 5 de descanso · 15 cada cuatro",
                WorkMin = s => 25, ShortMin = (s, w) => 5, LongMin = (s, w) => 15, LongEvery = s => s.LongBreakEvery
            },
            new MethodDef
            {
                Id = "5217", Name = "52 / 17", Label = "52/17",
                Summary = "52 de trabajo profundo · 17 de descanso",
                WorkMin = s => 52, ShortMin = (s, w) => 17, LongMin = (s, w) => 17, LongEvery = s => 0
            },
            new MethodDef
            {
                Id = "ultradian", Name = "Ultradiano", Label = "90/20",
                Summary = "90 minutos (ciclo ultradiano) · 20 de descanso",
                WorkMin = s => 90, ShortMin = (s, w) => 20, LongMin = (s, w) => 20, LongEvery = s => 0
            },
            new MethodDef
            {
                Id = "flow", Name = "Flowtime", Label = "Flow", OpenEnded = true,
                Summary = "Trabajá hasta perder el foco · descanso = un quinto",
                WorkMin = s => 0, ShortMin = (s, w) => AutoShort(w), LongMin = (s, w) => AutoShort(w), LongEvery = s => 0
            },
            new MethodDef
            {
                Id = "custom", Name = "Propio", Label = "Propio",
                Summary = "",
                WorkMin = s => s.CustomWorkMin,
                ShortMin = (s, w) => s.CustomManualBreaks ? s.CustomShortMin : AutoShort(s.CustomWorkMin),
                LongMin = (s, w) => s.CustomManualBreaks ? s.CustomLongMin : AutoLong(s.CustomWorkMin),
                LongEvery = s => s.LongBreakEvery
            },
        };

        public static MethodDef Get(string id) => All.FirstOrDefault(m => m.Id == id) ?? All[0];

        public static string Describe(MethodDef m, AppSettings s)
        {
            if (m.Id != "custom") return m.Summary;
            var every = m.LongEvery(s);
            var txt = $"{s.CustomWorkMin} de trabajo · {m.ShortMin(s, s.CustomWorkMin)} de descanso";
            if (every > 0) txt += $" · {m.LongMin(s, s.CustomWorkMin)} cada {every}";
            return txt;
        }

        public static string PhaseLatin(Phase p) => p == Phase.Work ? "LABORA" : p == Phase.ShortBreak ? "REQUIESCE" : "QUIES";
        public static string PhaseSpanish(Phase p) => p == Phase.Work ? "Trabajo" : p == Phase.ShortBreak ? "Descanso" : "Descanso largo";
    }
}
