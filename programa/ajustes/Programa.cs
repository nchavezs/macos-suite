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
        // --pagina dock abre los ajustes en esa página.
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
            if (args.Contains("--buscar")) return 0;  // la tarea diaria de la 1.1.0, si aún existe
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
                if (prueba) Tema.Forzado = args.Contains("--claro") ? false : args.Contains("--oscuro") ? true : (bool?)null;
                Tema.Aplicar(app.Resources, true);
                if (!prueba && datos.EnMarcha() == false) Task.Run(() => { try { Datos.Poner(true); } catch (Exception) { } });  // el estado lo dice la ventana
                int pag = Array.IndexOf(args, "--pagina");
                return app.Run(new Ventana(datos, pag >= 0 && pag + 1 < args.Length ? args[pag + 1] : "inicio"));
            }
        }
    }
}
