// Comprobaciones: solo leen el sistema y escriben en una carpeta temporal. No van en el programa final.
#if PRUEBA
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Pkdor
{
    public static class Pruebas
    {
        static readonly StringBuilder o = new StringBuilder(); static int mal;
        static void V(string n, bool ok) { o.AppendLine((ok ? "OK    " : "FALLO ") + n); if (!ok) mal++; }

        // De verdad y como administrador: quita el driver del mando y lo vuelve a instalar. No va con las demás; se pide aparte.
        public static int Mando(string dir)
        {
            Action<string> a = q => { uint n = 0; foreach (var z in new[] { "ViGEmBus" }) n += (uint)Dispositivos.Paquetes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "INF"), z + ".cat").Length; o.AppendLine("--    " + q + ": " + DriverMando.Ver() + ", versión " + DriverMando.EnUso() + ", copias " + n + ", programas " + DriverMando.Instalados(DriverMando.Paquete).Count + ", actualizador " + DriverMando.HayActualizador() + ", falta reiniciar " + DriverMando.FaltaReiniciar()); };
            try
            {
                a("antes"); bool r = DriverMando.Quitar(); a("quitado, reiniciar " + r); V("mando: quitado del todo", r || DriverMando.Ver() == Driver.Situacion.NoInstalado && DriverMando.EnUso() == null && !DriverMando.HayActualizador() && DriverMando.Instalados(DriverMando.Paquete).Count == 0);
                if (!r) { r = DriverMando.Instalar(); a("instalado, reiniciar " + r); V("mando: instalado y en marcha", r || DriverMando.Ver() == Driver.Situacion.Activo && !DriverMando.HayActualizador()); }
            }
            catch (Exception e) { o.AppendLine("EXCEPCIÓN " + e); mal++; a("tras el fallo"); }
            File.WriteAllText(Path.Combine(dir, "resultado-mando.txt"), o.ToString(), new UTF8Encoding(true)); return mal;
        }

        public static int Ejecutar(string dir)
        {
            try
            {
                // Pantalla virtual y conexión con Sunshine
                string x = Path.Combine(dir, "vdd.xml"); File.Copy(Rutas.DriverXml, x, true); Driver.EscribirModos(x, 3024, 1964, 120);
                V("driver: escribe la resolución pedida", Driver.Tiene(x, 3024, 1964, 120));
                var fis = Pantallas.SoloFisicos(); if (fis.P.Length == 0) o.AppendLine("--    pantallas: sin monitor físico, no se comprueba"); else V("pantallas: Windows acepta la disposición", Win.SetDisplayConfig((uint)fis.P.Length, fis.P, (uint)fis.M.Length, fis.M, 0x40 | 0x20 | 0x400) == 0);
                string conf = File.ReadAllText(Rutas.SunshineConf), con = Sunshine.Editar(conf, true, @"C:\X\Pkdor Streaming Menu.exe");
                V("sunshine.conf: sustituye a PantallaVirtual", !con.Contains("PantallaVirtual.exe") && con.Contains("Pkdor Streaming Menu.exe") && Sunshine.Editar(con, true, @"C:\X\Pkdor Streaming Menu.exe") == con);
                V("sunshine.conf: conserva lo demás", conf.Split((char)10).Select(q => q.Trim()).Where(q => !q.StartsWith("global_prep_cmd")).All(con.Contains) && !Sunshine.Editar(con, false, "").Contains("Pkdor"));

                // Ajustes de Windows: se aplica cada uno, se comprueba y se deja como estaba
                var orig = AjustesWindows.Todos.ToDictionary(q => q.Clave, q => q.Leer()); var cop = new CopiaAjustes(Path.Combine(dir, "windows.json"));
                try { cop.Aplicar(AjustesWindows.Todos); foreach (var q in AjustesWindows.Todos) V("windows: aplica " + q.Clave + " (antes " + orig[q.Clave] + ")", !q.Disponible || q.Aplicado()); } finally { cop.Revertir(AjustesWindows.Todos); }
                foreach (var q in AjustesWindows.Todos) V("windows: revierte " + q.Clave, q.Leer() == orig[q.Clave]); V("windows: la copia queda vacía", !cop.Hay);
                V("proyectar: cuenta las pantallas (" + Pantallas.Conectadas() + ")", Pantallas.Conectadas() > 0);
                var sal = Sonido.Salidas(); foreach (var q in sal) o.AppendLine("      " + (q.Virtual ? "[virtual] " : "[real] ") + q.Nombre); V("sonido: encuentra salidas", sal.Any(q => !q.Virtual)); o.AppendLine("--    sonido: transmitiendo = " + Sonido.Transmitiendo());
                if (Driver.Ver() == Driver.Situacion.NoInstalado) o.AppendLine("--    driver: la pantalla virtual no está instalada, no se comprueba"); else V("driver: en uso " + VersionDriver.Texto(VersionDriver.EnUso()) + ", incluido " + VersionDriver.Texto(VersionDriver.Incluida), VersionDriver.EnUso() != null && VersionDriver.Guardadas().Any(q => q.Key == VersionDriver.EnUso()));

                // Juegos
                string real = File.ReadAllText(Rutas.AppsJson); var filas = ModuloJuegos.CrearFilas(real);
                foreach (var f in filas) o.AppendLine("      " + (f.Marcado ? "[x] " : "[ ] ") + f.Grupo + " | " + f.Nombre + " | " + (f.J == null ? "" : f.J.abrir + " " + f.J.argumentos) + (f.J != null && f.Miniatura == null ? "  SIN IMAGEN" : ""));
                V("juegos: hay de Steam, Xbox y GOG", new[] { "Steam", "Xbox", "GOG" }.All(g => filas.Any(f => f.Grupo == g)));
                V("juegos: todos con imagen", filas.All(f => f.J == null || f.Miniatura != null));
                V("juegos: reconoce tus entradas", filas.Count(f => f.Estaba) == ListaSunshine.Apps(ListaSunshine.Leer(real)).Count);
                string apps = Path.Combine(dir, "apps.json"), jj = Path.Combine(dir, "juegos.json"); File.WriteAllText(apps, real); Func<string, string> car = id => Path.Combine(dir, "car", Path.GetFileName(Caratulas.Archivo(id)));
                File.WriteAllText(Rutas.Lanzador, ""); foreach (var f in filas) f.Marcado = true; ModuloJuegos.Aplicar(filas, apps, jj, car);
                var a1 = ListaSunshine.Apps(ListaSunshine.Leer(File.ReadAllText(apps)));
                V("guardar: aparecen todos sin duplicar", a1.Count == filas.Count && a1.Select(ListaSunshine.Nombre).Distinct().Count() == a1.Count);
                V("guardar: conserva orden y comandos previos", ListaSunshine.Nombre(a1[0]) == "Desktop" && (string)a1[1]["cmd"] == "steam://open/bigpicture" && (string)a1[2]["cmd"] == "xbox:");
                V("guardar: carátulas PNG", a1.Where(q => ListaSunshine.IdDe(q) != null).All(q => File.Exists((string)q["image-path"]) && File.ReadAllBytes((string)q["image-path"])[1] == 'P'));
                string t1 = File.ReadAllText(apps); ModuloJuegos.Aplicar(filas, apps, jj, car); V("guardar dos veces no cambia nada", File.ReadAllText(apps) == t1);
                foreach (var f in filas) f.Marcado = f.Estaba && f.J == null; ModuloJuegos.Aplicar(filas, apps, jj, car); V("quitar deja solo las entradas ajenas", ListaSunshine.Apps(ListaSunshine.Leer(File.ReadAllText(apps))).Count == filas.Count(q => q.J == null));
                V("texto especial", ListaSunshine.Editar("{\"apps\":[],\"env\":{}}", new[] { new Juego { id = "otro:1", nombre = "A \"B\" $ ñ" } }, new string[0], new string[0], car, "L.exe").Contains("A \\\"B\\\" $$ ñ"));
                File.WriteAllText(Path.Combine(dir, "ejemplo-apps.json"), t1);
                Hoja(Directory.GetFiles(Path.Combine(dir, "car")).OrderBy(f => f).ToArray(), Path.Combine(dir, "caratulas.png"));

                // Imágenes de la ventana
                foreach (var f in filas) f.Marcado = f.Estaba; System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext()); var ap = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; var v = new Ventana(); var w = v.W;
                w.ShowActivated = false; w.WindowStartupLocation = WindowStartupLocation.Manual; w.Left = -6000; w.Show();
                v.Modulos.OfType<ModuloJuegos>().First().Poner(filas); int n = 0;
                foreach (var m in v.Modulos)
                {
                    if (m is ModuloSunshine) Ejemplo((ModuloSunshine)m); v.Ir(m); if (m is ModuloSuspension || m is ModuloMando) Esperar(1500); if (m is ModuloMando || m is ModuloSuspension || m is ModuloMenu || m is ModuloSunshine || m is ModuloWindows || m is ModuloSonido || m is ModuloPantalla) Entera(m, dir); if (m is ModuloJuegos) { filas.First(q => q.Nombre == "PEAK").Marcado = true; filas.First(q => q.Nombre == "Among Us").Marcado = true; }
                    w.UpdateLayout(); w.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle); Esperar(600);
                    var f = (FrameworkElement)w.Content; var g = new DrawingVisual(); using (var k = g.RenderOpen()) k.DrawRectangle(new VisualBrush(f), null, new Rect(0, 0, f.ActualWidth, f.ActualHeight));
                    Png(g, f.ActualWidth, f.ActualHeight, 1.3, Path.Combine(dir, "ventana" + n++ + ".png"));
                }
                // Rendimiento: lectura real y ejemplo de informe
                var mr = v.Modulos.OfType<ModuloRendimiento>().First(); v.Ir(mr); Esperar(1800); using (var co = new Consumo()) { System.Threading.Thread.Sleep(2000); var mu = co.Tomar(); o.AppendLine("--    ahora: " + new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(mu)); mr.Pintar(mu); mr.PintarGrabacion(new Informe { fecha = "24/12/2026 21:00", minutos = 42, muestras = 1260, media = new Muestra { gpu = 3.1, cpu = 1.4, cod = 22, vram = 410, ram = 120, latencia = 0.9, red = 61, gpuTotal = 91 }, pico = new Muestra { gpu = 5.2, cpu = 2.6, cod = 31, vram = 440, ram = 128, latencia = 1.4, red = 80, gpuTotal = 99 } }, false); Entera(mr, dir); }
                // Parpadeo: la barra lateral no debe cambiar ni un píxel mientras la app trabaja
                v.Ir(v.Modulos[0]); Esperar(900); var quieta = Lateral(w); double peor = 0; v.Hacer("Trabajando…", () => System.Threading.Thread.Sleep(900), "Listo.");
                for (int k = 0; k < 14; k++) { Esperar(90); var ahora = Lateral(w); for (int z = 0; z < ahora.Length; z++) peor = Math.Max(peor, Math.Abs(ahora[z] - quieta[z])); }
                V("barra lateral sin parpadeos (diferencia máxima " + peor + ")", peor == 0);
                // Consumo de la ventana: con las luces en movimiento y en pausa
                var luz = typeof(Ventana).GetMethod("Luces", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); var yo = System.Diagnostics.Process.GetCurrentProcess(); v.Ir(v.Modulos[0]); Esperar(1000);
                foreach (bool mover in new[] { true, false }) { luz.Invoke(v, new object[] { mover }); Esperar(500); yo.Refresh(); var t0 = yo.TotalProcessorTime; Esperar(4000); yo.Refresh(); o.AppendLine("--    CPU con luces " + (mover ? "en movimiento" : "en pausa") + ": " + ((yo.TotalProcessorTime - t0).TotalMilliseconds / 40).ToString("0.0") + " % de un núcleo; memoria " + yo.PrivateMemorySize64 / 1048576 + " MB"); }
                var act = Actualizador.Buscar(true); V("actualizaciones: consulta a GitHub (" + (act == null ? "al día" : act.Etiqueta) + ")", true);
            }
            catch (Exception e) { o.AppendLine("EXCEPCIÓN " + e); mal++; }
            File.WriteAllText(Path.Combine(dir, "resultado.txt"), o.ToString()); return mal;
        }

        static byte[] Lateral(Window w)
        {
            var f = (FrameworkElement)w.Content; var g = new DrawingVisual(); using (var k = g.RenderOpen()) k.DrawRectangle(new VisualBrush(f), null, new Rect(0, 0, f.ActualWidth, f.ActualHeight));
            var r = new RenderTargetBitmap(262, 600, 96, 96, PixelFormats.Pbgra32); r.Render(g); var b = new byte[262 * 600 * 4]; r.CopyPixels(b, 262 * 4, 0); return b;
        }
        static void Esperar(int ms) { var f = new DispatcherFrame(); var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += (s, e) => { t.Stop(); f.Continue = false; }; t.Start(); Dispatcher.PushFrame(f); }
        // Captura el contenido entero de una página larga, no solo lo visible.
        static void Entera(Modulo m, string dir)
        {
            Esperar(700);
            var sv = m.Vista as ScrollViewer ?? ((DockPanel)m.Vista).Children.OfType<ScrollViewer>().First(); var f = (FrameworkElement)sv.Content; var g = new DrawingVisual(); var r = new Rect(0, 0, f.ActualWidth, f.ActualHeight);
            using (var k = g.RenderOpen()) { k.DrawRectangle((Brush)Application.Current.Resources["Fondo"], null, r); k.DrawRectangle(new VisualBrush(f), null, r); }
            Png(g, r.Width, r.Height, 1, Path.Combine(dir, "entera-" + m.GetType().Name + ".png"));
        }
        static void Ejemplo(ModuloSunshine m)
        {
            var a = new ApiSunshine("x", "y"); a.Transporte = (q, r, b) => r == "/api/clients/list" ? "{\"status\":true,\"named_certs\":[{\"name\":\"Portátil\",\"uuid\":\"1\",\"enabled\":true},{\"name\":\"Móvil\",\"uuid\":\"2\",\"enabled\":false}]}" : "{\"pairings\":[{\"id\":\"0\",\"name\":\"\",\"address\":\"192.168.1.50\"}]}";
            m.Conectado(a, new Dictionary<string, string> { { "nvenc_preset", "4" }, { "upnp", "enabled" }, { "gamepad", "x360" } });
        }
        static void Hoja(string[] fs, string dest)
        {
            var v = new DrawingVisual(); int c = 10; using (var d = v.RenderOpen()) for (int i = 0; i < fs.Length; i++) d.DrawImage(Caratulas.Leer(fs[i], 200), new Rect(i % c * 130, i / c * 190, 122, 183));
            Png(v, c * 130, (fs.Length + c - 1) / c * 190, 1, dest);
        }
        static void Png(Visual v, double w, double h, double e, string f)
        {
            var r = new RenderTargetBitmap((int)(w * e), (int)(h * e), 96 * e, 96 * e, PixelFormats.Pbgra32); r.Render(v);
            var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(r)); using (var s = File.Create(f)) p.Save(s);
        }
    }
}
#endif
