using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace MacSuite
{
    static class Programa
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowW(string c, string t);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int n);

        // Sin nada: pone en marcha macOS Suite si estaba cerrado y abre los ajustes.
        // --salir lo cierra (el menú de la manzana), --prueba no toca nada del equipo.
        // --buscar mira si hay versión nueva y, si la hay, avisa una vez (tarea de cada día).
        [STAThread]
        static int Main(string[] args)
        {
            if (args.Contains("--salir"))
            {
                try { Datos.Poner(false); return 0; }
                catch (Exception e) { MessageBox.Show((e.InnerException ?? e).Message, "macOS Suite", MessageBoxButton.OK, MessageBoxImage.Warning); return 1; }
            }
            var prueba = args.Contains("--prueba");
            int f = Array.IndexOf(args, "--fuente");
            if (f >= 0 && (f + 1 >= args.Length || !Actualizar.PonerFuente(args[f + 1]))) return 2;
            if (args.Contains("--buscar")) return Buscar();
            using (var unica = new Mutex(true, @"Local\MacSuite.Ajustes" + (prueba ? ".Prueba" : ""), out bool primera))
            {
                var datos = new Datos(prueba);
                if (!primera)
                {
                    var h = FindWindowW(null, Tema.T("Ajustes de macOS Suite", "macOS Suite Settings"));
                    if (h != IntPtr.Zero) { ShowWindow(h, 9); SetForegroundWindow(h); }
                    return 0;
                }
                var app = new Application();
                app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/Estilo.xaml") });
                Tema.Aplicar(app.Resources);
                if (!prueba && datos.EnMarcha() == false) Task.Run(() => { try { Datos.Poner(true); } catch (Exception) { } });  // el estado lo dice la ventana
                return app.Run(new Ventana(datos));
            }
        }

        static int Buscar()
        {
            Novedad n;
            try { n = Actualizar.Automatico ? Actualizar.Buscar() : null; }
            catch (Exception) { return 1; }  // sin conexión: otro día
            if (n == null || Actualizar.Avisada == n.version) return 0;
            Actualizar.Avisada = n.version;
            using (var icono = new System.Windows.Forms.NotifyIcon { Icon = System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location), Text = "macOS Suite", Visible = true })
            using (var reloj = new System.Windows.Forms.Timer { Interval = 60000 })
            {
                icono.BalloonTipClicked += (s, e) => { System.Diagnostics.Process.Start(System.Reflection.Assembly.GetExecutingAssembly().Location); System.Windows.Forms.Application.ExitThread(); };
                icono.BalloonTipClosed += (s, e) => System.Windows.Forms.Application.ExitThread();
                reloj.Tick += (s, e) => System.Windows.Forms.Application.ExitThread();
                reloj.Start();
                icono.ShowBalloonTip(20000, Tema.T("Actualización disponible", "Update available"),
                    Tema.T($"macOS Suite {n.version} está lista. Pulsa para verla.", $"macOS Suite {n.version} is ready. Click to see it."), System.Windows.Forms.ToolTipIcon.None);
                System.Windows.Forms.Application.Run();
            }
            return 0;
        }
    }
}
