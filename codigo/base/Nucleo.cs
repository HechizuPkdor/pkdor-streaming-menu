// Lógica: ajustes, driver, pantallas y Sunshine.
using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Xml;

namespace Pkdor
{
    public static class Rutas
    {
        public static readonly string Exe = Process.GetCurrentProcess().MainModule.FileName;
        public static readonly string Datos = Path.Combine(Path.GetDirectoryName(Exe), "datos");
        public static readonly string Ajustes = Path.Combine(Datos, "ajustes.txt");
        public static readonly string Estado = Path.Combine(Datos, "monitores-guardados.bin");
        public static readonly string Registro = Path.Combine(Datos, "registro.log");
        public static readonly string Copias = Path.Combine(Datos, "copias-de-seguridad");
        public static readonly string Lanzador = Path.Combine(Path.GetDirectoryName(Exe), "Pkdor Lanzador.exe");
        public static readonly string Juegos = Path.Combine(Datos, "juegos.json");
        public static readonly string Caratulas = Path.Combine(Datos, "caratulas");
        public const string AppsJson = @"C:\Program Files\Sunshine\config\apps.json";
        public const string DriverXml = @"C:\VirtualDisplayDriver\vdd_settings.xml";
        public const string SunshineConf = @"C:\Program Files\Sunshine\config\sunshine.conf";

        // La primera vez, trae los ajustes de la versión anterior (PantallaVirtual) si está en la carpeta de al lado.
        public static void Migrar()
        {
            try
            {
                if (File.Exists(Ajustes)) return;
                string v = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(Exe)), @"PantallaVirtual\datos\ajustes.txt");
                if (!File.Exists(v)) return;
                Directory.CreateDirectory(Datos); File.Copy(v, Ajustes); Log.Escribir("Ajustes traídos de PantallaVirtual");
            }
            catch (Exception e) { Log.Escribir("No se pudieron traer los ajustes: " + e.Message); }
        }

        public static void Respaldar(string archivo)
        {
            if (!File.Exists(archivo)) return;
            Directory.CreateDirectory(Copias);
            string dest = Path.Combine(Copias, Path.GetFileName(archivo) + "." + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
            File.Copy(archivo, dest, true);
        }
    }

    public static class Log
    {
        static readonly object candado = new object();
        public static void Escribir(string t)
        {
            try
            {
                lock (candado)
                {
                    Directory.CreateDirectory(Rutas.Datos);
                    var f = new FileInfo(Rutas.Registro);
                    if (f.Exists && f.Length > 1000000) f.Delete();
                    File.AppendAllText(Rutas.Registro, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff ") + Privacidad.Limpiar(t) + "\r\n");
                }
            }
            catch { }
        }
    }

    public class Ajustes
    {
        public bool SoloVirtual = true;        // apagar los monitores físicos durante el streaming
        public bool SiempreLista = true;       // dejar la virtual conectada en espera
        public string Hdr = "auto";            // auto | si | no
        public int Ancho = 1920, Alto = 1080, Hz = 60;
        public bool HdrManual = false;
        public string ModoManual = "solo";     // solo | junto
        public bool BuscarAlAbrir = true;      // consultar GitHub al abrir la ventana
        public bool VersionesPrueba = false;
        public bool WindowsAuto = false;       // ajustes de Windows solo durante la transmisión
        public HashSet<string> WindowsSin = new HashSet<string>(); // los que no se aplican solos
        public bool MenuJuego = true;          // menú sobre el juego durante la transmisión
        public Boton MenuMando = Botones.PorDefecto;      // combinaciones que lo abren
        public int[] MenuTeclas = Teclas.PorDefecto;
        public bool MenuPausa = true;          // detener el juego mientras el menú está abierto
        public int SuspenderTras = 0;          // minutos tras terminar la transmisión; 0 = nunca

        // La ventana comparte una sola copia para que un módulo no borre los ajustes de otro.
        static Ajustes comun; public static Ajustes Comun { get { return comun ?? (comun = Leer()); } }

        public static Ajustes Leer()
        {
            var a = new Ajustes();
            try
            {
                if (!File.Exists(Rutas.Ajustes)) return a;
                foreach (var l in File.ReadAllLines(Rutas.Ajustes))
                {
                    int i = l.IndexOf('='); if (i < 1) continue;
                    string k = l.Substring(0, i).Trim(), v = l.Substring(i + 1).Trim(); int n;
                    if (k == "solo_virtual") a.SoloVirtual = v == "1";
                    if (k == "siempre_lista") a.SiempreLista = v == "1";
                    if (k == "hdr" && (v == "auto" || v == "si" || v == "no")) a.Hdr = v;
                    if (k == "ancho" && int.TryParse(v, out n)) a.Ancho = n;
                    if (k == "alto" && int.TryParse(v, out n)) a.Alto = n;
                    if (k == "hz" && int.TryParse(v, out n)) a.Hz = n;
                    if (k == "hdr_manual") a.HdrManual = v == "1";
                    if (k == "buscar_al_abrir") a.BuscarAlAbrir = v == "1";
                    if (k == "versiones_prueba") a.VersionesPrueba = v == "1";
                    if (k == "windows_auto") a.WindowsAuto = v == "1";
                    if (k == "windows_sin") a.WindowsSin = new HashSet<string>(v.Split(',').Where(x => x != ""));
                    if (k == "modo_manual") a.ModoManual = v == "junto" ? "junto" : "solo";
                    if (k == "menu_juego") a.MenuJuego = v == "1";
                    if (k == "menu_mando") a.MenuMando = Botones.Leer(v);
                    if (k == "menu_teclas") a.MenuTeclas = Teclas.Leer(v) ?? Teclas.PorDefecto;
                    if (k == "menu_pausa") a.MenuPausa = v == "1";
                    if (k == "suspender_tras" && int.TryParse(v, out n) && n >= 0) a.SuspenderTras = n;
                }
            }
            catch (Exception e) { Log.Escribir("No se pudieron leer los ajustes: " + e.Message); }
            return a;
        }
        public void Guardar()
        {
            Directory.CreateDirectory(Rutas.Datos);
            File.WriteAllLines(Rutas.Ajustes, new[] {
                "solo_virtual=" + (SoloVirtual ? 1 : 0), "siempre_lista=" + (SiempreLista ? 1 : 0), "hdr=" + Hdr,
                "ancho=" + Ancho, "alto=" + Alto, "hz=" + Hz, "hdr_manual=" + (HdrManual ? 1 : 0), "modo_manual=" + ModoManual,
                "buscar_al_abrir=" + (BuscarAlAbrir ? 1 : 0), "versiones_prueba=" + (VersionesPrueba ? 1 : 0),
                "windows_auto=" + (WindowsAuto ? 1 : 0), "windows_sin=" + string.Join(",", WindowsSin),
                "menu_juego=" + (MenuJuego ? 1 : 0), "menu_mando=" + (int)MenuMando, "menu_teclas=" + Teclas.Escribir(MenuTeclas), "menu_pausa=" + (MenuPausa ? 1 : 0), "suspender_tras=" + SuspenderTras });
        }
    }

    // ------------------------------------------------------------------ Driver
    public static class Driver
    {
        static Guid claseDisplay = new Guid("4d36e968-e325-11ce-bfc1-08002be10318");
        public const string HwId = @"Root\MttVDD";
        const uint DIF_PROPERTYCHANGE = 0x12, DIF_REGISTERDEVICE = 0x19;
        public enum Situacion { NoInstalado, Desactivado, Activo, ConError }

        static SP_DEVINFO_DATA Nuevo() { return new SP_DEVINFO_DATA { cbSize = (uint)Marshal.SizeOf(typeof(SP_DEVINFO_DATA)) }; }

        // Ejecuta la acción sobre nuestro dispositivo. Devuelve false si no existe.
        static bool Con(Action<IntPtr, SP_DEVINFO_DATA> accion)
        {
            IntPtr h = Win.SetupDiGetClassDevsW(ref claseDisplay, null, IntPtr.Zero, 0);
            if (h == new IntPtr(-1)) throw new Win32Exception();
            try
            {
                var d = Nuevo();
                for (uint i = 0; Win.SetupDiEnumDeviceInfo(h, i, ref d); i++)
                {
                    var buf = new byte[1024]; uint t, r;
                    if (!Win.SetupDiGetDeviceRegistryPropertyW(h, ref d, 1, out t, buf, (uint)buf.Length, out r)) continue;
                    var ids = Encoding.Unicode.GetString(buf, 0, (int)r).Split('\0');
                    if (!ids.Any(x => x.Equals(HwId, StringComparison.OrdinalIgnoreCase))) continue;
                    accion(h, d);
                    return true;
                }
                return false;
            }
            finally { Win.SetupDiDestroyDeviceInfoList(h); }
        }

        public static string Instancia()
        {
            string id = null;
            Con((h, d) => { var s = new StringBuilder(260); uint r; if (Win.SetupDiGetDeviceInstanceIdW(h, ref d, s, 260, out r)) id = s.ToString(); });
            return id;
        }

        public static Situacion Ver()
        {
            var s = Situacion.NoInstalado;
            Con((h, d) =>
            {
                uint st, pr;
                if (Win.CM_Get_DevNode_Status(out st, out pr, d.devInst, 0) != 0) { s = Situacion.ConError; return; }
                if (pr == 22) s = Situacion.Desactivado;
                else if (pr != 0) { s = Situacion.ConError; }
                else s = (st & 8) != 0 ? Situacion.Activo : Situacion.ConError;
            });
            return s;
        }

        public static readonly string InfIncluido = Path.Combine(Path.GetDirectoryName(Rutas.Exe), "driver", "MttVDD.inf");

        public static bool EnWindows()
        {
            string almacen = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"DriverStore\FileRepository");
            return Directory.GetDirectories(almacen, "mttvdd.inf_amd64_*").Length > 0;
        }

        // Copia a Windows el driver que acompaña al programa. Windows comprueba la firma y puede pedir confirmación.
        static void Agregar()
        {
            if (!File.Exists(InfIncluido) && EnWindows()) return;
            if (!File.Exists(InfIncluido)) throw new Exception("Falta la carpeta \"driver\" junto al programa. Descomprime el .zip completo y vuelve a intentarlo.");
            Log.Escribir("Agregando el driver a Windows");
            if (!Win.SetupCopyOEMInfW(InfIncluido, null, 1, 0, IntPtr.Zero, 0, IntPtr.Zero, IntPtr.Zero) && !EnWindows())
                throw new Exception("Windows no aceptó el driver: " + new Win32Exception().Message);
        }

        // Crea el dispositivo virtual usando el driver firmado que ya está en el almacén de Windows.
        public static void Instalar()
        {
            if (Ver() != Situacion.NoInstalado) return;
            Agregar();
            Log.Escribir("Creando el dispositivo del driver");
            IntPtr h = Win.SetupDiCreateDeviceInfoList(ref claseDisplay, IntPtr.Zero);
            if (h == new IntPtr(-1)) throw new Win32Exception();
            try
            {
                var d = Nuevo();
                if (!Win.SetupDiCreateDeviceInfoW(h, "Display", ref claseDisplay, null, IntPtr.Zero, 1, ref d)) throw new Win32Exception();
                var id = Encoding.Unicode.GetBytes(HwId + "\0\0");
                if (!Win.SetupDiSetDeviceRegistryPropertyW(h, ref d, 1, id, (uint)id.Length)) throw new Win32Exception();
                if (!Win.SetupDiCallClassInstaller(DIF_REGISTERDEVICE, h, ref d)) throw new Win32Exception();
                bool reinicio;
                if (!Win.DiInstallDevice(IntPtr.Zero, h, ref d, IntPtr.Zero, 0, out reinicio))
                {
                    var ex = new Win32Exception(); bool x;
                    Win.DiUninstallDevice(IntPtr.Zero, h, ref d, 0, out x);
                    throw new Exception("Windows no pudo cargar el driver: " + ex.Message);
                }
                if (reinicio) Log.Escribir("Windows pide reiniciar para completar la instalación");
            }
            finally { Win.SetupDiDestroyDeviceInfoList(h); }
        }

        public static void Quitar()
        {
            Con((h, d) => { bool r; if (!Win.DiUninstallDevice(IntPtr.Zero, h, ref d, 0, out r)) throw new Win32Exception(); });
            Log.Escribir("Dispositivo eliminado");
        }

        public static void Cambiar(bool activar)
        {
            Log.Escribir(activar ? "Activando driver" : "Desactivando driver");
            bool hay = Con((h, d) =>
            {
                var p = new SP_PROPCHANGE_PARAMS { cbSize = 8, installFunction = DIF_PROPERTYCHANGE, stateChange = activar ? 1u : 2u, scope = 1, hwProfile = 0 };
                if (!Win.SetupDiSetClassInstallParamsW(h, ref d, ref p, (uint)Marshal.SizeOf(p))) throw new Win32Exception();
                if (!Win.SetupDiCallClassInstaller(DIF_PROPERTYCHANGE, h, ref d)) throw new Win32Exception();
            });
            if (!hay) throw new Exception("El driver no está instalado.");
        }

        // ---- Lista de resoluciones que lee el driver al arrancar
        static readonly int[] Tasas = { 60, 90, 120, 144, 165, 240 };
        static readonly string[] Comunes = { "1920x1080", "1920x1200", "2560x1440", "2560x1600", "2880x1800", "3840x2160" };

        // Este driver calcula ancho x alto x Hz con 32 bits: por encima de ese límite daría datos erróneos.
        public static bool Cabe(int w, int h, int hz) { return (ulong)w * (ulong)h * (ulong)hz <= uint.MaxValue; }

        public static void Validar(int w, int h, int hz)
        {
            if (w < 640 || h < 480 || w > 7680 || h > 4320) throw new Exception("La resolución debe estar entre 640x480 y 7680x4320.");
            if (w % 2 != 0 || h % 2 != 0) throw new Exception("El ancho y el alto deben ser números pares.");
            if (hz < 24 || hz > 500) throw new Exception("La tasa de refresco debe estar entre 24 y 500 Hz.");
            if (!Cabe(w, h, hz)) throw new Exception("El driver no admite " + w + "x" + h + " a " + hz + " Hz. Baja la resolución o los Hz.");
        }

        public static List<int[]> Modos(string xml)
        {
            var r = new List<int[]>();
            if (!File.Exists(xml)) return r;
            var doc = new XmlDocument(); doc.Load(xml);
            foreach (XmlNode n in doc.SelectNodes("//resolutions/resolution"))
            {
                int w, h;
                if (n["width"] == null || n["height"] == null) continue;
                if (!int.TryParse(n["width"].InnerText, out w) || !int.TryParse(n["height"].InnerText, out h)) continue;
                foreach (XmlNode f in n.SelectNodes("refresh_rate"))
                {
                    double hz;
                    if (double.TryParse(f.InnerText, NumberStyles.Float, CultureInfo.InvariantCulture, out hz)) r.Add(new[] { w, h, (int)Math.Round(hz) });
                }
            }
            return r;
        }

        public static bool Tiene(string xml, int w, int h, int hz) { return Modos(xml).Any(m => m[0] == w && m[1] == h && m[2] == hz); }

        // Opciones que piden las versiones nuevas del driver; la 24.12.24 las ignora. Sin ellas no habría cursor por hardware.
        // Con D3D12 desactivado procesa la imagen por la misma vía que la versión anterior.
        static readonly string[] Nuevas = { "cursor/AlphaCursorSupport=true", "cursor/CursorMaxX=128", "cursor/CursorMaxY=128", "cursor/XorCursorSupportLevel=2", "colour/ColourFormat=RGB", "iddcx/D3D12SwapChain=false" };
        static bool Completar(XmlDocument doc)
        {
            bool cambio = false;
            foreach (var t in Nuevas)
            {
                string g = t.Split('/')[0], k = t.Split('/')[1].Split('=')[0]; if (doc.SelectSingleNode("//" + k) != null) continue;
                var p = doc.DocumentElement[g] ?? doc.DocumentElement.AppendChild(doc.CreateElement(g)); var e = doc.CreateElement(k); e.InnerText = t.Split('=')[1]; p.AppendChild(e); cambio = true;
            }
            return cambio;
        }
        public static void CompletarArchivo(string xml) { var doc = new XmlDocument(); doc.Load(xml); if (Completar(doc)) using (var x = XmlWriter.Create(xml, new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true })) doc.Save(x); }

        // Pone el modo pedido el primero (preferido) y conserva los demás tamaños.
        public static void EscribirModos(string xml, int w, int h, int hz)
        {
            var doc = new XmlDocument();
            if (File.Exists(xml)) doc.Load(xml);
            else doc.LoadXml("<vdd_settings><monitors><count>1</count></monitors><gpu><friendlyname>default</friendlyname></gpu><resolutions/><options>" +
                "<CustomEdid>false</CustomEdid><PreventSpoof>false</PreventSpoof><EdidCeaOverride>false</EdidCeaOverride><HardwareCursor>true</HardwareCursor>" +
                "<SDR10bit>false</SDR10bit><HDRPlus>false</HDRPlus><logging>false</logging><debuglogging>false</debuglogging></options></vdd_settings>");
            var tam = new List<string> { w + "x" + h };
            tam.AddRange(Modos(xml).Select(m => m[0] + "x" + m[1]));
            tam.AddRange(Comunes);
            tam = tam.Distinct().Take(16).ToList();

            foreach (XmlNode g in doc.SelectNodes("//global/g_refresh_rate").Cast<XmlNode>().ToList()) g.ParentNode.RemoveChild(g);
            var raiz = doc.SelectSingleNode("//resolutions");
            if (raiz == null) raiz = doc.DocumentElement.AppendChild(doc.CreateElement("resolutions"));
            raiz.RemoveAll();
            foreach (var t in tam)
            {
                int tw = int.Parse(t.Split('x')[0]), th = int.Parse(t.Split('x')[1]);
                bool esPedido = tw == w && th == h;
                var tasas = new List<int>(); if (esPedido) tasas.Add(hz);
                tasas.AddRange(Tasas.Where(x => Cabe(tw, th, x)));
                foreach (int f in tasas.Distinct())
                {
                    var e = doc.CreateElement("resolution");
                    foreach (var kv in new[] { new[] { "width", tw.ToString() }, new[] { "height", th.ToString() }, new[] { "refresh_rate", f.ToString() } })
                    { var c = doc.CreateElement(kv[0]); c.InnerText = kv[1]; e.AppendChild(c); }
                    raiz.AppendChild(e);
                }
            }
            Completar(doc);
            Directory.CreateDirectory(Path.GetDirectoryName(xml));
            using (var x = XmlWriter.Create(xml, new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true })) doc.Save(x);
        }
    }

    // --------------------------------------------------------------- Pantallas
    public class Config { public PATH_INFO[] P = new PATH_INFO[0]; public MODE_INFO[] M = new MODE_INFO[0]; }
    public enum Modo { Solo, Principal, Junto }

    public class Vista
    {
        public Driver.Situacion Driver; public bool Activa; public int W, H, Hz; public bool Hdr, HdrPosible;
        public List<string> Fisicos = new List<string>();
    }

    public static class Pantallas
    {
        public static Config Consultar(uint flags)
        {
            for (int intento = 0; ; intento++)
            {
                uint np, nm; int e = Win.GetDisplayConfigBufferSizes(flags, out np, out nm);
                if (e != 0) throw new Win32Exception(e);
                var c = new Config { P = new PATH_INFO[np], M = new MODE_INFO[nm] };
                e = Win.QueryDisplayConfig(flags, ref np, c.P, ref nm, c.M, IntPtr.Zero);
                if (e == 122 && intento < 5) continue; // cambió entre las dos llamadas
                if (e != 0) throw new Win32Exception(e);
                Array.Resize(ref c.P, (int)np); Array.Resize(ref c.M, (int)nm);
                return c;
            }
        }

        static INFO_HEADER Cab(uint tipo, Type t, LUID a, uint id) { return new INFO_HEADER { type = tipo, size = (uint)Marshal.SizeOf(t), adapterId = a, id = id }; }

        // LUID del adaptador virtual, o null si no está presente.
        static LUID? AdaptadorVirtual(Config todos)
        {
            string inst = Driver.Instancia(); if (inst == null) return null;
            string clave = inst.Replace('\\', '#');
            var vistos = new HashSet<string>();
            foreach (var p in todos.P)
            {
                var a = p.target.adapterId; if (!vistos.Add(a.High + ":" + a.Low)) continue;
                var n = new ADAPTER_NAME { header = Cab(4, typeof(ADAPTER_NAME), a, 0) };
                if (Win.DisplayConfigGetDeviceInfo(ref n) == 0 && n.path != null && n.path.IndexOf(clave, StringComparison.OrdinalIgnoreCase) >= 0) return a;
            }
            return null;
        }

        static bool EsVirtual(PATH_INFO p, LUID? v) { return v.HasValue && p.target.adapterId.Igual(v.Value); }

        public static bool Presente()
        {
            var t = Consultar(Win.QDC_ALL_PATHS); var v = AdaptadorVirtual(t);
            return v.HasValue && t.P.Any(p => EsVirtual(p, v) && p.target.targetAvailable != 0);
        }

        static string Nombre(PATH_INFO p)
        {
            var n = new TARGET_NAME { header = Cab(2, typeof(TARGET_NAME), p.target.adapterId, p.target.id) };
            return Win.DisplayConfigGetDeviceInfo(ref n) == 0 && !string.IsNullOrEmpty(n.friendlyName) ? n.friendlyName : "Monitor";
        }

        public static Vista Ver()
        {
            var r = new Vista { Driver = Driver.Ver() };
            var c = Consultar(Win.QDC_ONLY_ACTIVE);
            var v = r.Driver == Driver.Situacion.Activo ? AdaptadorVirtual(c) : null;
            foreach (var p in c.P)
            {
                if (!EsVirtual(p, v)) { r.Fisicos.Add(Nombre(p)); continue; }
                r.Activa = true;
                if (p.source.modeIdx < c.M.Length) { r.W = (int)c.M[p.source.modeIdx].width; r.H = (int)c.M[p.source.modeIdx].height; }
                if (p.target.refreshRate.Den != 0) r.Hz = (int)Math.Round(p.target.refreshRate.Num / (double)p.target.refreshRate.Den);
                bool pos; r.Hdr = HdrActivo(p, out pos); r.HdrPosible = pos;
            }
            return r;
        }

        static bool HdrActivo(PATH_INFO p, out bool posible)
        {
            var i = new COLOR_INFO2 { header = Cab(15, typeof(COLOR_INFO2), p.target.adapterId, p.target.id) };
            if (Win.DisplayConfigGetDeviceInfo(ref i) == 0) { posible = (i.value & 16) != 0; return i.mode == 2; }
            var j = new COLOR_INFO { header = Cab(9, typeof(COLOR_INFO), p.target.adapterId, p.target.id) };
            if (Win.DisplayConfigGetDeviceInfo(ref j) == 0) { posible = (j.value & 1) != 0; return (j.value & 2) != 0; }
            posible = false; return false;
        }

        // Configuración activa sin la pantalla virtual, con los índices de modos recompactados.
        public static Config SoloFisicos()
        {
            var c = Consultar(Win.QDC_ONLY_ACTIVE); var v = AdaptadorVirtual(c);
            return Filtrar(c, p => !EsVirtual(p, v));
        }

        public static Config Filtrar(Config c, Func<PATH_INFO, bool> f)
        {
            var modos = new List<MODE_INFO>(); var mapa = new Dictionary<uint, uint>(); var paths = new List<PATH_INFO>();
            Func<uint, uint> mover = i =>
            {
                if (i == Win.IDX_NINGUNO || i >= c.M.Length) return Win.IDX_NINGUNO;
                uint n; if (!mapa.TryGetValue(i, out n)) { n = (uint)modos.Count; modos.Add(c.M[i]); mapa[i] = n; }
                return n;
            };
            foreach (var p0 in c.P.Where(f)) { var p = p0; p.source.modeIdx = mover(p.source.modeIdx); p.target.modeIdx = mover(p.target.modeIdx); paths.Add(p); }
            return new Config { P = paths.ToArray(), M = modos.ToArray() };
        }

        static int Aplicar(Config c, uint extra)
        {
            return Win.SetDisplayConfig((uint)c.P.Length, c.P, (uint)c.M.Length, c.M, Win.SDC_APPLY | Win.SDC_USE_SUPPLIED | Win.SDC_ALLOW_CHANGES | extra);
        }

        static void MoverFisicos(Config c, int w)
        {
            var o = Enumerable.Range(0, c.M.Length).Where(i => c.M[i].infoType == 1).ToList(); if (o.Count == 0) return;
            int min = o.Min(i => c.M[i].x);
            foreach (int i in o) c.M[i].x += w - min;
        }

        public static void Encender(int w, int h, int hz, Modo modo, Config fisicos)
        {
            var todos = Consultar(Win.QDC_ALL_PATHS); var v = AdaptadorVirtual(todos);
            var cand = todos.P.Where(p => EsVirtual(p, v) && p.target.targetAvailable != 0).OrderBy(p => p.source.id).ToArray();
            if (cand.Length == 0) throw new Exception("Windows no muestra la pantalla virtual.");
            var pv = cand[0];
            var baseC = modo == Modo.Solo ? new Config() : Filtrar(fisicos, p => true);
            int x = 0;
            if (modo == Modo.Principal) MoverFisicos(baseC, w);
            if (modo == Modo.Junto) foreach (var m in baseC.M.Where(m => m.infoType == 1)) x = Math.Max(x, m.x + (int)m.width);

            var modos = baseC.M.ToList(); var paths = baseC.P.ToList();
            pv.flags = 1; pv.source.statusFlags = 0; pv.target.statusFlags = 0;
            pv.source.modeIdx = (uint)modos.Count; pv.target.modeIdx = Win.IDX_NINGUNO;
            pv.target.refreshRate = new RATIONAL { Num = (uint)hz, Den = 1 }; pv.target.scanLine = 1; pv.target.rotation = 1; pv.target.scaling = 128;
            modos.Add(new MODE_INFO { infoType = 1, id = pv.source.id, adapterId = pv.source.adapterId, width = (uint)w, height = (uint)h, pixelFormat = 4, x = x, y = 0 });
            if (modo == Modo.Principal) paths.Insert(0, pv); else paths.Add(pv);
            int e = Aplicar(new Config { P = paths.ToArray(), M = modos.ToArray() }, 0);
            Log.Escribir("Encender " + w + "x" + h + "@" + hz + " modo " + modo + ": resultado " + e);
            if (e != 0) throw new Exception("Windows rechazó la configuración de pantalla: " + new Win32Exception(e).Message);

            Thread.Sleep(300);
            var s = Ver();
            if (s.W != w || s.H != h || s.Hz != hz) AjustarModo(w, h, hz);
        }

        static PATH_INFO? RutaVirtual()
        {
            var c = Consultar(Win.QDC_ONLY_ACTIVE); var v = AdaptadorVirtual(c);
            foreach (var p in c.P) if (EsVirtual(p, v)) return p;
            return null;
        }

        static void AjustarModo(int w, int h, int hz)
        {
            var p = RutaVirtual(); if (p == null) return;
            var n = new SOURCE_NAME { header = Cab(1, typeof(SOURCE_NAME), p.Value.source.adapterId, p.Value.source.id) };
            if (Win.DisplayConfigGetDeviceInfo(ref n) != 0) return;
            var dm = new DEVMODE(); dm.dmSize = (ushort)Marshal.SizeOf(typeof(DEVMODE));
            dm.dmPelsWidth = (uint)w; dm.dmPelsHeight = (uint)h; dm.dmDisplayFrequency = (uint)hz; dm.dmFields = 0x80000 | 0x100000 | 0x400000;
            int r = Win.ChangeDisplaySettingsExW(n.gdiName, ref dm, IntPtr.Zero, 0, IntPtr.Zero);
            Log.Escribir("Ajuste fino de modo en " + n.gdiName + ": " + r);
            Thread.Sleep(300);
        }

        public static void PonerHdr(bool activar)
        {
            var q = RutaVirtual(); if (q == null) return; var p = q.Value; bool pos;
            if (HdrActivo(p, out pos) == activar) return;
            if (activar && !pos) { Log.Escribir("Windows indica que esta pantalla no admite HDR"); return; }
            var s = new SET_VALUE { header = Cab(16, typeof(SET_VALUE), p.target.adapterId, p.target.id), value = activar ? 1u : 0u };
            int e = Win.DisplayConfigSetDeviceInfo(ref s);
            if (e != 0) { s.header.type = 10; e = Win.DisplayConfigSetDeviceInfo(ref s); }
            Log.Escribir("HDR " + (activar ? "sí" : "no") + ": resultado " + e);
            for (int i = 0; i < 20 && HdrActivo(p, out pos) != activar; i++) Thread.Sleep(100);
        }

        public static bool EsperarActiva()
        {
            int seguidas = 0;
            for (int i = 0; i < 25; i++) { var s = Ver(); seguidas = s.Activa && s.W > 0 ? seguidas + 1 : 0; if (seguidas >= 3) return true; Thread.Sleep(150); }
            return false;
        }

        public static bool HayFisicoConectado()
        {
            var t = Consultar(Win.QDC_ALL_PATHS); var v = AdaptadorVirtual(t);
            return t.P.Any(p => !EsVirtual(p, v) && p.target.targetAvailable != 0);
        }

        // ---- Modo de proyectar (Windows + P)
        public static int Conectadas() { return Consultar(Win.QDC_ALL_PATHS).P.Where(p => p.target.targetAvailable != 0).Select(p => p.target.adapterId.High + ":" + p.target.adapterId.Low + ":" + p.target.id).Distinct().Count(); }
        public static Config Actual() { return Consultar(Win.QDC_ONLY_ACTIVE); }
        public static void Proyectar(uint modo)
        {
            int e = Win.SetDisplayConfig(0, null, 0, null, Win.SDC_APPLY | modo); Log.Escribir("Proyectar " + modo + ": " + e);
            if (e != 0) throw new Exception("Windows no pudo cambiar el modo de proyección: " + new Win32Exception(e).Message);
        }
        public static void Poner(Config c) { int e = Aplicar(c, Win.SDC_SAVE); Log.Escribir("Proyección anterior: " + e); if (e != 0) throw new Exception("No se pudo volver al modo anterior: " + new Win32Exception(e).Message); }

        // Vuelve a los monitores físicos. Devuelve false si no hay ninguno conectado.
        public static bool VolverAFisicos(Config guardada)
        {
            if (guardada != null && guardada.P.Length > 0)
            {
                int e = Aplicar(guardada, Win.SDC_SAVE);
                Log.Escribir("Restaurar configuración guardada: " + e);
                if (e == 0 && SoloFisicos().P.Length > 0) return true;
            }
            if (SoloFisicos().P.Length == 0)
            {
                var t = Consultar(Win.QDC_ALL_PATHS); var v = AdaptadorVirtual(t);
                if (!t.P.Any(p => !EsVirtual(p, v) && p.target.targetAvailable != 0)) { Log.Escribir("No hay monitores físicos conectados"); return false; }
                int e = Win.SetDisplayConfig(0, null, 0, null, Win.SDC_APPLY | Win.SDC_TOPOLOGY_EXTEND);
                Log.Escribir("Restaurar extendiendo: " + e);
                Thread.Sleep(500);
            }
            var f = SoloFisicos(); if (f.P.Length == 0) return false;
            Log.Escribir("Dejar solo los físicos: " + Aplicar(Normalizar(f), Win.SDC_SAVE));
            return true;
        }

        // El monitor principal debe estar en (0,0).
        static Config Normalizar(Config c)
        {
            var o = Enumerable.Range(0, c.M.Length).Where(i => c.M[i].infoType == 1).ToList();
            if (o.Count == 0 || o.Any(i => c.M[i].x == 0 && c.M[i].y == 0)) return c;
            int x = c.M[o[0]].x, y = c.M[o[0]].y;
            foreach (int i in o) { c.M[i].x -= x; c.M[i].y -= y; }
            return c;
        }

        // ---- Guardar y leer la disposición original
        public static void Guardar(Config c, string archivo)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(archivo));
            using (var w = new BinaryWriter(File.Create(archivo)))
            {
                w.Write(c.P.Length); w.Write(c.M.Length);
                foreach (var p in c.P) w.Write(Bytes(p));
                foreach (var m in c.M) w.Write(Bytes(m));
            }
        }
        public static Config Leer(string archivo)
        {
            if (!File.Exists(archivo)) return null;
            try
            {
                using (var r = new BinaryReader(File.OpenRead(archivo)))
                {
                    int np = r.ReadInt32(), nm = r.ReadInt32(); if (np < 0 || nm < 0 || np > 64 || nm > 128) return null;
                    var c = new Config { P = new PATH_INFO[np], M = new MODE_INFO[nm] };
                    for (int i = 0; i < np; i++) c.P[i] = De<PATH_INFO>(r);
                    for (int i = 0; i < nm; i++) c.M[i] = De<MODE_INFO>(r);
                    return c;
                }
            }
            catch (Exception e) { Log.Escribir("Disposición guardada ilegible: " + e.Message); return null; }
        }
        static byte[] Bytes<T>(T v) where T : struct
        {
            int n = Marshal.SizeOf(typeof(T)); var b = new byte[n]; IntPtr p = Marshal.AllocHGlobal(n);
            try { Marshal.StructureToPtr(v, p, false); Marshal.Copy(p, b, 0, n); return b; } finally { Marshal.FreeHGlobal(p); }
        }
        static T De<T>(BinaryReader r) where T : struct
        {
            int n = Marshal.SizeOf(typeof(T)); var b = r.ReadBytes(n); if (b.Length != n) throw new EndOfStreamException();
            IntPtr p = Marshal.AllocHGlobal(n);
            try { Marshal.Copy(b, 0, p, n); return (T)Marshal.PtrToStructure(p, typeof(T)); } finally { Marshal.FreeHGlobal(p); }
        }
    }

    // ------------------------------------------------------------- Operaciones
    public static class Operaciones
    {
        public static T Exclusivo<T>(Func<T> f)
        {
            using (var m = new Mutex(false, "PkdorStreaming.Operacion"))
            {
                bool mio = false;
                try { try { mio = m.WaitOne(60000); } catch (AbandonedMutexException) { mio = true; } if (!mio) throw new Exception("Hay otra operación en curso."); return f(); }
                finally { if (mio) m.ReleaseMutex(); }
            }
        }

        public static void EsperarPantalla()
        {
            for (int i = 0; i < 75; i++) { try { if (Pantallas.Presente()) { Thread.Sleep(500); return; } } catch (Win32Exception) { } Thread.Sleep(200); }
            throw new Exception("El driver arrancó, pero la pantalla virtual no apareció. Estado: " + Driver.Ver());
        }

        static void Reiniciar()
        {
            if (Driver.Ver() != Driver.Situacion.Desactivado) Driver.Cambiar(false);
            Thread.Sleep(700);
            Driver.Cambiar(true);
            EsperarPantalla();
        }

        public static void Iniciar(int w, int h, int hz, bool hdr, Modo modo, bool porSunshine)
        {
            Exclusivo(() =>
            {
                Driver.Validar(w, h, hz);
                Log.Escribir("INICIAR " + w + "x" + h + "@" + hz + " hdr=" + hdr + " modo=" + modo);
                // Si ya había una sesión en marcha, la disposición original es la guardada, no la actual.
                var antes = Pantallas.SoloFisicos(); var previa = Pantallas.Leer(Rutas.Estado);
                bool sesion = previa != null && Pantallas.Ver().Activa;
                var original = sesion ? previa : antes;
                Pantallas.Guardar(original, Rutas.Estado);
                try
                {
                    if (Driver.Ver() == Driver.Situacion.NoInstalado) throw new Exception("El driver no está activado. Abre Pkdor Streaming Menu y actívalo en Pantalla virtual.");
                    if (!Driver.Tiene(Rutas.DriverXml, w, h, hz))
                    {
                        Rutas.Respaldar(Rutas.DriverXml);
                        Driver.EscribirModos(Rutas.DriverXml, w, h, hz);
                        Reiniciar();
                    }
                    else if (Driver.Ver() != Driver.Situacion.Activo || !Pantallas.Presente()) Reiniciar();

                    if (modo != Modo.Solo && original.P.Length == 0) modo = Modo.Solo;
                    Pantallas.Encender(w, h, hz, modo, original);
                    var s = Pantallas.Ver();
                    if (!s.Activa || s.W != w || s.H != h || s.Hz != hz)
                    {
                        // El driver pudo arrancar con una lista antigua: se recarga una vez.
                        Log.Escribir("Modo obtenido " + s.W + "x" + s.H + "@" + s.Hz + "; se reintenta");
                        Reiniciar(); Pantallas.Encender(w, h, hz, modo, original); s = Pantallas.Ver();
                    }
                    if (!s.Activa) throw new Exception("La pantalla virtual no se encendió.");
                    Pantallas.PonerHdr(hdr);
                    // Cambiar el HDR puede apagar la pantalla un instante: se espera a que quede estable.
                    if (!Pantallas.EsperarActiva())
                    {
                        Log.Escribir("La pantalla no volvió tras el cambio de HDR; se enciende de nuevo");
                        Pantallas.Encender(w, h, hz, modo, original); Pantallas.PonerHdr(hdr);
                        if (!Pantallas.EsperarActiva()) throw new Exception("La pantalla virtual se apagó al cambiar el HDR.");
                    }
                    s = Pantallas.Ver();
                    Log.Escribir("Activa: " + s.W + "x" + s.H + "@" + s.Hz + " HDR=" + s.Hdr);
                }
                catch (Exception e) { Log.Escribir("ERROR al iniciar: " + e); TerminarInterno(); throw; }
                return 0;
            });
            Process.Start(new ProcessStartInfo(Rutas.Exe, porSunshine ? "vigilar sunshine" : "vigilar") { UseShellExecute = true });
        }

        public static void Terminar()
        {
            try { AjustesWindows.AlTerminar(); } catch (Exception e) { Log.Escribir("Ajustes de Windows: " + e.Message); }
            bool fisico = Exclusivo(() => { Log.Escribir("TERMINAR"); return TerminarInterno(); });
            if (!fisico) Process.Start(new ProcessStartInfo(Rutas.Exe, "regreso") { UseShellExecute = true });
        }

        // Al volver a encender el monitor, quita la virtual del escritorio. Devuelve true cuando ya no hay nada que esperar.
        public static bool AtenderRegreso()
        {
            return Exclusivo(() =>
            {
                if (File.Exists(Rutas.Estado)) return true; // empezó otra sesión
                if (!Pantallas.HayFisicoConectado()) return false;
                Thread.Sleep(2000); // Windows recoloca las pantallas al detectar el monitor
                Log.Escribir("Monitor físico de vuelta");
                return TerminarInterno();
            });
        }

        static bool TerminarInterno()
        {
            bool hayFisico = Pantallas.VolverAFisicos(Pantallas.Leer(Rutas.Estado));
            try { File.Delete(Rutas.Estado); } catch { }
            // Sin monitor físico, la virtual se deja encendida: Sunshine necesita alguna pantalla.
            if (hayFisico && !Ajustes.Leer().SiempreLista && Driver.Ver() == Driver.Situacion.Activo) Driver.Cambiar(false);
            return hayFisico;
        }

        // Deja la virtual conectada pero apagada (en espera), o la desconecta.
        public static void Espera(bool lista)
        {
            Exclusivo(() =>
            {
                if (Driver.Ver() == Driver.Situacion.NoInstalado || File.Exists(Rutas.Estado) && Pantallas.Ver().Activa) return 0;
                var fis = Pantallas.SoloFisicos();
                if (!lista) { if (fis.P.Length > 0 && Driver.Ver() == Driver.Situacion.Activo) Driver.Cambiar(false); return 0; }
                if (Driver.Ver() != Driver.Situacion.Activo) { Driver.Cambiar(true); EsperarPantalla(); }
                if (fis.P.Length > 0) { Thread.Sleep(1000); Pantallas.VolverAFisicos(fis); }
                return 0;
            });
        }

        public static void ActivarDriver()
        {
            Exclusivo(() =>
            {
                var fis = Pantallas.SoloFisicos(); Pantallas.Guardar(fis, Rutas.Estado);
                Rutas.Respaldar(Rutas.DriverXml);
                var a = Ajustes.Leer();
                try
                {
                    Driver.EscribirModos(Rutas.DriverXml, a.Ancho, a.Alto, a.Hz);
                    Driver.Instalar(); EsperarPantalla(); Thread.Sleep(1000);
                }
                finally { TerminarInterno(); }
                return 0;
            });
        }

        public static void QuitarTodo()
        {
            Sunshine.Conectar(false);
            Exclusivo(() => { Pantallas.VolverAFisicos(Pantallas.Leer(Rutas.Estado)); try { File.Delete(Rutas.Estado); } catch { } Driver.Quitar(); return 0; });
        }
    }

    // ---------------------------------------------------------------- Sunshine
    public static class Sunshine
    {
        static readonly Regex Clave = new Regex(@"^[ \t]*global_prep_cmd[ \t]*=[ \t]*", RegexOptions.Multiline);

        // Localiza el valor (lista JSON) respetando comillas y saltos de línea.
        static bool Buscar(string t, out int ini, out int val, out int fin)
        {
            ini = val = fin = 0; var m = Clave.Match(t); if (!m.Success) return false;
            ini = m.Index; val = m.Index + m.Length; int i = val;
            if (i < t.Length && t[i] == '[')
            {
                int n = 0; bool com = false;
                for (; i < t.Length; i++)
                {
                    char c = t[i];
                    if (com) { if (c == '\\') i++; else if (c == '"') com = false; continue; }
                    if (c == '"') com = true; else if (c == '[') n++; else if (c == ']' && --n == 0) { i++; break; }
                }
            }
            else while (i < t.Length && t[i] != '\r' && t[i] != '\n') i++;
            fin = i; return true;
        }

        static bool Contiene(object o, string texto)
        {
            var d = o as Dictionary<string, object>; if (d == null) return false; object v;
            return (d.TryGetValue("do", out v) && (v + "").IndexOf(texto, StringComparison.OrdinalIgnoreCase) >= 0)
                || (d.TryGetValue("undo", out v) && (v + "").IndexOf(texto, StringComparison.OrdinalIgnoreCase) >= 0);
        }
        // También reconoce el comando de la versión anterior, para sustituirlo en vez de duplicarlo.
        static bool EsNuestro(object o) { return Contiene(o, "Pkdor Streaming Menu.exe") || Contiene(o, "PantallaVirtual.exe"); }
        static List<object> Lista(string t)
        {
            int a, b, c; if (!Buscar(t, out a, out b, out c)) return new List<object>();
            string v = t.Substring(b, c - b).Trim(); if (v == "") return new List<object>();
            return ((IEnumerable)new JavaScriptSerializer().DeserializeObject(v)).Cast<object>().ToList();
        }

        // Añade o quita solo nuestro comando; el resto del archivo no se toca.
        public static string Editar(string t, bool conectar, string exe)
        {
            var l = Lista(t).Where(o => !EsNuestro(o)).ToList();
            if (conectar) l.Insert(0, new Dictionary<string, object> { { "do", "\"" + exe + "\" iniciar" }, { "undo", "\"" + exe + "\" terminar" }, { "elevated", true } });
            int a, b, c; bool hay = Buscar(t, out a, out b, out c);
            string linea = l.Count == 0 ? "" : "global_prep_cmd = " + new JavaScriptSerializer().Serialize(l);
            if (hay)
            {
                if (linea == "") { while (c < t.Length && (t[c] == '\r' || t[c] == '\n')) { c++; if (t[c - 1] == '\n') break; } }
                return t.Substring(0, a) + linea + t.Substring(c);
            }
            if (linea == "") return t;
            if (t.Length > 0 && !t.EndsWith("\n")) t += "\n";
            return t + linea + "\n";
        }

        public static bool Existe { get { return File.Exists(Rutas.SunshineConf); } }
        public static bool Conectado()
        {
            try { return Existe && Lista(File.ReadAllText(Rutas.SunshineConf)).Any(o => Contiene(o, Rutas.Exe)); } catch { return false; }
        }
        public static bool UsaVersionAnterior()
        {
            try { return Existe && Lista(File.ReadAllText(Rutas.SunshineConf)).Any(o => Contiene(o, "PantallaVirtual.exe")); } catch { return false; }
        }
        // Opciones de Sunshine que impedirían capturar la pantalla virtual.
        public static string Conflicto()
        {
            if (!Existe) return null; string t = File.ReadAllText(Rutas.SunshineConf);
            if (Regex.IsMatch(t, @"^[ \t]*output_name[ \t]*=[ \t]*\S", RegexOptions.Multiline)) return "Sunshine tiene un monitor fijo elegido (Display Device Id). Déjalo vacío en su panel.";
            var m = Regex.Match(t, @"^[ \t]*dd_configuration_option[ \t]*=[ \t]*(\S+)", RegexOptions.Multiline);
            if (m.Success && m.Groups[1].Value != "disabled") return "Sunshine tiene activada su propia configuración de pantalla (Device configuration). Ponla en Disabled.";
            return null;
        }

        public static void Conectar(bool si)
        {
            if (!Existe) { if (si) throw new Exception("No encuentro la configuración de Sunshine."); return; }
            string t = File.ReadAllText(Rutas.SunshineConf), n = Editar(t, si, Rutas.Exe);
            if (t == n) return;
            Rutas.Respaldar(Rutas.SunshineConf);
            File.WriteAllText(Rutas.SunshineConf, n, new UTF8Encoding(false));
            Log.Escribir(si ? "Sunshine conectado" : "Sunshine desconectado");
            ReiniciarServicio();
        }

        public static bool EnMarcha()
        {
            try { using (var s = new System.ServiceProcess.ServiceController("SunshineService")) return s.Status == System.ServiceProcess.ServiceControllerStatus.Running; } catch { return false; }
        }
        public static void Arrancar()
        {
            using (var s = new System.ServiceProcess.ServiceController("SunshineService"))
            { s.Start(); s.WaitForStatus(System.ServiceProcess.ServiceControllerStatus.Running, TimeSpan.FromSeconds(30)); }
        }

        public const string AvisoDetener = "Nadie podrá conectarse hasta que lo inicies de nuevo en este PC. Si estás jugando a distancia, perderás la conexión y no podrás recuperarla desde fuera.";
        public static void Detener()
        {
            using (var s = new System.ServiceProcess.ServiceController("SunshineService"))
            { if (s.Status == System.ServiceProcess.ServiceControllerStatus.Stopped) return; s.Stop(); s.WaitForStatus(System.ServiceProcess.ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(30)); }
        }

        // Si estaba en marcha, lo reinicia para que lea los cambios.
        public static void ReiniciarServicio()
        {
            using (var s = new System.ServiceProcess.ServiceController("SunshineService"))
            {
                try
                {
                    if (s.Status != System.ServiceProcess.ServiceControllerStatus.Running) return;
                    s.Stop(); s.WaitForStatus(System.ServiceProcess.ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(30));
                    s.Start(); s.WaitForStatus(System.ServiceProcess.ServiceControllerStatus.Running, TimeSpan.FromSeconds(30));
                }
                catch (Exception e) { Log.Escribir("No se pudo reiniciar Sunshine: " + e.Message); throw new Exception("Los cambios se guardaron, pero Sunshine no se pudo reiniciar. Reinícialo a mano."); }
            }
        }
    }
}
