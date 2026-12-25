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
[assembly: AssemblyVersion("1.0.0.0")]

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
#if PRUEBA
                if (orden == "prueba") return Pruebas.Ejecutar(a[1]);
                if (orden == "prueba-basica") return PruebasBasicas.Ejecutar(a[1]);
#endif
            }
            catch (Exception e) { Log.Escribir("ERROR en '" + orden + "': " + e); return 0; } // nunca bloquear Sunshine
            Rutas.Migrar();
            var app = new Application(); app.Run(new Ventana().W);
            return 0;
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
            Operaciones.Iniciar(w, h, hz, hdr, c.SoloVirtual ? Modo.Solo : Modo.Principal, true);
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
                Win.SetTimer(IntPtr.Zero, IntPtr.Zero, 3000, IntPtr.Zero);
                int ausente = 0; MSG msg;
                while (Win.GetMessageW(out msg, IntPtr.Zero, 0, 0) > 0)
                {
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
