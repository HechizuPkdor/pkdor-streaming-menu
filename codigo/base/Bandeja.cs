// Icono junto al reloj. Es un proceso aparte y mínimo: al cerrar la ventana se libera toda su memoria.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace Pkdor
{
    // Señales entre procesos para que solo haya una ventana y un icono.
    public static class Unica
    {
        public const string Mostrar = "PkdorStreaming.Mostrar", FinBandeja = "PkdorStreaming.FinBandeja";
        public static void Avisar(string n) { EventWaitHandle e; if (EventWaitHandle.TryOpenExisting(n, out e)) using (e) e.Set(); }
        public static void Escuchar(string n, Action a) { var e = new EventWaitHandle(false, EventResetMode.AutoReset, n); ThreadPool.RegisterWaitForSingleObject(e, (s, t) => a(), null, Timeout.Infinite, false); }
        public static bool Tomar(string n, int espera, out Mutex m) { m = new Mutex(false, n); try { return m.WaitOne(espera); } catch (AbandonedMutexException) { return true; } }
    }

    public static class Bandeja
    {
        static void Abrir() { Process.Start(new ProcessStartInfo(Rutas.Exe) { UseShellExecute = true }); }

        public static int Ejecutar(bool avisar)
        {
            Mutex m; if (!Unica.Tomar("PkdorStreaming.Bandeja", 0, out m)) return 0;
            var menu = new ContextMenuStrip(); var abrir = menu.Items.Add("Abrir Pkdor Streaming Menu"); abrir.Font = new Font(abrir.Font, FontStyle.Bold); var sun = menu.Items.Add(""); menu.Items.Add(new ToolStripSeparator()); var salir = menu.Items.Add("Salir");
            Icon ico; using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.ico")) ico = new Icon(s, SystemInformation.SmallIconSize);
            var n = new NotifyIcon { Icon = ico, Text = "Pkdor Streaming Menu", ContextMenuStrip = menu, Visible = true };
            var ctx = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext(); SynchronizationContext.SetSynchronizationContext(ctx);
            Unica.Escuchar(Unica.FinBandeja, () => ctx.Post(_ => Application.ExitThread(), null));
            abrir.Click += (s, e) => Abrir(); n.BalloonTipClicked += (s, e) => Abrir(); n.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) Abrir(); }; salir.Click += (s, e) => Application.ExitThread();
            var son = new ToolStripMenuItem("Sonido"); menu.Items.Insert(2, son);
            foreach (var q in Sonido.Modos) { var k = q; var it = new ToolStripMenuItem(Sonido.Nombre(k)) { Tag = k }; son.DropDownItems.Add(it); it.Click += (s, e) => ThreadPool.QueueUserWorkItem(_ => { try { Sonido.Elegir(k); } catch (Exception x) { Log.Escribir("Sonido: " + x.Message); } }); }
            var alt = new ToolStripMenuItem("Salida de Windows"); menu.Items.Insert(3, alt);
            menu.Opening += (s, e) => {
                try { var l = Sonido.Salidas(); string ac = Sonido.SalidaActual(l); alt.DropDownItems.Clear(); foreach (var q in l.Where(x => !x.Virtual)) { string id = q.Id; var it = new ToolStripMenuItem(q.Nombre) { Checked = id == ac }; it.Click += (a, b) => ThreadPool.QueueUserWorkItem(_ => { try { Sonido.ElegirSalida(id); } catch (Exception x) { Log.Escribir("Sonido: " + x.Message); } }); alt.DropDownItems.Add(it); } } catch (Exception x) { Log.Escribir("Sonido: " + x.Message); }
                string mo = Sonido.Modo; foreach (ToolStripMenuItem i in son.DropDownItems) i.Checked = (string)i.Tag == mo;
                bool on = Sunshine.EnMarcha(); sun.Text = on ? "Detener Sunshine" : "Iniciar Sunshine"; sun.Enabled = Sunshine.Existe; };
            sun.Click += (s, e) =>
            {
                bool on = Sunshine.EnMarcha(); if (on && MessageBox.Show(Sunshine.AvisoDetener, "Detener Sunshine", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
                // En otro hilo, para que el icono no se quede bloqueado mientras el servicio responde.
                ThreadPool.QueueUserWorkItem(_ => { string t; try { if (on) Sunshine.Detener(); else Sunshine.Arrancar(); t = on ? "Sunshine está detenido." : "Sunshine está en marcha."; } catch (Exception x) { Log.Escribir("Bandeja: " + x.Message); t = "No se pudo " + (on ? "detener" : "iniciar") + " Sunshine."; } ctx.Post(z => n.ShowBalloonTip(4000, "Pkdor Streaming Menu", t, ToolTipIcon.None), null); });
            };
            // Mientras el sonido deba salir en este PC, comprueba si ha empezado una transmisión.
            int mirando = 0; var reloj = new System.Threading.Timer(_ => { if (Interlocked.Exchange(ref mirando, 1) == 1) return; try { Sonido.Vigilar(); Compania.Vigilar(); } finally { mirando = 0; } }, null, 3000, 3000);
            if (avisar) n.ShowBalloonTip(5000, "Pkdor Streaming Menu sigue abierto", "Haz clic aquí o en el icono junto al reloj para volver.", ToolTipIcon.None);
            Application.Run(); reloj.Dispose(); n.Visible = false; n.Dispose(); GC.KeepAlive(m); return 0;
        }
    }
}
