// Proceso de fondo, uno solo: el icono junto al reloj y lo que acompaña a cada transmisión. No carga la parte gráfica de la ventana.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Pkdor
{
    // Señales entre procesos para que solo haya una ventana y un proceso de fondo.
    public static class Unica
    {
#if PRUEBA
        public const string P = "PkdorPrueba."; // así las pruebas no hablan con la aplicación que esté abierta
#else
        public const string P = "PkdorStreaming.";
#endif
        public const string Mostrar = P + "Mostrar", FinBandeja = P + "FinFondo", VerBandeja = P + "VerFondo", AvisoBandeja = P + "AvisoFondo", FinAntigua = P + "FinBandeja", Relevo = P + "RelevoFondo";
        public static void Avisar(string n) { EventWaitHandle e; if (EventWaitHandle.TryOpenExisting(n, out e)) using (e) e.Set(); }
        public static void Escuchar(string n, Action a) { var e = new EventWaitHandle(false, EventResetMode.AutoReset, n); ThreadPool.RegisterWaitForSingleObject(e, (s, t) => a(), null, Timeout.Infinite, false); }
        public static bool Tomar(string n, int espera, out Mutex m) { m = new Mutex(false, n); try { return m.WaitOne(espera); } catch (AbandonedMutexException) { return true; } }
    }

    public static class Bandeja
    {
        const string Turno = Unica.P + "Fondo";
        static void Abrir() { Process.Start(new ProcessStartInfo(Rutas.Exe) { UseShellExecute = true }); }
        public static bool EnMarcha { get { Mutex m; if (!Mutex.TryOpenExisting(Turno, out m)) return false; m.Dispose(); return true; } }
        static void Lanzar(string orden) { Process.Start(new ProcessStartInfo(Rutas.Exe, orden) { UseShellExecute = true }); }
        // Al actualizar: el proceso anterior termina ya, aunque se esté transmitiendo, y el nuevo sigue con lo que hacía.
        public static void Relevar() { Unica.Avisar(Unica.FinBandeja); Unica.Avisar(Unica.Relevo); for (int i = 0; i < 40 && EnMarcha; i++) Thread.Sleep(100); if (EnMarcha) Terminar(); }
        // Las versiones hasta la 0.4 rc2 no entienden el relevo. Si tenían un juego detenido, Windows lo reanuda.
        static void Terminar()
        {
            int yo; string n; using (var p = Process.GetCurrentProcess()) { yo = p.Id; n = p.ProcessName; }
            foreach (var p in Process.GetProcessesByName(n)) using (p)
                try { string o = Orden(p.Id); if (p.Id == yo || !o.EndsWith(" bandeja") && !o.EndsWith(" compania")) continue; p.Kill(); p.WaitForExit(3000); Log.Escribir("Cerrado el proceso de fondo de la versión anterior"); } catch (Exception e) { Log.Escribir("Relevo: " + e.Message); }
        }
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint a, bool h, int pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("ntdll.dll")] static extern int NtQueryInformationProcess(IntPtr p, int que, IntPtr d, int n, out int r);
        // Con qué orden se abrió un proceso.
        static string Orden(int pid)
        {
            IntPtr h = OpenProcess(0x1000, false, pid), b = Marshal.AllocHGlobal(66000); int r; if (h == IntPtr.Zero) { Marshal.FreeHGlobal(b); return ""; }
            try { return NtQueryInformationProcess(h, 60, b, 66000, out r) != 0 ? "" : Marshal.PtrToStringUni(Marshal.ReadIntPtr(b, 8), (ushort)Marshal.ReadInt16(b) / 2).TrimEnd(); } finally { Marshal.FreeHGlobal(b); CloseHandle(h); }
        }
        // Con la ventana abierta: el icono está siempre, y los atajos funcionan también fuera de la transmisión.
        public static void Asegurar() { if (EnMarcha) Unica.Avisar(Unica.VerBandeja); else Lanzar("bandeja"); }
        // Al empezar una transmisión sin la aplicación abierta: sin icono y solo mientras dure.
        public static void AlIniciar() { var a = Ajustes.Leer(); if (!EnMarcha && (a.MenuJuego || a.SuspenderTras > 0 || MonitorPantalla.Modo != MonitorPantalla.No)) Lanzar("compania"); }

        public static int Ejecutar(bool conIcono)
        {
            // Tras actualizar, el anterior puede tardar un momento en salir.
            Mutex m; if (!Unica.Tomar(Turno, conIcono ? 4000 : 0, out m)) return 0;
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            var ctx = new WindowsFormsSynchronizationContext(); SynchronizationContext.SetSynchronizationContext(ctx);
            NotifyIcon n = null; var com = new Compania(ctx, !conIcono);
            Action poner = () => { if (n == null) n = Icono(ctx); n.Visible = true; }, quitar = () => { if (n != null) { n.Visible = false; n.Dispose(); n = null; } };
            Unica.Escuchar(Unica.VerBandeja, () => ctx.Post(_ => poner(), null)); Unica.Escuchar(Unica.FinBandeja, () => ctx.Post(_ => quitar(), null));
            Unica.Escuchar(Unica.AvisoBandeja, () => ctx.Post(_ => { poner(); n.ShowBalloonTip(5000, "Pkdor Streaming Menu sigue abierto", "Haz clic aquí o en el icono junto al reloj para volver.", ToolTipIcon.None); }, null));
            Unica.Escuchar(Unica.Relevo, () => ctx.Post(_ => Application.ExitThread(), null));
            if (conIcono) poner(); int libre = 0, quieto = 0;
            // Sin icono y sin nada pendiente, termina. Tras un minuto tranquilo, devuelve a Windows la memoria que no usa.
            var reloj = new System.Windows.Forms.Timer { Interval = 1000, Enabled = true };
            reloj.Tick += (s, e) => { if (com.Ocupada) quieto = 0; else if (++quieto == 60) Memoria.Soltar(); if (n != null || com.Ocupada) libre = 0; else if (++libre >= 2) Application.ExitThread(); };
            Application.Run(); reloj.Dispose(); com.Cerrar(); quitar(); GC.KeepAlive(m); return 0;
        }

        static NotifyIcon Icono(SynchronizationContext ctx)
        {
            var menu = new ContextMenuStrip(); var abrir = menu.Items.Add("Abrir Pkdor Streaming Menu"); abrir.Font = new Font(abrir.Font, FontStyle.Bold); var sun = menu.Items.Add(""); menu.Items.Add(new ToolStripSeparator()); var salir = menu.Items.Add("Salir");
            Icon ico; using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.ico")) ico = new Icon(s, SystemInformation.SmallIconSize);
            var n = new NotifyIcon { Icon = ico, Text = "Pkdor Streaming Menu", ContextMenuStrip = menu };
            abrir.Click += (s, e) => Abrir(); n.BalloonTipClicked += (s, e) => Abrir(); n.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) Abrir(); }; salir.Click += (s, e) => Unica.Avisar(Unica.FinBandeja);
            var son = new ToolStripMenuItem("Sonido"); menu.Items.Insert(2, son);
            foreach (var q in Sonido.Modos) { var k = q; var it = new ToolStripMenuItem(Sonido.Nombre(k)) { Tag = k }; son.DropDownItems.Add(it); it.Click += (s, e) => ThreadPool.QueueUserWorkItem(_ => { try { Sonido.Elegir(k); } catch (Exception x) { Log.Escribir("Sonido: " + x.Message); } }); }
            var alt = new ToolStripMenuItem("Salida de Windows"); menu.Items.Insert(3, alt);
            var mon = new ToolStripMenuItem("Monitor de rendimiento"); menu.Items.Insert(4, mon); foreach (var q in MonitorPantalla.Modos) { var k = q; var it = new ToolStripMenuItem(MonitorPantalla.Nombre(k)) { Tag = k }; mon.DropDownItems.Add(it); it.Click += (s, e) => MonitorPantalla.Elegir(k, null); }
            menu.Opening += (s, e) => {
                try { var l = Sonido.Salidas(); string ac = Sonido.SalidaActual(l); while (alt.DropDownItems.Count > 0) alt.DropDownItems[0].Dispose(); foreach (var q in l.Where(x => !x.Virtual)) { string id = q.Id; var it = new ToolStripMenuItem(q.Nombre) { Checked = id == ac }; it.Click += (a, b) => ThreadPool.QueueUserWorkItem(_ => { try { Sonido.ElegirSalida(id); } catch (Exception x) { Log.Escribir("Sonido: " + x.Message); } }); alt.DropDownItems.Add(it); } } catch (Exception x) { Log.Escribir("Sonido: " + x.Message); }
                string mo = Sonido.Modo, mm = MonitorPantalla.Modo; foreach (ToolStripMenuItem i in son.DropDownItems) i.Checked = (string)i.Tag == mo; foreach (ToolStripMenuItem i in mon.DropDownItems) i.Checked = (string)i.Tag == mm;
                bool on = Sunshine.EnMarcha(); sun.Text = on ? "Detener Sunshine" : "Iniciar Sunshine"; sun.Enabled = Sunshine.Existe; };
            sun.Click += (s, e) =>
            {
                bool on = Sunshine.EnMarcha(); if (on && MessageBox.Show(Sunshine.AvisoDetener, "Detener Sunshine", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
                // En otro hilo, para que el icono no se quede bloqueado mientras el servicio responde.
                ThreadPool.QueueUserWorkItem(_ => { string t; try { if (on) Sunshine.Detener(); else Sunshine.Arrancar(); t = on ? "Sunshine está detenido." : "Sunshine está en marcha."; } catch (Exception x) { Log.Escribir("Bandeja: " + x.Message); t = "No se pudo " + (on ? "detener" : "iniciar") + " Sunshine."; } ctx.Post(z => { if (n.Visible) n.ShowBalloonTip(4000, "Pkdor Streaming Menu", t, ToolTipIcon.None); }, null); });
            };
            return n;
        }
    }

    // Devuelve a Windows la memoria física que un proceso en reposo no está usando. Si la necesita, la recupera.
    public static class Memoria
    {
        [System.Runtime.InteropServices.DllImport("psapi.dll")] static extern bool EmptyWorkingSet(IntPtr h);
        public static void Soltar() { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); using (var p = Process.GetCurrentProcess()) EmptyWorkingSet(p.Handle); }
    }
}
