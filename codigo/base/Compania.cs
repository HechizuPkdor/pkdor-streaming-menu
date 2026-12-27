// Proceso que acompaña a cada transmisión: abre el menú sobre el juego y, al terminar, suspende el PC si se ha pedido.
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace Pkdor
{
    public static class Compania
    {
        const string Nombre = "PkdorStreaming.Compania"; public const string Cambio = "PkdorStreaming.CompaniaCambio";
        static bool EnMarcha { get { Mutex m; if (!Mutex.TryOpenExisting(Nombre, out m)) return false; m.Dispose(); return true; } }
        static bool HaceFalta(Ajustes a) { return a.MenuJuego || a.SuspenderTras > 0; }
        static void Lanzar() { Process.Start(new ProcessStartInfo(Rutas.Exe, "compania") { UseShellExecute = true }); }

        public static void AlIniciar() { if (HaceFalta(Ajustes.Leer()) && !EnMarcha) Lanzar(); }
        // Lo llaman cada pocos segundos la ventana y el icono junto al reloj, por si Sunshine no avisa.
        public static void Vigilar()
        {
            try { if (!EnMarcha && HaySunshine() && HaceFalta(Ajustes.Leer()) && Sonido.Transmitiendo()) { Log.Escribir("Menú del juego: transmisión detectada"); Lanzar(); } }
            catch (Exception e) { Log.Escribir("Menú del juego: " + e.Message); }
        }
#if PRUEBA
        // "segundos transmitiendo,segundos hasta suspender": hace todo menos suspender de verdad.
        static readonly string[] Falsa = (Environment.GetEnvironmentVariable("PKDOR_SIMULAR") ?? "").Split(',');
        static bool Simular { get { return Falsa.Length == 2; } }
        static bool Transmite(double s) { return Simular ? s < int.Parse(Falsa[0]) : HaySunshine() && Sonido.Transmitiendo(); }
        static int Limite(Ajustes a) { return Simular ? int.Parse(Falsa[1]) : a.SuspenderTras * 60; }
        static void Dormir(string m) { if (Simular) Log.Escribir("SIMULADO: se suspendería ahora"); else Energia.Suspender(m); }
#else
        const bool Simular = false;
        static bool Transmite(double s) { return HaySunshine() && Sonido.Transmitiendo(); }
        static int Limite(Ajustes a) { return a.SuspenderTras * 60; }
        static void Dormir(string m) { Energia.Suspender(m); }
#endif
        static bool HaySunshine() { var ps = Process.GetProcessesByName("sunshine"); foreach (var p in ps) p.Dispose(); return ps.Length > 0; }

        public static void TerminarTransmision()
        {
            Log.Escribir("Transmisión terminada desde el menú"); Sunshine.ReiniciarServicio();
            // Si Sunshine no llegó a avisar al cerrarse, los monitores se restauran aquí.
            Thread.Sleep(2000); if (File.Exists(Rutas.Estado)) Operaciones.Terminar();
        }

        // Ventana invisible que recibe el atajo de teclado y los mandos de PlayStation.
        class Oyente : NativeWindow
        {
            readonly Action atajo; readonly Mandos mandos;
            public Oyente(Action a, Mandos m) { atajo = a; mandos = m; CreateHandle(new CreateParams { Parent = (IntPtr)(-3) }); if (!Win.RegisterHotKey(Handle, 1, 1 | 2 | 4 | 0x4000, 0x7A)) Log.Escribir("No se pudo registrar el atajo del menú"); m.Escuchar(Handle); }
            protected override void WndProc(ref Message m) { if (m.Msg == 0x0312) atajo(); else if (m.Msg == 0x00FF) mandos.Recibir(m.LParam); base.WndProc(ref m); }
        }

        public static int Ejecutar()
        {
            Mutex mu; if (!Unica.Tomar(Nombre, 0, out mu)) return 0;
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            var ctx = new WindowsFormsSynchronizationContext(); SynchronizationContext.SetSynchronizationContext(ctx);
            var a = Ajustes.Leer(); var mandos = new Mandos(); var lector = new LectorMando(); var t = Stopwatch.StartNew(); MenuJuego menu = null; Oyente oyente = null; AvisoSuspension aviso = null; EsperaSuspension espera = null;
            Action<bool> abrir = mando => { try { if (menu != null && !menu.IsDisposed) { menu.Orden("cerrar"); return; } menu = MenuJuego.Abrir(mando); } catch (Exception e) { Log.Escribir("Menú del juego: " + e); } };
            Unica.Escuchar(Cambio, () => ctx.Post(_ => a = Ajustes.Leer(), null));
            if (a.MenuJuego) oyente = new Oyente(() => abrir(false), mandos);

            var rapido = new System.Windows.Forms.Timer { Interval = 40, Enabled = a.MenuJuego };
            rapido.Tick += (s, e) =>
            {
                bool hay = menu != null && !menu.IsDisposed; string o = lector.Paso(mandos.Leer(), Combinacion.Botones(a.MenuMando), hay, t.ElapsedMilliseconds);
                try { if (o == "abrir") abrir(true); else if (o != null && hay) menu.Orden(o); } catch (Exception x) { Log.Escribir("Menú del juego: " + x); }
            };

            // Ver si se sigue transmitiendo puede tardar: se mira en otro hilo.
            int mirando = 0; bool activa = true, hubo = false; double visto = 0;
            var lento = new System.Threading.Timer(_ => { if (Interlocked.Exchange(ref mirando, 1) == 1) return; try { activa = Transmite(t.Elapsed.TotalSeconds); if (activa) { visto = t.Elapsed.TotalSeconds; hubo = true; } } finally { mirando = 0; } }, null, 0, 3000);
            var segundero = new System.Windows.Forms.Timer { Interval = 1000, Enabled = true };
            segundero.Tick += (s, e) =>
            {
                double ahora = t.Elapsed.TotalSeconds;
                if (activa && ahora - visto < 15) { if (espera != null) { espera = null; if (aviso != null) { aviso.Close(); aviso = null; } rapido.Enabled = a.MenuJuego; } return; }
                if (espera == null)
                {
                    // Un corte corto no cuenta como final.
                    if (ahora - visto < (hubo ? 15 : 90)) return;
                    if (Sesion.Viva && a.SuspenderTras == 0) return; // la partida sigue abierta en Sunshine
                    if (!hubo || a.SuspenderTras == 0) { Application.ExitThread(); return; }
                    if (!Simular && !Energia.Lista) { Log.Escribir("No se suspende: falta algo para poder despertar el PC desde Moonlight"); Application.ExitThread(); return; }
                    rapido.Enabled = false; if (menu != null && !menu.IsDisposed) menu.Close();
                    espera = new EsperaSuspension(Limite(a), Energia.UltimoUso(), ahora); Log.Escribir("Transmisión terminada; el PC se suspenderá en " + a.SuspenderTras + " min si nadie lo usa");
                }
                int f = a.SuspenderTras == 0 ? -1 : espera.Faltan(Energia.UltimoUso(), Energia.Ocupado(), ahora);
                if (f < 0) { Log.Escribir("Suspensión cancelada: alguien está usando el PC"); Application.ExitThread(); return; }
                if (f > EsperaSuspension.Aviso) { if (aviso != null) { aviso.Close(); aviso = null; } return; }
                if (f > 0) { if (aviso == null) aviso = new AvisoSuspension(); aviso.Poner(f); return; }
                segundero.Stop(); if (aviso != null) aviso.Close(); try { Dormir("la transmisión terminó hace " + a.SuspenderTras + " min"); } catch (Exception x) { Log.Escribir("Suspensión: " + x.Message); } Application.ExitThread();
            };
            Application.Run(); lento.Dispose(); if (oyente != null) oyente.DestroyHandle(); GC.KeepAlive(mu); return 0;
        }
    }
}
