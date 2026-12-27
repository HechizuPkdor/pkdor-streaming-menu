// Lo que ocurre alrededor de una transmisión: atajos, menú sobre el juego, monitor en pantalla y suspensión al terminar. Vive en el proceso de fondo (Bandeja.cs).
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace Pkdor
{
    public class Compania
    {
        public const string Cambio = Unica.P + "CompaniaCambio", AbrirMenu = Unica.P + "AbrirMenu";
#if PRUEBA
        // "segundos transmitiendo,segundos hasta suspender", y ",real" para comprobar también si se puede despertar: hace todo menos suspender de verdad.
        static readonly string[] Falsa = (Environment.GetEnvironmentVariable("PKDOR_SIMULAR") ?? "").Split(',');
        static bool Simular { get { return Falsa.Length >= 2; } }
        static bool SinRevisar { get { return Falsa.Length == 2; } }
        static bool Transmite(double s) { return Simular ? s < int.Parse(Falsa[0]) : HaySunshine() && Sonido.Transmitiendo(); }
        static int Limite(Ajustes a) { return Simular ? int.Parse(Falsa[1]) : a.SuspenderTras * 60; }
        static void Dormir(string m) { if (Simular) Log.Escribir("SIMULADO: se suspendería ahora"); else Energia.Suspender(m); }
#else
        const bool Simular = false, SinRevisar = false;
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
            [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
            public Action Atajo; readonly Mandos mandos; public Oyente(Mandos m) { mandos = m; CreateHandle(new CreateParams { Parent = (IntPtr)(-3) }); }
            public bool Registrar(int[] t) { UnregisterHotKey(Handle, 1); uint m, k; return Teclas.Registrable(t, out m, out k) && Win.RegisterHotKey(Handle, 1, m, k); }
            public void Quitar() { UnregisterHotKey(Handle, 1); }
            protected override void WndProc(ref Message m) { if (m.Msg == 0x0312) Atajo(); else if (m.Msg == 0x00FF) mandos.Recibir(m.LParam); base.WndProc(ref m); }
        }

        readonly Mandos mandos = new Mandos(); readonly LectorMando lector = new LectorMando(); readonly Stopwatch t = Stopwatch.StartNew(); readonly Oyente oyente; readonly SynchronizationContext ctx;
        readonly System.Windows.Forms.Timer rapido = new System.Windows.Forms.Timer { Interval = 40 }, segundero = new System.Windows.Forms.Timer { Interval = 1000 }; System.Threading.Timer lento;
        Ajustes a; DateTime leido; string dicho; MenuJuego menu; AvisoSuspension aviso; EsperaSuspension espera; MonitorPantalla monitor; bool registrado, abajo, escuchando, manual; Action final; long cerrado = -1; long ultimo = -1000;
        volatile bool activa; bool hubo; double visto, faltaDesde = -1; int mirando;

        // Mientras haya algo entre manos, el proceso de fondo no se cierra aunque se quite el icono.
        public bool Ocupada { get { return HayMenu || cerrado >= 0 || activa || hubo || espera != null || Sesion.Viva || t.Elapsed.TotalSeconds < 90 && porSunshine; } } readonly bool porSunshine;
        bool HayMenu { get { return menu != null && !menu.IsDisposed; } }

        public Compania(SynchronizationContext c, bool sunshine)
        {
            ctx = c; porSunshine = sunshine; oyente = new Oyente(mandos) { Atajo = () => Alternar(false, "teclado") }; Leer();
            Unica.Escuchar(Cambio, () => ctx.Post(_ => Leer(), null)); Unica.Escuchar(AbrirMenu, () => ctx.Post(_ => Alternar(false, "ventana"), null)); Unica.Escuchar(MonitorPantalla.Cambio, () => ctx.Post(_ => { manual = MonitorPantalla.Modo != MonitorPantalla.No; Mostrar(); }, null));
            rapido.Tick += (s, e) => Mirar(); segundero.Tick += (s, e) => Segundo(); segundero.Start();
            // Ver si se transmite puede tardar: se mira en otro hilo.
            lento = new System.Threading.Timer(_ => { if (Interlocked.Exchange(ref mirando, 1) == 1) return; try { Sonido.Vigilar(); bool si = Transmite(t.Elapsed.TotalSeconds); if (si && !activa) Log.Escribir("Transmisión detectada"); activa = si; } catch (Exception x) { Log.Escribir("Transmisión: " + x.Message); } finally { mirando = 0; } }, null, 500, 3000);
        }
        public void Cerrar() { Pausa.Soltar(); lento.Dispose(); rapido.Dispose(); segundero.Dispose(); if (monitor != null) monitor.Close(); if (HayMenu) menu.Close(); oyente.DestroyHandle(); }

        void Leer()
        {
            leido = Fecha; a = Ajustes.Leer(); registrado = a.MenuJuego && oyente.Registrar(a.MenuTeclas); if (!a.MenuJuego) oyente.Quitar();
            string d = "Menú del juego: " + (!a.MenuJuego ? "desactivado" : "teclado " + Teclas.Nombre(a.MenuTeclas) + (registrado ? "" : " (solo al transmitir)") + ", mando " + Botones.Nombre(a.MenuMando, false) + (a.MenuPausa ? ", detiene el juego" : ", sin detener el juego")); if (d != dicho) Log.Escribir(dicho = d); Ritmo();
        }
        // El aviso de la ventana despierta a un solo proceso, y si hay dos versiones abiertas puede no ser este: también se mira el archivo.
        // Se le da medio segundo, para no leerlo mientras se está escribiendo.
        static DateTime Fecha { get { return File.GetLastWriteTimeUtc(Rutas.Ajustes); } }
        void AlDia() { var f = Fecha; if (f != leido && Math.Abs((DateTime.UtcNow - f).TotalMilliseconds) > 500) Leer(); }
        // Los mandos y las combinaciones especiales solo se leen al transmitir o con el menú abierto: en reposo no se gasta nada.
        void Ritmo()
        {
            bool si = a.MenuJuego && activa && espera == null || HayMenu || cerrado >= 0; if (rapido.Enabled != si) rapido.Enabled = si;
            if (si != escuchando) { escuchando = si; if (si) mandos.Escuchar(oyente.Handle); else mandos.Callar(); }
        }

        void Mirar()
        {
            try
            {
                var b = mandos.Leer(); if (cerrado >= 0) { Reanudar(b); return; }
                string o = lector.Paso(b, a.MenuJuego ? a.MenuMando : Boton.Nada, HayMenu, t.ElapsedMilliseconds);
                if (o == "abrir") Alternar(true, "mando"); else if (o != null && HayMenu) menu.Orden(o);
                bool ya = a.MenuJuego && Teclas.Estan(a.MenuTeclas); if (ya && !abajo) Alternar(false, "teclado"); abajo = ya; if (!HayMenu) Ritmo();
            }
            catch (Exception x) { Log.Escribir("Menú del juego: " + x); }
        }
        // Windows y la lectura directa pueden avisar de la misma pulsación: la segunda se ignora.
        void Alternar(bool mando, string como)
        {
            if (Grabando.Ahora || cerrado >= 0 || t.ElapsedMilliseconds - ultimo < 400) return; ultimo = t.ElapsedMilliseconds;
            try { if (HayMenu) { menu.Orden("cerrar"); return; } AlDia(); Log.Escribir("Menú del juego: abierto con " + como); menu = MenuJuego.Abrir(mando, mandos.EsPlayStation); menu.FormClosed += (s, e) => { final = ((MenuJuego)s).Final; cerrado = t.ElapsedMilliseconds; Ritmo(); }; Ritmo(); Detener(menu); } catch (Exception e) { Log.Escribir("Menú del juego: " + e); }
        }

        // Se da un momento al juego para enterarse de que ya no está delante; así no parece colgado.
        async void Detener(MenuJuego m)
        {
            if (!a.MenuPausa || m.Juego == IntPtr.Zero) { Log.Escribir("Juego sin detener: " + (a.MenuPausa ? "no hay ninguno delante" : "está desactivado en Menú del juego")); return; } await System.Threading.Tasks.Task.Delay(180);
            try { if (menu != m || !HayMenu) return; string no = Pausa.Poner(m.Juego); Log.Escribir(no == null ? "Juego detenido" : "Juego sin detener: " + no); } catch (Exception e) { Log.Escribir("Pausa del juego: " + e.Message); Pausa.Soltar(); }
        }
        // El juego vuelve cuando se sueltan los botones: así no recibe la pulsación con la que se cerró el menú.
        void Reanudar(Boton b)
        {
            if (b != Boton.Nada && t.ElapsedMilliseconds - cerrado < 1500) return; cerrado = -1; var f = final; final = null; Pausa.Soltar(); menu = null;
            try { if (f != null) f(); } catch (Exception e) { Log.Escribir("Menú del juego: " + e.Message); } Ritmo(); GC.Collect();
        }

        // El monitor se ve al transmitir, o si se acaba de activar a mano.
        void Mostrar()
        {
            bool ver = MonitorPantalla.Modo != MonitorPantalla.No && (activa || manual);
            if (!ver) { if (monitor != null) { monitor.Close(); monitor = null; System.Threading.Tasks.Task.Delay(2500).ContinueWith(_ => Memoria.Soltar()); } return; }
            try { if (monitor == null) monitor = new MonitorPantalla(); monitor.Leer(); } catch (Exception e) { Log.Escribir("Monitor: " + e); if (monitor != null) { monitor.Close(); monitor = null; } manual = false; }
        }

        void Segundo()
        {
            AlDia(); if (monitor != null) monitor.AlDia(); double ahora = t.Elapsed.TotalSeconds; if (activa) { visto = ahora; hubo = true; }
            Ritmo(); if (monitor == null ? activa && MonitorPantalla.Modo != MonitorPantalla.No : !(activa || manual)) Mostrar();
            if (activa) { if (espera != null) { espera = null; QuitarAviso(); Log.Escribir("Suspensión cancelada: hay otra transmisión"); } return; }
            if (!hubo) return;
            if (espera == null)
            {
                if (ahora - visto < 15) return; // un corte corto no cuenta como final
                if (a.SuspenderTras == 0) { hubo = Sesion.Viva; return; } // con pantalla virtual, la partida puede seguir abierta en Sunshine
                // Al volver de una suspensión, la red tarda unos segundos: se insiste antes de rendirse.
                var falta = SinRevisar ? null : Energia.Falta(); if (falta != null)
                {
                    if (faltaDesde < 0) faltaDesde = ahora; if (!falta.Duda && ahora - faltaDesde < 60) return;
                    Log.Escribir(falta.Duda ? "No se suspende: aún no se ha confirmado que Moonlight pueda despertar el PC" : "No se suspende. " + falta.Nombre + ": " + falta.Texto); Acabar(); return;
                }
                manual = false; Mostrar(); if (HayMenu) menu.Close();
                espera = new EsperaSuspension(Limite(a), Energia.UltimoUso(), ahora); Log.Escribir("Transmisión terminada; el PC se suspenderá en " + a.SuspenderTras + " min si nadie lo usa");
            }
            int f = a.SuspenderTras == 0 ? -1 : espera.Faltan(Energia.UltimoUso(), Energia.Ocupado(), ahora);
            if (f < 0) { Log.Escribir("Suspensión cancelada: alguien está usando el PC"); Acabar(); return; }
            if (f > EsperaSuspension.Aviso) { QuitarAviso(); return; }
            if (f > 0) { if (aviso == null) aviso = new AvisoSuspension(); aviso.Poner(f); return; }
            Acabar(); try { Dormir("la transmisión terminó hace " + a.SuspenderTras + " min"); } catch (Exception x) { Log.Escribir("Suspensión: " + x.Message); }
        }
        void QuitarAviso() { if (aviso != null) { aviso.Close(); aviso = null; } }
        void Acabar() { espera = null; hubo = false; faltaDesde = -1; QuitarAviso(); }
    }
}
