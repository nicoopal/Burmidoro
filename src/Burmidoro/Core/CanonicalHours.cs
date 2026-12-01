using System;
using System.Collections.Generic;
using System.Linq;

namespace Burmidoro.Core
{
    public class HourDef
    {
        public string Id;
        public string Name;
        public string Description;
        public string DefaultTime;
        public bool DefaultOn;
        public string Sound;      // id de sonido en SoundEngine
        public string Prayer;     // texto breve del aviso
    }

    /// <summary>Horas litúrgicas y toques tradicionales de campana.</summary>
    public static class CanonicalHours
    {
        public static readonly List<HourDef> All = new List<HourDef>
        {
            new HourDef { Id = "angelus_am", Name = "Ángelus de la mañana", DefaultTime = "06:00", Sound = "hour_angelus",
                Description = "Primer toque del día: tres series de tres campanadas.",
                Prayer = "El Ángel del Señor anunció a María, y concibió por obra del Espíritu Santo." },
            new HourDef { Id = "laudes", Name = "Laudes", DefaultTime = "07:00", Sound = "hour_laudes",
                Description = "Oración de la mañana, al salir el sol.",
                Prayer = "Señor, ábreme los labios, y mi boca proclamará tu alabanza." },
            new HourDef { Id = "tercia", Name = "Tercia", DefaultTime = "09:00", Sound = "hour_tercia",
                Description = "Hora tercera: tres campanadas.",
                Prayer = "Dios mío, ven en mi auxilio. Señor, date prisa en socorrerme." },
            new HourDef { Id = "angelus", Name = "Ángelus", DefaultTime = "12:00", Sound = "hour_angelus", DefaultOn = true,
                Description = "El toque del mediodía: tres series de tres y un repique.",
                Prayer = "El Ángel del Señor anunció a María, y concibió por obra del Espíritu Santo." },
            new HourDef { Id = "sexta", Name = "Sexta", DefaultTime = "12:00", Sound = "hour_sexta",
                Description = "Hora sexta, a media jornada: seis campanadas.",
                Prayer = "Dios mío, ven en mi auxilio. Señor, date prisa en socorrerme." },
            new HourDef { Id = "misericordia", Name = "Hora de la Misericordia", DefaultTime = "15:00", Sound = "hour_misericordia",
                Description = "Las tres de la tarde, hora de la muerte de Cristo.",
                Prayer = "Jesús, en Vos confío." },
            new HourDef { Id = "nona", Name = "Nona", DefaultTime = "15:00", Sound = "hour_nona",
                Description = "Hora novena: nueve campanadas.",
                Prayer = "Dios mío, ven en mi auxilio. Señor, date prisa en socorrerme." },
            new HourDef { Id = "angelus_pm", Name = "Ángelus de la tarde", DefaultTime = "18:00", Sound = "hour_angelus",
                Description = "Último Ángelus del día.",
                Prayer = "El Ángel del Señor anunció a María, y concibió por obra del Espíritu Santo." },
            new HourDef { Id = "visperas", Name = "Vísperas", DefaultTime = "19:00", Sound = "hour_visperas",
                Description = "Oración del atardecer, con repique.",
                Prayer = "Suba mi oración como incienso en tu presencia." },
            new HourDef { Id = "completas", Name = "Completas", DefaultTime = "21:00", Sound = "hour_completas",
                Description = "Última hora del día; se cierra con la Salve.",
                Prayer = "Dios todopoderoso nos conceda una noche tranquila y una muerte santa." },
            new HourDef { Id = "animas", Name = "Toque de ánimas", DefaultTime = "21:30", Sound = "hour_animas",
                Description = "Campana lenta por los difuntos. Memento mori.",
                Prayer = "Dales, Señor, el descanso eterno, y brille para ellos la luz perpetua." },
        };

        public static void EnsureSettings(AppSettings s)
        {
            foreach (var d in All)
                if (!s.Hours.Any(h => h.Id == d.Id))
                    s.Hours.Add(new HourSetting { Id = d.Id, Enabled = d.DefaultOn, Time = d.DefaultTime });
            s.Hours.RemoveAll(h => All.All(d => d.Id != h.Id));
            s.Hours = s.Hours.OrderBy(h => All.FindIndex(d => d.Id == h.Id)).ToList();
        }

        public static HourDef Def(string id) => All.FirstOrDefault(d => d.Id == id);

        /// <summary>Domingo de Pascua (algoritmo gregoriano anónimo / Meeus).</summary>
        public static DateTime Easter(int y)
        {
            int a = y % 19, b = y / 100, c = y % 100, d = b / 4, e = b % 4, f = (b + 8) / 25, g = (b - f + 1) / 3;
            int h = (19 * a + b - d - g + 15) % 30, i = c / 4, k = c % 4, l = (32 + 2 * e + 2 * i - h - k) % 7;
            int m = (a + 11 * h + 22 * l) / 451, month = (h + l - 7 * m + 114) / 31, day = ((h + l - 7 * m + 114) % 31) + 1;
            return new DateTime(y, month, day);
        }

        /// <summary>Del Domingo de Pascua a Pentecostés se reza el Regina Caeli en lugar del Ángelus.</summary>
        public static bool IsEasterTide(DateTime d)
        {
            var e = Easter(d.Year);
            return d.Date >= e && d.Date <= e.AddDays(49);
        }

        public static (string Name, string Prayer) Display(HourDef h, DateTime when)
        {
            if (h.Id.StartsWith("angelus") && IsEasterTide(when))
                return (h.Name.Replace("Ángelus", "Regina Caeli"), "Reina del cielo, alégrate, aleluya; porque el que mereciste llevar en tu seno, aleluya, resucitó según su palabra, aleluya.");
            return (h.Name, h.Prayer);
        }

        public static bool TryParseTime(string s, out TimeSpan t)
        {
            t = default;
            if (string.IsNullOrWhiteSpace(s)) return false;
            s = s.Trim().Replace('.', ':');
            if (!s.Contains(':') && int.TryParse(s, out var hh) && hh >= 0 && hh < 24) { t = new TimeSpan(hh, 0, 0); return true; }
            return TimeSpan.TryParse(s, out t) && t >= TimeSpan.Zero && t < TimeSpan.FromDays(1);
        }
    }
}
