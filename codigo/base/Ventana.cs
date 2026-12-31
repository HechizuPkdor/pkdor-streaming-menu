// Ventana principal y contrato de los módulos.
//
// PARA AÑADIR UN MÓDULO NUEVO:
//   1. Crea en "modulos" una clase que herede de Modulo (y su .xaml, si lo necesita).
//   2. Añádela a la lista de Ventana.CrearModulos.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Pkdor
{
    public abstract class Modulo
    {
        public Ventana V; FrameworkElement vista;
        public abstract string Nombre { get; }
        public abstract string Descripcion { get; }
        // Símbolo de la fuente Segoe Fluent Icons.
        public abstract string Icono { get; }
        // Una línea para la página de inicio.
        public virtual string Resumen() { return ""; }
        protected abstract FrameworkElement Crear();
        // Se llama al mostrar el módulo y cada 2 segundos mientras está a la vista.
        public virtual void Refrescar() { }
        public virtual void AlMostrar() { }
        public virtual bool PuedeCerrar() { return true; }
        // Al cerrar la aplicación: soltar lo que el módulo tenga abierto.
        public virtual void AlCerrar() { }
        public FrameworkElement Vista { get { return vista ?? (vista = Crear()); } }
        protected T C<T>(string n) where T : class { return Vista.FindName(n) as T; }
        protected static FrameworkElement Cargar(string recurso) { return (FrameworkElement)Ventana.Xaml(recurso); }
        protected static Brush Pincel(string n) { return (Brush)Application.Current.Resources[n]; }
        protected static Style Estilo(string n) { return (Style)Application.Current.Resources[n]; }
    }

    public class Ventana
    {
        public readonly Window W; public readonly List<Modulo> Modulos = CrearModulos();
        readonly DispatcherTimer reloj = new DispatcherTimer(); bool ocupado, forzar; Modulo actual;
        // Respeta la opción de Windows "Efectos de animación".
        public static bool Animar { get { return SystemParameters.ClientAreaAnimation; } }
        public bool Ocupado { get { return ocupado; } } public bool Forzada { get { return forzar; } }

        static List<Modulo> CrearModulos()
        {
            return new List<Modulo> { new ModuloInicio(), new ModuloPantalla(), new ModuloJuegos(), new ModuloMando(), new ModuloSonido(), new ModuloMenu(), new ModuloSuspension(), new ModuloWindows(), new ModuloSunshine(), new ModuloRendimiento() };
        }

        public static object Xaml(string recurso)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(recurso)) return XamlReader.Load(s);
        }

        public Ventana()
        {
            // Se dibuja con el procesador: hacerlo con la gráfica carga su driver en esta ventana, unos 50 MB más, y memoria de vídeo que es del juego.
            RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
            Application.Current.Resources.MergedDictionaries.Add((ResourceDictionary)Xaml("Estilos.xaml"));
            W = (Window)Xaml("Ventana.xaml");
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png")) { var im = System.Windows.Media.Imaging.BitmapFrame.Create(s, System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad); C<Image>("Logo").Source = im; }
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.ico")) W.Icon = System.Windows.Media.Imaging.BitmapFrame.Create(s, System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
            ocultar.Tick += (s, e) => QuitarAviso(); C<Border>("Aviso").MouseLeftButtonUp += (s, e) => { if (!ocupado) QuitarAviso(); };
            double alto = SystemParameters.WorkArea.Height; if (W.Height > alto) W.Height = Math.Max(540, alto);
            var menu = C<ListBox>("Menu"); var texto = (Brush)Application.Current.Resources["Texto"];
            foreach (var m in Modulos)
            {
                m.V = this; var f = new StackPanel { Orientation = Orientation.Horizontal };
                f.Children.Add(new TextBlock { Text = m.Icono, FontFamily = (FontFamily)Application.Current.Resources["Iconos"], FontSize = 16, Width = 30, VerticalAlignment = VerticalAlignment.Center, Foreground = texto });
                f.Children.Add(new TextBlock { Text = m.Nombre, Padding = new Thickness(0, 0, 0, 3), Foreground = texto });
                var it = new ListBoxItem { Content = f }; System.Windows.Automation.AutomationProperties.SetName(it, m.Nombre); menu.Items.Add(it);
            }
            menu.SelectionChanged += (s, e) => { if (menu.SelectedIndex >= 0) Mostrar(Modulos[menu.SelectedIndex]); };
            menu.SelectedIndex = 0;
            C<Button>("Salir").Click += (s, e) => Salir();
            W.Closing += (s, e) => { if (!forzar && (ocupado || Modulos.Any(m => !m.PuedeCerrar()))) e.Cancel = true; };
            W.Closed += (s, e) => { foreach (var m in Modulos) try { m.AlCerrar(); } catch (Exception x) { Log.Escribir("Al cerrar " + m.Nombre + ": " + x.Message); } };
            // El teclado también se ignora mientras hay un trabajo en marcha.
            W.PreviewKeyDown += (s, e) => { if (ocupado) e.Handled = true; };
            W.SourceInitialized += (s, e) => BarraOscura();
            // Las luces solo se mueven con la ventana en uso: no gastan nada mientras juegas.
            // Tampoco si nadie la toca durante un rato.
            var quietud = new DispatcherTimer { Interval = TimeSpan.FromSeconds(12) }; quietud.Tick += (s, e) => { quietud.Stop(); Luces(false); }; Action viva = () => { if (!W.IsActive) return; if (!quietud.IsEnabled) Luces(true); else quietud.Stop(); quietud.Start(); };
            W.Activated += (s, e) => viva(); W.PreviewMouseMove += (s, e) => viva(); W.PreviewKeyDown += (s, e) => viva();
            // Detrás de un juego, devuelve a Windows la memoria que no usa.
            var soltar = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) }; soltar.Tick += (s, e) => { soltar.Stop(); Memoria.Soltar(); }; W.Activated += (s, e) => soltar.Stop(); W.Deactivated += (s, e) => { quietud.Stop(); Luces(false); soltar.Start(); }; W.Closed += (s, e) => { quietud.Stop(); soltar.Stop(); };
            reloj.Interval = TimeSpan.FromSeconds(2); reloj.Tick += (s, e) => { if (!ocupado && actual != null && W.WindowState != WindowState.Minimized) actual.Refrescar(); }; reloj.Start();
        }

        T C<T>(string n) where T : class { return W.FindName(n) as T; }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int n);
        void BarraOscura()
        {
            var h = new WindowInteropHelper(W).Handle; int si = 1, fondo = 0x00221707, texto = 0x00FAF8F2;
            DwmSetWindowAttribute(h, 20, ref si, 4); DwmSetWindowAttribute(h, 35, ref fondo, 4); DwmSetWindowAttribute(h, 36, ref texto, 4);
        }

        readonly List<KeyValuePair<TranslateTransform, AnimationClock[]>> luces = new List<KeyValuePair<TranslateTransform, AnimationClock[]>>();
        void Luces(bool mover)
        {
            if (!Animar) return;
            if (luces.Count == 0)
            {
                if (!mover) return; int i = 0;
                foreach (UIElement u in C<Canvas>("Luces").Children)
                {
                    var t = new TranslateTransform(); u.RenderTransform = t; int signo = i % 2 == 0 ? 1 : -1; i++;
                    Func<double, double, AnimationClock> reloj1 = (d, s) =>
                    {
                        var a = new DoubleAnimation(0, d * signo, TimeSpan.FromSeconds(s)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
                        Timeline.SetDesiredFrameRate(a, 10); return a.CreateClock();
                    };
                    var cx = reloj1(130, 12 + i * 3); var cy = reloj1(80, 17 + i * 2);
                    t.ApplyAnimationClock(TranslateTransform.XProperty, cx); t.ApplyAnimationClock(TranslateTransform.YProperty, cy);
                    luces.Add(new KeyValuePair<TranslateTransform, AnimationClock[]>(t, new[] { cx, cy }));
                }
                return;
            }
            foreach (var k in luces.SelectMany(l => l.Value)) if (mover) k.Controller.Resume(); else k.Controller.Pause();
        }

        // Muestra la ventana si ya estaba abierta y se vuelve a ejecutar el programa.
        public void Traer() { if (W.WindowState == WindowState.Minimized) W.WindowState = WindowState.Normal; W.Activate(); W.Topmost = true; W.Topmost = false; }

        public void Ir(Modulo m) { C<ListBox>("Menu").SelectedIndex = Modulos.IndexOf(m); }
        // Cierra del todo, sin dejar el icono junto al reloj. Sunshine y la pantalla virtual no dependen de la ventana.
        public void Salir() { if (ocupado || !Modulos.All(m => m.PuedeCerrar())) return; Unica.Avisar(Unica.FinBandeja); CerrarYa(); }
        // Cierra sin preguntar: solo para reabrir tras una actualización.
        public void CerrarYa() { forzar = true; W.Close(); }

        void Mostrar(Modulo m)
        {
            actual = m; if (!ocupado) QuitarAviso();
            var v = m.Vista; C<ContentControl>("Pagina").Content = v;
            if (Animar)
            {
                var t = new TranslateTransform(); v.RenderTransform = t;
                v.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
                t.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(18, 0, TimeSpan.FromMilliseconds(280)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            }
            m.Refrescar(); m.AlMostrar();
        }

        readonly DispatcherTimer ocultar = new DispatcherTimer();
        void QuitarAviso() { ocultar.Stop(); C<Border>("Aviso").Visibility = Visibility.Collapsed; }

        // Los avisos normales se van solos; los errores se quedan hasta hacer clic o cambiar de página.
        public void Decir(string t, bool error = false, bool enCurso = false)
        {
            var m = C<TextBlock>("Mensaje"); m.Text = t; m.Foreground = (Brush)Application.Current.Resources[error ? "Error" : "Texto"];
            C<ProgressBar>("Progreso").Visibility = enCurso ? Visibility.Visible : Visibility.Collapsed;
            var a = C<Border>("Aviso"); if (a.Visibility != Visibility.Visible && Animar) a.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)));
            a.Visibility = Visibility.Visible; ocultar.Stop(); if (!error && !enCurso) { ocultar.Interval = TimeSpan.FromSeconds(6); ocultar.Start(); }
        }
        // Pide permiso antes de cualquier cambio que reinicie Sunshine. Importante si se usa el PC a distancia.
        public bool PermisoReinicio(string titulo)
        {
            return !Sunshine.EnMarcha() || Dialogo.Preguntar(W, titulo, "Para aplicar los cambios hay que reiniciar Sunshine. Si hay una transmisión en curso, incluida la tuya, se cortará. Podrás volver a conectarte en unos segundos.", "Reiniciar y aplicar");
        }

        // Ejecuta un trabajo en segundo plano y muestra el resultado. Solo uno a la vez.
        // Mientras dura se ignoran los clics, sin cambiar el aspecto: así nada parpadea en las tareas cortas.
        public async void Hacer(string antes, Action trabajo, string despues, Action luego = null)
        {
            if (ocupado) return; ocupado = true; Bloquear(true); bool bien = false;
            var lento = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) }; lento.Tick += (s, e) => { lento.Stop(); Decir(antes, false, true); }; lento.Start();
            try { await EnHilo(trabajo); lento.Stop(); if (despues == null) QuitarAviso(); else Decir(despues); bien = true; }
            catch (Exception e) { lento.Stop(); Log.Escribir("ERROR: " + e); Decir(e.Message, true); }
            ocupado = false; Bloquear(false);
            if (bien && luego != null) luego();
            actual.Refrescar();
        }
        void Bloquear(bool si) { foreach (UIElement e in new UIElement[] { C<ContentControl>("Pagina"), C<ListBox>("Menu"), C<Button>("Salir") }) e.IsHitTestVisible = !si; }
        public static Task EnHilo(Action f)
        {
            var t = new TaskCompletionSource<bool>();
            var h = new Thread(() => { try { f(); t.SetResult(true); } catch (Exception e) { t.SetException(e); } });
            h.SetApartmentState(ApartmentState.STA); h.IsBackground = true; h.Start();
            return t.Task;
        }
    }
}
