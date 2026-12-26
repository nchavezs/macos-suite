using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.AccessControl;
using System.ServiceProcess;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace MacSuite
{
    // Un ajuste, como lo describe el propio mod (esquema.json lo genera compilar.py).
    class Ajuste
    {
        public string clave, tipo, nombreEs, nombreEn, ayudaEs, ayudaEn;
        public object defecto;
        public List<Opcion> opciones;
        Texto _t; int _min, _max; bool _margen;
        public string Nombre => _t?.es != null ? Tema.T(_t.es, _t.en) : Tema.T(nombreEs, nombreEn);
        public string Ayuda => _t?.ayudaEs != null ? Tema.T(_t.ayudaEs, _t.ayudaEn) : Tema.T(ayudaEs, ayudaEn);
        public string Unidad => _t?.unidad;
        public string Si => _t?.si;       // cuándo tiene sentido (ver Paginas.Cumple)
        public bool Vivo => _t?.vivo == true;  // se puede aplicar mientras se arrastra
        public bool Libre;                // las opciones son ejemplos: también vale otra cosa
        public bool Largo => tipo == "lista" || clave.EndsWith(".hiddenApps") || clave.EndsWith(".trayHide");
        public string Buscable => Nombre + " " + Ayuda + " " + Tema.T(nombreEs, nombreEn) + " " + Tema.T(ayudaEs, ayudaEn);

        // Las palabras de paginas.json, si las tiene.
        public void Vestir(Texto t)
        {
            _t = t;
            _margen = t?.min != null && t.max != null; if (_margen) { _min = t.min.Value; _max = t.max.Value; } else _margen = DelTexto(out _min, out _max);
            if (t?.opciones == null) return;
            Libre = opciones == null || opciones.Count == 0;
            var nuevas = t.opciones.Where(o => Libre || opciones.Any(v => v.valor == o.Key))
                .Select(o => new Opcion { valor = o.Key, es = o.Value.Count > 0 ? o.Value[0] : Fecha(o.Key), en = o.Value.Count > 0 ? o.Value[1] : Fecha(o.Key) }).ToList();
            if (!Libre) nuevas.AddRange(opciones.Where(v => !t.opciones.ContainsKey(v.valor)));
            opciones = nuevas;
        }
        static string Fecha(string f) => DateTime.Now.ToString(f, System.Globalization.CultureInfo.CurrentCulture);

        public bool Margen(out int min, out int max) { min = _min; max = _max; return _margen; }

        // "Alto (20-48 px)", "De 0 a 1000": el margen se dice en el texto.
        bool DelTexto(out int min, out int max)
        {
            min = max = 0;
            var m = Regex.Match(nombreEs + " " + ayudaEs, @"(\d+)(?:\s*%)?\s*(?:-|a|y)\s*(\d+)(?=\s*(?:\)|px|ms|%|\.|,|$|\s*DPI))");
            if (!m.Success) return false;
            min = int.Parse(m.Groups[1].Value); max = int.Parse(m.Groups[2].Value);
            return max > min && max - min <= 1000 && Convert.ToInt32(defecto) >= min && Convert.ToInt32(defecto) <= max;
        }
    }
    class Opcion { public string valor, es, en; public override string ToString() => Tema.T(es, en); }
    class Seccion { public string clave, es, en; public List<Ajuste> ajustes; }
    class Mod { public string id, es, en; public List<Seccion> secciones; }

    class Datos
    {
        public const string Servicio = "macOSSuite";
        const string Mods = @"SOFTWARE\macOS Suite\Engine\Mods\";
        readonly bool _prueba;  // sin instalar: los cambios no salen de la memoria
        readonly Dictionary<string, object> _memoria = new Dictionary<string, object>();
        public List<Mod> Lista { get; }
        public bool Prueba => _prueba;

        public Datos(bool prueba)
        {
            _prueba = prueba;
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("esquema.json"))
            using (var r = new StreamReader(s))
                Lista = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<List<Mod>>(r.ReadToEnd());
        }

        RegistryKey Clave(string mod, bool escribir)
        {
            using (var raiz = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                return raiz.OpenSubKey(Mods + mod + @"\Settings", escribir ? RegistryKeyPermissionCheck.ReadWriteSubTree : RegistryKeyPermissionCheck.ReadSubTree,
                    escribir ? RegistryRights.SetValue | RegistryRights.QueryValues : RegistryRights.ReadKey);
        }

        public object Leer(Mod mod, Ajuste a)
        {
            if (a.tipo == "lista")
            {
                var lineas = new List<string>();
                for (int i = 0; ; i++)
                {
                    var v = Leer(mod?.id ?? DeQuien(a), $"{a.clave}[{i}]");
                    if (v == null) break;
                    if (v.ToString().Trim() != "") lineas.Add(v.ToString());
                }
                return string.Join(Environment.NewLine, lineas);
            }
            var x = Leer(mod?.id ?? DeQuien(a), a.clave) ?? a.defecto;
            // Hasta la 1.3.23 había «claro» y «oscuro» en cada parte: ahora es el tema quien lo decide.
            if (a.opciones != null && x is string t && a.opciones.All(o => o.valor != t))
            {
                var ahora = t.StartsWith("macos_") ? "macos_card" : t == "light" || t == "dark" ? "solid" : null;
                if (a.opciones.Any(o => o.valor == ahora)) x = ahora;
            }
            try
            {
                if (a.tipo == "si") return Convert.ToInt32(x) != 0;
                if (a.tipo == "numero") return Convert.ToInt32(x);
            }
            catch (Exception e) when (e is FormatException || e is OverflowException) { return a.tipo == "si" ? (object)Convert.ToBoolean(a.defecto) : Convert.ToInt32(a.defecto); }
            return x?.ToString() ?? "";
        }

        string DeQuien(Ajuste a) => Lista.First(m => m.secciones.Any(s => s.ajustes.Contains(a))).id;

        object Leer(string mod, string clave)
        {
            if (_prueba) return _memoria.TryGetValue(clave, out var v) ? v : null;
            using (var k = Clave(mod, false)) return k?.GetValue(clave);
        }

        public void Guardar(Mod mod, Ajuste a, object valor)
        {
            var cambios = new Dictionary<string, object>();
            if (a.tipo == "lista")
            {
                var lineas = valor.ToString().Split('\n').Select(l => l.Trim()).Where(l => l != "").ToList();
                if (lineas.Count == 0) lineas.Add("");
                for (int i = 0; i < lineas.Count; i++) cambios[$"{a.clave}[{i}]"] = lineas[i];
                for (int i = lineas.Count; Leer(mod.id, $"{a.clave}[{i}]") != null; i++) cambios[$"{a.clave}[{i}]"] = null;
            }
            else cambios[a.clave] = a.tipo == "si" ? (Convert.ToBoolean(valor) ? 1 : 0) : a.tipo == "numero" ? Convert.ToInt32(valor) : (object)valor.ToString();
            if (_prueba)
            {
                foreach (var c in cambios) if (c.Value == null) _memoria.Remove(c.Key); else _memoria[c.Key] = c.Value;
                return;
            }
            using (var k = Clave(mod.id, true))
            {
                if (k == null) throw new IOException(Tema.T("macOS Suite no está instalado.", "macOS Suite isn't installed."));
                foreach (var c in cambios)
                    if (c.Value == null) k.DeleteValue(c.Key, false);
                    else k.SetValue(c.Key, c.Value, c.Value is int ? RegistryValueKind.DWord : RegistryValueKind.String);
            }
        }

        public object Defecto(Ajuste a) => a.tipo == "si" ? Convert.ToBoolean(a.defecto) : a.tipo == "numero" ? Convert.ToInt32(a.defecto) : (object)(a.defecto?.ToString() ?? "");

        // El servicio en marcha es el mod puesto. Null: no está instalado.
        public bool? EnMarcha()
        {
            if (_prueba) return true;
            try { using (var s = new ServiceController(Servicio)) return s.Status == ServiceControllerStatus.Running || s.Status == ServiceControllerStatus.StartPending; }
            catch (InvalidOperationException) { return null; }
        }

        // La versión de prueba apunta lo que hace, para guardarlo en un informe.
        public bool Informe => Leer(Lista[0].id, "suite.report") is int n && n != 0;
        public Dictionary<string, object> Valores()
        {
            var d = new Dictionary<string, object>();
            using (var k = Clave(Lista[0].id, false)) foreach (var n in k?.GetValueNames() ?? new string[0]) d[n] = k.GetValue(n);
            return d;
        }

        // Con Windhawk abierto, los mods van en su motor (lo decide el servicio).
        public bool ConWindhawk()
        {
            if (_prueba) return false;
            using (var raiz = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)) using (var k = raiz.OpenSubKey(@"SOFTWARE\macOS Suite"))
                return k?.GetValue("ConWindhawk") is int si && si != 0;
        }

        public static void Poner(bool enMarcha)
        {
            using (var s = new ServiceController(Servicio))
            {
                var meta = enMarcha ? ServiceControllerStatus.Running : ServiceControllerStatus.Stopped;
                if (s.Status == meta) return;
                if (enMarcha) { if (s.Status == ServiceControllerStatus.StopPending) s.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(30)); if (s.Status != ServiceControllerStatus.StartPending) s.Start(); }
                else if (s.Status != ServiceControllerStatus.StopPending) s.Stop();
                s.WaitForStatus(meta, TimeSpan.FromSeconds(40));
            }
        }
    }
}
