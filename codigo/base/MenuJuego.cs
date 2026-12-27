// Menú que aparece sobre el juego durante la transmisión. No toca el juego por dentro: solo su ventana, como haría la barra de tareas.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Pkdor
{
    // Ventanas de otros programas.
    public static class Ventanas
    {
        delegate bool Cada(IntPtr h, IntPtr p);
        [DllImport("user32.dll")] static extern bool EnumWindows(Cada f, IntPtr p);
        [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h, Cada f, IntPtr p);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsHungAppWindow(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint q);
        [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr h, int i);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int c);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextW(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
        [DllImport("user32.dll")] static extern bool PostMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern uint SendInput(uint n, byte[] d, int tam);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int n);
        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int s);

        public static string Titulo(IntPtr h) { var s = new StringBuilder(256); GetWindowTextW(h, s, 256); return s.ToString().Trim(); }
        static string Clase(IntPtr h) { var s = new StringBuilder(128); GetClassNameW(h, s, 128); return s.ToString(); }
        public static bool EsEscritorio(IntPtr h) { return h == IntPtr.Zero || new[] { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd" }.Contains(Clase(h)); }
        // Las aplicaciones de la Tienda van dentro de una ventana de Windows: el proceso bueno es el de dentro.
        public static int Proceso(IntPtr h)
        {
            uint p; GetWindowThreadProcessId(h, out p); if (Clase(h) != "ApplicationFrameWindow") return (int)p;
            uint marco = p, dentro = 0; EnumChildWindows(h, (c, x) => { uint q; GetWindowThreadProcessId(c, out q); if (q != marco) { dentro = q; return false; } return true; }, IntPtr.Zero); return (int)dentro;
        }
        // Las mismas que enseña Alt + Tab.
        public static List<IntPtr> Abiertas()
        {
            var l = new List<IntPtr>(); int yo = Process.GetCurrentProcess().Id;
            EnumWindows((h, p) =>
            {
                int est = GetWindowLongW(h, -20), oculta; if (!IsWindowVisible(h) || (est & 0x80) != 0 || GetWindow(h, 4) != IntPtr.Zero && (est & 0x40000) == 0 || Titulo(h) == "" || EsEscritorio(h)) return true;
                if (DwmGetWindowAttribute(h, 14, out oculta, 4) == 0 && oculta != 0) return true;
                uint q; GetWindowThreadProcessId(h, out q); if (q != yo) l.Add(h); return true;
            }, IntPtr.Zero);
            return l;
        }
        public static void Enfocar(IntPtr h)
        {
            if (IsIconic(h)) ShowWindowAsync(h, 9);
            // Windows solo deja cambiar de ventana al programa que recibió la última entrada: un movimiento de ratón vacío basta.
            if (!SetForegroundWindow(h) || GetForegroundWindow() != h) { SendInput(1, new byte[IntPtr.Size == 8 ? 40 : 28], IntPtr.Size == 8 ? 40 : 28); SetForegroundWindow(h); }
        }
        public static void Minimizar(IntPtr h) { ShowWindowAsync(h, 11); }
        public static void Cerrar(IntPtr h) { PostMessageW(h, 0x0112, (IntPtr)0xF060, IntPtr.Zero); }
        // En pantalla completa exclusiva no se puede dibujar encima.
        public static bool Exclusiva() { int s; return SHQueryUserNotificationState(out s) == 0 && s == 3; }
    }

    public class Opcion { public string Texto, Nota = ""; public Action Hacer; public bool Peligro; }

    // Dibujo común del menú y del aviso de suspensión.
    public abstract class Flotante : Form
    {
        protected static readonly Color Fondo = Color.FromArgb(13, 24, 38), Marcado = Color.FromArgb(38, 92, 140), Texto = Color.FromArgb(242, 248, 250), Suave = Color.FromArgb(160, 180, 198), Rojo = Color.FromArgb(255, 150, 140);
        protected float U; protected Rectangle Zona;
        protected Flotante(Rectangle zona)
        {
            Zona = zona; U = Math.Max(0.75f, Math.Min(zona.Height / 1080f, zona.Width / 1100f));
            FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; ShowInTaskbar = false; TopMost = true; BackColor = Fondo; DoubleBuffered = true; AutoScaleMode = AutoScaleMode.None; Text = "Pkdor Streaming Menu";
        }
        protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x80; return c; } }
        protected int P(float x) { return (int)Math.Round(x * U); }
        protected Font Letra(float px, bool fuerte = false) { return new Font(fuerte ? "Segoe UI Semibold" : "Segoe UI", px * U, FontStyle.Regular, GraphicsUnit.Pixel); }
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int n);
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); int r = 2, b = 0x00604830; DwmSetWindowAttribute(Handle, 33, ref r, 4); DwmSetWindowAttribute(Handle, 34, ref b, 4); }
        protected const TextFormatFlags Corto = TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix;
    }

    public class MenuJuego : Flotante
    {
        readonly IntPtr juego; readonly bool exclusiva; readonly string nombre; readonly Stack<Action> atras = new Stack<Action>(); readonly string ayuda;
        List<Opcion> ops; string titulo, detalle; int sel; Action pintar; readonly Timer reloj = new Timer { Interval = 500 }; DateTime limite; public bool Volviendo;

        public static MenuJuego Abrir(bool mando)
        {
            var h = Ventanas.GetForegroundWindow(); bool ex = Ventanas.Exclusiva(); var z = Screen.FromHandle(h).Bounds; if (Ventanas.EsEscritorio(h)) h = IntPtr.Zero;
            if (h != IntPtr.Zero && ex) Ventanas.Minimizar(h);
            var m = new MenuJuego(h, ex, z, mando); m.Show(); Ventanas.Enfocar(m.Handle); m.Activate(); return m;
        }

        MenuJuego(IntPtr h, bool ex, Rectangle z, bool mando) : base(z)
        {
            juego = h; exclusiva = ex; nombre = h == IntPtr.Zero ? "Escritorio" : Ventanas.Titulo(h); if (nombre == "") nombre = "Ventana sin nombre";
            ayuda = mando ? "Cruceta: moverse    A / ✕: elegir    B / ○: volver" : "Flechas: moverse    Intro: elegir    Esc: volver"; KeyPreview = true;
            reloj.Tick += (s, e) => Vigilar(); Principal();
        }

        void Poner(string t, string d, List<Opcion> l, Action yo, int s = 0)
        {
            reloj.Stop(); titulo = t; detalle = d; ops = l; pintar = yo; sel = Math.Min(s, l.Count - 1);
            int an = P(620), al = P(Alto) + Visibles * P(64) + P(52); Bounds = new Rectangle(Zona.X + (Zona.Width - an) / 2, Zona.Y + (Zona.Height - al) / 2, an, al); Invalidate();
        }
        int Alto { get { return detalle == "" ? 76 : 128; } }
        int Visibles { get { return Math.Min(ops.Count, 9); } }
        int Primera { get { return Math.Max(0, Math.Min(sel - Visibles / 2, ops.Count - Visibles)); } }
        void Entrar(Action a) { atras.Push(pintar); a(); }

        void Principal() { Principal(0); }
        void Principal(int s)
        {
            var l = new List<Opcion>();
            if (juego != IntPtr.Zero && Ventanas.IsWindow(juego))
            {
                l.Add(new Opcion { Texto = "Volver al juego", Hacer = Volver });
                l.Add(new Opcion { Texto = "Cambiar de ventana", Hacer = () => Entrar(Cambiar) });
                l.Add(new Opcion { Texto = "Minimizar", Hacer = () => { Ventanas.Minimizar(juego); Close(); } });
                l.Add(new Opcion { Texto = "Cerrar el juego", Hacer = () => Entrar(Cerrar) });
            }
            else { l.Add(new Opcion { Texto = "Cerrar este menú", Hacer = Close }); l.Add(new Opcion { Texto = "Cambiar de ventana", Hacer = () => Entrar(Cambiar) }); }
            l.Add(new Opcion { Texto = "Administrador de tareas", Hacer = () => { Close(); Tareas(); } }); int son = l.Count;
            l.Add(new Opcion { Texto = "Sonido", Nota = Sonido.Nombre(Sonido.Modo), Hacer = () => { string m = Sonido.Siguiente(Sonido.Modo); EnSegundoPlano(() => Sonido.Elegir(m)); ops[son].Nota = Sonido.Nombre(m); Invalidate(); } });
            l.Add(new Opcion { Texto = "Terminar la transmisión", Hacer = () => Entrar(() => Confirmar("¿Terminar la transmisión?", "Sunshine se reinicia y puede cerrar el juego. Guarda antes la partida.", "Terminar", () => EnSegundoPlano(Compania.TerminarTransmision))) });
            if (Energia.Admite) l.Add(new Opcion { Texto = "Suspender el PC", Hacer = () => Entrar(Dormir) });
            Poner(nombre, juego != IntPtr.Zero && Ventanas.IsHungAppWindow(juego) ? "No responde" : "", l, () => Principal(s), s);
        }

        void Cambiar()
        {
            var l = Ventanas.Abiertas().Where(h => h != juego).Select(h => new Opcion { Texto = Ventanas.Titulo(h), Hacer = () => { Close(); Ventanas.Enfocar(h); } }).ToList();
            string d = l.Count == 0 ? "No hay otras ventanas abiertas." : ""; l.Add(new Opcion { Texto = "Atrás", Hacer = Atras }); Poner("Cambiar de ventana", d, l, Cambiar);
        }

        // Primero se pide por las buenas, como con el botón de cerrar. Si a los 8 segundos sigue ahí, se ofrece forzarlo.
        void Cerrar()
        {
            Confirmar("¿Cerrar " + nombre + "?", "Guarda antes la partida: el juego puede cerrarse sin avisar.", "Cerrar", () =>
            {
                Ventanas.Cerrar(juego); limite = DateTime.Now.AddSeconds(8);
                Poner("Cerrando…", nombre, new List<Opcion> { new Opcion { Texto = "Volver al juego", Hacer = Volver } }, Cerrar); reloj.Start();
            }, false);
        }
        void Vigilar()
        {
            if (!Ventanas.IsWindow(juego)) { Close(); return; } if (DateTime.Now < limite) return; reloj.Stop();
            Confirmar("El juego sigue abierto", "Puede estar preguntando algo: vuelve a él para verlo. Si lo fuerzas, perderás lo que no hayas guardado.", "Forzar el cierre", Forzar, false); ops[0].Texto = "Volver al juego"; ops[0].Hacer = Volver;
        }
        void Forzar()
        {
            try { int id = Ventanas.Proceso(juego); using (var p = Process.GetProcessById(id)) { string n = p.ProcessName.ToLowerInvariant(); if (id < 5 || id == Process.GetCurrentProcess().Id || new[] { "explorer", "sunshine", "dwm", "csrss", "winlogon" }.Contains(n)) throw new Exception("es parte de Windows o de la transmisión"); Log.Escribir("Cierre forzado desde el menú: " + p.ProcessName); p.Kill(); } Close(); }
            catch (Exception e) { Log.Escribir("Cierre forzado: " + e.Message); Poner("No se pudo cerrar", e.Message, new List<Opcion> { new Opcion { Texto = "Atrás", Hacer = () => Principal(0) } }, Principal); }
        }

        void Dormir()
        {
            bool lista = false; try { lista = Energia.Lista; } catch (Exception e) { Log.Escribir("Suspensión: " + e.Message); }
            Confirmar("¿Suspender el PC?", lista ? "La transmisión se corta y el juego queda en pausa. Despiértalo desde Moonlight." : "Falta algo para despertarlo desde Moonlight: puede que tengas que ir hasta el PC. Míralo en Suspensión.", "Suspender", () => EnSegundoPlano(() => { System.Threading.Thread.Sleep(500); Energia.Suspender("desde el menú del juego"); }));
        }

        void Confirmar(string t, string d, string si, Action hacer, bool cerrar = true)
        {
            Poner(t, d, new List<Opcion> { new Opcion { Texto = "Cancelar", Hacer = Atras }, new Opcion { Texto = si, Peligro = true, Hacer = () => { if (cerrar) Close(); hacer(); } } }, () => Confirmar(t, d, si, hacer, cerrar));
        }
        static void EnSegundoPlano(Action a) { System.Threading.ThreadPool.QueueUserWorkItem(_ => { try { a(); } catch (Exception e) { Log.Escribir("Menú del juego: " + e.Message); } }); }
        static void Tareas()
        {
            try { using (var p = Process.Start(new ProcessStartInfo(Environment.ExpandEnvironmentVariables(@"%windir%\System32\Taskmgr.exe")) { UseShellExecute = true })) { if (p == null) return; for (int i = 0; i < 30 && p.MainWindowHandle == IntPtr.Zero && !p.HasExited; i++) { System.Threading.Thread.Sleep(100); p.Refresh(); } if (!p.HasExited && p.MainWindowHandle != IntPtr.Zero) Ventanas.Enfocar(p.MainWindowHandle); } }
            catch (Exception e) { Log.Escribir("Administrador de tareas: " + e.Message); }
        }

        void Volver() { Close(); if (juego != IntPtr.Zero && Ventanas.IsWindow(juego)) Ventanas.Enfocar(juego); }
        void Atras() { if (atras.Count == 0) Volver(); else atras.Pop()(); }

        public void Orden(string o)
        {
            if (IsDisposed || o == null) return;
            if (o == "arriba" || o == "abajo") { sel = (sel + (o == "abajo" ? 1 : ops.Count - 1)) % ops.Count; Invalidate(); }
            else if (o == "aceptar") ops[sel].Hacer(); else if (o == "volver") Atras(); else if (o == "cerrar") Volver();
        }
        protected override bool IsInputKey(Keys k) { return true; }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            var k = e.KeyCode; string o = k == Keys.Up ? "arriba" : k == Keys.Down ? "abajo" : k == Keys.Enter || k == Keys.Space ? "aceptar" : k == Keys.Escape || k == Keys.Back ? "volver" : null; if (o != null) { e.Handled = true; Orden(o); }
        }
        int En(int y) { int i = (y - P(Alto)) / P(64); return y < P(Alto) || i >= Visibles ? -1 : Primera + i; }
        protected override void OnMouseMove(MouseEventArgs e) { int i = En(e.Y); if (i >= 0 && i != sel && ops.Count <= Visibles) { sel = i; Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e) { int i = En(e.Y); if (i >= 0) { sel = i; Orden("aceptar"); } }
        protected override void OnMouseWheel(MouseEventArgs e) { Orden(e.Delta > 0 ? "arriba" : "abajo"); }
        protected override void OnFormClosed(FormClosedEventArgs e) { reloj.Dispose(); base.OnFormClosed(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; int m = P(28), an = ClientSize.Width - 2 * m;
            using (var ft = Letra(26, true)) using (var fn = Letra(18)) using (var fo = Letra(22)) using (var fa = Letra(16)) using (var b = new SolidBrush(Marcado))
            {
                TextRenderer.DrawText(g, titulo, ft, new Rectangle(m, P(20), an, P(40)), Texto, Corto);
                TextRenderer.DrawText(g, detalle, fn, new Rectangle(m, P(62), an, P(60)), Suave, TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                int p = Primera;
                for (int i = 0; i < Visibles; i++)
                {
                    var o = ops[p + i]; var r = new Rectangle(P(16), P(Alto) + i * P(64), ClientSize.Width - P(32), P(58));
                    if (p + i == sel) using (var c = Redondo(r, P(12))) g.FillPath(b, c);
                    TextRenderer.DrawText(g, o.Texto, fo, new Rectangle(m, r.Y, o.Nota == "" ? an : an - P(230), r.Height), o.Peligro ? Rojo : Texto, Corto);
                    if (o.Nota != "") TextRenderer.DrawText(g, o.Nota, fn, new Rectangle(m + an - P(230), r.Y, P(230), r.Height), p + i == sel ? Texto : Suave, Corto | TextFormatFlags.Right);
                }
                TextRenderer.DrawText(g, ayuda, fa, new Rectangle(m, ClientSize.Height - P(46), an, P(36)), Suave, Corto);
            }
        }
        static GraphicsPath Redondo(Rectangle r, int d) { var p = new GraphicsPath(); d *= 2; p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p; }
    }

    // "El PC se suspenderá en 60 s". No quita el foco a lo que haya abierto.
    public class AvisoSuspension : Flotante
    {
        int seg; public AvisoSuspension() : base(Screen.PrimaryScreen.Bounds) { Bounds = new Rectangle(Zona.X + (Zona.Width - P(560)) / 2, Zona.Y + P(60), P(560), P(116)); }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x08000000; return c; } }
        public void Poner(int s) { if (s == seg) return; seg = s; Invalidate(); if (!Visible) Show(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            using (var a = Letra(24, true)) using (var b = Letra(18))
            {
                TextRenderer.DrawText(e.Graphics, "El PC se suspenderá en " + seg + " s", a, new Rectangle(P(26), P(18), ClientSize.Width - P(52), P(40)), Texto, Corto);
                TextRenderer.DrawText(e.Graphics, "Mueve el ratón o pulsa una tecla para cancelarlo.", b, new Rectangle(P(26), P(62), ClientSize.Width - P(52), P(34)), Suave, Corto);
            }
        }
    }
}
