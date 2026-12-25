// Ventana principal y contrato de los módulos.
//
// PARA AÑADIR UN MÓDULO NUEVO:
//   1. Crea en "modulos" una clase que herede de Modulo (y su .xaml, si lo necesita).
//   2. Añádela a la lista de Ventana.CrearModulos.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

namespace Pkdor
{
    public abstract class Modulo
    {
        public Ventana V; FrameworkElement vista;
        public abstract string Nombre { get; }
        public abstract string Descripcion { get; }
        // Una línea para la página de inicio.
        public virtual string Resumen() { return ""; }
        protected abstract FrameworkElement Crear();
        // Se llama al mostrar el módulo y cada 2 segundos mientras está a la vista.
        public virtual void Refrescar() { }
        public virtual void AlMostrar() { }
        public virtual bool PuedeCerrar() { return true; }
        public FrameworkElement Vista { get { return vista ?? (vista = Crear()); } }
        protected T C<T>(string n) where T : class { return Vista.FindName(n) as T; }
        protected static FrameworkElement Cargar(string recurso) { return (FrameworkElement)Ventana.Xaml(recurso); }
    }

    public class Ventana
    {
        public readonly Window W; public readonly List<Modulo> Modulos = CrearModulos();
        readonly DispatcherTimer reloj = new DispatcherTimer(); bool ocupado; Modulo actual;

        static List<Modulo> CrearModulos()
        {
            return new List<Modulo> { new ModuloInicio(), new ModuloPantalla(), new ModuloJuegos() };
        }

        public static object Xaml(string recurso)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(recurso)) return XamlReader.Load(s);
        }

        public Ventana()
        {
            Application.Current.Resources.MergedDictionaries.Add((ResourceDictionary)Xaml("Estilos.xaml"));
            W = (Window)Xaml("Ventana.xaml");
            W.MaxHeight = Math.Max(520, SystemParameters.WorkArea.Height);
            var menu = C<ListBox>("Menu");
            foreach (var m in Modulos) { m.V = this; menu.Items.Add(new TextBlock { Text = m.Nombre, Padding = new Thickness(0, 0, 0, 3), Foreground = Brushes.White }); }
            menu.SelectionChanged += (s, e) => { if (menu.SelectedIndex >= 0) Mostrar(Modulos[menu.SelectedIndex]); };
            menu.SelectedIndex = 0;
            W.Closing += (s, e) => { if (ocupado || Modulos.Any(m => !m.PuedeCerrar())) e.Cancel = true; };
            reloj.Interval = TimeSpan.FromSeconds(2); reloj.Tick += (s, e) => { if (!ocupado && actual != null) actual.Refrescar(); }; reloj.Start();
        }

        T C<T>(string n) where T : class { return W.FindName(n) as T; }

        public void Ir(Modulo m) { C<ListBox>("Menu").SelectedIndex = Modulos.IndexOf(m); }

        void Mostrar(Modulo m)
        {
            actual = m; C<Border>("Aviso").Visibility = Visibility.Collapsed;
            C<ContentControl>("Pagina").Content = m.Vista; m.Refrescar(); m.AlMostrar();
        }

        public void Decir(string t, bool error = false)
        {
            var m = C<TextBlock>("Mensaje"); m.Text = t; m.Foreground = error ? Brushes.Firebrick : new SolidColorBrush(Color.FromRgb(0x2F, 0x3A, 0x4A));
            C<Border>("Aviso").Visibility = Visibility.Visible;
        }

        // Pide permiso antes de cualquier cambio que reinicie Sunshine. Importante si se usa el PC a distancia.
        public bool PermisoReinicio(string titulo)
        {
            return !Sunshine.EnMarcha() || MessageBox.Show(W, "Para aplicar los cambios hay que reiniciar Sunshine. Si hay una transmisión en curso, incluida la tuya, se cortará. Podrás volver a conectarte en unos segundos.", titulo, MessageBoxButton.OKCancel) == MessageBoxResult.OK;
        }

        // Ejecuta un trabajo en segundo plano y muestra el resultado. Solo uno a la vez.
        public async void Hacer(string antes, Action trabajo, string despues, Action luego = null)
        {
            if (ocupado) return; ocupado = true; ((UIElement)W.Content).IsEnabled = false; Decir(antes);
            bool bien = false;
            try { await EnHilo(trabajo); if (despues == null) C<Border>("Aviso").Visibility = Visibility.Collapsed; else Decir(despues); bien = true; }
            catch (Exception e) { Log.Escribir("ERROR: " + e); Decir(e.Message, true); }
            ocupado = false; ((UIElement)W.Content).IsEnabled = true;
            if (bien && luego != null) luego();
            actual.Refrescar();
        }

        static Task EnHilo(Action f)
        {
            var t = new TaskCompletionSource<bool>();
            var h = new Thread(() => { try { f(); t.SetResult(true); } catch (Exception e) { t.SetException(e); } });
            h.SetApartmentState(ApartmentState.STA); h.IsBackground = true; h.Start();
            return t.Task;
        }
    }
}
