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
                V("sunshine.conf: conserva lo demás", con.Contains("encoder = nvenc") && con.Contains("nvenc_preset = 4") && !Sunshine.Editar(con, false, "").Contains("Pkdor"));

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
                foreach (var f in filas) f.Marcado = f.Estaba && f.J == null; ModuloJuegos.Aplicar(filas, apps, jj, car); V("quitar deja solo Desktop", ListaSunshine.Apps(ListaSunshine.Leer(File.ReadAllText(apps))).Count == 1);
                V("texto especial", ListaSunshine.Editar("{\"apps\":[],\"env\":{}}", new[] { new Juego { id = "otro:1", nombre = "A \"B\" $ ñ" } }, new string[0], new string[0], car, "L.exe").Contains("A \\\"B\\\" $$ ñ"));
                File.WriteAllText(Path.Combine(dir, "ejemplo-apps.json"), t1);
                Hoja(Directory.GetFiles(Path.Combine(dir, "car")).OrderBy(f => f).ToArray(), Path.Combine(dir, "caratulas.png"));

                // Imágenes de la ventana
                foreach (var f in filas) f.Marcado = f.Estaba; var ap = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; var v = new Ventana(); var w = v.W;
                w.ShowActivated = false; w.WindowStartupLocation = WindowStartupLocation.Manual; w.Left = -6000; w.Show();
                ((ModuloJuegos)v.Modulos[2]).Poner(filas); int n = 0;
                foreach (var m in v.Modulos)
                {
                    v.Ir(m); if (n == 2) { filas.First(q => q.Nombre == "PEAK").Marcado = true; filas.First(q => q.Nombre == "Among Us").Marcado = true; }
                    w.UpdateLayout(); w.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                    var f = (FrameworkElement)w.Content; var g = new DrawingVisual(); using (var k = g.RenderOpen()) k.DrawRectangle(new VisualBrush(f), null, new Rect(0, 0, f.ActualWidth, f.ActualHeight));
                    Png(g, f.ActualWidth, f.ActualHeight, 1.3, Path.Combine(dir, "ventana" + n++ + ".png"));
                }
            }
            catch (Exception e) { o.AppendLine("EXCEPCIÓN " + e); mal++; }
            File.WriteAllText(Path.Combine(dir, "resultado.txt"), o.ToString()); return mal;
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
