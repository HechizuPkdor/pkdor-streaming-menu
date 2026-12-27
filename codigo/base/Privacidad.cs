// Protección de datos personales. Todo lo que se guarda en el registro o sale a internet pasa por aquí.
//
// AL PROGRAMAR: escribe en el registro solo con Log.Escribir y abre conexiones solo con Privacidad.Salida(url).
// codigo\seguridad\revisar.ps1 bloquea el commit si no se hace así.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;

namespace Pkdor
{
    public static class Privacidad
    {
        const RegexOptions Op = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        static Regex R(string p) { return new Regex(p, Op, TimeSpan.FromSeconds(1)); }

        // El orden importa: las direcciones con clave van antes que los correos, que se parecen.
        static readonly KeyValuePair<Regex, string>[] Reglas = new Dictionary<string, string>
        {
            { @"-----BEGIN [A-Z ]*PRIVATE KEY[\s\S]*?(-----END [A-Z ]*PRIVATE KEY-----|\z)", "<clave>" },
            { @"\b(gh[pousr]_|github_pat_|sk-|xox[abposr]-)[A-Za-z0-9_-]{10,}|\beyJ[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]+\.[A-Za-z0-9_-]*", "<clave>" },
            { @"\b(Basic|Bearer)\s+[A-Za-z0-9+/_.=-]{8,}", "$1 <clave>" },
            { @"(://)[^\s/:@]+:[^\s/@]+@", "$1<clave>@" },
            { @"((?:passw(?:or)?d|pwd|contraseña|clave|secret|token|api_?key|pin)[""']?\s*[:=]\s*)(""[^""]*""|'[^']*'|[^\s,;&}<]+)", "$1<clave>" },
            { @"([a-z]:[\\/]+(?:Users|Usuarios)[\\/]+)(?!(?:Public|Default|All Users)\b)[^\\/\s""'<>|:*?]+", "$1<usuario>" },
            { @"[a-z0-9._%+-]+@[a-z0-9-]+(\.[a-z0-9-]+)*\.[a-z]{2,}", "<correo>" },
            { @"\bS-1-5-21(-\d+)+", "<cuenta>" },
            { @"(?<![0-9a-f:-])([0-9a-f]{2}[:-]){5}[0-9a-f]{2}(?![0-9a-f:-])", "<mac>" },
            { @"(?<![0-9a-f:])(fe80|f[cd][0-9a-f]{2}|2[0-9a-f]{3}):(?=[0-9a-f:]*:)[0-9a-f:]{4,}(%\d+)?", "<ip>" },
            // Se dejan la dirección del propio PC y los números de versión.
            { @"(?<![\d.]|Version=)(?!127\.|0\.0\.0\.0)(?!\d+\.\d+\.0\.0(?!\d))(25[0-5]|2[0-4]\d|1?\d?\d)(\.(25[0-5]|2[0-4]\d|1?\d?\d)){3}(?![\d.])", "<ip>" }
        }.Select(x => new KeyValuePair<Regex, string>(R(x.Key), x.Value)).ToArray();

        [DllImport("secur32.dll", CharSet = CharSet.Unicode)] static extern bool GetUserNameExW(int f, StringBuilder s, ref uint n);
        static string NombreCompleto() { try { uint n = 256; var s = new StringBuilder(256); return GetUserNameExW(3, s, ref n) ? s.ToString() : ""; } catch { return ""; } }

        static KeyValuePair<Regex, string>[] propios;
        // Nombres de este PC y de su usuario.
        static KeyValuePair<Regex, string>[] Propios
        {
            get
            {
                return propios ?? (propios = Nombres(new[] { NombreCompleto(), Path.GetFileName(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)), Environment.UserName }, Environment.MachineName));
            }
        }
        public static KeyValuePair<Regex, string>[] Nombres(IEnumerable<string> usuario, string pc)
        {
            Func<string, string, KeyValuePair<Regex, string>> f = (n, por) => new KeyValuePair<Regex, string>(R(@"(?<![\p{L}\d])" + Regex.Escape(n) + @"(?![\p{L}\d])"), por);
            return usuario.Where(x => !string.IsNullOrEmpty(x) && x.Length > 2).Distinct().OrderByDescending(x => x.Length).Select(x => f(x, "<usuario>")).Concat(pc != null && pc.Length > 2 ? new[] { f(pc, "<pc>") } : new KeyValuePair<Regex, string>[0]).ToArray();
        }

        // Quita del texto lo que identifica a una persona, a su PC o a su red. Si algo falla, no se guarda nada.
        public static string Limpiar(string t) { return Limpiar(t, null); }
        public static string Limpiar(string t, KeyValuePair<Regex, string>[] nombres)
        {
            if (string.IsNullOrEmpty(t)) return "";
            try { foreach (var r in (nombres ?? Propios).Concat(Reglas)) t = r.Key.Replace(t, r.Value); return t; }
            catch { return "(texto omitido por privacidad)"; }
        }

        // Únicos sitios con los que habla la aplicación. Tampoco deja salir datos personales dentro de la dirección.
        static readonly string[] Sitios = { "127.0.0.1", "localhost", "api.github.com", "github.com" };
        public static bool Permitido(Uri u)
        {
            string h = u.Host.ToLowerInvariant(); return u.Scheme == "https" && u.UserInfo == "" && (Sitios.Contains(h) || h.EndsWith(".githubusercontent.com"));
        }
        public static string Salida(string url)
        {
            Uri u; if (!Uri.TryCreate(url, UriKind.Absolute, out u) || !Permitido(u)) throw new Exception("Conexión bloqueada: la aplicación solo habla con GitHub y con el Sunshine de este PC.");
            // El nombre del proyecto no cuenta, aunque alguien se llame igual en Windows.
            string t = Regex.Replace(Uri.UnescapeDataString(url), "hechizupkdor|pkdor-streaming-menu", "", Op); if (!u.IsLoopback && Limpiar(t) != t) throw new Exception("Conexión bloqueada: la dirección contiene datos personales.");
            return url;
        }

        [DllImport("wtsapi32.dll", CharSet = CharSet.Unicode)] static extern bool WTSQuerySessionInformationW(IntPtr s, int id, int q, out IntPtr p, out uint n);
        [DllImport("wtsapi32.dll")] static extern void WTSFreeMemory(IntPtr p);
        static string DeSesion(int q) { IntPtr p; uint n; if (!WTSQuerySessionInformationW(IntPtr.Zero, -1, q, out p, out n)) return ""; try { return Marshal.PtrToStringUni(p) ?? ""; } finally { WTSFreeMemory(p); } }

        // La carpeta "datos" solo la abren el usuario de esta sesión, los administradores y Windows.
        public static bool Protegida(string dir) { return Directory.GetAccessControl(dir, AccessControlSections.Access).AreAccessRulesProtected; }
        public static void Proteger(string dir)
        {
            if (!Directory.Exists(dir) || Protegida(dir)) return;
            var quien = new HashSet<IdentityReference> { new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), WindowsIdentity.GetCurrent().User };
            // Si se abrió con la clave de otro administrador, quien tiene la sesión también necesita leerla: su Sunshine abre los juegos.
            string s = DeSesion(5), d = DeSesion(7); if (s != "") quien.Add(new NTAccount(d, s).Translate(typeof(SecurityIdentifier)));
            var acl = new DirectorySecurity(); acl.SetAccessRuleProtection(true, false);
            foreach (var q in quien) acl.AddAccessRule(new FileSystemAccessRule(q, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            Directory.SetAccessControl(dir, acl);
        }

        // Limpia también lo que escribieron en el registro las versiones anteriores.
        public static void LimpiarArchivo(string f)
        {
            if (!File.Exists(f)) return;
            using (var s = new FileStream(f, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                string t = new StreamReader(s, Encoding.UTF8).ReadToEnd(), n = string.Join("\n", t.Split('\n').Select(x => Limpiar(x))); if (n == t) return;
                var b = new UTF8Encoding(false).GetBytes(n); s.SetLength(0); s.Write(b, 0, b.Length);
            }
        }

    }
}
