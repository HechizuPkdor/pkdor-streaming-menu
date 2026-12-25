// Busca juegos y tiendas instalados. Solo lee: registro de Windows y archivos de cada tienda.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Xml;
using Microsoft.Win32;

namespace Pkdor
{
    // Lo que se guarda en datos\juegos.json. "Pkdor Lanzador.exe" lee estos mismos campos.
    public class Juego
    {
        public string id, nombre, tienda, abrir, argumentos = "", carpeta = "", imagen = "", alCerrar = "";
        public bool vertical, propio;
        public List<string> vigilar = new List<string>();      // carpetas cuyos programas cuentan como "el juego"
        public List<string> ejecutables = new List<string>();  // nombres, para cuando Windows no deja ver la ruta
        public string paquete = "";                            // identidad del paquete de Xbox
    }

    public static class Deteccion
    {
        public const string Tiendas = "Tiendas";

        public static List<Juego> Todo()
        {
            var r = new List<Juego>();
            foreach (var f in new Func<IEnumerable<Juego>>[] { Lanzadores, Steam, Xbox, Gog, Epic, Ubisoft, Riot })
                try { r.AddRange(f().ToList()); } catch (Exception e) { Log.Escribir("Detección " + f.Method.Name + ": " + e.Message); }
            return r.GroupBy(j => j.id).Select(g => g.First()).ToList();
        }

        static string Reg(string clave, string valor)
        {
            foreach (var vista in new[] { RegistryView.Registry64, RegistryView.Registry32 })
                using (var b = RegistryKey.OpenBaseKey(clave.StartsWith("HKCU") ? RegistryHive.CurrentUser : RegistryHive.LocalMachine, vista))
                using (var k = b.OpenSubKey(clave.Substring(5)))
                { var v = k == null ? null : k.GetValue(valor) as string; if (!string.IsNullOrEmpty(v)) return v; }
            return null;
        }
        static IEnumerable<RegistryKey> Sub(string clave)
        {
            using (var b = RegistryKey.OpenBaseKey(clave.StartsWith("HKCU") ? RegistryHive.CurrentUser : RegistryHive.LocalMachine, RegistryView.Registry32))
            using (var k = b.OpenSubKey(clave.Substring(5)))
                if (k != null) foreach (var n in k.GetSubKeyNames()) using (var s = k.OpenSubKey(n)) if (s != null) yield return s;
        }
        static string Ult(RegistryKey k) { return k.Name.Substring(k.Name.LastIndexOf('\\') + 1); }

        static string RutaSteam() { var p = Reg(@"HKCU\Software\Valve\Steam", "SteamPath"); return p == null ? null : Path.GetFullPath(p.Replace('/', '\\')); }

        // ---- Tiendas y lanzadores
        static IEnumerable<Juego> Lanzadores()
        {
            var l = new List<Juego>();
            Action<string, string, string, string, string> mas = (id, nombre, exe, abrir, arg) =>
            {
                if (exe != null && !File.Exists(exe)) return;
                l.Add(new Juego { id = "tienda:" + id, nombre = nombre, tienda = Tiendas, abrir = abrir ?? exe, argumentos = arg ?? "", imagen = exe ?? abrir, carpeta = exe == null ? "" : Path.GetDirectoryName(exe) });
            };
            string st = RutaSteam();
            if (st != null) { mas("steam", "Steam Big Picture", Path.Combine(st, "steam.exe"), "steam://open/bigpicture", null); if (l.Count > 0) l[0].alCerrar = "steam://close/bigpicture"; }
            if (Paquetes().Any(p => p.Key.StartsWith("Microsoft.GamingApp_"))) mas("xbox", "Xbox", null, @"shell:AppsFolder\Microsoft.GamingApp_8wekyb3d8bbwe!Microsoft.Xbox.App", null);
            string g = Reg(@"HKLM\SOFTWARE\GOG.com\GalaxyClient\paths", "client"); if (g != null) mas("gog", "GOG Galaxy", Path.Combine(g, "GalaxyClient.exe"), null, null);
            string ep = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Epic Games\Launcher\Portal\Binaries\Win64\EpicGamesLauncher.exe"); mas("epic", "Epic Games", ep, null, null);
            string ea = Reg(@"HKLM\SOFTWARE\Electronic Arts\EA Desktop", "LauncherAppPath"); if (ea != null) mas("ea", "EA app", ea, null, null);
            string u = Reg(@"HKLM\SOFTWARE\Ubisoft\Launcher", "InstallDir"); if (u != null) mas("ubisoft", "Ubisoft Connect", Path.Combine(u, "UbisoftConnect.exe"), null, null);
            string ro = Reg(@"HKLM\SOFTWARE\Rockstar Games\Launcher", "InstallFolder"); if (ro != null) mas("rockstar", "Rockstar Games", Path.Combine(ro, "Launcher.exe"), null, null);
            string ri = ClienteRiot(); if (ri != null) mas("riot", "Riot Client", ri, null, null);
            mas("battlenet", "Battle.net", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Battle.net\Battle.net Launcher.exe"), null, null);
            return l;
        }

        // ---- Steam
        static readonly HashSet<string> NoJuegos = new HashSet<string> { "228980", "388080", "431960", "993090", "1070560", "1391110", "1493710", "1628350", "2180100", "250820" };
        static string Vdf(string t, string k) { var m = Regex.Match(t, "\"" + k + "\"\\s+\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.IgnoreCase); return m.Success ? Regex.Replace(m.Groups[1].Value, @"\\(.)", "$1") : null; }

        static IEnumerable<Juego> Steam()
        {
            string st = RutaSteam(); if (st == null) yield break;
            string bib = Path.Combine(st, @"steamapps\libraryfolders.vdf"); if (!File.Exists(bib)) yield break;
            var rutas = Regex.Matches(File.ReadAllText(bib), "\"path\"\\s+\"([^\"]+)\"").Cast<Match>().Select(m => m.Groups[1].Value.Replace(@"\\", @"\")).Distinct(StringComparer.OrdinalIgnoreCase);
            foreach (var r in rutas)
            {
                string sa = Path.Combine(r, "steamapps"); if (!Directory.Exists(sa)) continue;
                foreach (var f in Directory.GetFiles(sa, "appmanifest_*.acf"))
                {
                    string t = File.ReadAllText(f), id = Vdf(t, "appid"), dir = Vdf(t, "installdir"), nombre = Vdf(t, "name"); int estado;
                    if (id == null || dir == null || nombre == null || NoJuegos.Contains(id) || nombre.StartsWith("Proton ") || nombre.StartsWith("Steam Linux Runtime")) continue;
                    if (int.TryParse(Vdf(t, "StateFlags"), out estado) && (estado & 4) == 0) continue; // sin terminar de instalar
                    string ruta = Path.Combine(sa, "common", dir); if (!Directory.Exists(ruta)) continue;
                    var j = new Juego { id = "steam:" + id, nombre = nombre, tienda = "Steam", abrir = "steam://rungameid/" + id, vigilar = { ruta } };
                    string im = CaratulaSteam(Path.Combine(st, @"appcache\librarycache", id));
                    if (im != null) { j.imagen = im; j.vertical = true; }
                    yield return j;
                }
            }
        }
        static string CaratulaSteam(string dir)
        {
            if (!Directory.Exists(dir)) return null;
            var fs = Directory.GetFiles(dir, "library_*.jpg", SearchOption.AllDirectories);
            return fs.FirstOrDefault(f => f.EndsWith("library_600x900.jpg")) ?? fs.FirstOrDefault(f => f.EndsWith("library_capsule.jpg")) ?? fs.FirstOrDefault(f => Path.GetFileName(f).StartsWith("library_capsule"));
        }

        // ---- Xbox / Microsoft Store: paquetes del usuario que traen configuración de juego
        static List<KeyValuePair<string, string>> Paquetes()
        {
            var r = new List<KeyValuePair<string, string>>();
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages"))
                if (k != null) foreach (var n in k.GetSubKeyNames()) using (var s = k.OpenSubKey(n)) { var p = s.GetValue("PackageRootFolder") as string; if (p != null) r.Add(new KeyValuePair<string, string>(n, p)); }
            return r;
        }

        static IEnumerable<Juego> Xbox()
        {
            // Carpetas reales de instalación (XboxGames y similares), por identidad del paquete.
            var reales = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var d in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady))
            {
                string gr = Path.Combine(d.Name, ".GamingRoot"); if (!File.Exists(gr)) continue;
                var b = File.ReadAllBytes(gr); if (b.Length < 10) continue;
                string raiz = Path.Combine(d.Name, Encoding.Unicode.GetString(b, 8, b.Length - 8).Split('\0')[0]); if (!Directory.Exists(raiz)) continue;
                foreach (var g in Directory.GetDirectories(raiz))
                    try
                    {
                        string c = Path.Combine(g, @"Content\MicrosoftGame.config"); if (!File.Exists(c)) continue;
                        var x = new XmlDocument(); x.Load(c); var id = x.SelectSingleNode("//*[local-name()='Identity']/@Name"); if (id != null) reales[id.Value] = Path.Combine(g, "Content");
                    }
                    catch (Exception e) { Log.Escribir("Xbox " + g + ": " + e.Message); }
            }
            foreach (var p in Paquetes())
            {
                Juego j = null;
                try
                {
                    string cfg = Path.Combine(p.Value, "MicrosoftGame.config"), man = Path.Combine(p.Value, "AppxManifest.xml");
                    if (!(File.Exists(cfg) || File.Exists(Path.Combine(p.Value, "xboxservices.config"))) || !File.Exists(man)) continue;
                    var m = new XmlDocument(); m.Load(man);
                    string nombre = m.SelectSingleNode("//*[local-name()='Properties']/*[local-name()='DisplayName']").InnerText, app = m.SelectSingleNode("//*[local-name()='Application']/@Id").Value;
                    string idn = p.Key.Substring(0, p.Key.IndexOf('_')), pub = p.Key.Substring(p.Key.LastIndexOf('_') + 1), dir; if (!reales.TryGetValue(idn, out dir)) dir = p.Value;
                    j = new Juego { id = "xbox:" + idn, nombre = nombre, tienda = "Xbox", abrir = @"shell:AppsFolder\" + idn + "_" + pub + "!" + app, paquete = idn, vigilar = { dir } };
                    if (File.Exists(cfg))
                    {
                        var x = new XmlDocument(); x.Load(cfg);
                        foreach (XmlNode e in x.SelectNodes("//*[local-name()='Executable']/@Name")) j.ejecutables.Add(Path.GetFileName(e.Value.Replace('/', '\\')));
                        var dn = x.SelectSingleNode("//*[local-name()='ShellVisuals']/@DefaultDisplayName"); if (nombre.StartsWith("ms-resource") && dn != null) j.nombre = dn.Value;
                        foreach (var a in new[] { "Square480x480Logo", "Square150x150Logo", "StoreLogo" })
                        {
                            var n = x.SelectSingleNode("//*[local-name()='ShellVisuals']/@" + a); if (n == null) continue;
                            string f = Path.Combine(dir, n.Value); if (File.Exists(f)) { j.imagen = f; break; }
                        }
                    }
                    if (j.nombre.StartsWith("ms-resource")) j.nombre = idn.Substring(idn.IndexOf('.') + 1);
                    if (j.imagen == "") j.imagen = j.abrir;
                    // El launcher de Minecraft abre el juego desde otra carpeta: no se puede saber cuándo termina.
                    if (idn == "Microsoft.4297127D64EC6" || idn == "Microsoft.MinecraftJavaEdition") { j.vigilar.Clear(); j.ejecutables.Clear(); j.paquete = ""; }
                }
                catch (Exception e) { Log.Escribir("Xbox " + p.Key + ": " + e.Message); continue; }
                yield return j;
            }
        }

        // ---- GOG, Epic, Ubisoft y Riot
        static IEnumerable<Juego> Gog()
        {
            foreach (var k in Sub(@"HKLM\SOFTWARE\GOG.com\Games"))
            {
                string exe = k.GetValue("exe") as string, dir = k.GetValue("path") as string, dep = k.GetValue("dependsOn") as string;
                if (!string.IsNullOrEmpty(dep) || string.IsNullOrEmpty(exe) || !File.Exists(exe)) continue; // las expansiones no se lanzan solas
                yield return new Juego { id = "gog:" + Ult(k), nombre = k.GetValue("gameName") as string, tienda = "GOG", abrir = exe, argumentos = k.GetValue("launchParam") as string ?? "", carpeta = k.GetValue("workingDir") as string ?? dir, imagen = exe, vigilar = { dir } };
            }
        }
        static IEnumerable<Juego> Epic()
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data\Manifests"); if (!Directory.Exists(dir)) yield break;
            foreach (var f in Directory.GetFiles(dir, "*.item"))
            {
                var d = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(File.ReadAllText(f)) as Dictionary<string, object>; if (d == null) continue;
                Func<string, string> s = n => { object v; return d.TryGetValue(n, out v) ? v + "" : ""; };
                string app = s("AppName"), ruta = s("InstallLocation"); if (app == "" || !Directory.Exists(ruta) || s("LaunchExecutable") == "" || (s("MainGameAppName") != "" && s("MainGameAppName") != app)) continue;
                yield return new Juego { id = "epic:" + app, nombre = s("DisplayName"), tienda = "Epic Games", abrir = "com.epicgames.launcher://apps/" + Uri.EscapeDataString(app) + "?action=launch&silent=true", imagen = Path.Combine(ruta, s("LaunchExecutable")), vigilar = { ruta } };
            }
        }
        static IEnumerable<Juego> Ubisoft()
        {
            foreach (var k in Sub(@"HKLM\SOFTWARE\Ubisoft\Launcher\Installs"))
            {
                string dir = (k.GetValue("InstallDir") as string ?? "").Replace('/', '\\').TrimEnd('\\'); if (dir == "" || !Directory.Exists(dir)) continue;
                yield return new Juego { id = "ubisoft:" + Ult(k), nombre = Path.GetFileName(dir), tienda = "Ubisoft", abrir = "uplay://launch/" + Ult(k) + "/0", imagen = MayorExe(dir), vigilar = { dir } };
            }
        }
        static string MayorExe(string dir) { return Directory.GetFiles(dir, "*.exe").OrderByDescending(f => new FileInfo(f).Length).FirstOrDefault() ?? ""; }

        static string ClienteRiot()
        {
            string f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Riot Games\RiotClientInstalls.json"); if (!File.Exists(f)) return null;
            var m = Regex.Match(File.ReadAllText(f), "\"rc_default\"\\s*:\\s*\"([^\"]+)\""); if (!m.Success) return null;
            string exe = m.Groups[1].Value.Replace('/', '\\'); return File.Exists(exe) ? exe : null;
        }
        static IEnumerable<Juego> Riot()
        {
            string cl = ClienteRiot(); if (cl == null) yield break;
            string meta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Riot Games\Metadata");
            foreach (var q in new[] { new[] { "valorant", "VALORANT", "VALORANT.exe" }, new[] { "league_of_legends", "League of Legends", "LeagueClient.exe" } })
            {
                string y = Path.Combine(meta, q[0] + ".live", q[0] + ".live.product_settings.yaml"); if (!File.Exists(y)) continue;
                var m = Regex.Match(File.ReadAllText(y), "product_install_full_path:\\s*\"([^\"]+)\""); if (!m.Success) continue;
                string dir = m.Groups[1].Value.Replace('/', '\\'); if (!File.Exists(Path.Combine(dir, q[2]))) continue;
                string ico = Path.Combine(meta, q[0] + ".live", q[0] + ".live.ico");
                yield return new Juego { id = "riot:" + q[0], nombre = q[1], tienda = "Riot Games", abrir = cl, argumentos = "--launch-product=" + q[0] + " --launch-patchline=live", carpeta = Path.GetDirectoryName(cl), imagen = File.Exists(ico) ? ico : Path.Combine(dir, q[2]), vigilar = { dir } };
            }
        }
    }
}
