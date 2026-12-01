using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Threading;
using NAudio.Vorbis;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace Burmidoro.Audio
{
    public class SoundDef
    {
        public string Id;
        public string Name;
        public string Group;            // "Catedral", "Grabaciones", "Sencillos"
        public Func<float[]> Synth;     // sonido sintetizado
        public string Resource;         // o grabación embebida (snd/xxx.ogg)
        public double MaxSeconds = 20;
        public double FadeSeconds = 3;
        public string Fallback;         // si falta la grabación
        public bool Selectable = true;  // aparece en las listas de Ajustes
        public float Gain = 0.85f;      // nivel de pico tras normalizar
    }

    /// <summary>
    /// Mezclador único (NAudio) para campanas, avisos y ambientes. Los sonidos se generan o
    /// decodifican una sola vez y quedan en memoria.
    /// </summary>
    public class SoundEngine : IDisposable
    {
        static readonly WaveFormat Format = WaveFormat.CreateIeeeFloatWaveFormat(Synth.Rate, 2);
        readonly MixingSampleProvider _mixer;
        WaveOutEvent _out;
        readonly ConcurrentDictionary<string, float[]> _cache = new ConcurrentDictionary<string, float[]>();
        readonly Dictionary<string, SoundDef> _defs = new Dictionary<string, SoundDef>();
        readonly HashSet<string> _resources;
        readonly DispatcherTimer _idleCloser;
        DateTime _lastActivity = DateTime.Now;
        readonly List<ISampleProvider> _previews = new List<ISampleProvider>();

        FadeInOutSampleProvider _ambientFade;
        VolumeSampleProvider _ambientVol;
        string _ambientId;

        public IReadOnlyList<SoundDef> Catalog { get; }
        public List<(string Id, string Name)> Ambients { get; } = new List<(string, string)>();

        public SoundEngine()
        {
            _mixer = new MixingSampleProvider(Format) { ReadFully = true };
            _resources = new HashSet<string>(Assembly.GetExecutingAssembly().GetManifestResourceNames());

            var list = new List<SoundDef>
            {
                // Catedral (sintetizadas)
                new SoundDef { Id = "bell_grave", Group = "Catedral", Name = "Campana mayor", Synth = () => Synth.Toll(73, 3, 2.7, 4.6, 0.55) },
                new SoundDef { Id = "bell_media", Group = "Catedral", Name = "Campana mediana", Synth = () => Synth.Toll(147, 2, 1.9, 2.8, 0.5) },
                new SoundDef { Id = "carillon_asc", Group = "Catedral", Name = "Carillón ascendente", Synth = () => Synth.Carillon(true) },
                new SoundDef { Id = "carillon_desc", Group = "Catedral", Name = "Carillón descendente", Synth = () => Synth.Carillon(false) },
                new SoundDef { Id = "peal", Group = "Catedral", Name = "Repique de campanas", Synth = () => Synth.Peal() },
                new SoundDef { Id = "sanctus", Group = "Catedral", Name = "Campanillas de sacristía", Synth = Synth.SanctusBells },

                // Grabaciones reales (Wikimedia Commons, licencias libres; ver CREDITS.md)
                new SoundDef { Id = "rec_repique", Group = "Grabaciones", Name = "Repique a distesa (Italia)", Resource = "snd/repique_distesa.ogg", MaxSeconds = 16, Fallback = "peal" },
                new SoundDef { Id = "rec_slancio", Group = "Grabaciones", Name = "Repique a slancio (Italia)", Resource = "snd/repique_slancio.ogg", MaxSeconds = 16, Fallback = "peal" },
                new SoundDef { Id = "rec_glocke", Group = "Grabaciones", Name = "Campana de iglesia", Resource = "snd/campana_glocke.ogg", MaxSeconds = 14, Fallback = "bell_media" },
                new SoundDef { Id = "rec_szeged", Group = "Grabaciones", Name = "Campana de San Gerardo (Szeged)", Resource = "snd/campana_szeged.ogg", MaxSeconds = 18, Fallback = "bell_grave" },
                new SoundDef { Id = "rec_westminster", Group = "Grabaciones", Name = "Carillón de Westminster (Quebec)", Resource = "snd/carillon_westminster.mp3", MaxSeconds = 24, Fallback = "carillon_desc" },
                new SoundDef { Id = "rec_campanilla", Group = "Grabaciones", Name = "Campanilla", Resource = "snd/campanilla.ogg", MaxSeconds = 6, FadeSeconds = 1.5, Fallback = "sanctus" },
                new SoundDef { Id = "rec_salve", Group = "Grabaciones", Name = "Campanas: Salve Regina", Resource = "snd/salve_regina_campanas.ogg", MaxSeconds = 30, Fallback = "carillon_desc" },
                new SoundDef { Id = "rec_difuntos", Group = "Grabaciones", Name = "Campana de difuntos", Resource = "snd/campana_difuntos.ogg", MaxSeconds = 26, Fallback = "bell_grave" },

                // Sencillos
                new SoundDef { Id = "chime", Group = "Sencillos", Name = "Chime suave", Synth = Synth.Chime },
                new SoundDef { Id = "wood", Group = "Sencillos", Name = "Bloque de madera", Synth = Synth.WoodBlock, Gain = 0.7f },
                new SoundDef { Id = "digital", Group = "Sencillos", Name = "Digital", Synth = Synth.Digital, Gain = 0.35f },
                new SoundDef { Id = "bowl", Group = "Sencillos", Name = "Cuenco", Synth = Synth.SingingBowl },
                new SoundDef { Id = "none", Group = "Sencillos", Name = "Sin sonido", Synth = () => new float[2] },

                // Toques de las horas canónicas
                new SoundDef { Id = "hour_angelus", Selectable = false, Name = "Ángelus", Resource = "snd/angelus_havre.mp3", MaxSeconds = 75, FadeSeconds = 6, Fallback = "synth_angelus" },
                new SoundDef { Id = "synth_angelus", Selectable = false, Name = "Ángelus (sintetizado)", Synth = Synth.Angelus },
                new SoundDef { Id = "hour_laudes", Selectable = false, Name = "Laudes", Resource = "snd/repique_slancio.ogg", MaxSeconds = 18, Fallback = "peal" },
                new SoundDef { Id = "hour_tercia", Selectable = false, Name = "Tercia", Synth = () => Synth.Toll(98, 3, 2.4, 3.6, 0.5) },
                new SoundDef { Id = "hour_sexta", Selectable = false, Name = "Sexta", Synth = () => Synth.Toll(98, 6, 2.2, 3.6, 0.5) },
                new SoundDef { Id = "hour_nona", Selectable = false, Name = "Nona", Synth = () => Synth.Toll(98, 9, 2.0, 3.6, 0.48) },
                new SoundDef { Id = "hour_misericordia", Selectable = false, Name = "Misericordia", Synth = () => Synth.Toll(196, 3, 2.3, 2.6, 0.45) },
                new SoundDef { Id = "hour_visperas", Selectable = false, Name = "Vísperas", Resource = "snd/repique_distesa.ogg", MaxSeconds = 24, Fallback = "peal" },
                new SoundDef { Id = "hour_completas", Selectable = false, Name = "Completas", Resource = "snd/salve_regina_campanas.ogg", MaxSeconds = 40, Fallback = "carillon_desc" },
                new SoundDef { Id = "hour_animas", Selectable = false, Name = "Ánimas", Resource = "snd/campana_difuntos.ogg", MaxSeconds = 40, FadeSeconds = 6, Fallback = "synth_animas" },
                new SoundDef { Id = "synth_animas", Selectable = false, Name = "Ánimas (sintetizado)", Synth = () => Synth.Toll(65, 5, 4.6, 6, 0.55, 0.92) },
            };
            foreach (var d in list) _defs[d.Id] = d;
            Catalog = list.Where(d => d.Selectable && (d.Resource == null || _resources.Contains(d.Resource))).ToList();

            Ambients.Add(("none", "Silencio"));
            Ambients.Add(("organ", "Órgano"));
            if (ChantTracks.Count > 0) Ambients.Add(("chant", "Canto gregoriano"));
            Ambients.Add(("rain", "Lluvia sobre piedra"));
            Ambients.Add(("candles", "Velas en la nave"));

            _idleCloser = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            _idleCloser.Tick += (s, e) => CloseIfIdle();
            _idleCloser.Start();
        }

        public List<string> ChantTracks => _resources.Where(r => r.StartsWith("chant/")).OrderBy(r => r).ToList();

        public string NameOf(string id) => _defs.TryGetValue(id ?? "", out var d) ? d.Name : id;

        /// <summary>Precalcula en segundo plano los sonidos elegidos para que suenen sin demora.</summary>
        public void Warmup(IEnumerable<string> ids)
        {
            var list = ids.ToList();
            Task.Run(() => { foreach (var id in list) try { GetBuffer(id); } catch { } });
        }

        string Resolve(string id)
        {
            for (int guard = 0; guard < 4 && id != null; guard++)
            {
                if (!_defs.TryGetValue(id, out var d)) return "chime";
                if (d.Resource == null || _resources.Contains(d.Resource)) return id;
                id = d.Fallback;
            }
            return "chime";
        }

        float[] GetBuffer(string id)
        {
            id = Resolve(id);
            return _cache.GetOrAdd(id, key =>
            {
                var d = _defs[key];
                return d.Synth != null ? Normalize(d.Synth(), d.Gain) : LoadRecording(d);
            });
        }

        // ------------------------------------------------------------------ reproducción

        void EnsureOutput()
        {
            _lastActivity = DateTime.Now;
            if (_out != null) return;
            try
            {
                _out = new WaveOutEvent { DesiredLatency = 160, NumberOfBuffers = 3 };
                _out.Init(_mixer);
                _out.Play();
            }
            catch
            {
                try { _out?.Dispose(); } catch { }
                _out = null;
            }
        }

        void CloseIfIdle()
        {
            if (_out == null) return;
            if (_mixer.MixerInputs.Any()) { _lastActivity = DateTime.Now; return; }
            if ((DateTime.Now - _lastActivity).TotalSeconds < 20) return;
            try { _out.Stop(); _out.Dispose(); } catch { }
            _out = null;
        }

        /// <summary>Reproduce un sonido del catálogo. Se genera en segundo plano si todavía no está listo.</summary>
        public void Play(string id, double volume, bool preview = false)
        {
            if (id == "none" || volume <= 0.001) return;
            Task.Run(() => GetBuffer(id)).ContinueWith(t =>
            {
                if (t.IsFaulted || t.Result == null) return;
                System.Windows.Application.Current?.Dispatcher.Invoke(() =>
                {
                    if (preview) StopPreviews();
                    var src = new VolumeSampleProvider(new BufferProvider(t.Result, false)) { Volume = (float)volume };
                    if (preview) _previews.Add(src);
                    EnsureOutput();
                    _mixer.AddMixerInput(src);
                });
            });
        }

        /// <summary>Exporta todos los sonidos a WAV (para revisar la síntesis: --exportar-sonidos).</summary>
        public List<string> ExportAll(string dir)
        {
            Directory.CreateDirectory(dir);
            var report = new List<string>();
            foreach (var d in _defs.Values)
            {
                try
                {
                    var buf = GetBuffer(d.Id);
                    float peak = 0; double sum = 0;
                    foreach (var v in buf) { peak = Math.Max(peak, Math.Abs(v)); sum += v * v; }
                    var path = Path.Combine(dir, d.Id + ".wav");
                    WaveFileWriter.CreateWaveFile16(path, new BufferProvider(buf, false));
                    report.Add($"{d.Id}\t{Resolve(d.Id)}\t{buf.Length / 2.0 / Synth.Rate:0.0}s\tpico {peak:0.00}\trms {Math.Sqrt(sum / Math.Max(1, buf.Length)):0.000}");
                }
                catch (Exception ex) { report.Add($"{d.Id}\tERROR {ex.Message}"); }
            }
            return report;
        }

        public void StopPreviews()
        {
            foreach (var p in _previews) _mixer.RemoveMixerInput(p);
            _previews.Clear();
        }

        // ------------------------------------------------------------------ ambiente

        public string AmbientPlaying => _ambientId;

        public void StartAmbient(string id, double volume)
        {
            if (id == null || id == "none") { StopAmbient(); return; }
            if (_ambientId == id && _ambientVol != null) { _ambientVol.Volume = (float)volume; return; }
            StopAmbient();
            _ambientId = id;
            Task.Run<ISampleProvider>(() =>
            {
                switch (id)
                {
                    case "organ": return new BufferProvider(_cache.GetOrAdd("amb_organ", k => Normalize(Synth.OrganDrone(), 0.7f)), true);
                    case "rain": return new BufferProvider(_cache.GetOrAdd("amb_rain", k => Normalize(Synth.Rain(), 0.6f)), true);
                    case "candles": return new BufferProvider(_cache.GetOrAdd("amb_candles", k => Normalize(Synth.Candles(), 0.6f)), true);
                    case "chant": return new PlaylistProvider(ChantTracks);
                    default: return null;
                }
            }).ContinueWith(t =>
            {
                if (t.IsFaulted || t.Result == null) return;
                System.Windows.Application.Current?.Dispatcher.Invoke(() =>
                {
                    if (_ambientId != id || _ambientVol != null) return; // cambió mientras se generaba
                    _ambientFade = new FadeInOutSampleProvider(t.Result, true);
                    _ambientFade.BeginFadeIn(2500);
                    _ambientVol = new VolumeSampleProvider(_ambientFade) { Volume = (float)volume };
                    EnsureOutput();
                    _mixer.AddMixerInput(_ambientVol);
                });
            });
        }

        public void SetAmbientVolume(double v)
        {
            if (_ambientVol != null) _ambientVol.Volume = (float)v;
        }

        public void StopAmbient()
        {
            _ambientId = null;
            if (_ambientVol == null) return;
            var vol = _ambientVol; var fade = _ambientFade;
            _ambientVol = null; _ambientFade = null;
            fade.BeginFadeOut(1800);
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2000) };
            t.Tick += (s, e) => { t.Stop(); _mixer.RemoveMixerInput(vol); (fade as IDisposable)?.Dispose(); };
            t.Start();
        }

        public void Dispose()
        {
            _idleCloser.Stop();
            try { _out?.Stop(); _out?.Dispose(); } catch { }
            _out = null;
        }

        // ------------------------------------------------------------------ decodificación

        internal static ISampleProvider OpenResource(string name, out IDisposable owner)
        {
            var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
            if (stream == null) { owner = null; return null; }
            WaveStream reader;
            if (name.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".oga", StringComparison.OrdinalIgnoreCase))
                reader = new VorbisWaveReader(stream, true);
            else
                reader = new Mp3FileReader(stream);
            owner = reader;
            ISampleProvider sp = reader.ToSampleProvider();
            if (sp.WaveFormat.SampleRate != Synth.Rate) sp = new WdlResamplingSampleProvider(sp, Synth.Rate);
            if (sp.WaveFormat.Channels == 1) sp = new MonoToStereoSampleProvider(sp);
            return sp;
        }

        float[] LoadRecording(SoundDef d)
        {
            var sp = OpenResource(d.Resource, out var owner);
            using (owner)
            {
                if (sp == null) return new float[2];
                int max = (int)(d.MaxSeconds + 6) * Synth.Rate * 2;
                var data = new List<float>(max);
                var buf = new float[Synth.Rate * 2];
                int n;
                while (data.Count < max && (n = sp.Read(buf, 0, buf.Length)) > 0)
                    for (int i = 0; i < n; i++) data.Add(buf[i]);
                var arr = data.ToArray();

                // quita el silencio inicial
                float peak = 0; foreach (var v in arr) peak = Math.Max(peak, Math.Abs(v));
                int first = 0;
                if (peak > 0) { while (first < arr.Length && Math.Abs(arr[first]) < peak * 0.04f) first++; }
                first = Math.Max(0, (first / 2 - Synth.Rate / 30) * 2);
                int len = Math.Min(arr.Length - first, (int)(d.MaxSeconds * Synth.Rate) * 2);
                var res = new float[Math.Max(2, len)];
                Array.Copy(arr, first, res, 0, Math.Max(0, len));

                // fundido de salida si se cortó
                if (arr.Length - first > len)
                {
                    int fade = Math.Min(res.Length / 2, (int)(d.FadeSeconds * Synth.Rate));
                    int frames = res.Length / 2;
                    for (int i = 0; i < fade; i++)
                    {
                        float g = (float)Math.Pow(1 - (double)i / fade, 2);
                        int f = frames - fade + i;
                        res[f * 2] *= g; res[f * 2 + 1] *= g;
                    }
                }
                return Normalize(res, d.Gain);
            }
        }

        static float[] Normalize(float[] a, float target)
        {
            float peak = 0; foreach (var v in a) peak = Math.Max(peak, Math.Abs(v));
            if (peak < 1e-6) return a;
            float g = target / peak;
            for (int i = 0; i < a.Length; i++) a[i] *= g;
            return a;
        }
    }

    /// <summary>Reproduce un buffer en memoria, una vez o en bucle.</summary>
    class BufferProvider : ISampleProvider
    {
        readonly float[] _data; readonly bool _loop; int _pos;
        public BufferProvider(float[] data, bool loop) { _data = data; _loop = loop; }
        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(Synth.Rate, 2);
        public int Read(float[] buffer, int offset, int count)
        {
            int written = 0;
            while (written < count)
            {
                int avail = _data.Length - _pos;
                if (avail <= 0)
                {
                    if (!_loop || _data.Length == 0) break;
                    _pos = 0; avail = _data.Length;
                }
                int n = Math.Min(avail, count - written);
                Array.Copy(_data, _pos, buffer, offset + written, n);
                _pos += n; written += n;
            }
            return written;
        }
    }

    /// <summary>Lista de reproducción continua (canto gregoriano), decodificada en streaming.</summary>
    class PlaylistProvider : ISampleProvider, IDisposable
    {
        readonly List<string> _tracks; int _index; ISampleProvider _cur; IDisposable _owner; int _gap;
        public PlaylistProvider(List<string> tracks)
        {
            _tracks = tracks;
            _index = new Random().Next(Math.Max(1, tracks.Count));
        }
        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(Synth.Rate, 2);
        public int Read(float[] buffer, int offset, int count)
        {
            int written = 0, guard = 0;
            while (written < count && guard++ < _tracks.Count + 4)
            {
                if (_gap > 0)
                {
                    int n = Math.Min(_gap, count - written);
                    Array.Clear(buffer, offset + written, n);
                    _gap -= n; written += n; continue;
                }
                if (_cur == null)
                {
                    if (_tracks.Count == 0) break;
                    try { _cur = SoundEngine.OpenResource(_tracks[_index % _tracks.Count], out _owner); } catch { _cur = null; }
                    _index++;
                    if (_cur == null) continue;
                }
                int r = _cur.Read(buffer, offset + written, count - written);
                if (r <= 0)
                {
                    _owner?.Dispose(); _owner = null; _cur = null;
                    _gap = Synth.Rate * 2 * 3; // tres segundos de silencio entre piezas
                    continue;
                }
                written += r; guard = 0;
            }
            if (written < count) { Array.Clear(buffer, offset + written, count - written); written = count; }
            return written;
        }
        public void Dispose() { _owner?.Dispose(); }
    }
}
