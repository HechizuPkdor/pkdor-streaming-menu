// Métricas en vivo para el monitor: FPS de cualquier juego (sesión ETW, como PresentMon, sin inyectar nada) y sensores de la gráfica (D3DKMT, como el Administrador de tareas). Solo lee.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace Pkdor
{
    // Convierte marcas de "fotograma presentado" en FPS. No depende de ETW: se puede probar con tiempos inventados.
    public class Fotogramas
    {
        // Fuentes: 0 DXGI, 1 D3D9, 2 núcleo gráfico (Present), 3 núcleo gráfico (PresentHistory).
        // Imágenes que calcula el propio juego, según sus marcas de NVIDIA Reflex: 4 al presentar, 5 al dibujar, 6 al simular.
        const double Guardado = 6.5, Margen = 1.6; const int Tope = 8192;
        class Proceso { public readonly Queue<double>[] f = { new Queue<double>(), new Queue<double>(), new Queue<double>(), new Queue<double>(), new Queue<double>(), new Queue<double>(), new Queue<double>() }; public double ultimo; }
        readonly Dictionary<int, Proceso> ps = new Dictionary<int, Proceso>(); double limpieza;

        public int Procesos { get { lock (ps) return ps.Count; } }

        public void Evento(int pid, int fuente, double segundos)
        {
            lock (ps)
            {
                if (segundos - limpieza > 10)
                {
                    var viejos = new List<int>(); foreach (var x in ps) if (segundos - x.Value.ultimo > 10) viejos.Add(x.Key);
                    foreach (var v in viejos) ps.Remove(v); limpieza = segundos;
                }
                Proceso p; if (!ps.TryGetValue(pid, out p)) ps[pid] = p = new Proceso();
                var q = p.f[fuente]; while (q.Count > 0 && (q.Count >= Tope || segundos - q.Peek() > Guardado)) q.Dequeue();
                q.Enqueue(segundos); p.ultimo = Math.Max(p.ultimo, segundos);
            }
        }

        // Marcas ordenadas de la mejor fuente. "fin" es el final de la ventana: la última marca o, si el juego se paró, ahora menos el retraso de entrega.
        double[] Marcas(int pid, double ahora, out double fin, bool reales = false)
        {
            fin = 0; double[] t;
            lock (ps)
            {
                Proceso p; if (!ps.TryGetValue(pid, out p)) return new double[0];
                Func<int, bool> viva = i => { foreach (var x in p.f[i]) if (ahora - x <= Guardado) return true; return false; };
                // Con DXGI o D3D9 se ignora el núcleo, para no contar dos veces el mismo fotograma.
                int f = reales ? (viva(4) ? 4 : viva(5) ? 5 : 6) : viva(0) ? 0 : viva(1) ? 1 : p.f[2].Count >= p.f[3].Count && viva(2) ? 2 : viva(3) ? 3 : 2;
                t = p.f[f].ToArray();
            }
            if (t.Length == 0) return t;
            Array.Sort(t); fin = Math.Max(t[t.Length - 1], ahora - Margen); return t;
        }

        // Media del último segundo.
        public double Fps(int pid, double ahora) { return Fps(pid, ahora, false); }
        // Solo las que calcula el juego, sin las que añade DLSS o FSR. 0 si el juego no lo indica.
        public double Reales(int pid, double ahora) { return Fps(pid, ahora, true); }
        double Fps(int pid, double ahora, bool reales)
        {
            double fin; var t = Marcas(pid, ahora, out fin, reales); int i = t.Length; while (i > 0 && t[i - 1] > fin - 1) i--;
            int k = t.Length - i; if (k == 0) return 0;
            if (fin > t[t.Length - 1]) return k;
            int tramos = i > 0 ? k : k - 1; double largo = fin - t[i > 0 ? i - 1 : i]; return tramos > 0 && largo > 0 ? tramos / largo : 0;
        }

        // Duración de cada fotograma (ms) de los últimos 5 s, del más antiguo al más nuevo.
        List<float> Duraciones(int pid, double ahora)
        {
            double fin; var t = Marcas(pid, ahora, out fin); var r = new List<float>();
            for (int i = 1; i < t.Length; i++) if (t[i - 1] >= fin - 5) r.Add((float)((t[i] - t[i - 1]) * 1000));
            return r;
        }

        // "1 % bajo": FPS medios del 1 % de fotogramas más lentos de los últimos 5 s.
        public double Bajo1(int pid, double ahora)
        {
            var d = Duraciones(pid, ahora); if (d.Count == 0) return 0; d.Sort(); int n = Math.Max(1, (int)Math.Ceiling(d.Count * 0.01)); double s = 0;
            for (int i = d.Count - n; i < d.Count; i++) s += d[i];
            return s > 0 ? 1000 * n / s : 0;
        }

        public float[] Tiempos(int pid, int n, double ahora)
        {
            var d = Duraciones(pid, ahora); n = Math.Max(0, Math.Min(n, d.Count)); return d.GetRange(d.Count - n, n).ToArray();
        }
    }

    // Sesión ETW en tiempo real. Necesita administrador (o el grupo "Usuarios del registro de rendimiento").
    public class ContadorFps : IDisposable
    {
        const DllImportSearchPath Sis = DllImportSearchPath.System32;
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode), DefaultDllImportSearchPaths(Sis)] static extern uint StartTraceW(out ulong sesion, string nombre, IntPtr prop);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode), DefaultDllImportSearchPaths(Sis)] static extern uint ControlTraceW(ulong sesion, string nombre, IntPtr prop, uint orden);
        [DllImport("advapi32.dll"), DefaultDllImportSearchPaths(Sis)] static extern uint EnableTraceEx2(ulong sesion, ref Guid proveedor, uint orden, byte nivel, ulong alguna, ulong todas, uint espera, ref PARAMETROS p);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true), DefaultDllImportSearchPaths(Sis)] static extern ulong OpenTraceW(ref REGISTRO r);
        [DllImport("advapi32.dll"), DefaultDllImportSearchPaths(Sis)] static extern uint ProcessTrace(ulong[] h, uint n, IntPtr desde, IntPtr hasta);
        [DllImport("advapi32.dll"), DefaultDllImportSearchPaths(Sis)] static extern uint CloseTrace(ulong h);

        [StructLayout(LayoutKind.Sequential)] internal struct WNODE { public uint tam, proveedor; public ulong contexto; public long hora; public Guid guid; public uint reloj, marcas; }
        [StructLayout(LayoutKind.Sequential)] internal struct PROPIEDADES { public WNODE nodo; public uint tamBufer, minimo, maximo, maxArchivo, modo, vaciado, activar; public int edad; public uint bufers, libres, perdidos, escritos, perdidosLog, perdidosVivo; public IntPtr hilo; public uint posArchivo, posNombre; }
        [StructLayout(LayoutKind.Sequential)] internal struct PARAMETROS { public uint version, propiedad, control; public Guid origen; public IntPtr filtros; public uint nFiltros; }
        [StructLayout(LayoutKind.Sequential)] internal struct FILTRO { public ulong datos; public uint tam, tipo; }
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] internal delegate void AlLlegar(IntPtr registro);
        // EVENT_TRACE_LOGFILEW (x64): solo se declaran los campos que se usan.
        [StructLayout(LayoutKind.Explicit, Size = 448)] internal struct REGISTRO
        {
            [FieldOffset(0)] public IntPtr archivo; [FieldOffset(8)] public IntPtr sesion; [FieldOffset(28)] public uint modo; [FieldOffset(424)] public IntPtr alEvento;
        }

        internal const string Sesion = "PkdorStreaming.Fps";
        internal class Proveedor { public Guid id; public ulong claves; public ushort[] eventos; public int[] fuentes; public long a, b; }
        static Proveedor P(string g, ulong claves, ushort[] ev, int[] fu) { var id = new Guid(g); var x = id.ToByteArray(); return new Proveedor { id = id, claves = claves, eventos = ev, fuentes = fu, a = BitConverter.ToInt64(x, 0), b = BitConverter.ToInt64(x, 8) }; }
        // Solo se piden los eventos de "empieza a presentar": poco volumen y casi sin coste.
        internal static readonly Proveedor[] Proveedores = {
            P("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9", 0x2, new ushort[] { 42, 55 }, new[] { 0, 0 }),          // DXGI: Present y PresentMultiplaneOverlay
            P("783ACA0A-790E-4D7F-8451-AA850511C6B9", 0x2, new ushort[] { 1 }, new[] { 1 }),                  // D3D9: Present
            P("802EC45A-1E99-4B83-9920-87C98277BA9D", 0x8000000, new ushort[] { 184, 171 }, new[] { 2, 3 }),  // DxgKrnl (Vulkan, OpenGL): Present y PresentHistory
            P("0D216F06-82A6-4D49-BC4F-8F38AE56EFAB", ulong.MaxValue, new ushort[0], new int[0]),                              // Marcas de Reflex que emiten los juegos con DLSS
        };

        internal readonly Fotogramas datos = new Fotogramas();
        readonly AlLlegar alLlegar; // hay que conservarlo mientras Windows pueda llamarlo
        ulong sesion, lectura = ulong.MaxValue; Thread hilo; Mutex dueño; volatile bool cerrando; volatile string error;

        public bool Disponible { get { return error == null && !cerrando; } }
        public string Error { get { return error; } }
        static double Ahora { get { return Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency; } }
        public double Fps(int pid) { return datos.Fps(pid, Ahora); }
        public double Reales(int pid) { return datos.Reales(pid, Ahora); }
        public double Bajo1(int pid) { return datos.Bajo1(pid, Ahora); }
        public float[] Tiempos(int pid, int n) { return datos.Tiempos(pid, n, Ahora); }

        public ContadorFps()
        {
            alLlegar = Recibir;
            try { error = Iniciar(); } catch (Exception e) { error = "No se pueden medir los FPS: " + e.Message; }
            if (error != null) Soltar();
        }
        // Solo para pruebas: sin sesión, para leer eventos de un archivo.
        internal ContadorFps(bool sinSesion) { alLlegar = Recibir; }

        string Iniciar()
        {
            const string enUso = "Otra ventana de la aplicación ya está midiendo los FPS.";
            bool nuevo; try { dueño = new Mutex(false, @"Global\" + Sesion, out nuevo); } catch (UnauthorizedAccessException) { return enUso; }
            if (!nuevo) return enUso;
            uint r = Orden(p => StartTraceW(out sesion, Sesion, p));
            if (r == 183) { Parar(0); r = Orden(p => StartTraceW(out sesion, Sesion, p)); } // quedó abierta tras un cierre brusco
            if (r != 0) { sesion = 0; return r == 5 ? "Para medir los FPS hace falta ejecutar la aplicación como administrador." : "No se pudo iniciar la medida de FPS (error " + r + " de Windows)."; }
            foreach (var v in Proveedores) { r = Activar(sesion, v); if (r != 0) return "No se pudo activar la medida de FPS (error " + r + " de Windows)."; }
            var n = Marshal.StringToHGlobalUni(Sesion);
            try { lectura = Abrir(new REGISTRO { sesion = n, modo = 0x10000000 | 0x1000 | 0x100 }); } finally { Marshal.FreeHGlobal(n); } // registros, hora QPC, en vivo
            if (lectura == ulong.MaxValue) return "No se pudo leer la medida de FPS (error " + Marshal.GetLastWin32Error() + " de Windows).";
            hilo = new Thread(() => { uint x = Procesar(lectura); if (!cerrando) error = "La medida de FPS se detuvo (código " + x + " de Windows)."; }) { IsBackground = true, Name = Sesion };
            hilo.Start(); return null;
        }

        internal static PROPIEDADES Ajustes(int total)
        {
            // En vivo, entrega cada segundo y reloj QPC.
            return new PROPIEDADES { nodo = new WNODE { tam = (uint)total, reloj = 1, marcas = 0x20000 }, tamBufer = 16, minimo = 4, maximo = 32, modo = 0x100, vaciado = 1, posNombre = (uint)Marshal.SizeOf(typeof(PROPIEDADES)) };
        }
        static uint Orden(Func<IntPtr, uint> f)
        {
            int total = Marshal.SizeOf(typeof(PROPIEDADES)) + 1024; var p = Marshal.AllocHGlobal(total);
            try { for (int i = 0; i < total; i += 8) Marshal.WriteInt64(p, i, 0); Marshal.StructureToPtr(Ajustes(total), p, false); return f(p); }
            finally { Marshal.FreeHGlobal(p); }
        }
        static void Parar(ulong s) { Orden(p => ControlTraceW(s, s == 0 ? Sesion : null, p, 1)); }

        // Activa un proveedor pidiendo solo sus eventos de presentación (filtro por identificador).
        internal static uint Activar(ulong s, Proveedor v)
        {
            int tam = 4 + 2 * v.eventos.Length; var ids = Marshal.AllocHGlobal(tam); var fil = Marshal.AllocHGlobal(16);
            try
            {
                Marshal.WriteInt16(ids, 0, 1); Marshal.WriteInt16(ids, 2, (short)v.eventos.Length); // FilterIn = sí
                for (int i = 0; i < v.eventos.Length; i++) Marshal.WriteInt16(ids, 4 + 2 * i, (short)v.eventos[i]);
                Marshal.StructureToPtr(new FILTRO { datos = (ulong)ids.ToInt64(), tam = (uint)tam, tipo = 0x80000200 }, fil, false);
                var par = new PARAMETROS { version = 2, filtros = v.eventos.Length > 0 ? fil : IntPtr.Zero, nFiltros = v.eventos.Length > 0 ? 1u : 0 }; var id = v.id;
                uint r = EnableTraceEx2(s, ref id, 1, 5, v.claves, 0, 0, ref par);
                if (r != 0) { par.filtros = IntPtr.Zero; par.nFiltros = 0; r = EnableTraceEx2(s, ref id, 1, 5, v.claves, 0, 0, ref par); } // sin filtro: se descartan al leer
                return r;
            }
            finally { Marshal.FreeHGlobal(ids); Marshal.FreeHGlobal(fil); }
        }

        internal ulong Abrir(REGISTRO r) { r.alEvento = Marshal.GetFunctionPointerForDelegate(alLlegar); return OpenTraceW(ref r); }
        internal static uint Procesar(ulong h) { return ProcessTrace(new[] { h }, 1, IntPtr.Zero, IntPtr.Zero); }
        internal static void Cerrar(ulong h) { CloseTrace(h); }
        internal double frecuencia = Stopwatch.Frequency;

        // EVENT_RECORD: solo se lee la cabecera (proceso en 12, hora en 16, proveedor en 24, identificador en 40) y, en las marcas de Reflex, los datos (largo en 86, puntero en 96).
        internal void Recibir(IntPtr e)
        {
            try
            {
                long a = Marshal.ReadInt64(e, 24), b = Marshal.ReadInt64(e, 32);
                foreach (var v in Proveedores)
                {
                    if (v.a != a || v.b != b) continue;
                    if (v.eventos.Length == 0)
                    {
                        // "Marker" (4 bytes) y "FrameID" (8), y en las versiones nuevas otro dato de 4. El resto de sus avisos son más cortos.
                        int largo = (ushort)Marshal.ReadInt16(e, 86); if (largo != 12 && largo != 16) return; int m = Marshal.ReadInt32(Marshal.ReadIntPtr(e, 96)), q = m == 4 ? 4 : m == 2 ? 5 : m == 0 ? 6 : -1; if (q > 0) datos.Evento(Marshal.ReadInt32(e, 12), q, Marshal.ReadInt64(e, 16) / frecuencia); return;
                    }
                    int i = Array.IndexOf(v.eventos, (ushort)Marshal.ReadInt16(e, 40));
                    if (i >= 0) datos.Evento(Marshal.ReadInt32(e, 12), v.fuentes[i], Marshal.ReadInt64(e, 16) / frecuencia);
                    return;
                }
            }
            catch (Exception) { } // una excepción aquí cerraría la aplicación
        }

        void Soltar()
        {
            if (sesion != 0) { Parar(sesion); sesion = 0; }
            if (lectura != ulong.MaxValue) { CloseTrace(lectura); lectura = ulong.MaxValue; }
            if (hilo != null) { hilo.Join(2000); hilo = null; }
            if (dueño != null) { dueño.Dispose(); dueño = null; }
        }
        public void Dispose() { cerrando = true; Soltar(); GC.SuppressFinalize(this); GC.KeepAlive(alLlegar); }
        ~ContadorFps() { if (sesion != 0) Parar(sesion); } // una sesión ETW sobrevive al proceso si no se para
    }

    // Lo que el controlador no informa queda en double.NaN. Temperatura en °C, potencia en % del límite, relojes en MHz, ventilador en RPM.
    public class LecturaGrafica { public string nombre = ""; public double temperatura = double.NaN, potencia = double.NaN, relojMemoria = double.NaN, relojNucleo = double.NaN, ventilador = double.NaN; }

    public static class Grafica
    {
        const DllImportSearchPath Sis = DllImportSearchPath.System32;
        [StructLayout(LayoutKind.Sequential)] internal struct LUID { public uint bajo; public int alto; }
        [StructLayout(LayoutKind.Sequential)] internal struct ADAPTADOR { public uint h; public LUID luid; public uint salidas; public int regiones; }
        [StructLayout(LayoutKind.Sequential)] internal struct LISTA { public uint n; public IntPtr adaptadores; }
        [StructLayout(LayoutKind.Sequential)] internal struct DESDELUID { public LUID luid; public uint h; }
        [StructLayout(LayoutKind.Sequential)] internal struct CONSULTA { public uint h, tipo; public IntPtr datos; public uint tam; }
        [StructLayout(LayoutKind.Sequential)] internal struct DATOSGPU { public uint fisico; public ulong relojMem, relojMemMax, relojMemOC, anchoMem, anchoPCIe; public uint rpm, potencia, temperatura; public byte estado; }
        [StructLayout(LayoutKind.Sequential)] internal struct DATOSNODO { public uint nodo, fisico; public ulong reloj, relojMax, relojOC; public uint voltaje, voltajeMax, voltajeOC; public ulong latencia; }
        [StructLayout(LayoutKind.Sequential)] internal struct TOPESGPU { public uint fisico; public ulong anchoMem, anchoPCIe; public uint rpmMax, temperaturaMax, temperaturaAviso; }
        [DllImport("gdi32.dll"), DefaultDllImportSearchPaths(Sis)] static extern int D3DKMTEnumAdapters2(ref LISTA l);
        [DllImport("gdi32.dll"), DefaultDllImportSearchPaths(Sis)] static extern int D3DKMTOpenAdapterFromLuid(ref DESDELUID a);
        [DllImport("gdi32.dll"), DefaultDllImportSearchPaths(Sis)] static extern int D3DKMTQueryAdapterInfo(ref CONSULTA c);
        [DllImport("gdi32.dll"), DefaultDllImportSearchPaths(Sis)] static extern int D3DKMTCloseAdapter(ref uint h);

        static LUID elegida; static string nombre; static bool hay; static readonly object cerrojo = new object();

        static bool Consultar<T>(uint h, uint tipo, ref T v) where T : struct
        {
            int tam = Marshal.SizeOf(typeof(T)); var p = Marshal.AllocHGlobal(tam);
            try
            {
                Marshal.StructureToPtr(v, p, false); var c = new CONSULTA { h = h, tipo = tipo, datos = p, tam = (uint)tam };
                if (D3DKMTQueryAdapterInfo(ref c) != 0) return false;
                v = (T)Marshal.PtrToStructure(p, typeof(T)); return true;
            }
            finally { Marshal.FreeHGlobal(p); }
        }

        // Nombre de la tarjeta (KMTQAITYPE_ADAPTERREGISTRYINFO = 8: cuatro textos de 260 caracteres, el primero es el nombre).
        static string Nombre(uint h)
        {
            var p = Marshal.AllocHGlobal(2080);
            try { var c = new CONSULTA { h = h, tipo = 8, datos = p, tam = 2080 }; return D3DKMTQueryAdapterInfo(ref c) == 0 ? Marshal.PtrToStringUni(p) : ""; }
            finally { Marshal.FreeHGlobal(p); }
        }

        // La gráfica real con más memoria propia; se descartan las de software y las pantallas virtuales.
        static bool Elegir()
        {
            var l = new LISTA(); if (D3DKMTEnumAdapters2(ref l) != 0 || l.n == 0) return false;
            int paso = Marshal.SizeOf(typeof(ADAPTADOR)), hueco = (int)l.n + 4; l.n = (uint)hueco; l.adaptadores = Marshal.AllocHGlobal(paso * hueco);
            try
            {
                if (D3DKMTEnumAdapters2(ref l) != 0) return false;
                long mejor = -1;
                for (int i = 0; i < l.n; i++)
                {
                    var a = (ADAPTADOR)Marshal.PtrToStructure(l.adaptadores + i * paso, typeof(ADAPTADOR));
                    try
                    {
                        uint clase = 0; if (!Consultar(a.h, 15, ref clase) || (clase & 1) == 0 || (clase & (4 | 64)) != 0) continue; // sin 3D, software o indirecta
                        var mem = new SEGMENTOS(); long m = Consultar(a.h, 3, ref mem) ? (long)mem.dedicada : 0;
                        if (m > mejor) { mejor = m; elegida = a.luid; nombre = Nombre(a.h); hay = true; }
                    }
                    finally { D3DKMTCloseAdapter(ref a.h); }
                }
                return hay;
            }
            finally { Marshal.FreeHGlobal(l.adaptadores); }
        }
        [StructLayout(LayoutKind.Sequential)] internal struct SEGMENTOS { public ulong dedicada, sistema, compartida; }

        public static LecturaGrafica Leer()
        {
            var r = new LecturaGrafica();
            lock (cerrojo) try
            {
                var a = new DESDELUID { luid = elegida };
                if (!hay || D3DKMTOpenAdapterFromLuid(ref a) != 0) // primera vez, o cambió al reiniciar el controlador
                {
                    hay = false; if (!Elegir()) return r;
                    a.luid = elegida; if (D3DKMTOpenAdapterFromLuid(ref a) != 0) return r;
                }
                try
                {
                    r.nombre = nombre;
                    var d = new DATOSGPU(); if (Consultar(a.h, 62, ref d))
                    {
                        if (d.temperatura > 0) r.temperatura = d.temperatura / 10.0;
                        if (d.potencia > 0) r.potencia = d.potencia / 10.0;
                        if (d.relojMem > 0) r.relojMemoria = d.relojMem / 1e6;
                        var t = new TOPESGPU(); // con ventilador informado, 0 RPM es "parado", no "sin dato"
                        if (d.rpm > 0 || (Consultar(a.h, 63, ref t) && t.rpmMax > 0)) r.ventilador = d.rpm;
                    }
                    var n = new DATOSNODO(); if (Consultar(a.h, 61, ref n) && n.reloj > 0) r.relojNucleo = n.reloj / 1e6; // nodo 0: el motor 3D
                }
                finally { D3DKMTCloseAdapter(ref a.h); }
            }
            catch (EntryPointNotFoundException) { }
            return r;
        }
    }
}
