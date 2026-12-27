// Habla con el panel local de Sunshine usando el mismo usuario y clave que su web.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Pkdor
{
    public class Dispositivo { public string Id, Nombre; public bool Activo; }
    public class Peticion { public string Id, Nombre, Direccion; }

    public class ApiSunshine
    {
        readonly string usuario, clave;
        // Las pruebas lo sustituyen para no necesitar un Sunshine real.
        public Func<string, string, string, string> Transporte;
        public ApiSunshine(string u, string c) { usuario = u; clave = c; Transporte = Enviar; }

        static string Opcion(string n)
        {
            var m = Regex.Match(File.ReadAllText(Rutas.SunshineConf), @"^[ \t]*" + n + @"[ \t]*=[ \t]*(.+?)[ \t\r]*$", RegexOptions.Multiline); return m.Success ? m.Groups[1].Value : null;
        }
        static int Puerto { get { int p; return (int.TryParse(Opcion("port"), out p) ? p : 47989) + 1; } }
        public static string Web { get { return "https://localhost:" + Puerto; } }

        // La clave solo se envía si quien responde tiene el certificado de este Sunshine.
        static bool Autentico(X509Certificate c)
        {
            string f = Opcion("cert"); f = f == null ? @"credentials\cacert.pem" : f.Replace('/', '\\'); if (!Path.IsPathRooted(f)) f = Path.Combine(Path.GetDirectoryName(Rutas.SunshineConf), f);
            var b = Regex.Match(File.ReadAllText(f), "-----BEGIN CERTIFICATE-----(.+?)-----END CERTIFICATE-----", RegexOptions.Singleline);
            return c != null && b.Success && Convert.FromBase64String(b.Groups[1].Value).SequenceEqual(c.GetRawCertData());
        }

        string Enviar(string metodo, string ruta, string cuerpo)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; bool falso = false;
            var p = (HttpWebRequest)WebRequest.Create(Privacidad.Salida("https://127.0.0.1:" + Puerto + ruta)); p.Method = metodo; p.Proxy = null; p.Timeout = p.ReadWriteTimeout = 30000; p.AllowAutoRedirect = false; p.KeepAlive = false;
            p.ServerCertificateValidationCallback = (s, c, ch, e) => { bool ok = false; try { ok = Autentico(c); } catch (Exception x) { Log.Escribir("Certificado de Sunshine: " + x.Message); } falso = !ok; return ok; };
            p.Headers[HttpRequestHeader.Authorization] = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes(usuario + ":" + clave));
            try
            {
                if (cuerpo != null) { var b = Encoding.UTF8.GetBytes(cuerpo); p.ContentType = "application/json"; p.ContentLength = b.Length; using (var s = p.GetRequestStream()) s.Write(b, 0, b.Length); }
                using (var r = (HttpWebResponse)p.GetResponse()) using (var s = new StreamReader(r.GetResponseStream(), Encoding.UTF8))
                {
                    if ((int)r.StatusCode >= 300) throw new Exception("Sunshine aún no tiene usuario y clave. Créalos una vez en " + Web + ".");
                    return s.ReadToEnd();
                }
            }
            catch (WebException e)
            {
                if (falso) throw new Exception("Lo que responde en el puerto de Sunshine no tiene su certificado. No se envió tu clave.");
                var r = e.Response as HttpWebResponse; if (r == null) throw new Exception("Sunshine no responde. Comprueba que está en marcha.");
                if (r.StatusCode == HttpStatusCode.Unauthorized) throw new UnauthorizedAccessException("El usuario o la clave no son correctos.");
                using (var s = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) Log.Escribir("Sunshine " + ruta + " " + (int)r.StatusCode + ": " + s.ReadToEnd());
                throw new Exception("Sunshine rechazó la operación.");
            }
        }

        static JavaScriptSerializer J() { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }; }
        Dictionary<string, object> Pedir(string m, string r, object c) { return (Dictionary<string, object>)J().DeserializeObject(Transporte(m, r, c == null ? null : J().Serialize(c))); }
        static bool Si(Dictionary<string, object> d) { object v; return d.TryGetValue("status", out v) && v is bool && (bool)v; }
        static IEnumerable<Dictionary<string, object>> Lista(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v is IEnumerable ? ((IEnumerable)v).OfType<Dictionary<string, object>>() : new Dictionary<string, object>[0]; }
        static string T(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) ? v + "" : ""; }

        public List<Dispositivo> Dispositivos() { return Lista(Pedir("GET", "/api/clients/list", null), "named_certs").Select(d => new Dispositivo { Id = T(d, "uuid"), Nombre = T(d, "name"), Activo = !d.ContainsKey("enabled") || (d["enabled"] is bool && (bool)d["enabled"]) }).OrderBy(d => d.Nombre).ToList(); }
        public List<Peticion> Peticiones() { return Lista(Pedir("GET", "/api/pin", null), "pairings").Select(d => new Peticion { Id = T(d, "id"), Nombre = T(d, "name"), Direccion = T(d, "address") }).ToList(); }
        public void Emparejar(string id, string pin, string nombre) { if (!Si(Pedir("POST", "/api/pin", new Dictionary<string, object> { { "pairing_id", id }, { "pin", pin }, { "name", nombre } }))) throw new Exception("No se pudo emparejar. Revisa el PIN y vuelve a intentarlo desde Moonlight."); }
        public void Quitar(string id) { if (!Si(Pedir("POST", "/api/clients/unpair", new Dictionary<string, object> { { "uuid", id } }))) throw new Exception("Sunshine no encontró ese dispositivo."); }
        public void Permitir(string id, bool si) { if (!Si(Pedir("POST", "/api/clients/update", new Dictionary<string, object> { { "uuid", id }, { "enabled", si } }))) throw new Exception("Sunshine no encontró ese dispositivo."); }

        public Dictionary<string, string> Config()
        {
            var d = Pedir("GET", "/api/config", null); foreach (var k in new[] { "status", "platform", "version" }) d.Remove(k);
            return d.ToDictionary(k => k.Key, k => k.Value + "");
        }
        // Sunshine reemplaza el archivo entero: se envía todo lo que había más los cambios. Un valor null vuelve al predeterminado.
        public bool Guardar(Dictionary<string, string> cambios)
        {
            var c = Config(); bool alguno = false;
            foreach (var k in cambios)
            {
                string v; bool hay = c.TryGetValue(k.Key, out v); if (hay ? v == k.Value : k.Value == null) continue;
                alguno = true; if (k.Value == null) c.Remove(k.Key); else c[k.Key] = k.Value;
            }
            if (!alguno) return false;
            if (!Si(Pedir("POST", "/api/config", c))) throw new Exception("Sunshine no guardó los cambios.");
            return true;
        }

    }
}
