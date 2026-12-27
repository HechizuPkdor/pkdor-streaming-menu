// Dónde suena el PC durante la transmisión. Se cambia en vivo y sin tocar la configuración de Sunshine.
//
// Sunshine pone como salida un altavoz virtual y captura lo que suena en él. Para oírlo también aquí, se copia ese sonido
// al altavoz real; para que no salga en Moonlight, se silencia solo la sesión con la que Sunshine captura.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;

namespace Pkdor
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class EnumeradorAudio { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IEnumAudio { [PreserveSig] int Enumerar(int flujo, int estado, out IColeccionAudio c); [PreserveSig] int Predeterminado(int flujo, int papel, out IDispAudio d); [PreserveSig] int Obtener([MarshalAs(UnmanagedType.LPWStr)] string id, out IDispAudio d); }
    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IColeccionAudio { [PreserveSig] int Cuantos(out uint n); [PreserveSig] int Elemento(uint i, out IDispAudio d); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDispAudio { [PreserveSig] int Activar(ref Guid i, int c, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); [PreserveSig] int Propiedades(int a, out IPropAudio p); [PreserveSig] int Id([MarshalAs(UnmanagedType.LPWStr)] out string s); [PreserveSig] int Estado(out int s); }
    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropAudio { [PreserveSig] int Cuantas(out uint n); [PreserveSig] int En(uint i, IntPtr k); [PreserveSig] int Valor(ref ClaveAudio k, IntPtr v); }
    [StructLayout(LayoutKind.Sequential)] struct ClaveAudio { public Guid f; public uint id; }
    [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IClienteAudio { [PreserveSig] int Iniciar(int modo, uint op, long d, long p, IntPtr f, IntPtr s); [PreserveSig] int Capacidad(out uint n); [PreserveSig] int Latencia(out long l); [PreserveSig] int Ocupado(out uint n); int NoUsado1(); int NoUsado2(); int NoUsado3(); [PreserveSig] int Empezar(); [PreserveSig] int Parar(); [PreserveSig] int Vaciar(); [PreserveSig] int Evento(IntPtr h); [PreserveSig] int Servicio(ref Guid i, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICapturaAudio { [PreserveSig] int Tomar(out IntPtr d, out uint n, out uint f, IntPtr a, IntPtr b); [PreserveSig] int Soltar(uint n); [PreserveSig] int Siguiente(out uint n); }
    [ComImport, Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISalidaAudio { [PreserveSig] int Tomar(uint n, out IntPtr d); [PreserveSig] int Soltar(uint n, uint f); }
    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IGestorSesiones { int NoUsado1(); int NoUsado2(); [PreserveSig] int Sesiones(out ISesiones s); }
    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISesiones { [PreserveSig] int Cuantas(out int n); [PreserveSig] int Obtener(int i, [MarshalAs(UnmanagedType.IUnknown)] out object s); }
    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISesionAudio { [PreserveSig] int Estado(out int s); int b(); int c(); int d(); int e(); int f(); int g(); int h(); int i(); int j(); int k(); [PreserveSig] int Proceso(out uint p); }
    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IVolumenSesion { [PreserveSig] int Poner(float v, ref Guid g); [PreserveSig] int Ver(out float v); [PreserveSig] int Silenciar(int m, ref Guid g); [PreserveSig] int Silenciada(out int m); }

    // Interfaz con la que Windows cambia la salida predeterminada; es la misma que usa Sunshine.
    [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")] class PoliticaAudio { }
    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPoliticaAudio { int a(); int b(); int c(); int d(); int e(); int f(); int g(); int h(); int i(); int j(); [PreserveSig] int Predeterminar([MarshalAs(UnmanagedType.LPWStr)] string id, int papel); }

    public class SalidaAudio { public string Id, Nombre; public bool Virtual; }

    public static class Sonido
    {
        public const string Moonlight = "moonlight", Ambos = "ambos", Pc = "pc";
        public static readonly string[] Modos = { Moonlight, Ambos, Pc };
        const string Mutex = "PkdorStreaming.Sonido"; public const string Cambio = "PkdorStreaming.SonidoCambio";
        static readonly string Archivo = Path.Combine(Rutas.Datos, "sonido.txt"), Marca = Path.Combine(Rutas.Datos, "sonido-silenciado");
        static readonly object candado = new object();

        public static string Nombre(string m) { return m == Ambos ? "En los dos" : m == Pc ? "Solo en este PC" : "Solo en Moonlight"; }
        public static string Siguiente(string m) { return Modos[(Array.IndexOf(Modos, m) + 1) % Modos.Length]; }

        // ---- Preferencia guardada. Archivo propio, porque la cambian la ventana, el icono y el atajo de teclado.
        static string Leer(string clave)
        {
            try { if (File.Exists(Archivo)) foreach (var l in File.ReadAllLines(Archivo)) if (l.StartsWith(clave + "=")) return l.Substring(clave.Length + 1).Trim(); } catch (IOException) { }
            return "";
        }
        static void Guardar(string clave, string valor)
        {
            lock (candado)
            {
                Directory.CreateDirectory(Rutas.Datos); var l = File.Exists(Archivo) ? File.ReadAllLines(Archivo).Where(x => !x.StartsWith(clave + "=")).ToList() : new List<string>();
                l.Add(clave + "=" + valor); File.WriteAllLines(Archivo, l);
            }
        }
        public static string Modo { get { string m = Leer("modo"); return Modos.Contains(m) ? m : Moonlight; } }
        // La salida de Windows en este PC, que es también a la que se copia el sonido.
        public static string SalidaElegida { get { return Leer("salida"); } }

        public static void Elegir(string modo) { if (modo != Modo) { Guardar("modo", modo); Log.Escribir("Sonido: " + Nombre(modo)); } Atender(); }

        // Cambia la salida de Windows. Durante una transmisión la ocupa el altavoz virtual de Sunshine: se copia ya a la nueva y Windows la recibe al terminar.
        public static void ElegirSalida(string id)
        {
            var s = Salidas().FirstOrDefault(x => x.Id == id && !x.Virtual); if (s == null) throw new Exception("Esa salida ya no está conectada.");
            var pre = Salidas().FirstOrDefault(x => x.Id == IdPredeterminada()); bool ocupada = pre != null && pre.Virtual && Transmitiendo();
            Guardar("pendiente", ocupada ? id : ""); if (!ocupada) Predeterminar(id); Guardar("salida", id); Log.Escribir("Salida de Windows: " + s.Nombre + (ocupada ? ", al terminar la transmisión" : "")); Atender();
        }
        static void Predeterminar(string id)
        {
            object p = new PoliticaAudio(); try { for (int papel = 0; papel < 3; papel++) if (((IPoliticaAudio)p).Predeterminar(id, papel) != 0) throw new Exception("Windows no pudo cambiar la salida de sonido."); } finally { Soltar(p); }
        }
        // Mantiene al día la salida de este PC, también si se cambia desde Windows.
        static void Seguir()
        {
            string id = IdPredeterminada(); if (id == null) return; string pen = Leer("pendiente"); if (id == vista && pen == "") return;
            var s = Salidas(); if (!s.Any(x => x.Id == id && !x.Virtual)) { vista = id; return; }
            if (pen != "" && s.Any(x => x.Id == pen)) { if (pen != id) { Predeterminar(pen); Log.Escribir("Salida de Windows cambiada al terminar la transmisión"); } Guardar("pendiente", ""); id = pen; }
            if (Leer("previa") != id) Guardar("previa", id);
            // Si la elegida solo está desenchufada, se conserva para cuando vuelva.
            string el = SalidaElegida; if (el != id && pen == "" && s.Any(x => x.Id == el)) Guardar("salida", id); vista = id;
        }
        static void Atender() { if (EnMarcha) Unica.Avisar(Cambio); else if (HaceFalta && Transmitiendo()) Lanzar(); }

        static bool HaceFalta { get { return Modo != Moonlight || File.Exists(Marca); } }
        static bool EnMarcha { get { Mutex m; if (!System.Threading.Mutex.TryOpenExisting(Mutex, out m)) return false; m.Dispose(); return true; } }
        static void Lanzar() { Process.Start(new ProcessStartInfo(Rutas.Exe, "sonido") { UseShellExecute = true }); }

        // Por si Sunshine no avisa a la aplicación al empezar: lo llaman cada pocos segundos la ventana y el icono junto al reloj.
        static string vista;
        public static void Vigilar()
        {
            try
            {
                Seguir(); // al transmitir, Sunshine cambia la salida por su altavoz virtual
                if (HaceFalta && !EnMarcha && Transmitiendo()) { Log.Escribir("Sonido: transmisión detectada"); Lanzar(); }
            }
            catch (Exception e) { Log.Escribir("Sonido: " + e.Message); }
        }

        // Qué está pasando de verdad, para la ventana y el registro.
        public static string Situacion(List<SalidaAudio> s, bool activa)
        {
            string m = Modo; if (!activa) return "No hay ninguna transmisión en curso. Se aplicará en la próxima.";
            var pre = s.FirstOrDefault(x => x.Id == IdPredeterminada()); var dest = s.FirstOrDefault(x => x.Id == Destino(s));
            if (pre != null && !pre.Virtual) return m == Moonlight ? "Sunshine no usa un altavoz virtual, así que también suena en " + pre.Nombre + "." : "Suena en " + pre.Nombre + ".";
            if (m == Moonlight) return "Transmitiendo. Este PC está en silencio.";
            if (dest == null) return "Este PC no tiene altavoces ni auriculares conectados. Si el sonido salía por el monitor, al apagarlo desaparece: conecta otra salida.";
            if (SalidaElegida != "" && dest.Id != SalidaElegida) return "La salida que elegiste no está conectada. Suena en " + dest.Nombre + ".";
            return "Suena en " + dest.Nombre + ".";
        }

        // Al empezar una transmisión, antes de que Sunshine cambie la salida.
        public static void AlIniciar()
        {
            Seguir();
            if (HaceFalta && !EnMarcha) Lanzar();
        }

        // ---- Dispositivos
        static IEnumAudio Enumerador() { return (IEnumAudio)new EnumeradorAudio(); }
        static void Soltar(object o) { if (o != null) Marshal.ReleaseComObject(o); }

        static string Propiedad(IDispAudio d, string guid, uint id)
        {
            IPropAudio p; if (d.Propiedades(0, out p) != 0) return "";
            IntPtr v = Marshal.AllocHGlobal(24); try { for (int i = 0; i < 24; i += 8) Marshal.WriteInt64(v, i, 0); var k = new ClaveAudio { f = new Guid(guid), id = id }; if (p.Valor(ref k, v) != 0 || Marshal.ReadInt16(v) != 31) return ""; return Marshal.PtrToStringUni(Marshal.ReadIntPtr(v, 8)) ?? ""; }
            finally { PropVariantClear(v); Marshal.FreeHGlobal(v); Soltar(p); }
        }
        [DllImport("ole32.dll")] static extern int PropVariantClear(IntPtr v);

        // El altavoz virtual que use Sunshine: el de Steam o el que se haya escrito en su configuración.
        static string VirtualElegido()
        {
            try { var m = Regex.Match(File.ReadAllText(Rutas.SunshineConf), @"^[ \t]*virtual_sink[ \t]*=[ \t]*(\S.*?)[ \t]*\r?$", RegexOptions.Multiline); return m.Success ? m.Groups[1].Value : ""; } catch { return ""; }
        }

        public static List<SalidaAudio> Salidas()
        {
            var r = new List<SalidaAudio>(); var en = Enumerador(); IColeccionAudio c; if (en.Enumerar(0, 1, out c) != 0) return r;
            string v = VirtualElegido(); uint n; c.Cuantos(out n);
            for (uint i = 0; i < n; i++)
            {
                IDispAudio d; if (c.Elemento(i, out d) != 0) continue; string id; d.Id(out id);
                string nombre = Propiedad(d, "a45c254e-df1c-4efd-8020-67d146a850e0", 14), placa = Propiedad(d, "026e516e-b814-414b-83cd-856d6fef4822", 2);
                r.Add(new SalidaAudio { Id = id, Nombre = nombre == "" ? "Salida de audio" : nombre, Virtual = placa.StartsWith("Steam Streaming") || (v != "" && (v == id || v == nombre || v == placa)) }); Soltar(d);
            }
            Soltar(c); Soltar(en); return r;
        }
        static string IdPredeterminada()
        {
            var en = Enumerador(); IDispAudio d; string id = null; if (en.Predeterminado(0, 0, out d) == 0) d.Id(out id); Soltar(d); Soltar(en); return id;
        }
        // La que se ve en la ventana: la de Windows o, mientras la ocupa el altavoz virtual, a la que se copia.
        public static string SalidaActual(List<SalidaAudio> s) { string id = IdPredeterminada(); return s.Any(x => x.Id == id && !x.Virtual) ? id : Destino(s); }
        static string Destino(List<SalidaAudio> s)
        {
            foreach (var id in new[] { SalidaElegida, Leer("previa") }) if (id != "" && s.Any(x => x.Id == id && !x.Virtual)) return id;
            return s.Where(x => !x.Virtual).Select(x => x.Id).FirstOrDefault();
        }

        // Recorre las sesiones con las que Sunshine captura el sonido. Devuelve cuántas están activas.
        static int SesionesDeSunshine(IEnumerable<string> ids, Action<IVolumenSesion> f)
        {
            var ps = Process.GetProcessesByName("sunshine"); var pids = new HashSet<uint>(ps.Select(p => (uint)p.Id)); foreach (var p in ps) p.Dispose(); if (pids.Count == 0) return 0;
            int activas = 0; var en = Enumerador(); Guid ig = typeof(IGestorSesiones).GUID;
            foreach (var id in ids)
            {
                IDispAudio d; object o; if (en.Obtener(id, out d) != 0) continue; ISesiones ss;
                if (d.Activar(ref ig, 23, IntPtr.Zero, out o) == 0)
                {
                    if (((IGestorSesiones)o).Sesiones(out ss) == 0)
                    {
                        int n; ss.Cuantas(out n);
                        for (int i = 0; i < n; i++)
                        {
                            object s; if (ss.Obtener(i, out s) != 0) continue; uint pid; int est; ((ISesionAudio)s).Proceso(out pid);
                            if (pids.Contains(pid)) { ((ISesionAudio)s).Estado(out est); if (est == 1) activas++; if (est != 2 && f != null) f((IVolumenSesion)s); }
                            Soltar(s);
                        }
                        Soltar(ss);
                    }
                    Soltar(o);
                }
                Soltar(d);
            }
            Soltar(en); return activas;
        }
        public static bool Transmitiendo() { try { return SesionesDeSunshine(Salidas().Select(s => s.Id), null) > 0; } catch (Exception e) { Log.Escribir("Sonido: " + e.Message); return false; } }

        static void PonerSilencio(List<SalidaAudio> s, bool si)
        {
            if (!si && !File.Exists(Marca)) return; int tocadas = 0, fallos = 0; Guid g = Guid.Empty;
            // La marca va antes: Windows recuerda el silencio, y así se quita aunque este proceso no llegue a terminar bien.
            if (si && !File.Exists(Marca)) File.WriteAllText(Marca, "");
            SesionesDeSunshine(s.Select(x => x.Id), v => { int m; if (v.Silenciada(out m) == 0 && (m != 0) == si || v.Silenciar(si ? 1 : 0, ref g) == 0) tocadas++; else fallos++; });
            if (!si && tocadas > 0 && fallos == 0) File.Delete(Marca);
        }

        // ---- Proceso que acompaña a la transmisión mientras el sonido no sea "solo en Moonlight"
        public static int Ejecutar()
        {
            Mutex m; if (!Unica.Tomar(Mutex, 0, out m)) return 0;
            var fin = new ManualResetEvent(false); var h = new Thread(() => { try { Bucle(); } catch (Exception e) { Log.Escribir("Sonido: " + e); } fin.Set(); }); h.SetApartmentState(ApartmentState.MTA); h.Start(); fin.WaitOne(); GC.KeepAlive(m); return 0;
        }

        static void Bucle()
        {
            Espejo espejo = null; string clave = null, error = null, situ = null; var visto = Stopwatch.StartNew(); var reintento = Stopwatch.StartNew(); bool hubo = false;
            using (var cambio = new EventWaitHandle(false, EventResetMode.AutoReset, Cambio))
                try
                {
                    while (true)
                    {
                        Seguir(); string modo = Modo; var s = Salidas(); string pre = IdPredeterminada(); bool activa = SesionesDeSunshine(s.Select(x => x.Id), null) > 0; if (activa) { visto.Restart(); hubo = true; }
                        PonerSilencio(s, modo == Pc);
                        if (modo == Moonlight && !File.Exists(Marca)) return;
                        // Entre una conexión y otra la partida puede seguir abierta: mientras tanto, se espera.
                        if (visto.Elapsed.TotalSeconds > (hubo ? 15 : 90) && !Sesion.Viva) return;

                        string si = Situacion(s, activa); if (si != situ) { situ = si; Log.Escribir("Sonido (" + Nombre(modo).ToLowerInvariant() + "): " + si); }
                        string dest = Destino(s); bool copiar = activa && modo != Moonlight && dest != null && s.Any(x => x.Id == pre && x.Virtual); string k = copiar ? pre + ">" + dest : null;
                        if (espejo != null && (espejo.Error != null || k != clave)) { if (espejo.Error != null && espejo.Error != error) { error = espejo.Error; Log.Escribir("Copia de sonido: " + error); } espejo.Dispose(); espejo = null; reintento.Restart(); }
                        if (k != null && espejo == null && (k != clave || reintento.ElapsedMilliseconds > 2000)) { if (k != clave) Log.Escribir("Copiando el sonido a " + s.First(x => x.Id == dest).Nombre); espejo = new Espejo(pre, dest); }
                        clave = k; cambio.WaitOne(500);
                    }
                }
                finally { if (espejo != null) espejo.Dispose(); }
        }

        // Copia lo que suena en un altavoz a otro, con unas centésimas de segundo de retraso.
        public class Espejo : IDisposable
        {
            readonly Thread h; volatile bool parar; public volatile string Error; public long Copiadas;
            public Espejo(string origen, string destino) { h = new Thread(() => { try { Copiar(origen, destino); } catch (Exception e) { Error = e.Message; } }) { IsBackground = true, Priority = ThreadPriority.Highest }; h.SetApartmentState(ApartmentState.MTA); h.Start(); }
            public void Dispose() { parar = true; h.Join(2000); }

            [DllImport("avrt.dll", CharSet = CharSet.Unicode)] static extern IntPtr AvSetMmThreadCharacteristicsW(string t, ref uint i);
            [DllImport("avrt.dll")] static extern bool AvRevertMmThreadCharacteristics(IntPtr h);
            const int Hz = 48000; const uint Autoconvertir = 0x80000000 | 0x08000000, Bucle = 0x20000, ConEvento = 0x40000;
            static void Bien(int hr, string q) { if (hr != 0) throw new Exception(q + " (0x" + hr.ToString("X8") + ")"); }

            static IntPtr Formato()
            {
                IntPtr p = Marshal.AllocHGlobal(18); Marshal.WriteInt16(p, 0, 3); Marshal.WriteInt16(p, 2, 2); Marshal.WriteInt32(p, 4, Hz); Marshal.WriteInt32(p, 8, Hz * 8); Marshal.WriteInt16(p, 12, 8); Marshal.WriteInt16(p, 14, 32); Marshal.WriteInt16(p, 16, 0); return p;
            }
            static IClienteAudio Cliente(IEnumAudio en, string id, uint op, long duracion, IntPtr f)
            {
                IDispAudio d; object o; Bien(en.Obtener(id, out d), "No se encuentra la salida"); Guid i = typeof(IClienteAudio).GUID; Bien(d.Activar(ref i, 23, IntPtr.Zero, out o), "No se pudo abrir la salida"); Soltar(d);
                Bien(((IClienteAudio)o).Iniciar(0, op, duracion, 0, f, IntPtr.Zero), "La salida no se pudo iniciar"); return (IClienteAudio)o;
            }

            void Copiar(string origen, string destino)
            {
                uint tarea = 0; IntPtr av = AvSetMmThreadCharacteristicsW("Pro Audio", ref tarea), f = Formato(); IEnumAudio en = null; IClienteAudio ent = null, sal = null;
                using (var ev = new AutoResetEvent(false))
                    try
                    {
                        en = Enumerador(); ent = Cliente(en, origen, Bucle | ConEvento | Autoconvertir, 1000000, f); sal = Cliente(en, destino, Autoconvertir, 2000000, f);
                        Bien(ent.Evento(ev.SafeWaitHandle.DangerousGetHandle()), "Evento"); object o; Guid ic = typeof(ICapturaAudio).GUID, isa = typeof(ISalidaAudio).GUID;
                        Bien(ent.Servicio(ref ic, out o), "Captura"); var cap = (ICapturaAudio)o; Bien(sal.Servicio(ref isa, out o), "Salida"); var rep = (ISalidaAudio)o;
                        uint tam; Bien(sal.Capacidad(out tam), "Capacidad"); var datos = new float[Hz * 2]; Bien(sal.Empezar(), "Reproducir"); Bien(ent.Empezar(), "Capturar");
                        while (!parar)
                        {
                            ev.WaitOne(50); uint n;
                            while (true)
                            {
                                Bien(cap.Siguiente(out n), "Captura interrumpida"); if (n == 0) break;
                                IntPtr p, q; uint m, fl, lleno; Bien(cap.Tomar(out p, out m, out fl, IntPtr.Zero, IntPtr.Zero), "Captura interrumpida"); int c = (int)m * 2; if (datos.Length < c) datos = new float[c];
                                bool silencio = (fl & 2) != 0; if (!silencio) Marshal.Copy(p, datos, 0, c); cap.Soltar(m);
                                Bien(sal.Ocupado(out lleno), "Salida interrumpida");
                                // Al quedarse sin datos se añade un margen de 20 ms; si se acumulan más de 80 ms, se descarta para no retrasarse.
                                if (lleno == 0 && rep.Tomar(Hz / 50, out q) == 0) { rep.Soltar(Hz / 50, 2); lleno = Hz / 50; }
                                if (lleno > Hz * 8 / 100 || m > tam - lleno) continue;
                                Bien(rep.Tomar(m, out q), "Salida interrumpida"); if (!silencio) Marshal.Copy(datos, 0, q, c); rep.Soltar(m, silencio ? 2u : 0); Copiadas += m;
                            }
                            uint z; Bien(sal.Ocupado(out z), "Salida interrumpida");
                        }
                    }
                    finally { if (ent != null) { ent.Parar(); Soltar(ent); } if (sal != null) { sal.Parar(); Soltar(sal); } Soltar(en); Marshal.FreeHGlobal(f); if (av != IntPtr.Zero) AvRevertMmThreadCharacteristics(av); }
            }
        }
    }

    // Una transmisión con pantalla virtual está en marcha mientras exista su vigilante.
    public static class Sesion
    {
        public static bool Viva { get { Mutex m; if (!Mutex.TryOpenExisting("PkdorStreaming.Vigilante", out m)) return false; m.Dispose(); return true; } }
    }
}
