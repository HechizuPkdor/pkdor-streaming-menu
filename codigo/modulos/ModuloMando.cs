// Módulo "Mando": instalar y quitar el driver que presenta a los juegos el mando de Moonlight.
using System;
using System.Windows;
using System.Windows.Controls;

namespace Pkdor
{
    // Lo que se ve en la página. Aparte, para poder comprobar cada caso sin tocar el PC.
    public class EstadoMando { public Driver.Situacion Driver; public Version Version; public bool Reiniciar, Actualizador, DePago, HaySunshine, Solo; }

    public class ModuloMando : Modulo
    {
        public override string Nombre { get { return "Mando"; } }
        public override string Icono { get { return "\uE7FC"; } }
        public override string Descripcion { get { return "Instala o quita el driver que hace llegar tu mando a los juegos."; } }
        public override string Resumen()
        {
            var s = DriverMando.Ver();
            return s == Driver.Situacion.Activo ? "Listo." : s == Driver.Situacion.NoInstalado ? "Sin instalar: los juegos no verán tu mando." : "El driver del mando necesita atención.";
        }
        TextBlock titulo, texto, version; Button instalar, quitar; CheckBox solo; Border bActualizador, bSunshine, bPago; bool mirando, reiniciar;

        static Border Bloque(params UIElement[] h) { var s = new StackPanel(); foreach (var x in h) s.Children.Add(x); return new Border { Style = Estilo("Bloque"), Child = s }; }
        static TextBlock Titulo(string t) { return new TextBlock { Text = t, Style = Estilo("Titulo") }; }
        static TextBlock Nota(string t) { return new TextBlock { Text = t, Style = Estilo("Nota"), Margin = new Thickness(0, 6, 0, 0) }; }
        static TextBlock Texto(string t) { return new TextBlock { Text = t, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) }; }
        static Button Boton(string t) { return new Button { Content = t, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 14, 0, 0) }; }

        protected override FrameworkElement Crear()
        {
            var p = new StackPanel { Margin = new Thickness(24), MaxWidth = 720 }; p.Children.Add(new TextBlock { Text = Nombre, Style = Estilo("Pagina") });
            titulo = Titulo(""); texto = Texto(""); version = Nota("");
            instalar = Boton("Instalar driver"); instalar.Style = Estilo("Principal"); instalar.Click += (s, e) => Instalar();
            quitar = Boton("Quitar driver"); quitar.Click += (s, e) => Quitar();
            p.Children.Add(Bloque(titulo, texto, version, instalar, quitar));

            var tarea = Boton("Quitar el actualizador"); tarea.Click += (s, e) => V.Hacer("Quitando…", DriverMando.QuitarActualizador, "Actualizador quitado. El mando sigue funcionando.");
            bActualizador = Bloque(Titulo("Actualizador abandonado"), Texto("El instalador original dejó una tarea que cada día busca versiones en una web que ya no es de su autor. Él mismo recomienda quitarla. El mando no la necesita."), tarea); p.Children.Add(bActualizador);

            solo = new CheckBox { Content = "Usar solo este driver en Sunshine", Margin = new Thickness(0, 14, 0, 0) }; solo.Click += (s, e) => CambiarSolo();
            bSunshine = Bloque(Titulo("Sunshine"), solo, Nota("Sunshine deja de avisar para que compres el suyo. Los juegos verán un mando de Xbox 360 o de PlayStation 4, según lo elegido en la página Sunshine.")); p.Children.Add(bSunshine);

            var pago = Boton("Quitar el driver de pago"); pago.Click += (s, e) => QuitarDePago();
            bPago = Bloque(Titulo("Driver de pago de Sunshine"), Texto("También está instalado en este PC. Sin licencia no hace nada; si la has comprado, no lo quites."), pago); p.Children.Add(bPago);
            return new ScrollViewer { Content = p, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        }

        const string Reinicia = "Reinicia el PC para terminar.";
        void Instalar()
        {
            // Sunshine solo busca el driver al arrancar.
            if (!V.PermisoReinicio("Instalar el driver del mando")) return; bool r = false;
            V.Hacer("Instalando el driver del mando…", () =>
            {
                r = DriverMando.Instalar();
                if (Sunshine.Existe && Sunshine.LeerOpcion(DriverMando.Opcion) == null && !DriverMando.HayDePago()) Sunshine.GuardarOpcion(DriverMando.Opcion, DriverMando.Solo);
                if (!r) Sunshine.ReiniciarServicio();
            }, null, () => { reiniciar = r; V.Decir(r ? "Driver instalado. " + Reinicia : "Driver instalado. Ya puedes usar el mando."); });
        }
        void Quitar()
        {
            if (!Dialogo.Preguntar(V.W, "Quitar el driver del mando", "Los juegos dejarán de ver el mando de Moonlight. Otros programas que lo usen, como DS4Windows, también lo perderán. Podrás volver a instalarlo desde aquí.", "Quitar")) return; bool r = false;
            V.Hacer("Quitando el driver del mando…", () => r = DriverMando.Quitar(), null, () => { reiniciar = r; V.Decir(r ? "Driver quitado. " + Reinicia : "Driver quitado."); });
        }
        void QuitarDePago()
        {
            if (!Dialogo.Preguntar(V.W, "Quitar el driver de pago", "Se desinstalará el driver de pago de Sunshine. Si tienes una licencia, dejará de usarse en este PC.", "Quitar")) return; bool r = false;
            V.Hacer("Quitando el driver de pago…", () => r = DriverMando.QuitarDePago(), null, () => V.Decir(r ? "Driver de pago quitado. " + Reinicia : "Driver de pago quitado."));
        }
        void CambiarSolo()
        {
            bool si = solo.IsChecked == true; if (!V.PermisoReinicio("Cambiar el driver del mando")) { solo.IsChecked = !si; return; }
            V.Hacer("Guardando y reiniciando Sunshine…", () => { if (Sunshine.GuardarOpcion(DriverMando.Opcion, si ? DriverMando.Solo : DriverMando.Cualquiera)) Sunshine.ReiniciarServicio(); }, "Cambios guardados.");
        }

        public override async void Refrescar()
        {
            if (mirando) return; mirando = true; var v = Vista; EstadoMando m = null;
            try
            {
                await Ventana.EnHilo(() => m = new EstadoMando
                {
                    Driver = DriverMando.Ver(), Version = DriverMando.EnUso(), Reiniciar = DriverMando.FaltaReiniciar(), Actualizador = DriverMando.HayActualizador(),
                    DePago = DriverMando.HayDePago(), HaySunshine = Sunshine.Existe, Solo = Sunshine.LeerOpcion(DriverMando.Opcion) == DriverMando.Solo
                });
            }
            catch (Exception e) { Log.Escribir("Mando: " + e.Message); }
            mirando = false; if (m == null) return; m.Reiniciar |= reiniciar; Pintar(m);
        }

        public void Pintar(EstadoMando m)
        {
            bool hay = m.Driver != Driver.Situacion.NoInstalado, bien = m.Driver == Driver.Situacion.Activo && !m.Reiniciar;
            titulo.Text = m.Reiniciar ? "Falta reiniciar el PC" : bien ? "El mando está listo" : hay ? "El driver del mando no funciona" : "Falta el driver del mando";
            titulo.Foreground = Pincel(bien ? "Bien" : m.Reiniciar || !hay ? "Aviso" : "Error");
            texto.Text = m.Reiniciar ? "Windows terminará el cambio al reiniciar." : bien ? "Al conectarte con Moonlight, los juegos verán tu mando como si estuviera enchufado a este PC." :
                hay ? "Quítalo, reinicia el PC y vuelve a instalarlo." : "Sin él, Sunshine recibe tu mando pero los juegos no lo ven. Sunshine ya no lo instala; aquí es gratis.";
            version.Text = "ViGEmBus " + (m.Version ?? VersionDriver.DeInf(DriverMando.InfIncluido) ?? new Version(1, 21, 442)).ToString(3) + ": libre y firmado por Microsoft. Su autor ya no publica versiones nuevas.";
            instalar.Visibility = !hay && !m.Reiniciar ? Visibility.Visible : Visibility.Collapsed; quitar.Visibility = hay && !m.Reiniciar ? Visibility.Visible : Visibility.Collapsed;
            bActualizador.Visibility = m.Actualizador ? Visibility.Visible : Visibility.Collapsed; bSunshine.Visibility = m.HaySunshine ? Visibility.Visible : Visibility.Collapsed; bPago.Visibility = m.DePago ? Visibility.Visible : Visibility.Collapsed;
            solo.IsChecked = m.Solo;
        }
    }
}
