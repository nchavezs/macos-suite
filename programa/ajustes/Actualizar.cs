using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace MacSuite
{
    class Novedad { public string version, sha256, notas, notasEn; public long tamano; }

    // Las actualizaciones salen de GitHub. Lo que se instala corre como administrador, así que solo vale
    // lo que lleve la firma de clave-publica.xml (la privada la tiene quien publica; ver publicar.py).
    static class Actualizar
    {
        const string Repo = "https://github.com/nchavezs/macos-suite", Instalador = "macOS-Suite-Instalar.exe";
        const string Mia = @"Software\macOS Suite";
        public static string Fuente;  // --fuente http://localhost:…/ : para probar antes de publicar
        public static readonly Version Actual = Assembly.GetExecutingAssembly().GetName().Version;
        public static string Texto => Actual.ToString(3);

        public static bool Automatico
        {
            get { using (var k = Registry.CurrentUser.OpenSubKey(Mia)) return !(k?.GetValue("BuscarActualizaciones") is int n) || n != 0; }
            set { using (var k = Registry.CurrentUser.CreateSubKey(Mia)) k.SetValue("BuscarActualizaciones", value ? 1 : 0); }
        }
        public static string Avisada
        {
            get { using (var k = Registry.CurrentUser.OpenSubKey(Mia)) return k?.GetValue("VersionAvisada") as string; }
            set { using (var k = Registry.CurrentUser.CreateSubKey(Mia)) k.SetValue("VersionAvisada", value); }
        }

        public static bool PonerFuente(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || !u.IsLoopback) return false;
            Fuente = u.AbsoluteUri.TrimEnd('/') + "/";
            return true;
        }

        static HttpWebResponse Pedir(string url)
        {
            var p = (HttpWebRequest)WebRequest.Create(url);
            p.UserAgent = "macOS-Suite"; p.Timeout = 15000; p.ReadWriteTimeout = 30000;
            p.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            return (HttpWebResponse)p.GetResponse();
        }
        static byte[] Bajar(string url, int tope)
        {
            using (var r = Pedir(url)) using (var s = r.GetResponseStream()) using (var m = new MemoryStream())
            {
                var b = new byte[8192];
                for (int n; (n = s.Read(b, 0, b.Length)) > 0;) { m.Write(b, 0, n); if (m.Length > tope) throw new InvalidDataException(); }
                return m.ToArray();
            }
        }

        static bool Firmado(byte[] datos, byte[] firma)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("clave-publica.xml")) using (var r = new StreamReader(s))
            using (var rsa = new RSACng())
            {
                rsa.FromXmlString(r.ReadToEnd());
                return rsa.VerifyData(datos, firma, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            }
        }

        // La versión nueva, o null si ya está la última. Sin nada publicado todavía, también null.
        public static Novedad Buscar()
        {
            var de = Fuente ?? Repo + "/releases/latest/download/";
            byte[] datos, firma;
            try { datos = Bajar(de + "actualizacion.json", 65536); firma = Bajar(de + "actualizacion.json.firma", 4096); }
            catch (WebException e) when ((e.Response as HttpWebResponse)?.StatusCode == HttpStatusCode.NotFound) { return null; }
            if (!Firmado(datos, firma)) throw new InvalidDataException(NoEsMia);
            var n = new JavaScriptSerializer().Deserialize<Novedad>(Encoding.UTF8.GetString(datos));
            return new Version(n.version + ".0") > Actual ? n : null;
        }
        static string NoEsMia => Tema.T("La actualización no lleva la firma correcta, así que no se instala.", "The update isn't signed correctly, so it won't be installed.");

        // La baja, comprueba que es la firmada y abre su instalador (Windows pide permiso).
        public static void Instalar(Novedad n, Action<double> avance)
        {
            var carpeta = Path.Combine(Path.GetTempPath(), "macOS-Suite-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(carpeta);
            var archivo = Path.Combine(carpeta, Instalador);
            try
            {
                using (var r = Pedir((Fuente ?? Repo + "/releases/download/v" + n.version + "/") + Instalador)) using (var s = r.GetResponseStream())
                using (var f = File.Create(archivo))
                {
                    var b = new byte[81920]; long van = 0;
                    for (int c; (c = s.Read(b, 0, b.Length)) > 0;)
                    {
                        f.Write(b, 0, c); van += c;
                        if (van > n.tamano) throw new InvalidDataException(NoEsMia);
                        avance((double)van / n.tamano);
                    }
                }
                // Abierto hasta que arranque: así nadie lo cambia después de comprobarlo.
                using (var f = new FileStream(archivo, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    using (var sha = SHA256.Create())
                        if (!string.Equals(BitConverter.ToString(sha.ComputeHash(f)).Replace("-", ""), n.sha256, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException(NoEsMia);
                    Process.Start(new ProcessStartInfo(archivo, "--actualizar") { UseShellExecute = true, Verb = "runas" });
                }
            }
            catch
            {
                try { Directory.Delete(carpeta, true); } catch (IOException) { }
                throw;
            }
        }
    }
}
