using System;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using SmileModManager.Core;
using SmileModManager.UI;

namespace SmileModManager
{
    public partial class App : Application
    {
        // Una finestra per utente; con una cartella dati diversa (prove) si lavora in parallelo.
        private static string Channel => "SmileModManager." + Environment.UserName + "." + (uint)Settings.Folder.ToLowerInvariant().GetHashCode();
        private Mutex single;

        static App()
        {
            // Newtonsoft.Json viaggia dentro l'exe.
            AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
            {
                if (new AssemblyName(e.Name).Name != "Newtonsoft.Json") return null;
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Newtonsoft.Json.dll"))
                using (var m = new MemoryStream()) { s.CopyTo(m); return Assembly.Load(m.ToArray()); }
            };
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            string data = Environment.GetEnvironmentVariable("SMILE_DATI");
            if (!string.IsNullOrEmpty(data)) Settings.Folder = Path.GetFullPath(data);

            var packages = e.Args.Where(File.Exists).Select(Path.GetFullPath).ToArray();
            single = new Mutex(true, Channel, out bool first);
            if (!first)
            {
                SendToOpenWindow(packages);
                Shutdown();
                return;
            }

            DispatcherUnhandledException += (_, x) =>
            {
                x.Handled = true;
                Dialog.Error(MainWindow, "Qualcosa non ha funzionato", x.Exception.Message);
            };
            var window = new MainWindow();
            MainWindow = window;
            window.Show();
            Listen(window);
            window.Start(packages);
        }

        private static void SendToOpenWindow(string[] packages)
        {
            try
            {
                using (var pipe = new NamedPipeClientStream(".", Channel, PipeDirection.Out))
                {
                    pipe.Connect(3000);
                    using (var w = new StreamWriter(pipe)) foreach (var p in packages) w.WriteLine(p);
                }
            }
            catch (Exception e) when (e is IOException || e is TimeoutException) { }
        }

        private static void Listen(MainWindow window)
        {
            var thread = new Thread(() =>
            {
                while (true)
                    try
                    {
                        using (var pipe = new NamedPipeServerStream(Channel, PipeDirection.In))
                        {
                            pipe.WaitForConnection();
                            using (var r = new StreamReader(pipe))
                            {
                                var files = r.ReadToEnd().Split('\n').Select(l => l.Trim()).Where(File.Exists).ToArray();
                                window.Dispatcher.BeginInvoke(new Action(() => window.OpenFromOutside(files)));
                            }
                        }
                    }
                    catch (IOException) { Thread.Sleep(500); }
            }) { IsBackground = true };
            thread.Start();
        }
    }
}
