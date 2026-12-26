using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace MacSuite
{
    class ModNuevo { public string id, dll, version, include, exclude, includeCustom, architecture; public List<string> enWindhawk; }

    // Lo que hace el instalador, sin la ventana.
    static class Instalacion
    {
        public const string Marca = "Glasello";  // el nombre que se ve
        // El de carpetas, servicio y registro no cambia: así quien ya lo tenía se actualiza sin perder nada.
        public const string Nombre = "macOS Suite", Servicio = "macOSSuite", Tarea = "macOS Suite - Actualizaciones";
        public static readonly string Version = Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
        const string Raiz = @"SOFTWARE\macOS Suite", Quitar = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\macOS Suite";
        const string ModsWindhawk = @"SOFTWARE\Windhawk\Engine\Mods\";
        public static readonly string Carpeta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Nombre);
        static readonly string Datos = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), Nombre);
        static readonly string Acceso = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), Marca + ".lnk");
        static readonly string AccesoDeAntes = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), Nombre + ".lnk");
        static readonly string Desinstalador = Path.Combine(Carpeta, "Desinstalar.exe");
        static RegistryKey LM => RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        static T Json<T>(string recurso)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(recurso))
            using (var r = new StreamReader(s)) return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<T>(r.ReadToEnd());
        }

        public static bool Instalado { get { using (var lm = LM) using (var k = lm.OpenSubKey(Raiz)) return k?.GetValue("InstallPath") is string; } }

        static int Compilacion { get { using (var lm = LM) using (var k = lm.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")) return int.TryParse(k?.GetValue("CurrentBuildNumber") as string, out int n) ? n : 0; } }
        // 17763 es Windows 10 1809: antes no están las piezas con las que se dibujan el Dock y la isla.
        const int Minima = 17763;

        // Windows 10 u 11 de 64 bits (no ARM: el Dock solo va en x64).
        public static string Impedimento()
        {
            if (Compilacion < Minima) return Tema.T($"Hace falta Windows 10 versión 1809 o posterior. Este equipo tiene la compilación {Compilacion}.", $"Windows 10 version 1809 or later is required. This PC has build {Compilacion}.");
            if (Environment.GetEnvironmentVariable("PROCESSOR_ARCHITEW6432") == "ARM64" || Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE") == "ARM64")
                return Tema.T("No funciona en Windows para ARM.", "It doesn't work on Windows on ARM.");
            return null;
        }

        // Los mods iguales que hay activos en Windhawk: a la vez se pisarían.
        public static List<string> ActivosEnWindhawk()
        {
            using (var lm = LM)
                return Json<List<ModNuevo>>("mods.json").SelectMany(m => m.enWindhawk.Where(id => id != m.id)).Where(id =>
                {
                    using (var k = lm.OpenSubKey(ModsWindhawk + id)) return k?.GetValue("LibraryFileName") is string && Convert.ToInt32(k.GetValue("Disabled") ?? 0) == 0;
                }).ToList();
        }

        // Si hay ajustes de este mod en Windhawk, activo o no, que aún no se hayan traído.
        public static bool AjustesPorTraer()
        {
            using (var lm = LM)
            {
                using (var k = lm.OpenSubKey(Raiz)) if (Convert.ToInt32(k?.GetValue("AjustesTraidos") ?? 0) != 0) return false;
                return Json<List<ModNuevo>>("mods.json").Any(m => AjustesDeWindhawk(lm, m) != null);
            }
        }

        public static void Instalar(bool traerAjustes, Action<string, double> paso)
        {
            var mods = Json<List<ModNuevo>>("mods.json");
            paso(Tema.T("Preparando…", "Getting ready…"), 0.05);
            bool abiertos = CerrarAjustes();  // los de la versión de antes no conocen las opciones nuevas
            PararServicio();
            Protegida(Carpeta); Protegida(Datos);
            paso(Tema.T("Copiando archivos…", "Copying files…"), 0.2);
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("paquete.zip"))
            using (var z = new ZipArchive(s))
                foreach (var e in z.Entries)
                {
                    if (e.Name == "") continue;
                    var destino = e.FullName.StartsWith("App/") ? Path.Combine(Carpeta, e.FullName.Substring(4).Replace('/', '\\')) : Path.Combine(Datos, e.FullName.Replace('/', '\\'));
                    Directory.CreateDirectory(Path.GetDirectoryName(destino));
                    Escribir(destino, f => { using (var de = e.Open()) de.CopyTo(f); });
                }
            var yo = Assembly.GetExecutingAssembly().Location;
            if (!string.Equals(yo, Desinstalador, StringComparison.OrdinalIgnoreCase))
                Escribir(Desinstalador, f => { using (var de = File.OpenRead(yo)) de.CopyTo(f); });

            paso(Tema.T("Guardando los ajustes…", "Saving the settings…"), 0.55);
            using (var lm = LM)
            {
                var apagados = new List<string>();
                using (var antes = lm.OpenSubKey(Raiz)) if (antes?.GetValue("WindhawkDisabled") is string[] a) apagados.AddRange(a);
                foreach (var m in mods)
                {
                    using (var k = lm.CreateSubKey($@"{Raiz}\Engine\Mods\{m.id}"))
                    {
                        k.SetValue("LibraryFileName", m.dll); k.SetValue("Disabled", 0); k.SetValue("LoggingEnabled", 0);
                        k.SetValue("Include", m.include); k.SetValue("Exclude", m.exclude); k.SetValue("IncludeCustom", m.includeCustom);
                        k.SetValue("ExcludeCustom", ""); k.SetValue("Architecture", m.architecture); k.SetValue("Version", m.version);
                        k.SetValue("SettingsChangeTime", (int)((DateTimeOffset.UtcNow.ToUnixTimeSeconds()) & 0x7FFFFFFF));
                    }
                    using (var k = lm.CreateSubKey($@"{Raiz}\Engine\Mods\{m.id}\Settings"))
                    {
                        PorDefecto(m.id, k, traerAjustes ? AjustesDeWindhawk(lm, m) : null);
                        EstilosDeAntes(k);
                        if (Compilacion < 22000) k.SetValue("suite.report", 1);  // mientras Windows 10 esté en pruebas
                        // Lo único que puede cambiar quien no es administrador: los ajustes. Nunca qué archivo se carga.
                        var permisos = k.GetAccessControl();
                        permisos.AddAccessRule(new RegistryAccessRule(new SecurityIdentifier(WellKnownSidType.InteractiveSid, null),
                            RegistryRights.ReadKey | RegistryRights.SetValue, AccessControlType.Allow));
                        k.SetAccessControl(permisos);
                    }
                    foreach (var id in m.enWindhawk.Where(id => id != m.id))
                        using (var k = lm.OpenSubKey(ModsWindhawk + id, true))
                            if (k?.GetValue("LibraryFileName") is string && Convert.ToInt32(k.GetValue("Disabled") ?? 0) == 0)
                            {
                                k.SetValue("Disabled", 1);
                                if (!apagados.Contains(id)) apagados.Add(id);
                            }
                }
                using (var k = lm.CreateSubKey(Raiz))
                {
                    k.SetValue("InstallPath", Carpeta); k.SetValue("Version", Version);
                    if (traerAjustes) k.SetValue("AjustesTraidos", 1);
                    k.SetValue("WindhawkDisabled", apagados.ToArray(), RegistryValueKind.MultiString);
                }
                using (var k = lm.CreateSubKey(Quitar))
                {
                    k.SetValue("DisplayName", Marca); k.SetValue("DisplayVersion", Version); k.SetValue("Publisher", "nchavezs");
                    k.SetValue("DisplayIcon", Path.Combine(Carpeta, Nombre + ".exe")); k.SetValue("InstallLocation", Carpeta);
                    k.SetValue("UninstallString", $"\"{Desinstalador}\" --desinstalar"); k.SetValue("NoModify", 1); k.SetValue("NoRepair", 1);
                    k.SetValue("EstimatedSize", (int)(new DirectoryInfo(Carpeta).GetFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) / 1024), RegistryValueKind.DWord);
                }
            }
            Viejos(mods);
            CrearAcceso();
            QuitarTarea();
            paso(Tema.T("Poniéndolo en marcha…", "Starting it…"), 0.8);
            EsperarAWindhawk(mods);
            CrearServicio();
            using (var s = new ServiceController(Servicio)) { s.Start(); s.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(40)); }
            if (abiertos) AbrirAjustes();
            paso(Tema.T("Listo", "Done"), 1);
        }

        // Si estaban abiertos.
        static bool CerrarAjustes()
        {
            bool alguno = false;
            foreach (var p in Process.GetProcessesByName(Nombre)) using (p)
                try { alguno = true; p.CloseMainWindow(); if (!p.WaitForExit(2000)) p.Kill(); }
                catch (Exception e) when (e is Win32Exception || e is InvalidOperationException) { }  // ya se había cerrado
            return alguno;
        }

        public static void Desinstalar(bool borrarAjustes, Action<string, double> paso)
        {
            paso(Tema.T("Cerrando Glasello…", "Closing Glasello…"), 0.15);
            CerrarAjustes();
            PararServicio();
            BorrarServicio();
            paso(Tema.T("Quitando archivos…", "Removing files…"), 0.6);
            using (var lm = LM)
            {
                using (var k = lm.OpenSubKey(Raiz))
                    foreach (var id in k?.GetValue("WindhawkDisabled") as string[] ?? new string[0])
                        using (var w = lm.OpenSubKey(ModsWindhawk + id, true)) if (w?.GetValue("LibraryFileName") is string) w.SetValue("Disabled", 0);
                // Lo que se puso en Windhawk para ir en su motor.
                var propios = Json<List<ModNuevo>>("mods.json").Select(m => m.id).ToList();
                Thread.Sleep(3000);
                foreach (var id in propios) lm.DeleteSubKeyTree(ModsWindhawk + id, false);
                Viejos(new List<ModNuevo>(), propios);
                if (borrarAjustes) lm.DeleteSubKeyTree(Raiz, false);
                else using (var k = lm.OpenSubKey(Raiz, true)) foreach (var v in new[] { "InstallPath", "WindhawkDisabled", "ConWindhawk" }) k?.DeleteValue(v, false);
                lm.DeleteSubKeyTree(Quitar, false);
            }
            QuitarTarea();
            File.Delete(Acceso); File.Delete(AccesoDeAntes);
            Borrar(Datos); Borrar(Carpeta);
            if (borrarAjustes) Borrar(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MacSuite"));
            paso(Tema.T("Listo", "Done"), 1);
        }

        // Apagado en Windhawk, el Explorador aún tarda en soltarlo. Los dos a la vez se pisarían.
        static void EsperarAWindhawk(List<ModNuevo> mods)
        {
            var suyos = mods.SelectMany(m => m.enWindhawk.Where(id => id != m.id)).ToList();
            bool Puesto()
            {
                foreach (var p in Process.GetProcessesByName("explorer")) using (p)
                    try { if (p.Modules.Cast<ProcessModule>().Any(m => suyos.Any(id => m.ModuleName.StartsWith(id + "_", StringComparison.OrdinalIgnoreCase)))) return true; }
                    catch (Exception e) when (e is Win32Exception || e is InvalidOperationException) { }  // se cerró mientras se miraba
                return false;
            }
            for (int i = 0; i < 40 && Puesto(); i++) Thread.Sleep(500);
            if (Puesto()) throw new InvalidOperationException(Tema.T("Windhawk aún tiene el mod puesto. Reinicia el equipo y vuelve a intentarlo.", "Windhawk still has the mod loaded. Restart the PC and try again."));
        }

        // Los de fábrica solo donde no haya nada: al actualizar se conservan los tuyos.
        static void PorDefecto(string id, RegistryKey k, Dictionary<string, object> traidos)
        {
            var mod = Json<List<Dictionary<string, object>>>("esquema.json").First(m => (string)m["id"] == id);
            foreach (Dictionary<string, object> s in (System.Collections.IEnumerable)mod["secciones"])
                foreach (Dictionary<string, object> a in (System.Collections.IEnumerable)s["ajustes"])
                {
                    string clave = (string)a["clave"], tipo = (string)a["tipo"];
                    if (tipo == "lista")
                    {
                        if (traidos != null && traidos.ContainsKey(clave + "[0]")) foreach (var t in traidos.Where(t => t.Key.StartsWith(clave + "["))) k.SetValue(t.Key, t.Value);
                        else if (k.GetValue(clave + "[0]") == null) k.SetValue(clave + "[0]", a["defecto"] ?? "");
                        continue;
                    }
                    object v = tipo == "si" ? (Convert.ToBoolean(a["defecto"]) ? 1 : 0) : tipo == "numero" ? Convert.ToInt32(a["defecto"]) : (object)(a["defecto"]?.ToString() ?? "");
                    if (traidos != null && traidos.TryGetValue(clave, out var t2) && t2.GetType() == v.GetType()) k.SetValue(clave, t2);
                    else if (k.GetValue(clave) == null) k.SetValue(clave, v);
                }
        }

        // Estilos del Dock que ya no están: el que más se le parece.
        static void EstilosDeAntes(RegistryKey k)
        {
            void Propio(string color, int cantidad) { k.SetValue("dock.color", "custom"); k.SetValue("dock.customColor", color); k.SetValue("dock.amount", cantidad); }
            switch (k.GetValue("dock.color") as string)
            {
                case "auto":
                    using (var t = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                        k.SetValue("dock.color", Convert.ToInt32(t?.GetValue("SystemUsesLightTheme") ?? 0) != 0 ? "light" : "dark");
                    break;
                case "oled": Propio("#000000", 85); break;
                case "sonoma": Propio("#804822", 50); break;
                case "accent": k.SetValue("dock.color", "blur"); break;
            }
        }

        static Dictionary<string, object> AjustesDeWindhawk(RegistryKey lm, ModNuevo m)
        {
            foreach (var id in m.enWindhawk.Where(id => id != m.id))
                using (var k = lm.OpenSubKey(ModsWindhawk + id + @"\Settings"))
                    if (k != null && k.ValueCount > 0) return k.GetValueNames().ToDictionary(n => n, n => k.GetValue(n));
            return null;
        }

        // Carpetas donde solo escribe un administrador: lo que hay dentro se carga en todos los programas.
        static void Protegida(string carpeta)
        {
            var d = Directory.CreateDirectory(carpeta);
            var p = new DirectorySecurity();
            p.SetAccessRuleProtection(true, false);
            void Regla(WellKnownSidType quien, FileSystemRights que) => p.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(quien, null), que,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            Regla(WellKnownSidType.LocalSystemSid, FileSystemRights.FullControl);
            Regla(WellKnownSidType.BuiltinAdministratorsSid, FileSystemRights.FullControl);
            Regla(WellKnownSidType.WorldSid, FileSystemRights.ReadAndExecute);
            p.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier("S-1-15-2-1"), FileSystemRights.ReadAndExecute,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            p.SetOwner(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null));
            d.SetAccessControl(p);
        }

        // Un programa puede tardar un momento en soltar el archivo: entonces se aparta y se borra al reiniciar.
        static void Escribir(string destino, Action<Stream> contenido)
        {
            var nuevo = destino + ".nuevo";
            using (var f = File.Create(nuevo)) contenido(f);
            for (int i = 0; File.Exists(destino); i++)
            {
                try { File.Delete(destino); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    if (i < 6) { Thread.Sleep(500); continue; }
                    var viejo = destino + "." + Guid.NewGuid().ToString("N").Substring(0, 6) + ".viejo";
                    File.Move(destino, viejo); MoveFileExW(viejo, null, 4);
                }
            }
            File.Move(nuevo, destino);
        }

        static void Viejos(List<ModNuevo> mods, List<string> propios = null)
        {
            propios = propios ?? mods.Select(m => m.id).ToList();
            var suyo = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Windhawk", "Engine", "Mods");
            foreach (var bits in new[] { "64", "32" }) foreach (var c in new[] { Path.Combine(Datos, "Engine", "Mods", bits), Path.Combine(Datos, "Engine", "ConWindhawk", bits), Path.Combine(suyo, bits) })
            {
                if (!Directory.Exists(c)) continue;
                foreach (var f in Directory.GetFiles(c, "*.dll")) if (!mods.Any(m => m.dll == Path.GetFileName(f)) && (!c.StartsWith(suyo) || propios.Any(id => Path.GetFileName(f).StartsWith(id + "_")))) try { File.Delete(f); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { MoveFileExW(f, null, 4); }
            }
        }

        static void Borrar(string carpeta)
        {
            if (!Directory.Exists(carpeta)) return;
            for (int i = 0; i < 6; i++)
            {
                try { Directory.Delete(carpeta, true); return; }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Thread.Sleep(500); }
            }
            foreach (var f in Directory.GetFiles(carpeta, "*", SearchOption.AllDirectories)) MoveFileExW(f, null, 4);
            foreach (var d in Directory.GetDirectories(carpeta, "*", SearchOption.AllDirectories).OrderByDescending(d => d.Length)) MoveFileExW(d, null, 4);
            MoveFileExW(carpeta, null, 4);
        }

        static void CrearAcceso()
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            File.Delete(AccesoDeAntes);
            var l = shell.CreateShortcut(Acceso);
            l.TargetPath = Path.Combine(Carpeta, Nombre + ".exe"); l.WorkingDirectory = Carpeta;
            l.Description = Tema.T("Ajustes de Glasello", "Glasello Settings"); l.Save();
        }

        // La 1.1.0 dejaba una tarea que buscaba actualizaciones cada día. Ahora solo se buscan cuando se piden.
        static void QuitarTarea()
        {
            if (File.Exists(Path.Combine(Environment.SystemDirectory, "Tasks", Tarea))) Schtasks($"/delete /tn \"{Tarea}\" /f");
        }
        static int Schtasks(string args)
        {
            using (var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), args) { UseShellExecute = false, CreateNoWindow = true })) { p.WaitForExit(20000); return p.HasExited ? p.ExitCode : 1; }
        }

        // Los ajustes no se abren como administrador, aunque el instalador lo sea.
        public static void AbrirAjustes()
        {
            Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), $"\"{Path.Combine(Carpeta, Nombre + ".exe")}\"") { UseShellExecute = false });
        }

        static void PararServicio()
        {
            try
            {
                using (var s = new ServiceController(Servicio))
                {
                    if (s.Status == ServiceControllerStatus.Stopped) return;
                    if (s.Status != ServiceControllerStatus.StopPending) s.Stop();
                    s.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(60));
                }
                Thread.Sleep(1500);  // el Explorador termina de soltar el mod
            }
            catch (InvalidOperationException e) when (e.InnerException is Win32Exception w && w.NativeErrorCode == 1060) { }  // no existe
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool MoveFileExW(string de, string a, int modo);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr OpenSCManagerW(string m, string d, uint a);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateServiceW(IntPtr m, string n, string t, uint a, uint tipo, uint inicio, uint error, string ruta, string g, IntPtr i, string d, string c, string p);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr OpenServiceW(IntPtr m, string n, uint a);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool ChangeServiceConfigW(IntPtr s, uint tipo, uint inicio, uint error, string ruta, string g, IntPtr i, string d, string c, string p, string t);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool ChangeServiceConfig2W(IntPtr s, uint nivel, ref string d);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool SetServiceObjectSecurity(IntPtr s, uint que, byte[] sd);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool DeleteService(IntPtr s);
        [DllImport("advapi32.dll")] static extern bool CloseServiceHandle(IntPtr s);

        static void CrearServicio()
        {
            var ruta = $"\"{Path.Combine(Carpeta, "macsuite-servicio.exe")}\"";
            var m = OpenSCManagerW(null, null, 0xF003F);
            if (m == IntPtr.Zero) throw new Win32Exception();
            try
            {
                var s = OpenServiceW(m, Servicio, 0xF01FF);
                if (s == IntPtr.Zero) s = CreateServiceW(m, Servicio, Marca, 0xF01FF, 0x10, 2, 1, ruta, null, IntPtr.Zero, null, null, null);
                else if (!ChangeServiceConfigW(s, 0x10, 2, 1, ruta, null, IntPtr.Zero, null, null, null, Marca)) throw new Win32Exception();
                if (s == IntPtr.Zero) throw new Win32Exception();
                try
                {
                    var d = Tema.T("Carga Glasello. Si se para, Windows vuelve a su aspecto normal.", "Loads Glasello. If stopped, Windows goes back to its usual look.");
                    ChangeServiceConfig2W(s, 1, ref d);
                    // Como cualquier servicio, y además quien usa el equipo puede abrirlo y cerrarlo sin ser administrador.
                    var sd = new RawSecurityDescriptor("D:(A;;CCLCSWRPWPDTLOCRRC;;;SY)(A;;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;BA)(A;;CCLCSWRPWPLOCRRC;;;IU)(A;;CCLCSWLOCRRC;;;SU)");
                    var b = new byte[sd.BinaryLength]; sd.GetBinaryForm(b, 0);
                    if (!SetServiceObjectSecurity(s, 4, b)) throw new Win32Exception();
                }
                finally { CloseServiceHandle(s); }
            }
            finally { CloseServiceHandle(m); }
        }

        static void BorrarServicio()
        {
            var m = OpenSCManagerW(null, null, 0xF003F);
            if (m == IntPtr.Zero) throw new Win32Exception();
            var s = OpenServiceW(m, Servicio, 0x10000);
            if (s != IntPtr.Zero) { DeleteService(s); CloseServiceHandle(s); }
            CloseServiceHandle(m);
        }
    }
}
