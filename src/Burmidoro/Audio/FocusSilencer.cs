using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Threading;
using Burmidoro.Core;
using Burmidoro.Sys;
using NAudio.CoreAudioApi;

namespace Burmidoro.Audio
{
    /// <summary>
    /// Modo silencio: durante el foco silencia el audio de las demás aplicaciones (y los sonidos del
    /// sistema, que incluyen los de las notificaciones), salvo las de la lista permitida.
    /// Usa el mezclador de volumen por aplicación de Windows y luego restaura todo.
    /// </summary>
    public class FocusSilencer
    {
        static readonly string StatePath = Path.Combine(SettingsStore.Folder, "silencio-activo.json");
        readonly AppSettings _s;
        readonly HashSet<string> _mutedByUs = new HashSet<string>();
        readonly DispatcherTimer _rescan;
        readonly int _ownPid = Environment.ProcessId;
        int? _dndBefore;

        public bool Active { get; private set; }
        public bool DndApplied { get; private set; }
        public event EventHandler Changed;

        public static readonly string[] Browsers = { "chrome", "msedge", "firefox", "brave", "opera", "vivaldi", "arc" };

        public FocusSilencer(AppSettings s)
        {
            _s = s;
            _rescan = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            _rescan.Tick += (a, b) => Apply();
            RecoverAfterCrash();
        }

        bool Allowed(string process)
        {
            if (string.IsNullOrEmpty(process)) return false;
            var p = process.ToLowerInvariant();
            foreach (var a in _s.SilenceAllow)
            {
                var k = a.Trim().ToLowerInvariant();
                if (k.Length == 0) continue;
                if (k == "navegador" && Browsers.Any(b => p.Contains(b))) return true;
                if (p.Contains(k)) return true;
            }
            return false;
        }

        static string ProcessName(uint pid)
        {
            try { return Process.GetProcessById((int)pid).ProcessName; } catch { return ""; }
        }

        public void Enable()
        {
            if (Active) return;
            Active = true;
            Apply();
            _rescan.Start();
            if (_s.TryWindowsDnd)
            {
                _dndBefore = WindowsDnd.Read();
                DndApplied = (_dndBefore ?? 0) == 0 && WindowsDnd.Write(2);
                SaveState();
            }
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public void Disable()
        {
            if (!Active) return;
            Active = false;
            _rescan.Stop();
            Restore();
            if (DndApplied) { WindowsDnd.Write(_dndBefore ?? 0); DndApplied = false; }
            Changed?.Invoke(this, EventArgs.Empty);
        }

        void Apply()
        {
            if (!Active) return;
            bool changed = false;
            ForEachSession((key, session) =>
            {
                var pid = session.GetProcessID;
                if (pid == _ownPid) return;
                bool system = session.IsSystemSoundsSession;
                if (!system && Allowed(ProcessName(pid))) return;
                var vol = session.SimpleAudioVolume;
                if (!vol.Mute)
                {
                    vol.Mute = true;
                    _mutedByUs.Add(key);
                    changed = true;
                }
            });
            if (changed) SaveState();
        }

        void Restore()
        {
            ForEachSession((key, session) =>
            {
                if (_mutedByUs.Contains(key)) session.SimpleAudioVolume.Mute = false;
            });
            _mutedByUs.Clear();
            try { File.Delete(StatePath); } catch { }
        }

        static void ForEachSession(Action<string, AudioSessionControl> action)
        {
            try
            {
                using var en = new MMDeviceEnumerator();
                foreach (var dev in en.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
                {
                    try
                    {
                        var mgr = dev.AudioSessionManager;
                        mgr.RefreshSessions();
                        var sessions = mgr.Sessions;
                        for (int i = 0; i < sessions.Count; i++)
                        {
                            try
                            {
                                var sc = sessions[i];
                                var key = dev.ID + "|" + sc.GetSessionInstanceIdentifier;
                                action(key, sc);
                            }
                            catch { }
                        }
                    }
                    catch { }
                    finally { dev.Dispose(); }
                }
            }
            catch { }
        }

        /// <summary>Lista de procesos con audio ahora mismo (para ayudar a armar la lista permitida).</summary>
        public static List<string> CurrentAudioApps()
        {
            var res = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            var own = Environment.ProcessId;
            ForEachSession((k, s) =>
            {
                if (s.IsSystemSoundsSession || s.GetProcessID == own) return;
                var n = ProcessName(s.GetProcessID);
                if (n.Length > 0) res.Add(n);
            });
            return res.ToList();
        }

        void SaveState()
        {
            try { File.WriteAllText(StatePath, JsonSerializer.Serialize(new { muted = _mutedByUs.ToList(), dnd = DndApplied, dndBefore = _dndBefore ?? 0 })); } catch { }
        }

        /// <summary>Si Burmidoro se cerró de golpe con el silencio activo, devuelve el sonido a las apps.</summary>
        void RecoverAfterCrash()
        {
            try
            {
                if (!File.Exists(StatePath)) return;
                using var doc = JsonDocument.Parse(File.ReadAllText(StatePath));
                foreach (var k in doc.RootElement.GetProperty("muted").EnumerateArray()) _mutedByUs.Add(k.GetString());
                if (doc.RootElement.TryGetProperty("dnd", out var dnd) && dnd.GetBoolean())
                    WindowsDnd.Write(doc.RootElement.TryGetProperty("dndBefore", out var b) ? b.GetInt32() : 0);
                Restore();
            }
            catch { try { File.Delete(StatePath); } catch { } }
        }
    }
}
