// Entrada del programa: ventana y órdenes "iniciar", "terminar" y "vigilar".
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

[assembly: AssemblyTitle("Pkdor Streaming Menu")]

namespace Pkdor
{
    public static class Programa
    {
        [STAThread]
        public static int Main(string[] a)
        {
            string orden = a.Length > 0 ? a[0] : "";
            try
            {
                if (orden == "iniciar") return IniciarDesdeSunshine();
                if (orden == "terminar") { Operaciones.Terminar(); return 0; }
                if (orden == "vigilar") return Vigilar(a.Length > 1 && a[1] == "sunshine");
                if (orden == "regreso") return Regreso();
                if (orden == "medir") return EnMedida();
                if (orden == "bandeja") return EnBandeja(true);
                if (orden == "sonido") return Sonido.Ejecutar();
                if (orden == "compania") return EnBandeja(false);
#if PRUEBA
                if (orden == "prueba-relevo") { Bandeja.Relevar(); return Bandeja.EnMarcha ? 1 : 0; }
                if (orden == "prueba-salida") { Sonido.ElegirSalida(a[1]); return 0; }
                if (orden == "prueba-grabar") return PruebasGrabar.Ejecutar(a[1]);
                if (orden == "prueba-latido") { while (true) { File.AppendAllText(a[1], Privacidad.Limpiar(".")); Thread.Sleep(40); } }
                if (orden == "prueba-pausa") { Pausa.Poner(int.Parse(a[1])); Thread.Sleep(20000); return 0; }
                if (orden == "prueba") return Pruebas.Ejecutar(a[1]);
                if (orden == "prueba-mando") return Pruebas.Mando(a[1]);
                if (orden == "prueba-basica") return PruebasBasicas.Ejecutar(a[1]);
#endif
            }
            catch (Exception e) { Log.Escribir("ERROR en '" + orden + "': " + e); return 0; } // nunca bloquear Sunshine
            return Abrir(orden == "reabrir");
        }

        // En métodos aparte: así los procesos en segundo plano no cargan la parte gráfica y ocupan menos memoria.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static int EnMedida() { return Grabacion.Ejecutar(); }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static int EnBandeja(bool icono) { return Bandeja.Ejecutar(icono); }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static int Abrir(bool esperar)
        {
            Mutex m; if (!Unica.Tomar("PkdorStreaming.Ventana", esperar ? 10000 : 0, out m)) { Unica.Avisar(Unica.Mostrar); return 0; }
            Unica.Avisar(Unica.FinAntigua); if (esperar) Bandeja.Relevar(); Rutas.Migrar(); ProtegerDatos();
            // Restos de versiones anteriores: la clave recordada y la medición de red ya no se usan.
            foreach (var f in new[] { "acceso.bin", "conexion.json" }) try { File.Delete(System.IO.Path.Combine(Rutas.Datos, f)); } catch (Exception e) { Log.Escribir("Limpieza: " + e.Message); }
            // Si el PC se apagó a mitad de una transmisión, los ajustes de Windows se quedaron puestos.
            if (!Sesion.Viva) try { AjustesWindows.AlTerminar(); } catch (Exception e) { Log.Escribir("Ajustes de Windows: " + e.Message); }
            var app = new Application(); var v = new Ventana(); bool apagando = false; app.SessionEnding += (s, e) => apagando = true;
            Bandeja.Asegurar();
            Unica.Escuchar(Unica.Mostrar, () => v.W.Dispatcher.BeginInvoke(new Action(v.Traer)));
            app.Run(v.W);
            if (!v.Forzada && !apagando) { Bandeja.Asegurar(); Unica.Avisar(Unica.AvisoBandeja); }
            GC.KeepAlive(m); return 0;
        }
        static void ProtegerDatos()
        {
            try { Privacidad.Proteger(Rutas.Datos); } catch (Exception e) { Log.Escribir("No se pudo proteger la carpeta de datos: " + e.Message); }
            try { Privacidad.LimpiarArchivo(Rutas.Registro); Privacidad.LimpiarArchivo(System.IO.Path.Combine(Rutas.Datos, "lanzador.log")); } catch (Exception e) { Log.Escribir("No se pudo limpiar el registro: " + e.Message); }
        }
        static int Entorno(string n, int def)
        {
            double v; return double.TryParse(Environment.GetEnvironmentVariable(n), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) ? (int)Math.Round(v) : def;
        }

        static int IniciarDesdeSunshine()
        {
            var c = Ajustes.Leer();
            int w = Entorno("SUNSHINE_CLIENT_WIDTH", c.Ancho), h = Entorno("SUNSHINE_CLIENT_HEIGHT", c.Alto), hz = Entorno("SUNSHINE_CLIENT_FPS", c.Hz);
            bool hdr = c.Hdr == "si" || (c.Hdr == "auto" && Environment.GetEnvironmentVariable("SUNSHINE_CLIENT_HDR") == "true");
            try { Sonido.AlIniciar(); } catch (Exception e) { Log.Escribir("Sonido: " + e.Message); }
            try { Bandeja.AlIniciar(); } catch (Exception e) { Log.Escribir("Menú del juego: " + e.Message); }
            try { AjustesWindows.AlIniciar(); } catch (Exception e) { Log.Escribir("Ajustes de Windows: " + e.Message); }
            // Si la pantalla falla, Iniciar ya lo registra; los ajustes de Windows se deshacen porque no habrá vigilante que lo haga.
            try { Operaciones.Iniciar(w, h, hz, hdr, c.SoloVirtual ? Modo.Solo : Modo.Principal, true); } catch { AjustesWindows.AlTerminar(); throw; }
            return 0;
        }

        // Tras una sesión sin monitor físico, espera a que se encienda alguno.
        static int Regreso()
        {
            using (var m = new Mutex(false, "PkdorStreaming.Regreso"))
            {
                bool mio; try { mio = m.WaitOne(0); } catch (AbandonedMutexException) { mio = true; }
                if (!mio) return 0;
                while (true)
                {
                    Thread.Sleep(3000);
                    try { if (Operaciones.AtenderRegreso()) return 0; } catch (Exception e) { Log.Escribir("Regreso: " + e.Message); }
                }
            }
        }

        // Acompaña a la sesión: atajo de emergencia y restauración si Sunshine se cierra sin avisar.
        static int Vigilar(bool sunshine)
        {
            using (var m = new Mutex(false, "PkdorStreaming.Vigilante"))
            {
                bool mio; try { mio = m.WaitOne(2000); } catch (AbandonedMutexException) { mio = true; }
                if (!mio) return 0;
                if (!Win.RegisterHotKey(IntPtr.Zero, 1, 1 | 2 | 4, 0x79)) Log.Escribir("No se pudo registrar el atajo de emergencia");
                if (!Win.RegisterHotKey(IntPtr.Zero, 2, 1 | 2 | 4, 0x78)) Log.Escribir("No se pudo registrar el atajo de sonido");
                Win.SetTimer(IntPtr.Zero, IntPtr.Zero, 3000, IntPtr.Zero);
                int ausente = 0; MSG msg;
                while (Win.GetMessageW(out msg, IntPtr.Zero, 0, 0) > 0)
                {
                    if (msg.message == 0x0312 && msg.wParam == (IntPtr)2) { try { Sonido.Elegir(Sonido.Siguiente(Sonido.Modo)); } catch (Exception e) { Log.Escribir("Sonido: " + e.Message); } continue; }
                    if (msg.message == 0x0312) { Log.Escribir("Atajo de emergencia"); Operaciones.Terminar(); return 0; }
                    if (msg.message != 0x0113) continue;
                    if (!File.Exists(Rutas.Estado)) return 0;
                    if (!sunshine) continue;
                    var ps = Process.GetProcessesByName("sunshine"); ausente = ps.Length == 0 ? ausente + 1 : 0;
                    foreach (var p in ps) p.Dispose();
                    if (ausente >= 3) { Log.Escribir("Sunshine se cerró; se restauran los monitores"); Operaciones.Terminar(); return 0; }
                }
                return 0;
            }
        }
    }
}
