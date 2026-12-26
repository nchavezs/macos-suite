using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Web.Script.Serialization;

namespace MacSuite
{
    // Cómo se enseñan los ajustes del mod (paginas.json): en qué página y grupo va cada uno, con qué
    // palabras y cuándo tiene sentido. Lo que no esté allí sale en las opciones avanzadas de su página.
    class Grupo { public string es, en; public List<string> ajustes = new List<string>(); public string Titulo => Tema.T(es, en); }
    class Pagina
    {
        public string clave, es, en, glifo = "E713", color = "#8E8E93", parte, resumenEs, resumenEn;
        public List<Grupo> grupos = new List<Grupo>();
        public List<Grupo> avanzados = new List<Grupo>();
        public Mod mod;
        public string Titulo => Tema.T(es, en);
        public string Resumen => Tema.T(resumenEs, resumenEn);
        public string Glifo => ((char)Convert.ToInt32(glifo, 16)).ToString();
        public IEnumerable<string> Todos => grupos.Concat(avanzados).SelectMany(g => g.ajustes);
    }
    class Texto { public string es, en, ayudaEs, ayudaEn, unidad, si; public int? min, max; public bool vivo; public Dictionary<string, List<string>> opciones; }

    class Paginas
    {
        class Archivo { public List<Pagina> paginas; public Dictionary<string, Texto> textos; }
        static readonly Dictionary<string, string> Casa = new Dictionary<string, string> { ["magnification"] = "dock", ["styleMac"] = "dock", ["items"] = "dock", ["behavior"] = "dock" };
        public readonly List<Pagina> Lista;
        readonly Dictionary<string, Ajuste> _ajustes = new Dictionary<string, Ajuste>();
        public Ajuste this[string clave] => _ajustes.TryGetValue(clave, out var a) ? a : null;

        public Paginas(List<Mod> mods)
        {
            Archivo f;
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("paginas.json")) using (var r = new StreamReader(s))
                f = new JavaScriptSerializer().Deserialize<Archivo>(r.ReadToEnd());
            Lista = f.paginas;
            foreach (var mod in mods) foreach (var s in mod.secciones)
                {
                    foreach (var a in s.ajustes) { _ajustes[a.clave] = a; a.Vestir(f.textos.TryGetValue(a.clave, out var t) ? t : null); }
                    if (s.clave == "general") continue;
                    var p = Lista.FirstOrDefault(x => x.clave == (Casa.TryGetValue(s.clave, out var c) ? c : s.clave));
                    if (p == null) Lista.Add(p = new Pagina { clave = s.clave, es = s.es, en = s.en, grupos = { new Grupo { ajustes = s.ajustes.Select(a => a.clave).ToList() } } });
                    p.mod = mod;
                    var resto = s.ajustes.Select(a => a.clave).Except(p.Todos).ToList();
                    if (resto.Count > 0) p.avanzados.Add(new Grupo { ajustes = resto });
                }
        }

        // "dock.color=custom|dark&behavior.autoHide!=true"
        public bool Cumple(string si, Func<string, object> valor) => string.IsNullOrEmpty(si) || si.Split('&').All(c =>
        {
            int i = c.IndexOf('='); bool no = c[i - 1] == '!';
            var clave = c.Substring(0, no ? i - 1 : i);
            var x = clave == "@windows" ? Windows : DeTodos(clave, valor) ?? valor(clave); var v = x is bool b ? (b ? "true" : "false") : x.ToString();
            return c.Substring(i + 1).Split('|').Contains(v) != no;
        });
        // El estilo elegido en Inicio manda sobre el de cada parte, salvo que sea «Personalizado».
        static readonly HashSet<string> Estilos = new HashSet<string> { "dock.color", "topbar.style", "launchpad.searchStyle", "notify.style" };
        static object DeTodos(string clave, Func<string, object> valor) => Estilos.Contains(clave) && valor("general.style") is string e && e != "custom" ? e : null;
        // "10" u "11": hay ajustes que solo existen en uno.
        static readonly string Windows = Compilacion() < 22000 ? "10" : "11";
        static int Compilacion()
        {
            using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")) return int.TryParse(k?.GetValue("CurrentBuildNumber") as string, out int n) ? n : 0;
        }
        public bool DeEsteWindows(string si) => string.IsNullOrEmpty(si) || si.Split('&').Where(c => c.StartsWith("@")).All(c => Cumple(c, null));
        // De qué ajuste depende, para decirlo.
        public Ajuste Depende(string si) => this[si.Split('=')[0].TrimEnd('!')];
    }
}
