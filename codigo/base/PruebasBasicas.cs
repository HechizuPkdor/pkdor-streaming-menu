// Comprobaciones que no necesitan Sunshine, driver ni juegos: las ejecuta GitHub con cada cambio.
#if PRUEBA
using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;

namespace Pkdor
{
    public static class PruebasBasicas
    {
        static readonly StringBuilder o = new StringBuilder(); static int mal;
        static void V(string n, bool ok) { o.AppendLine((ok ? "OK    " : "FALLO ") + n); if (!ok) mal++; }

        public static int Ejecutar(string dir)
        {
            try
            {
                V("estructuras de Windows", Marshal.SizeOf(typeof(PATH_INFO)) == 72 && Marshal.SizeOf(typeof(MODE_INFO)) == 64 && Marshal.SizeOf(typeof(DEVMODE)) == 220 && Marshal.SizeOf(typeof(SP_DEVINFO_DATA)) == 32);

                string x = Path.Combine(dir, "ci-vdd.xml"); File.Delete(x); Driver.EscribirModos(x, 2880, 1800, 90); Driver.EscribirModos(x, 3024, 1964, 120); var m = Driver.Modos(x);
                V("driver: modo pedido primero y conserva el anterior", m[0].SequenceEqual(new[] { 3024, 1964, 120 }) && m.Any(q => q[0] == 2880 && q[1] == 1800));
                V("driver: sin duplicados y dentro del límite", m.Select(q => string.Join("x", q)).Distinct().Count() == m.Count && m.All(q => Driver.Cabe(q[0], q[1], q[2])));
                bool r = false; try { Driver.Validar(7680, 4320, 240); } catch { r = true; } V("driver: rechaza modos imposibles", r);

                string exe = @"C:\X\Pkdor Streaming Menu.exe", conf = "encoder = nvenc\nglobal_prep_cmd = [{\"do\":\"\\\"C:\\\\V\\\\PantallaVirtual.exe\\\" iniciar\",\"undo\":\"\"},{\"do\":\"otro ] [\",\"undo\":\"\"}]\nupnp = enabled\n";
                string c1 = Sunshine.Editar(conf, true, exe), c0 = Sunshine.Editar(c1, false, exe);
                V("sunshine.conf: conectar", !c1.Contains("PantallaVirtual") && c1.Contains("Pkdor Streaming Menu.exe") && c1.Contains("otro ] [") && c1.EndsWith("\nupnp = enabled\n") && Sunshine.Editar(c1, true, exe) == c1);
                V("sunshine.conf: desconectar", !c0.Contains("Pkdor") && c0.Contains("otro ] [") && c0.StartsWith("encoder = nvenc\n"));
                V("sunshine.conf: vacío", Sunshine.Editar(Sunshine.Editar("a = 1\n", true, exe), false, exe) == "a = 1\n");

                Func<string, string> car = id => Path.Combine(dir, "ci-car", Path.GetFileName(Caratulas.Archivo(id)));
                string apps = "{\"apps\":[{\"name\":\"Desktop\",\"image-path\":\"desktop.png\"},{\"name\":\"Steam Big Picture\",\"cmd\":\"steam://open/bigpicture\"}],\"env\":{\"A\":\"1\"}}";
                var j = new Juego { id = "steam:1", nombre = "Año \"1\" $", abrir = "steam://rungameid/1" };
                string a1 = ListaSunshine.Editar(apps, new[] { j }, new string[0], new string[0], car, @"C:\X\Pkdor Lanzador.exe"); var l = ListaSunshine.Apps(ListaSunshine.Leer(a1));
                V("lista: añade al final y conserva el resto", l.Count == 3 && ListaSunshine.Nombre(l[0]) == "Desktop" && ListaSunshine.IdDe(l[2]) == "steam:1" && ListaSunshine.Nombre(l[2]) == "Año \"1\" $$" && a1.Contains("\"A\": \"1\""));
                V("lista: repetir no cambia nada", ListaSunshine.Editar(a1, new[] { j }, new string[0], new string[0], car, @"C:\X\Pkdor Lanzador.exe") == a1);
                V("lista: quitar", ListaSunshine.Apps(ListaSunshine.Leer(ListaSunshine.Editar(a1, new Juego[0], new[] { "steam:1", "tienda:steam" }, new[] { "Desktop" }, car, "L"))).Count == 0);

                Caratulas.Crear(car("steam:1"), "Juego de prueba", Environment.GetFolderPath(Environment.SpecialFolder.Windows) + @"\explorer.exe", false);
                var im = Caratulas.Leer(car("steam:1"), 0); V("carátula: PNG de 600 x 900", im != null && im.PixelWidth == 600 && im.PixelHeight == 900);

                new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; var v = new Ventana(); V("la ventana y todos los módulos cargan", v.Modulos.Count > 0 && v.Modulos.All(q => q.Vista != null && q.Nombre != ""));
            }
            catch (Exception e) { o.AppendLine("EXCEPCIÓN " + e); mal++; }
            File.WriteAllText(Path.Combine(dir, "resultado-basicas.txt"), o.ToString(), new UTF8Encoding(true)); return mal;
        }
    }
}
#endif
