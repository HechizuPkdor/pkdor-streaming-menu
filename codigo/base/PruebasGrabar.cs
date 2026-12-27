// Comprueba el diálogo de grabar combinaciones con teclas de verdad. Toma el foco: espera a que nadie use el PC.
#if PRUEBA
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Pkdor
{
    public static class PruebasGrabar
    {
        [DllImport("user32.dll")] static extern void keybd_event(byte v, byte s, uint f, IntPtr x);
        static readonly StringBuilder o = new StringBuilder(); static int mal; static void V(string n, bool ok) { o.AppendLine((ok ? "OK    " : "FALLO ") + n); if (!ok) mal++; }
        static void Tocar(params byte[] t) { foreach (var v in t) { keybd_event(v, 0, 0, IntPtr.Zero); Thread.Sleep(40); } Thread.Sleep(120); foreach (var v in t.Reverse()) keybd_event(v, 0, 2, IntPtr.Zero); Thread.Sleep(250); }
        static T Buscar<T>(DependencyObject d, Func<T, bool> f) where T : class { for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++) { var h = VisualTreeHelper.GetChild(d, i); var t = h as T; if (t != null && f(t)) return t; var r = Buscar(h, f); if (r != null) return r; } return null; }

        public static int Ejecutar(string dir)
        {
            for (int i = 0; unchecked((uint)Environment.TickCount - Energia.UltimoUso()) < 60000; i++) { if (i > 540) { File.WriteAllText(Path.Combine(dir, "grabar.txt"), "NO HECHA: el PC no ha estado libre"); return 9; } Thread.Sleep(1000); }
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; var v = new Ventana(); var m = v.Modulos.OfType<ModuloMenu>().First(); var vista = m.Vista; var d = app.Dispatcher; Func<Window> dia = () => app.Windows.OfType<Window>().FirstOrDefault(w => w.Title == "Grabar combinación de teclas" && w.IsVisible);
            Func<Button> guardar = () => Buscar<Button>(dia(), b => (b.Content as string) == "Guardar"); Func<string, bool> pone = t => Buscar<TextBlock>(dia(), b => b.Text.Contains(t)) != null;
            var h = new Thread(() =>
            {
                try
                {
                    Thread.Sleep(900); V("el diálogo se abre y no deja guardar todavía", d.Invoke(() => dia() != null && !guardar().IsEnabled));
                    Tocar(0x41); V("una letra sola se rechaza y explica por qué", d.Invoke(() => !guardar().IsEnabled && pone("sin querer")));
                    Tocar(0x1B); V("Esc no cierra el diálogo", d.Invoke(() => dia() != null)); Tocar(0x0D); V("Intro no guarda", d.Invoke(() => dia() != null));
                    Tocar(17, 18, 0x4D); V("graba Ctrl + Alt + M", d.Invoke(() => guardar().IsEnabled && pone("Ctrl + Alt + M")));
                    d.Invoke(() => { var w = dia(); var b = new RenderTargetBitmap((int)w.ActualWidth, (int)w.ActualHeight, 96, 96, PixelFormats.Pbgra32); b.Render((Visual)w.Content); var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(b)); using (var f = File.Create(Path.Combine(dir, "grabar.png"))) p.Save(f); guardar().RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); });
                }
                catch (Exception e) { V("EXCEPCIÓN " + e, false); d.Invoke(() => { if (dia() != null) dia().Close(); }); }
            }) { IsBackground = true }; h.Start();
            typeof(ModuloMenu).GetMethod("GrabarTeclado", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(m, null); h.Join(3000);
            V("queda guardada", Teclas.Nombre(Ajustes.Leer().MenuTeclas) == "Ctrl + Alt + M"); File.WriteAllText(Path.Combine(dir, "grabar.txt"), o.ToString()); return mal;
        }
    }
}
#endif
