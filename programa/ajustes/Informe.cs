using System;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Microsoft.Win32;

namespace MacSuite
{
    // Lo que hace falta para arreglar algo que falla en un equipo sin herramientas. Se queda en el escritorio:
    // no se envía a ningún sitio. Sin claves ni listas escritas por el usuario.
    static class Informe
    {
        static readonly string[] Fuera = { ".aiKey", ".hiddenApps", ".trayHide", ".logo", "excluded_programs", "web_apps" };

        public static string Guardar(Datos datos)
        {
            var t = new StringBuilder();
            void Parte(string titulo, Action hacer)
            {
                t.AppendLine("== " + titulo);
                try { hacer(); } catch (Exception e) { t.AppendLine("(" + e.GetType().Name + ": " + e.Message + ")"); }
                t.AppendLine();
            }
            Parte("Windows", () =>
            {
                using (var raiz = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)) using (var k = raiz.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                    foreach (var n in new[] { "ProductName", "DisplayVersion", "CurrentBuildNumber", "UBR" }) t.AppendLine(n + ": " + k?.GetValue(n));
                t.AppendLine("macOS Suite " + Actualizar.Texto + ", en marcha: " + datos.EnMarcha() + ", con Windhawk: " + datos.ConWindhawk());
                t.AppendLine($"Pantalla {System.Windows.SystemParameters.PrimaryScreenWidth * Escala():0}x{System.Windows.SystemParameters.PrimaryScreenHeight * Escala():0}, escala {Escala() * 100:0} %, monitores: {(System.Windows.SystemParameters.VirtualScreenWidth > System.Windows.SystemParameters.PrimaryScreenWidth ? "varios" : "uno")}");
            });
            Parte("Fuentes", () => { foreach (var n in new[] { "Segoe MDL2 Assets", "Segoe Fluent Icons", "Segoe UI Variable Text" }) using (var f = new Font(n, 10)) t.AppendLine(n + ": " + (f.Name == n)); });
            Parte("Explorador", () =>
            {
                foreach (var p in Process.GetProcessesByName("explorer")) using (p)
                    {
                        t.AppendLine($"explorer {p.Id}, desde {p.StartTime:HH:mm:ss}, {p.PrivateMemorySize64 / 1048576} MB, procesador {p.TotalProcessorTime.TotalSeconds:0.0} s");
                        foreach (ProcessModule m in p.Modules) if (new[] { "macos-suite", "macsuite", "windhawk", "twinui", "Taskbar" }.Any(x => m.ModuleName.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0)) t.AppendLine("  " + m.ModuleName + " " + m.FileVersionInfo.FileVersion);
                    }
            });
            Parte("Cierres inesperados (1 dia)", () =>
            {
                var q = new EventLogQuery("Application", PathType.LogName, "*[System[(EventID=1000 or EventID=1002) and TimeCreated[timediff(@SystemTime) <= 86400000]]]");
                using (var r = new EventLogReader(q)) for (EventRecord e; (e = r.ReadEvent()) != null;) using (e)
                        {
                            var d = string.Join(" | ", e.Properties.Take(9).Select(x => x.Value?.ToString()));
                            if (d.IndexOf("explorer", StringComparison.OrdinalIgnoreCase) >= 0 || d.IndexOf("macos", StringComparison.OrdinalIgnoreCase) >= 0) t.AppendLine(e.TimeCreated + " " + d);
                        }
            });
            Parte("Ajustes", () => { foreach (var v in datos.Valores().OrderBy(x => x.Key)) if (!Fuera.Any(f => v.Key.Contains(f))) t.AppendLine(v.Key + " = " + v.Value); });

            var destino = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "macOS-Suite-informe-" + DateTime.Now.ToString("HHmm") + ".zip");
            File.Delete(destino);
            using (var z = ZipFile.Open(destino, ZipArchiveMode.Create))
            {
                var yo = Environment.UserName;  // el nombre de la carpeta personal no hace falta
                using (var w = new StreamWriter(z.CreateEntry("informe.txt").Open(), Encoding.UTF8)) w.Write(t.ToString().Replace(@"\Users\" + yo, @"\Users\_"));
                var log = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MacSuite", "informe.log");
                if (File.Exists(log)) using (var f = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) using (var r = new StreamReader(f, Encoding.UTF8)) using (var w = new StreamWriter(z.CreateEntry("registro.txt").Open(), Encoding.UTF8)) w.Write(r.ReadToEnd().Replace(@"\Users\" + yo, @"\Users\_"));
                var ancho = (int)Math.Round(System.Windows.SystemParameters.PrimaryScreenWidth * Escala()); var alto = (int)Math.Round(System.Windows.SystemParameters.PrimaryScreenHeight * Escala());
                using (var b = new Bitmap(ancho, alto)) using (var g = Graphics.FromImage(b)) { g.CopyFromScreen(0, 0, 0, 0, b.Size); using (var s = z.CreateEntry("pantalla.png").Open()) using (var m = new MemoryStream()) { b.Save(m, System.Drawing.Imaging.ImageFormat.Png); m.Position = 0; m.CopyTo(s); } }
            }
            return destino;
        }

        static double Escala() { using (var g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96.0; }
    }
}
