using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Burmidoro.Core;

namespace Burmidoro
{
    public partial class App : Application
    {
        public static AppController Ctl { get; private set; }
        Mutex _mutex;
        EventWaitHandle _showSignal;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // Una sola instancia: si ya está abierta, se le pide que se muestre y esta se cierra.
            _mutex = new Mutex(true, "Burmidoro.SingleInstance.v1", out bool first);
            _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, "Burmidoro.ShowSignal.v1");
            if (!first)
            {
                _showSignal.Set();
                Shutdown();
                return;
            }
            var t = new Thread(() =>
            {
                while (true)
                {
                    _showSignal.WaitOne();
                    Dispatcher.BeginInvoke(new Action(() => Ctl?.ShowMain()));
                }
            }) { IsBackground = true, Name = "ShowSignal" };
            t.Start();

            DispatcherUnhandledException += (s, ex) =>
            {
                try { System.IO.File.AppendAllText(System.IO.Path.Combine(SettingsStore.Folder, "errores.log"), $"{DateTime.Now:s} {ex.Exception}\n\n"); } catch { }
                ex.Handled = true;
            };

            if (e.Args.Any(a => a == "--rapido")) TimerEngine.SecondsPerMinute = 2;
            if (e.Args.Any(a => a == "--rapidisimo")) TimerEngine.SecondsPerMinute = 0.1;
            bool minimized = e.Args.Any(a => a == "--minimized");

            Ctl = new AppController();
            Ctl.Start(minimized);

            // --captura <carpeta>: guarda imágenes de cada pantalla y se cierra (documentación / pruebas)
            int ci = Array.IndexOf(e.Args, "--captura");
            if (ci >= 0 && ci + 1 < e.Args.Length) RunCapture(e.Args[ci + 1]);

            int xi = Array.IndexOf(e.Args, "--exportar-sonidos");
            if (xi >= 0 && xi + 1 < e.Args.Length)
            {
                var rep = Ctl.Sound.ExportAll(e.Args[xi + 1]);
                System.IO.File.WriteAllLines(System.IO.Path.Combine(e.Args[xi + 1], "informe.txt"), rep);
                Ctl.Exit();
            }
        }

        async void RunCapture(string dir)
        {
            System.IO.Directory.CreateDirectory(dir);
            async System.Threading.Tasks.Task Shot(string name, int waitMs)
            {
                await System.Threading.Tasks.Task.Delay(waitMs);
                Ctl.Main.CapturePng(System.IO.Path.Combine(dir, name + ".png"));
            }
            await Shot("01_inicio", 2500);
            Ctl.Engine.Start();
            await Shot("02_trabajando", 9000);
            Ctl.Engine.Pause();
            foreach (var p in new[] { "tasks", "stats", "hours", "settings" })
            {
                Ctl.Main.OpenPage(p);
                await Shot("03_" + p, 900);
            }
            Ctl.Main.OpenPage(null);
            Ctl.S.Method = "custom"; Ctl.Engine.ResetCycle();
            await Shot("04_propio", 600);
            Ctl.S.Method = "pomodoro"; Ctl.Engine.ResetCycle();
            Ctl.Exit();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            try { _mutex?.ReleaseMutex(); } catch { }
            base.OnExit(e);
        }
    }
}
