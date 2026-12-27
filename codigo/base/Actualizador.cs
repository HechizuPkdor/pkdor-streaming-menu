// Busca versiones nuevas en GitHub y las instala.
// Consulta primero de forma pública; si el repositorio es privado, usa la sesión de GitHub CLI si existe.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace Pkdor
{
    public class Lanzamiento { public Version Version; public string Etiqueta, Notas, Archivo, Url, Sha256; public bool Prueba; }

    public static class Actualizador
    {
        const string Repo = "HechizuPkdor/pkdor-streaming-menu", Gh = @"C:\Program Files\GitHub CLI\gh.exe";
        static readonly string[] Programas = { "Pkdor Streaming Menu.exe", "Pkdor Lanzador.exe" };
        public static Version Actual { get { var v = Assembly.GetExecutingAssembly().GetName().Version; return new Version(v.Major, v.Minor, v.Build); } }

        public static string Texto(Version v) { return v.Build > 0 ? v.ToString(3) : v.ToString(2); }

        // Devuelve la versión más alta superior a la instalada, o null.
        public static Lanzamiento Buscar(bool pruebas)
        {
            string json;
            try { json = Encoding.UTF8.GetString(Bajar("https://api.github.com/repos/" + Repo + "/releases?per_page=20")); }
            catch (WebException e)
            {
                var r = e.Response as HttpWebResponse;
                if (r == null) throw new Exception("No hay conexión con GitHub.");
                if (!File.Exists(Gh)) throw new Exception(r.StatusCode == HttpStatusCode.NotFound ? "No tienes acceso a las versiones: el repositorio es privado." : "GitHub no respondió bien. Prueba más tarde.");
                json = EjecutarGh("api \"repos/" + Repo + "/releases?per_page=20\"");
            }
            return Elegir(json, Actual, pruebas);
        }

        public static Lanzamiento Elegir(string json, Version actual, bool pruebas)
        {
            var l = new List<Lanzamiento>();
            foreach (var o in ((IEnumerable)new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(json)).OfType<Dictionary<string, object>>())
            {
                Version v; string et = o["tag_name"] + ""; if ((bool)o["draft"] || !Version.TryParse(et.TrimStart('v'), out v)) continue; v = new Version(v.Major, v.Minor, Math.Max(0, v.Build));
                bool pre = (bool)o["prerelease"]; if (pre && !pruebas) continue;
                foreach (var a in ((IEnumerable)o["assets"]).OfType<Dictionary<string, object>>())
                {
                    object d; string n = a["name"] + "", h = a.TryGetValue("digest", out d) ? d + "" : ""; if (!n.EndsWith(".zip") || !h.StartsWith("sha256:")) continue;
                    l.Add(new Lanzamiento { Version = v, Etiqueta = et, Notas = (o["body"] + "").Replace("\r", "").Replace("**", "").Replace("`", ""), Archivo = n, Url = a["browser_download_url"] + "", Sha256 = h.Substring(7), Prueba = pre }); break;
                }
            }
            return l.Where(x => x.Version > actual).OrderByDescending(x => x.Version).FirstOrDefault();
        }

        static byte[] Bajar(string url)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var p = (HttpWebRequest)WebRequest.Create(Privacidad.Salida(url)); p.UserAgent = "Pkdor-Streaming-Menu"; p.Timeout = 15000; p.ReadWriteTimeout = 60000;
            using (var r = p.GetResponse()) using (var s = r.GetResponseStream()) using (var m = new MemoryStream()) { Privacidad.Salida(r.ResponseUri.GetLeftPart(UriPartial.Authority)); s.CopyTo(m); return m.ToArray(); }
        }

        static string EjecutarGh(string args)
        {
            using (var p = Process.Start(new ProcessStartInfo(Gh, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8 }))
            {
                var err = p.StandardError.ReadToEndAsync(); string s = p.StandardOutput.ReadToEnd(); p.WaitForExit();
                if (p.ExitCode != 0) { Log.Escribir("gh: " + err.Result); throw new Exception("No se pudo consultar GitHub con tu sesión. Comprueba que sigue iniciada."); }
                return s;
            }
        }

        // Descarga, comprueba la huella y sustituye los programas. La versión anterior queda en datos\version-anterior.
        public static void Instalar(Lanzamiento l)
        {
            string tmp = Path.Combine(Rutas.Datos, "actualizacion"); if (Directory.Exists(tmp)) Directory.Delete(tmp, true); Directory.CreateDirectory(tmp);
            try
            {
                string zip = Path.Combine(tmp, "nueva.zip");
                try { File.WriteAllBytes(zip, Bajar(l.Url)); }
                catch (WebException)
                {
                    if (!File.Exists(Gh)) throw new Exception("No se pudo descargar la actualización.");
                    EjecutarGh("release download \"" + l.Etiqueta + "\" --repo " + Repo + " --pattern \"" + l.Archivo + "\" --dir \"" + tmp + "\""); zip = Path.Combine(tmp, l.Archivo);
                }
                if (!Huella(zip).Equals(l.Sha256, StringComparison.OrdinalIgnoreCase)) throw new Exception("La descarga no coincide con la publicada. No se ha instalado nada.");
                string ex = Path.Combine(tmp, "x"); ZipFile.ExtractToDirectory(zip, ex);
                Reemplazar(ex, Path.GetDirectoryName(Rutas.Exe), Path.Combine(Rutas.Datos, "version-anterior")); Log.Escribir("Actualizado a " + l.Version);
            }
            finally { try { Directory.Delete(tmp, true); } catch { } }
        }

        public static string Huella(string f) { using (var s = SHA256.Create()) using (var a = File.OpenRead(f)) return BitConverter.ToString(s.ComputeHash(a)).Replace("-", ""); }

        // Windows permite mover un programa en ejecución: así se cambia sin cerrar nada, ni una sesión en curso.
        public static void Reemplazar(string origen, string destino, string anterior)
        {
            string exe = Directory.GetFiles(origen, Programas[0], SearchOption.AllDirectories).FirstOrDefault(); if (exe == null) throw new Exception("El paquete no contiene el programa.");
            string raiz = Path.GetDirectoryName(exe); if (!File.Exists(Path.Combine(raiz, Programas[1]))) throw new Exception("El paquete está incompleto.");
            anterior = Path.Combine(anterior, DateTime.Now.ToString("yyyyMMdd-HHmmss")); Directory.CreateDirectory(anterior);
            var movidos = new List<string>(); var puestos = new List<string>();
            try
            {
                foreach (var f in Directory.GetFiles(raiz, "*", SearchOption.AllDirectories))
                {
                    string rel = f.Substring(raiz.Length + 1), d = Path.Combine(destino, rel); if (rel.StartsWith("datos\\", StringComparison.OrdinalIgnoreCase)) continue;
                    if (File.Exists(d))
                    {
                        if (new FileInfo(d).Length == new FileInfo(f).Length && Huella(d) == Huella(f)) continue;
                        string g = Path.Combine(anterior, rel); Directory.CreateDirectory(Path.GetDirectoryName(g)); File.Move(d, g); movidos.Add(rel);
                    }
                    Directory.CreateDirectory(Path.GetDirectoryName(d)); puestos.Add(d); File.Copy(f, d);
                }
            }
            catch (Exception)
            {
                foreach (var p in puestos) try { File.Delete(p); } catch { }
                foreach (var m in movidos) File.Move(Path.Combine(anterior, m), Path.Combine(destino, m));
                throw;
            }
            // Solo se conserva la copia más reciente.
            foreach (var v in Directory.GetDirectories(Path.GetDirectoryName(anterior)).Where(v => v != anterior)) try { Directory.Delete(v, true); } catch { }
        }
    }
}
