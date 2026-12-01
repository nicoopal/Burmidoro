using System;
using System.Collections.Generic;

namespace Burmidoro.Audio
{
    /// <summary>
    /// Síntesis aditiva de campanas y de los sonidos "sencillos".
    /// Todo devuelve audio estéreo intercalado (L,R,L,R…) a 44.1 kHz en float.
    /// </summary>
    public static class Synth
    {
        public const int Rate = 44100;
        const double TwoPi = Math.PI * 2;

        /// <summary>Parciales típicos de una campana de iglesia, relativos al "hum".</summary>
        static readonly (double Ratio, double Amp, double Decay)[] ChurchPartials =
        {
            (0.5,   0.10, 1.10),   // sub-hum, apenas
            (1.0,   0.55, 1.00),   // hum
            (2.0,   0.50, 0.70),   // prima (nota del golpe)
            (2.4,   0.45, 0.55),   // tercera menor: el color "triste" de las campanas
            (3.0,   0.22, 0.40),   // quinta
            (4.0,   0.65, 0.42),   // nominal
            (5.03,  0.18, 0.22),   // décima
            (5.35,  0.14, 0.18),   // undécima
            (6.02,  0.16, 0.15),   // duodécima
            (8.04,  0.11, 0.09),   // octava nominal superior
            (10.7,  0.06, 0.05),
            (13.4,  0.04, 0.035),
        };

        /// <summary>Una campanada. hum en Hz; decay = segundos de caída del hum.</summary>
        public static void AddBell(float[] buf, double atSec, double hum, double decay, double gain, double pan = 0, int seed = 1, double brightness = 1.0)
        {
            var rng = new Random(seed);
            int start = (int)(atSec * Rate);
            int len = (int)(decay * 5.5 * Rate);
            double l = Math.Cos((pan + 1) * Math.PI / 4), r = Math.Sin((pan + 1) * Math.PI / 4);

            foreach (var (ratio, amp0, dec) in ChurchPartials)
            {
                double f = hum * ratio;
                if (f > 16000) continue;
                double amp = amp0 * (ratio >= 4 ? brightness : 1.0);
                double tau = decay * dec;
                // cada parcial es un "doblete" levemente desafinado: produce el batido (warble) de las campanas reales
                double beat = 0.2 + rng.NextDouble() * 1.4;
                double f2 = f + beat * (rng.NextDouble() < 0.5 ? -1 : 1);
                double ph1 = rng.NextDouble() * TwoPi, ph2 = rng.NextDouble() * TwoPi;
                double w1 = TwoPi * f / Rate, w2 = TwoPi * f2 / Rate;
                int n = Math.Min(len, (int)(tau * 7 * Rate));
                for (int i = 0; i < n; i++)
                {
                    int idx = start + i;
                    if (idx * 2 + 1 >= buf.Length) break;
                    double t = (double)i / Rate;
                    double env = Math.Exp(-t / tau) * (t < 0.002 ? t / 0.002 : 1.0);
                    double v = amp * env * (Math.Sin(ph1 + w1 * i) * 0.6 + Math.Sin(ph2 + w2 * i) * 0.4);
                    buf[idx * 2] += (float)(v * gain * l);
                    buf[idx * 2 + 1] += (float)(v * gain * r);
                }
            }

            // el golpe del badajo: un ruido muy corto y brillante
            int strike = (int)(0.025 * Rate);
            double lp = 0;
            for (int i = 0; i < strike; i++)
            {
                int idx = start + i;
                if (idx * 2 + 1 >= buf.Length) break;
                double noise = rng.NextDouble() * 2 - 1;
                lp += 0.35 * (noise - lp);
                double v = (noise - lp) * Math.Exp(-i / (0.004 * Rate)) * 0.35 * brightness;
                buf[idx * 2] += (float)(v * gain * l);
                buf[idx * 2 + 1] += (float)(v * gain * r);
            }
        }

        public static float[] NewBuffer(double seconds) => new float[(int)(seconds * Rate) * 2];

        public static double Note(int midi) => 440.0 * Math.Pow(2, (midi - 69) / 12.0);

        // ------------------------------------------------------------------ campanas

        /// <summary>Toque de N campanadas de una misma campana.</summary>
        public static float[] Toll(double hum, int strokes, double interval, double decay, double gain = 0.5, double room = 0.88)
        {
            var buf = NewBuffer(strokes * interval + decay * 4 + 3);
            for (int i = 0; i < strokes; i++)
                AddBell(buf, 0.05 + i * interval, hum, decay, gain, pan: (i % 2 == 0 ? -0.1 : 0.1), seed: 7 + i);
            return Reverb.Apply(buf, room, 0.35);
        }

        /// <summary>Ángelus: tres series de tres campanadas y luego un repique de nueve.</summary>
        public static float[] Angelus()
        {
            var buf = NewBuffer(46);
            double t = 0.1, hum = 98;
            for (int set = 0; set < 3; set++)
            {
                for (int i = 0; i < 3; i++) { AddBell(buf, t, hum, 3.2, 0.42, (i - 1) * 0.08, 11 + set * 3 + i); t += 2.1; }
                t += 3.2;
            }
            t += 0.8;
            for (int i = 0; i < 9; i++) { AddBell(buf, t, hum, 3.2, 0.38, (i % 2 == 0 ? -0.15 : 0.15), 40 + i); t += 1.15; }
            return Reverb.Apply(buf, 0.9, 0.36);
        }

        /// <summary>Repique de varias campanas (como en vísperas o fiesta).</summary>
        public static float[] Peal(double seconds = 9)
        {
            double[] hums = { Note(62) / 2, Note(64) / 2, Note(66) / 2, Note(69) / 2, Note(71) / 2 };
            var buf = NewBuffer(seconds + 6);
            var rng = new Random(5);
            double t = 0.1; int k = 0;
            while (t < seconds)
            {
                // ronda descendente, como el cambio de campanas
                int b = hums.Length - 1 - (k % hums.Length);
                AddBell(buf, t, hums[b], 1.8, 0.28, -0.6 + 1.2 * b / (hums.Length - 1), 100 + k, 1.1);
                t += 0.34 + rng.NextDouble() * 0.04; k++;
                if (k % hums.Length == 0) t += 0.3;
            }
            return Reverb.Apply(buf, 0.86, 0.32);
        }

        /// <summary>Carillón: cuatro notas, ascendente (volver al trabajo) o descendente (descanso).</summary>
        public static float[] Carillon(bool ascending)
        {
            int[] notes = ascending ? new[] { 67, 72, 76, 79 } : new[] { 79, 76, 72, 67 };
            var buf = NewBuffer(10);
            for (int i = 0; i < notes.Length; i++)
                AddBell(buf, 0.05 + i * 0.62, Note(notes[i]) / 2, 1.6, 0.36, -0.3 + 0.2 * i, 200 + i, 0.9);
            if (ascending) AddBell(buf, 0.05 + 4 * 0.62 + 0.3, Note(72) / 2, 2.4, 0.3, 0, 210, 0.8);
            return Reverb.Apply(buf, 0.84, 0.32);
        }

        /// <summary>Campanillas de sacristía: un racimo de campanitas agudas, sacudido tres veces.</summary>
        public static float[] SanctusBells()
        {
            var buf = NewBuffer(5.5);
            double[] hums = { 640, 760, 905 };
            var rng = new Random(9);
            for (int shake = 0; shake < 3; shake++)
                for (int j = 0; j < 7; j++)
                {
                    double at = 0.05 + shake * 0.75 + j * 0.035 + rng.NextDouble() * 0.02;
                    AddBell(buf, at, hums[j % 3], 0.45, 0.16, -0.3 + rng.NextDouble() * 0.6, 300 + shake * 10 + j, 1.2);
                }
            return Reverb.Apply(buf, 0.75, 0.25);
        }

        // ------------------------------------------------------------------ sonidos sencillos

        static void AddTone(float[] buf, double at, double f, double dur, double gain, double[] harmonics, double attack = 0.005, double pan = 0)
        {
            int start = (int)(at * Rate), n = (int)(dur * Rate);
            double l = Math.Cos((pan + 1) * Math.PI / 4), r = Math.Sin((pan + 1) * Math.PI / 4);
            for (int i = 0; i < n; i++)
            {
                int idx = start + i;
                if (idx * 2 + 1 >= buf.Length) break;
                double t = (double)i / Rate;
                double env = Math.Min(1, t / attack) * Math.Exp(-t / (dur / 4.5));
                double v = 0;
                for (int h = 0; h < harmonics.Length; h++) v += harmonics[h] * Math.Sin(TwoPi * f * (h + 1) * t);
                v *= env * gain;
                buf[idx * 2] += (float)(v * l);
                buf[idx * 2 + 1] += (float)(v * r);
            }
        }

        public static float[] Chime()
        {
            var buf = NewBuffer(3.2);
            AddTone(buf, 0.02, Note(81), 2.2, 0.28, new[] { 1, 0.25, 0.08 }, pan: -0.2);
            AddTone(buf, 0.30, Note(88), 2.6, 0.24, new[] { 1, 0.22, 0.06 }, pan: 0.2);
            return Reverb.Apply(buf, 0.6, 0.2);
        }

        public static float[] WoodBlock()
        {
            var buf = NewBuffer(1.6);
            for (int k = 0; k < 3; k++)
            {
                double at = 0.02 + k * 0.22;
                AddTone(buf, at, 880, 0.12, 0.45, new[] { 1, 0.0, 0.3 }, 0.0008);
                AddTone(buf, at, 1470, 0.07, 0.25, new[] { 1.0 }, 0.0008);
            }
            return Reverb.Apply(buf, 0.4, 0.12);
        }

        public static float[] Digital()
        {
            var buf = NewBuffer(1.6);
            for (int k = 0; k < 2; k++)
                for (int j = 0; j < 3; j++)
                {
                    int start = (int)((0.02 + k * 0.6 + j * 0.13) * Rate), n = (int)(0.08 * Rate);
                    for (int i = 0; i < n; i++)
                    {
                        double t = (double)i / Rate;
                        double env = Math.Min(1, t / 0.004) * Math.Min(1, (0.08 - t) / 0.004);
                        double v = (Math.Sin(TwoPi * 1046.5 * t) + 0.2 * Math.Sin(TwoPi * 3139.5 * t)) * 0.22 * env;
                        buf[(start + i) * 2] += (float)v; buf[(start + i) * 2 + 1] += (float)v;
                    }
                }
            return buf;
        }

        public static float[] SingingBowl()
        {
            var buf = NewBuffer(9);
            // los cuencos tienen parciales inarmónicos y un batido marcado
            AddTone(buf, 0.02, 220, 8.5, 0.30, new[] { 1.0 }, 0.01, -0.1);
            AddTone(buf, 0.02, 221.6, 8.5, 0.22, new[] { 1.0 }, 0.01, 0.1);
            AddTone(buf, 0.02, 220 * 2.71, 6, 0.14, new[] { 1.0 }, 0.01);
            AddTone(buf, 0.02, 220 * 5.12, 3.5, 0.06, new[] { 1.0 }, 0.01);
            return Reverb.Apply(buf, 0.7, 0.2);
        }

        // ------------------------------------------------------------------ ambientes (en bucle)

        /// <summary>Órgano: progresión lenta en re menor. El bucle es continuo (sin cortes).</summary>
        public static float[] OrganDrone()
        {
            double loop = 48;
            int frames = (int)(loop * Rate);
            var buf = new float[frames * 2];
            int[][] chords =
            {
                new[] { 38, 50, 57, 62, 65 },  // re menor
                new[] { 34, 46, 53, 58, 62 },  // si bemol
                new[] { 41, 53, 57, 60, 65 },  // fa
                new[] { 33, 45, 52, 57, 61 },  // la (dominante)
            };
            double seg = loop / chords.Length, fade = 4.5;
            double[] reg = { 1, 0.55, 0.32, 0.12, 0.18, 0.05, 0.06, 0.03 }; // registro de "principal"
            for (int c = 0; c < chords.Length; c++)
            {
                double t0 = c * seg - fade / 2, t1 = t0 + seg + fade;
                foreach (var midi in chords[c])
                {
                    double f = Note(midi);
                    double g = midi < 45 ? 0.05 : 0.035;
                    for (int h = 0; h < reg.Length; h++)
                    {
                        double fh = f * (h + 1);
                        if (fh > 6000) break;
                        double detune = 1 + (h % 2 == 0 ? 0.0007 : -0.0005);
                        double w = TwoPi * fh * detune / Rate;
                        int s0 = (int)(t0 * Rate), s1 = (int)(t1 * Rate);
                        for (int i = s0; i < s1; i++)
                        {
                            double tt = (double)(i - s0) / Rate, len = t1 - t0;
                            double env = tt < fade ? 0.5 - 0.5 * Math.Cos(Math.PI * tt / fade)
                                       : tt > len - fade ? 0.5 - 0.5 * Math.Cos(Math.PI * (len - tt) / fade) : 1;
                            double v = reg[h] * g * env * Math.Sin(w * i + h);
                            int idx = ((i % frames) + frames) % frames;
                            buf[idx * 2] += (float)(v * (h % 2 == 0 ? 1.0 : 0.85));
                            buf[idx * 2 + 1] += (float)(v * (h % 2 == 0 ? 0.85 : 1.0));
                        }
                    }
                }
            }
            return Reverb.ApplyLooped(buf, 0.92, 0.45);
        }

        /// <summary>Lluvia sobre piedra: ruido rosa filtrado y gotas sueltas.</summary>
        public static float[] Rain()
        {
            double loop = 24;
            int frames = (int)(loop * Rate);
            var buf = new float[frames * 2];
            var rng = new Random(3);
            double b0 = 0, b1 = 0, b2 = 0, lpL = 0, lpR = 0;
            for (int i = 0; i < frames; i++)
            {
                double white = rng.NextDouble() * 2 - 1;
                b0 = 0.99765 * b0 + white * 0.0990460; b1 = 0.96300 * b1 + white * 0.2965164; b2 = 0.57000 * b2 + white * 1.0526913;
                double pink = (b0 + b1 + b2 + white * 0.1848) * 0.11;
                lpL += 0.25 * (pink - lpL);
                double w2 = rng.NextDouble() * 2 - 1;
                lpR += 0.25 * (pink * 0.8 + w2 * 0.03 - lpR);
                double swell = 0.8 + 0.2 * Math.Sin(TwoPi * i / frames * 2);
                buf[i * 2] = (float)(lpL * 0.5 * swell); buf[i * 2 + 1] = (float)(lpR * 0.5 * swell);
            }
            for (int k = 0; k < (int)(loop * 9); k++)
            {
                int at = rng.Next(frames);
                double f = 1800 + rng.NextDouble() * 2600, g = 0.02 + rng.NextDouble() * 0.05, pan = rng.NextDouble() * 2 - 1;
                int n = (int)(0.025 * Rate);
                for (int i = 0; i < n; i++)
                {
                    double t = (double)i / Rate;
                    double v = Math.Sin(TwoPi * f * t * (1 - t * 8)) * Math.Exp(-t / 0.006) * g;
                    int idx = (at + i) % frames;
                    buf[idx * 2] += (float)(v * (1 - pan) / 2); buf[idx * 2 + 1] += (float)(v * (1 + pan) / 2);
                }
            }
            buf = Crossfade(buf, 1.5);
            return Reverb.ApplyLooped(buf, 0.7, 0.25);
        }

        /// <summary>Nave en silencio: rumor grave de la catedral y el crepitar de las velas.</summary>
        public static float[] Candles()
        {
            double loop = 30;
            int frames = (int)(loop * Rate);
            var buf = new float[frames * 2];
            var rng = new Random(11);
            double brown = 0;
            for (int i = 0; i < frames; i++)
            {
                brown = (brown + (rng.NextDouble() * 2 - 1) * 0.02) * 0.995;
                float v = (float)(brown * 0.55);
                buf[i * 2] = v; buf[i * 2 + 1] = v * 0.95f;
            }
            for (int k = 0; k < 70; k++)
            {
                int at = rng.Next(frames);
                int clicks = 1 + rng.Next(4);
                double pan = rng.NextDouble() * 1.4 - 0.7;
                for (int c = 0; c < clicks; c++)
                {
                    int s = at + c * (int)(rng.NextDouble() * 0.03 * Rate);
                    double g = 0.03 + rng.NextDouble() * 0.06;
                    int n = (int)(0.004 * Rate);
                    for (int i = 0; i < n; i++)
                    {
                        double v = (rng.NextDouble() * 2 - 1) * Math.Exp(-i / (0.0008 * Rate)) * g;
                        int idx = (s + i) % frames;
                        buf[idx * 2] += (float)(v * (1 - pan) / 2); buf[idx * 2 + 1] += (float)(v * (1 + pan) / 2);
                    }
                }
            }
            buf = Crossfade(buf, 1.5);
            return Reverb.ApplyLooped(buf, 0.9, 0.4);
        }

        /// <summary>Funde el final con el principio para que el bucle no tenga corte.</summary>
        static float[] Crossfade(float[] buf, double seconds)
        {
            int frames = buf.Length / 2, n = (int)(seconds * Rate);
            for (int i = 0; i < n; i++)
            {
                double a = (double)i / n;
                int tail = frames - n + i;
                for (int ch = 0; ch < 2; ch++)
                    buf[i * 2 + ch] = (float)(buf[i * 2 + ch] * a + buf[tail * 2 + ch] * (1 - a));
            }
            Array.Resize(ref buf, (frames - n) * 2);
            return buf;
        }
    }

    /// <summary>Reverberación tipo Freeverb (Schroeder/Moorer): da el espacio de una nave de piedra.</summary>
    public static class Reverb
    {
        static readonly int[] CombTuning = { 1116, 1188, 1277, 1356, 1422, 1491, 1557, 1617 };
        static readonly int[] AllpassTuning = { 556, 441, 341, 225 };
        const int Spread = 23;

        class Comb
        {
            readonly float[] _b; int _i; float _store; readonly float _fb, _d1, _d2;
            public Comb(int size, float fb, float damp) { _b = new float[size]; _fb = fb; _d1 = damp; _d2 = 1 - damp; }
            public float Process(float x)
            {
                float y = _b[_i];
                _store = y * _d2 + _store * _d1;
                _b[_i] = x + _store * _fb;
                if (++_i >= _b.Length) _i = 0;
                return y;
            }
        }

        class Allpass
        {
            readonly float[] _b; int _i;
            public Allpass(int size) { _b = new float[size]; }
            public float Process(float x)
            {
                float bo = _b[_i];
                float y = -x + bo;
                _b[_i] = x + bo * 0.5f;
                if (++_i >= _b.Length) _i = 0;
                return y;
            }
        }

        public static float[] Apply(float[] input, double room, double wet, double dry = 0.85, double damp = 0.35)
        {
            var output = (float[])input.Clone();
            Process(input, output, room, wet, dry, damp, input.Length / 2);
            return output;
        }

        /// <summary>Para bucles: procesa dos vueltas y se queda con la segunda, así la cola se continúa.</summary>
        public static float[] ApplyLooped(float[] input, double room, double wet, double dry = 0.85, double damp = 0.35)
        {
            int frames = input.Length / 2;
            var twice = new float[input.Length * 2];
            Array.Copy(input, 0, twice, 0, input.Length);
            Array.Copy(input, 0, twice, input.Length, input.Length);
            var outTwice = (float[])twice.Clone();
            Process(twice, outTwice, room, wet, dry, damp, frames * 2);
            var res = new float[input.Length];
            Array.Copy(outTwice, input.Length, res, 0, input.Length);
            return res;
        }

        static void Process(float[] input, float[] output, double room, double wet, double dry, double damp, int frames)
        {
            float fb = (float)(0.7 + 0.28 * room), dmp = (float)(damp * 0.4);
            var combL = new List<Comb>(); var combR = new List<Comb>();
            foreach (var t in CombTuning) { combL.Add(new Comb(t, fb, dmp)); combR.Add(new Comb(t + Spread, fb, dmp)); }
            var apL = new List<Allpass>(); var apR = new List<Allpass>();
            foreach (var t in AllpassTuning) { apL.Add(new Allpass(t)); apR.Add(new Allpass(t + Spread)); }
            float gain = 0.015f;
            for (int i = 0; i < frames; i++)
            {
                float x = (input[i * 2] + input[i * 2 + 1]) * gain;
                float l = 0, r = 0;
                for (int c = 0; c < combL.Count; c++) { l += combL[c].Process(x); r += combR[c].Process(x); }
                for (int a = 0; a < apL.Count; a++) { l = apL[a].Process(l); r = apR[a].Process(r); }
                output[i * 2] = (float)(input[i * 2] * dry + l * wet * 3);
                output[i * 2 + 1] = (float)(input[i * 2 + 1] * dry + r * wet * 3);
            }
        }
    }
}
