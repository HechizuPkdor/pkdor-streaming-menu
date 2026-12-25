// Módulo "Pantalla virtual": controles del driver y conexión automática con Moonlight.
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Pkdor
{
    public class ModuloPantalla : Modulo
    {
        public override string Nombre { get { return "Pantalla virtual"; } }
        public override string Icono { get { return "\uE7F4"; } }
        public override string Descripcion { get { return "Adapta la imagen al dispositivo desde el que juegas, aunque tu monitor esté apagado."; } }
        readonly Ajustes aj = Ajustes.Comun; bool cargando = true;

        public override string Resumen()
        {
            try
            {
                var s = Driver.Ver(); if (s == Driver.Situacion.NoInstalado) return "Driver sin activar.";
                return Sunshine.Conectado() ? "Se adapta sola a Moonlight." : Sunshine.UsaVersionAnterior() ? "Sunshine usa la versión anterior, PantallaVirtual." : "Uso manual: no está conectada con Moonlight.";
            }
            catch { return ""; }
        }

        protected override FrameworkElement Crear() { return Cargar("Pantalla.xaml"); }

        void Preparar()
        {
            var modos = new[] { new[] { aj.Ancho, aj.Alto } }.Concat(Driver.Modos(Rutas.DriverXml).Select(m => new[] { m[0], m[1] }))
                .Concat(new[] { new[] { 1920, 1080 }, new[] { 1920, 1200 }, new[] { 2560, 1440 }, new[] { 2560, 1600 }, new[] { 2880, 1800 }, new[] { 3840, 2160 } });
            foreach (var t in modos.OrderBy(m => m[0]).ThenBy(m => m[1]).Select(m => m[0] + " x " + m[1]).Distinct()) C<ComboBox>("Res").Items.Add(t);
            foreach (var f in new[] { 60, 90, 120, 144, 165, 240 }) C<ComboBox>("Hz").Items.Add(f.ToString());
            C<ComboBox>("Res").Text = aj.Ancho + " x " + aj.Alto; C<ComboBox>("Hz").Text = aj.Hz.ToString();
            C<CheckBox>("Solo").IsChecked = aj.SoloVirtual; C<CheckBox>("Lista").IsChecked = aj.SiempreLista;
            C<CheckBox>("HdrManual").IsChecked = aj.HdrManual; C<RadioButton>("MSolo").IsChecked = aj.ModoManual == "solo"; C<RadioButton>("MJunto").IsChecked = aj.ModoManual != "solo";
            C<ComboBox>("Hdr").SelectedIndex = aj.Hdr == "auto" ? 0 : aj.Hdr == "si" ? 1 : 2;

            C<CheckBox>("Solo").Click += (s, e) => { aj.SoloVirtual = C<CheckBox>("Solo").IsChecked == true; aj.Guardar(); };
            C<ComboBox>("Hdr").SelectionChanged += (s, e) => { aj.Hdr = (string)((ComboBoxItem)C<ComboBox>("Hdr").SelectedItem).Tag; aj.Guardar(); };
            C<CheckBox>("Lista").Click += (s, e) => { aj.SiempreLista = C<CheckBox>("Lista").IsChecked == true; aj.Guardar(); bool l = aj.SiempreLista; V.Hacer("Aplicando…", () => Operaciones.Espera(l), "Guardado."); };
            C<CheckBox>("Auto").Click += (s, e) =>
            {
                bool si = C<CheckBox>("Auto").IsChecked == true;
                if (!V.PermisoReinicio("Pantalla virtual")) { Refrescar(); return; }
                V.Hacer(si ? "Conectando con Sunshine…" : "Desconectando de Sunshine…", () => Sunshine.Conectar(si), si ? "Listo. Se aplicará en la próxima conexión de Moonlight." : "Sunshine vuelve a funcionar sin la pantalla virtual.");
            };
            C<Button>("Activar").Click += (s, e) => V.Hacer("Activando el driver. La pantalla puede parpadear…", Operaciones.ActivarDriver, "Driver activado.");
            C<Button>("Restaurar").Click += (s, e) => V.Hacer("Volviendo a tu monitor…", Operaciones.Terminar, "Tu monitor está restaurado.");
            C<Button>("Encender").Click += (s, e) => Encender();
            C<Button>("SubirDriver").Click += (s, e) => CambiarDriver(Driver.InfIncluido);
            C<Button>("BajarDriver").Click += (s, e) => CambiarDriver(VersionDriver.Anterior(VersionDriver.EnUso()));
            C<Button>("Quitar").Content = "Quitar pantalla virtual";
            C<Button>("Quitar").Click += (s, e) =>
            {
                if (!Dialogo.Preguntar(V.W, "Quitar pantalla virtual", "Se eliminará la pantalla virtual y se desconectará de Sunshine, que se reiniciará: cualquier transmisión en curso se cortará. El driver seguirá guardado en Windows y podrás activarla de nuevo.", "Quitar")) return;
                V.Hacer("Quitando…", Operaciones.QuitarTodo, "Pantalla virtual eliminada.");
            };
        }

        void CambiarDriver(string inf)
        {
            string v = VersionDriver.Texto(VersionDriver.DeInf(inf));
            if (!Dialogo.Preguntar(V.W, "Cambiar al driver " + v, "La pantalla virtual se apagará unos segundos. Si estás usando el PC a distancia, la imagen se congelará y puede que tengas que volver a conectarte. Si el driver no funciona, se repone solo el que tienes ahora.", "Cambiar")) return;
            V.Hacer("Cambiando el driver. La pantalla puede parpadear…", () => VersionDriver.Cambiar(inf), "Driver " + v + " en uso.");
        }

        void PintarDriver(bool inst)
        {
            C<Border>("BloqueDriver").Visibility = inst ? Visibility.Visible : Visibility.Collapsed; if (!inst) return;
            var uso = VersionDriver.EnUso(); var inc = VersionDriver.Incluida; bool sube = uso != null && inc != null && inc > uso;
            C<TextBlock>("VersionDriver").Text = "En uso: versión " + VersionDriver.Texto(uso) + "." + (sube ? " Hay una más reciente, la " + VersionDriver.Texto(inc) + ", incluida con la aplicación." : "");
            C<Button>("SubirDriver").Visibility = sube ? Visibility.Visible : Visibility.Collapsed; C<Button>("BajarDriver").Visibility = VersionDriver.Anterior(uso) != null ? Visibility.Visible : Visibility.Collapsed;
        }

        void Encender()
        {
            var r = Regex.Match(C<ComboBox>("Res").Text, @"^\s*(\d{3,4})\s*[xX×* ]\s*(\d{3,4})\s*$"); int hz;
            if (!r.Success) { V.Decir("Escribe la resolución como ancho x alto, por ejemplo 2880 x 1800.", true); return; }
            if (!int.TryParse(C<ComboBox>("Hz").Text.Trim(), out hz)) { V.Decir("Escribe el refresco como un número entero, por ejemplo 90.", true); return; }
            int w = int.Parse(r.Groups[1].Value), h = int.Parse(r.Groups[2].Value);
            try { Driver.Validar(w, h, hz); } catch (Exception e) { V.Decir(e.Message, true); return; }
            aj.Ancho = w; aj.Alto = h; aj.Hz = hz; aj.HdrManual = C<CheckBox>("HdrManual").IsChecked == true; aj.ModoManual = C<RadioButton>("MSolo").IsChecked == true ? "solo" : "junto"; aj.Guardar();
            var modo = aj.ModoManual == "solo" ? Modo.Solo : Modo.Junto; bool hdr = aj.HdrManual;
            V.Hacer("Encendiendo la pantalla virtual…", () => Operaciones.Iniciar(w, h, hz, hdr, modo, false), "Pantalla virtual encendida.", () => { if (modo == Modo.Solo) Confirmar(); });
        }

        // Si nadie confirma en 15 segundos es que no se ve la imagen: se vuelve al monitor.
        void Confirmar()
        {
            bool ok = Dialogo.CuentaAtras("¿Ves esta ventana?", n => "Si no respondes, volverás a tu monitor en " + n + " s.", 15, "Mantener");
            if (!ok) V.Hacer("Volviendo a tu monitor…", Operaciones.Terminar, "Tu monitor está restaurado.");
        }

        public override void Refrescar()
        {
            if (cargando) { Preparar(); cargando = false; }
            Vista v; try { v = Pantallas.Ver(); } catch (Exception e) { C<TextBlock>("Estado").Text = "No se pudo leer el estado"; C<TextBlock>("Detalle").Text = e.Message; return; }
            string fis = v.Fisicos.Count == 0 ? "Ningún monitor físico encendido." : "Monitor en uso: " + string.Join(", ", v.Fisicos) + ".";
            bool inst = v.Driver != Driver.Situacion.NoInstalado; string e1, d1 = fis, col = "Apagado";
            if (!inst) { e1 = "Driver sin activar"; d1 = Driver.EnWindows() ? "El driver ya está en tu PC. Actívalo para empezar." : "Al activarlo se instalará el driver incluido."; }
            else if (v.Driver == Driver.Situacion.ConError) { e1 = "El driver tiene un error"; d1 = "Prueba a quitar la pantalla virtual y activarla de nuevo."; col = "Error"; }
            else if (v.Activa) { e1 = "Encendida: " + v.W + " x " + v.H + " a " + v.Hz + " Hz" + (v.Hdr ? ", HDR" : ""); col = "Bien"; }
            else if (v.Driver == Driver.Situacion.Activo) { e1 = "Lista, en espera"; col = "Acento"; }
            else e1 = "Apagada";
            C<TextBlock>("Estado").Text = e1; C<TextBlock>("Detalle").Text = d1; C<Ellipse>("Luz").Fill = Pincel(col);
            C<Button>("Activar").Visibility = inst ? Visibility.Collapsed : Visibility.Visible;
            C<Button>("Restaurar").Visibility = v.Activa ? Visibility.Visible : Visibility.Collapsed;
            C<Border>("BloqueAuto").IsEnabled = inst && Sunshine.Existe; C<Border>("BloqueManual").IsEnabled = inst; C<Button>("Quitar").IsEnabled = inst;
            C<Button>("Encender").Content = v.Activa ? "Aplicar cambios" : "Encender";
            PintarDriver(inst);
            C<CheckBox>("Auto").IsChecked = Sunshine.Conectado();
            C<TextBlock>("Anterior").Visibility = Sunshine.UsaVersionAnterior() ? Visibility.Visible : Visibility.Collapsed;
            string cf = Sunshine.Existe ? Sunshine.Conflicto() : "No encuentro Sunshine en este PC.";
            var c = C<TextBlock>("Conflicto"); c.Text = cf ?? ""; c.Visibility = cf == null ? Visibility.Collapsed : Visibility.Visible;
        }
    }
}
