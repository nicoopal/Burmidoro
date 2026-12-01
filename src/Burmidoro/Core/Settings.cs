using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Threading;

namespace Burmidoro.Core
{
    public class HourSetting
    {
        public string Id { get; set; }
        public bool Enabled { get; set; }
        public string Time { get; set; }
    }

    public class AppSettings
    {
        // Método y tiempos
        public string Method { get; set; } = "pomodoro";
        public int CustomWorkMin { get; set; } = 40;
        public bool CustomManualBreaks { get; set; } = false;
        public int CustomShortMin { get; set; } = 8;
        public int CustomLongMin { get; set; } = 24;
        public int LongBreakEvery { get; set; } = 4;
        public bool AutoStartBreaks { get; set; } = true;
        public bool AutoStartWork { get; set; } = false;
        public int DailyGoal { get; set; } = 8;

        // Sonidos
        public string WorkEndSound { get; set; } = "rec_repique";
        public string BreakEndSound { get; set; } = "carillon_asc";
        public double Volume { get; set; } = 0.8;
        public string Ambient { get; set; } = "none";
        public double AmbientVolume { get; set; } = 0.35;
        public bool AmbientInBreaks { get; set; } = false;

        // Silencio
        public bool SilenceDuringFocus { get; set; } = false;
        public List<string> SilenceAllow { get; set; } = new List<string> { "spotify" };
        public bool TryWindowsDnd { get; set; } = true;

        // Horas canónicas
        public List<HourSetting> Hours { get; set; } = new List<HourSetting>();
        public double HoursVolume { get; set; } = 0.7;
        public bool HoursDuringFocus { get; set; } = true;
        public bool HoursShowPrayer { get; set; } = true;

        // Comportamiento
        public bool CloseToTray { get; set; } = true;
        public bool StartWithWindows { get; set; } = false;
        public bool StartMinimized { get; set; } = false;
        public bool IdlePause { get; set; } = false;
        public int IdleMinutes { get; set; } = 10;
        public bool Animations { get; set; } = true;
        public bool Hotkeys { get; set; } = true;
        public bool MiniTopmost { get; set; } = true;
        public bool ShowToasts { get; set; } = true;
        public bool TrayHintShown { get; set; } = false;

        // Estado
        public string ActiveTaskId { get; set; }
        public double MainLeft { get; set; } = double.NaN;
        public double MainTop { get; set; } = double.NaN;
        public double MiniLeft { get; set; } = double.NaN;
        public double MiniTop { get; set; } = double.NaN;
    }

    public static class SettingsStore
    {
        public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Burmidoro");
        static readonly string FilePath = Path.Combine(Folder, "settings.json");
        static DispatcherTimer _debounce;

        public static readonly JsonSerializerOptions Json = new JsonSerializerOptions
        {
            WriteIndented = true,
            NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        public static AppSettings Current { get; private set; }

        public static AppSettings Load()
        {
            Directory.CreateDirectory(Folder);
            try
            {
                if (File.Exists(FilePath))
                    Current = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Json);
            }
            catch { /* archivo dañado: se usan los valores por defecto */ }
            Current ??= new AppSettings();
            CanonicalHours.EnsureSettings(Current);
            return Current;
        }

        /// <summary>Guarda con una pequeña demora para agrupar cambios seguidos.</summary>
        public static void Save()
        {
            if (_debounce == null)
            {
                _debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
                _debounce.Tick += (s, e) => { _debounce.Stop(); SaveNow(); };
            }
            _debounce.Stop();
            _debounce.Start();
        }

        public static void SaveNow()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                var tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(Current, Json));
                File.Move(tmp, FilePath, true);
            }
            catch { }
        }
    }
}
