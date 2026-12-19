using System;
using System.Globalization;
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
        // One window per user; with a different data folder (tests) several can run side by side.
        private static string Channel => "SmileModManager." + Environment.UserName + "." + (uint)Settings.Folder.ToLowerInvariant().GetHashCode();
        private Mutex single;

        static App()
        {
            // Newtonsoft.Json travels inside the exe.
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
            // Windows' own error messages appear next to ours: same language.
            CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentUICulture = new CultureInfo("en-US");
            string data = Environment.GetEnvironmentVariable("SMILE_DATA");
            if (!string.IsNullOrEmpty(data)) Settings.Folder = Path.GetFullPath(data);

            bool updated = e.Args.Length == 2 && e.Args[0] == Updates.Argument;
            if (updated) Updates.Finish(Assembly.GetExecutingAssembly().Location, e.Args[1]);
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
                Dialog.Error(MainWindow, "Something went wrong", x.Exception.Message);
            };
            var window = new MainWindow();
            MainWindow = window;
            window.Show();
            Listen(window);
            window.Start(packages, updated);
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
