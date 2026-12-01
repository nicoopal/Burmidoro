using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Burmidoro.Core
{
    /// <summary>Una sesión registrada en el Libro de Horas.</summary>
    public class SessionRecord
    {
        [JsonPropertyName("s")] public DateTime Start { get; set; }
        [JsonPropertyName("e")] public DateTime End { get; set; }
        [JsonPropertyName("p")] public string Phase { get; set; }
        [JsonPropertyName("plan")] public int PlannedSec { get; set; }
        [JsonPropertyName("sec")] public int Seconds { get; set; }
        [JsonPropertyName("ok")] public bool Completed { get; set; }
        [JsonPropertyName("m")] public string Method { get; set; }
        [JsonPropertyName("t")] public string TaskId { get; set; }
        [JsonPropertyName("tt")] public string TaskTitle { get; set; }
    }

    public class DayStat
    {
        public DateTime Day;
        public int Pomodoros;
        public double FocusMinutes;
    }

    public class StatsStore
    {
        static readonly string FilePath = Path.Combine(SettingsStore.Folder, "libro-de-horas.jsonl");
        readonly List<SessionRecord> _all = new List<SessionRecord>();
        public IReadOnlyList<SessionRecord> All => _all;
        public event EventHandler Changed;

        public StatsStore()
        {
            try
            {
                if (File.Exists(FilePath))
                    foreach (var line in File.ReadLines(FilePath, Encoding.UTF8))
                    {
                        if (string.IsNullOrWhiteSpace(line)) continue;
                        try { _all.Add(JsonSerializer.Deserialize<SessionRecord>(line)); } catch { }
                    }
            }
            catch { }
        }

        public void Add(SessionRecord r)
        {
            _all.Add(r);
            try
            {
                Directory.CreateDirectory(SettingsStore.Folder);
                File.AppendAllText(FilePath, JsonSerializer.Serialize(r) + "\n", Encoding.UTF8);
            }
            catch { }
            Changed?.Invoke(this, EventArgs.Empty);
        }

        IEnumerable<SessionRecord> Work => _all.Where(r => r.Phase == "Work");

        public DayStat Day(DateTime day)
        {
            var d = day.Date;
            var items = Work.Where(r => r.End.Date == d).ToList();
            return new DayStat
            {
                Day = d,
                Pomodoros = items.Count(r => r.Completed),
                FocusMinutes = items.Sum(r => r.Seconds) / 60.0
            };
        }

        public List<DayStat> LastDays(int n) => Enumerable.Range(0, n).Select(i => Day(DateTime.Today.AddDays(-(n - 1 - i)))).ToList();

        HashSet<DateTime> ActiveDays => new HashSet<DateTime>(Work.Where(r => r.Completed).Select(r => r.End.Date));

        /// <summary>Días seguidos con al menos un pomodoro completo (si hoy todavía no hay, cuenta desde ayer).</summary>
        public int CurrentStreak
        {
            get
            {
                var days = ActiveDays;
                var d = DateTime.Today;
                if (!days.Contains(d)) d = d.AddDays(-1);
                int n = 0;
                while (days.Contains(d)) { n++; d = d.AddDays(-1); }
                return n;
            }
        }

        public int BestStreak
        {
            get
            {
                var days = ActiveDays.OrderBy(x => x).ToList();
                int best = 0, cur = 0; DateTime prev = DateTime.MinValue;
                foreach (var d in days)
                {
                    cur = (prev != DateTime.MinValue && (d - prev).TotalDays == 1) ? cur + 1 : 1;
                    best = Math.Max(best, cur); prev = d;
                }
                return best;
            }
        }

        public int TotalPomodoros => Work.Count(r => r.Completed);
        public double TotalHours => Work.Sum(r => r.Seconds) / 3600.0;

        /// <summary>Minutos de foco por hora del día (últimos 30 días).</summary>
        public double[] ByHourOfDay()
        {
            var res = new double[24];
            var from = DateTime.Today.AddDays(-30);
            foreach (var r in Work.Where(r => r.Start >= from))
            {
                // reparte la sesión entre las horas que abarcó
                var t = r.Start; var end = r.Start.AddSeconds(r.Seconds);
                while (t < end)
                {
                    var nextHour = t.Date.AddHours(t.Hour + 1);
                    var segEnd = nextHour < end ? nextHour : end;
                    res[t.Hour] += (segEnd - t).TotalMinutes;
                    t = segEnd;
                }
            }
            return res;
        }

        public List<(string Title, int Pomodoros, double Minutes)> TasksSince(DateTime from)
        {
            return Work.Where(r => r.End >= from && !string.IsNullOrEmpty(r.TaskTitle))
                .GroupBy(r => r.TaskTitle)
                .Select(g => (g.Key, g.Count(r => r.Completed), g.Sum(r => r.Seconds) / 60.0))
                .OrderByDescending(x => x.Item3).ToList();
        }
    }
}
