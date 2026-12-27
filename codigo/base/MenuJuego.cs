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
        [DllImport("user32.dll")] static extern IntPtr SendMessageTimeoutW(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint ms, out IntPtr r);
        [DllImport("user32.dll")] static extern IntPtr GetClassLongPtrW(IntPtr h, int i);
        // Icono de una ventana, o null si no lo da. No espera a los programas que no responden.
        public static Bitmap Icono(IntPtr h)
        {
            IntPtr i = IntPtr.Zero; foreach (int t in new[] { 1, 2 }) if (i == IntPtr.Zero) SendMessageTimeoutW(h, 0x7F, (IntPtr)t, IntPtr.Zero, 2, 50, out i); if (i == IntPtr.Zero) i = GetClassLongPtrW(h, -14); if (i == IntPtr.Zero) return null;
            try { using (var c = Icon.FromHandle(i)) return c.ToBitmap(); } catch (Exception) { return null; }
        }
        // En pantalla completa exclusiva no se puede dibujar encima.
        public static bool Exclusiva() { int s; return SHQueryUserNotificationState(out s) == 0 && s == 3; }
    }

    // Icono: un símbolo de la letra de iconos de Windows, "#" y una esquina, o la imagen del programa.
    public class Opcion { public string Texto, Nota = "", Icono = ""; public Bitmap Imagen; public Action Hacer; public bool Peligro; }

    public class MenuJuego : Cristal
    {
        class Pagina { public string T, D; public List<Opcion> Ops; public int Sel; }
        const int Fila = 60, Pie = 50, Ancho = 620, Max = 9, Columna = 44; const float Curva = 24;
        readonly IntPtr juego; readonly string nombre, ayuda; readonly Stack<Action> atras = new Stack<Action>(); readonly Desenfoque fondo; readonly bool animar = Animar;
        Pagina ahora, antes; Action pintar; int sentido; DateTime limite; readonly Timer reloj = new Timer { Interval = 250 }, cuadro = new Timer { Interval = 15 }; readonly Stopwatch crono = Stopwatch.StartNew(); double previo;
        float abierto, cambio = 1, sel, despl, alto, golpe; bool cerrando;
        // Lo que hay que hacer cuando el menú ya no se vea y el juego vuelva a estar en marcha.
        public Action Final;

        public static MenuJuego Abrir(bool mando, bool ps)
        {
            var h = Ventanas.GetForegroundWindow(); bool ex = Ventanas.Exclusiva(); var z = Screen.FromHandle(h).Bounds; if (Ventanas.EsEscritorio(h)) h = IntPtr.Zero;
            if (h != IntPtr.Zero && ex) Ventanas.Minimizar(h);
            var m = new MenuJuego(h, z, mando, ps); m.Animacion(null, null); m.Show(); m.Seguir(); Ventanas.Enfocar(m.Handle); m.Activate(); return m;
        }
        public IntPtr Juego { get { return juego; } }

        MenuJuego(IntPtr h, Rectangle z, bool mando, bool ps) : base(z)
        {
            juego = h; nombre = h == IntPtr.Zero ? "Escritorio" : Ventanas.Titulo(h); if (nombre == "") nombre = "Ventana sin nombre"; fondo = new Desenfoque(z);
            ayuda = mando ? "Cruceta: moverse    " + (ps ? "✕: elegir    ○: volver" : "A: elegir    B: volver") : "Flechas: moverse    Intro: elegir    Esc: volver"; KeyPreview = true;
            reloj.Tick += (s, e) => Vigilar(); cuadro.Tick += Animacion; Principal(0); sel = ahora.Sel; despl = Primera; alto = Alto(ahora); if (!animar) abierto = 1;
        }

        // ---- Páginas
        void Poner(string t, string d, List<Opcion> l, Action yo, int s = 0)
        {
            reloj.Stop(); if (ahora != null && sentido != 0) { antes = ahora; cambio = animar ? 0 : 1; } else if (ahora != null && ahora.T != t) { antes = ahora; cambio = animar ? 0 : 1; sentido = 1; }
            ahora = new Pagina { T = t, D = d, Ops = l, Sel = Math.Max(0, Math.Min(s, l.Count - 1)) }; pintar = yo; if (cambio == 0) { sel = ahora.Sel; despl = Primera; } haciaAtras = sentido < 0; sentido = 0; Seguir();
        }
        bool haciaAtras;
        void Entrar(Action a) { atras.Push(pintar); sentido = 1; a(); }
        void Atras() { if (atras.Count == 0) Volver(); else { sentido = -1; atras.Pop()(); } }
        void Volver() { var h = juego; Salir(h == IntPtr.Zero ? (Action)null : () => { if (Ventanas.IsWindow(h)) Ventanas.Enfocar(h); }); }
        void Salir(Action final) { if (cerrando) return; Final = final; cerrando = true; if (!animar) abierto = 0; Seguir(); }

        void Principal(int s)
        {
            var l = new List<Opcion>();
            if (juego != IntPtr.Zero && Ventanas.IsWindow(juego))
            {
                l.Add(new Opcion { Texto = "Volver al juego", Icono = "\uE7FC", Hacer = Volver });
                l.Add(new Opcion { Texto = "Cambiar de ventana", Icono = "\uE7C4", Hacer = () => Entrar(Cambiar) });
                l.Add(new Opcion { Texto = "Minimizar", Icono = "\uE921", Hacer = () => Salir(() => Ventanas.Minimizar(juego)) });
                l.Add(new Opcion { Texto = "Cerrar el juego", Icono = "\uE8BB", Hacer = () => Entrar(Cerrar) });
            }
            else { l.Add(new Opcion { Texto = "Cerrar este menú", Icono = "\uE72B", Hacer = () => Salir(null) }); l.Add(new Opcion { Texto = "Cambiar de ventana", Icono = "\uE7C4", Hacer = () => Entrar(Cambiar) }); }
            l.Add(new Opcion { Texto = "Administrador de tareas", Icono = "\uE9D9", Hacer = () => Salir(Tareas) }); int son = l.Count;
            l.Add(new Opcion { Texto = "Sonido", Icono = "\uE767", Nota = Sonido.Nombre(Sonido.Modo), Hacer = () => { string m = Sonido.Siguiente(Sonido.Modo); EnSegundoPlano(() => Sonido.Elegir(m)); ahora.Ops[son].Nota = Sonido.Nombre(m); Seguir(); } });
            l.Add(new Opcion { Texto = "Monitor de rendimiento", Icono = "\uEC4A", Nota = MonitorPantalla.Nombre(MonitorPantalla.Modo), Hacer = () => Entrar(() => Rendimiento(0)) });
            l.Add(new Opcion { Texto = "Terminar la transmisión", Icono = "\uE71A", Hacer = () => Entrar(() => Confirmar("¿Terminar la transmisión?", "Sunshine se reinicia y puede cerrar el juego. Guarda antes la partida.", "Terminar", () => EnSegundoPlano(Compania.TerminarTransmision))) });
            if (Energia.Admite) l.Add(new Opcion { Texto = "Suspender el PC", Icono = "\uE708", Hacer = () => Entrar(Dormir) });
            // Al volver de una página, se queda marcada la opción por la que se entró.
            Poner(nombre, juego != IntPtr.Zero && !Pausa.Puesta && Ventanas.IsHungAppWindow(juego) ? "No responde" : "", l, null, s); var yo = ahora; pintar = () => Principal(yo.Sel);
        }

        void Cambiar()
        {
            var l = Ventanas.Abiertas().Where(h => h != juego).Select(h => new Opcion { Texto = Ventanas.Titulo(h), Icono = "\uE737", Imagen = Dibujo(h), Hacer = () => Salir(() => Ventanas.Enfocar(h)) }).ToList();
            string d = l.Count == 0 ? "No hay otras ventanas abiertas." : ""; l.Add(new Opcion { Texto = "Atrás", Icono = "\uE72B", Hacer = Atras }); Poner("Cambiar de ventana", d, l, Cambiar);
        }

        readonly List<Bitmap> imagenes = new List<Bitmap>();
        Bitmap Dibujo(IntPtr h) { var b = Ventanas.Icono(h); if (b != null) imagenes.Add(b); return b; }

        // Cada opción se aplica al momento: el monitor se ve detrás del menú.
        void Rendimiento(int s)
        {
            string mo = MonitorPantalla.Modo, es = MonitorPantalla.Esquina; var l = new List<Opcion>();
            foreach (var q in MonitorPantalla.Modos) { var k = q; int i = l.Count; l.Add(new Opcion { Texto = MonitorPantalla.Nombre(k), Icono = k == MonitorPantalla.No ? "\uED1A" : k == MonitorPantalla.Minimo ? "\uE76F" : k == MonitorPantalla.Compacto ? "\uE8FD" : "\uE9D2", Nota = k == mo ? "Elegido" : "", Hacer = () => { MonitorPantalla.Elegir(k, null); Rendimiento(i); } }); }
            foreach (var q in MonitorPantalla.Esquinas) { var k = q; int i = l.Count; l.Add(new Opcion { Texto = MonitorPantalla.NombreEsquina(k), Icono = "#" + k, Nota = k == es ? "Elegida" : "", Hacer = () => { MonitorPantalla.Elegir(null, k); Rendimiento(i); } }); }
            l.Add(new Opcion { Texto = "Atrás", Icono = "\uE72B", Hacer = Atras }); Poner("Monitor de rendimiento", "", l, () => Rendimiento(0), s);
        }

        // Primero se pide por las buenas, como con el botón de cerrar. Si a los 8 segundos sigue ahí, se ofrece forzarlo.
        void Cerrar()
        {
            Confirmar("¿Cerrar " + nombre + "?", "Guarda antes la partida: el juego puede cerrarse sin avisar.", "Cerrar", () =>
            {
                Pausa.Soltar(); Ventanas.Cerrar(juego); limite = DateTime.Now.AddSeconds(8); // para cerrarse, el juego tiene que estar en marcha
                Poner("Cerrando…", nombre, new List<Opcion> { new Opcion { Texto = "Volver al juego", Icono = "\uE7FC", Hacer = Volver } }, Cerrar); reloj.Start();
            }, false);
        }
        void Vigilar()
        {
            if (!Ventanas.IsWindow(juego)) { Salir(null); return; } if (DateTime.Now < limite) return; reloj.Stop();
            Confirmar("El juego sigue abierto", "Puede estar preguntando algo: vuelve a él para verlo. Si lo fuerzas, perderás lo que no hayas guardado.", "Forzar el cierre", Forzar, false); ahora.Ops[0].Texto = "Volver al juego"; ahora.Ops[0].Icono = "\uE7FC"; ahora.Ops[0].Hacer = Volver;
        }
        void Forzar()
        {
            try { int id = Ventanas.Proceso(juego); using (var p = Process.GetProcessById(id)) { string n = p.ProcessName.ToLowerInvariant(); if (id < 5 || id == Process.GetCurrentProcess().Id || new[] { "explorer", "sunshine", "dwm", "csrss", "winlogon" }.Contains(n)) throw new Exception("Es parte de Windows o de la transmisión."); Log.Escribir("Cierre forzado desde el menú: " + p.ProcessName); p.Kill(); } Salir(null); }
            catch (Exception e) { Log.Escribir("Cierre forzado: " + e.Message); Poner("No se pudo cerrar", e.Message, new List<Opcion> { new Opcion { Texto = "Atrás", Icono = "\uE72B", Hacer = () => { sentido = -1; atras.Clear(); Principal(0); } } }, () => Principal(0)); }
        }

        void Dormir()
        {
            string t = "Falta algo para despertarlo desde Moonlight: puede que tengas que ir hasta el PC. Míralo en Suspensión.";
            try { var f = Energia.Falta(); if (f == null) t = "La transmisión se corta y el juego queda en pausa. Despiértalo desde Moonlight."; else if (f.Duda) t = "Aún no se ha comprobado que Moonlight pueda despertarlo: puede que tengas que ir hasta el PC."; } catch (Exception e) { Log.Escribir("Suspensión: " + e.Message); }
            Confirmar("¿Suspender el PC?", t, "Suspender", () => EnSegundoPlano(() => { System.Threading.Thread.Sleep(500); Energia.Suspender("desde el menú del juego"); }));
        }

        void Confirmar(string t, string d, string si, Action hacer, bool cerrar = true)
        {
            Poner(t, d, new List<Opcion> { new Opcion { Texto = "Cancelar", Icono = "\uE72B", Hacer = Atras }, new Opcion { Texto = si, Icono = "\uE73E", Peligro = true, Hacer = () => { if (cerrar) Salir(hacer); else hacer(); } } }, () => Confirmar(t, d, si, hacer, cerrar));
        }
        static void EnSegundoPlano(Action a) { System.Threading.ThreadPool.QueueUserWorkItem(_ => { try { a(); } catch (Exception e) { Log.Escribir("Menú del juego: " + e.Message); } }); }
        static void Tareas()
        {
            try { using (var p = Process.Start(new ProcessStartInfo(Environment.ExpandEnvironmentVariables(@"%windir%\System32\Taskmgr.exe")) { UseShellExecute = true })) { if (p == null) return; for (int i = 0; i < 30 && p.MainWindowHandle == IntPtr.Zero && !p.HasExited; i++) { System.Threading.Thread.Sleep(100); p.Refresh(); } if (!p.HasExited && p.MainWindowHandle != IntPtr.Zero) Ventanas.Enfocar(p.MainWindowHandle); } }
            catch (Exception e) { Log.Escribir("Administrador de tareas: " + e.Message); }
        }

        // ---- Órdenes
        public void Orden(string o)
        {
            if (IsDisposed || cerrando || o == null) return;
            if (o == "arriba" || o == "abajo") { ahora.Sel = (ahora.Sel + (o == "abajo" ? 1 : ahora.Ops.Count - 1)) % ahora.Ops.Count; Seguir(); }
            else if (o == "aceptar") { golpe = 1; Seguir(); ahora.Ops[ahora.Sel].Hacer(); } else if (o == "volver") Atras(); else if (o == "cerrar") Volver();
        }
        protected override bool IsInputKey(Keys k) { return true; }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            var k = e.KeyCode; string o = k == Keys.Up ? "arriba" : k == Keys.Down ? "abajo" : k == Keys.Enter || k == Keys.Space ? "aceptar" : k == Keys.Escape || k == Keys.Back ? "volver" : null; if (o != null) { e.Handled = true; Orden(o); }
        }
        int En(int y) { int i = y - M - Cabecera(ahora); return i < 0 || i >= Visibles(ahora) * P(Fila) ? -1 : Primera + i / P(Fila); }
        protected override void OnMouseMove(MouseEventArgs e) { int i = En(e.Y); if (i >= 0 && i != ahora.Sel && ahora.Ops.Count <= Max) { ahora.Sel = i; Seguir(); } }
        protected override void OnMouseUp(MouseEventArgs e) { int i = En(e.Y); if (i >= 0) { ahora.Sel = i; Orden("aceptar"); } }
        protected override void OnMouseWheel(MouseEventArgs e) { Orden(e.Delta > 0 ? "arriba" : "abajo"); }
        protected override void OnFormClosed(FormClosedEventArgs e) { reloj.Dispose(); cuadro.Dispose(); fondo.Dispose(); if (placa != null) placa.Dispose(); foreach (var b in imagenes) b.Dispose(); base.OnFormClosed(e); }

        // ---- Animación: solo mientras algo se mueve. Quieto no gasta nada.
        int M { get { return P(26); } }
        static int Visibles(Pagina p) { return Math.Min(p.Ops.Count, Max); }
        int Cabecera(Pagina p) { return P(p.D == "" ? 80 : 132); }
        int Alto(Pagina p) { return Cabecera(p) + Visibles(p) * P(Fila) + P(Pie); }
        int Primera { get { return Math.Max(0, Math.Min(ahora.Sel - Max / 2, ahora.Ops.Count - Visibles(ahora))); } }
        void Seguir() { if (IsHandleCreated && !cuadro.Enabled) { previo = crono.Elapsed.TotalSeconds; cuadro.Start(); } }
        static float Acercar(float v, float a, float paso, float cerca) { return Math.Abs(a - v) < cerca ? a : v + (a - v) * paso; }

        void Animacion(object o, EventArgs e)
        {
            double t = crono.Elapsed.TotalSeconds; float dt = o == null ? 0 : (float)Math.Min(0.05, t - previo); previo = t; float paso = animar ? 1 - (float)Math.Exp(-dt * 20) : 1;
            abierto = Math.Max(0, Math.Min(1, abierto + (cerrando ? -dt / 0.15f : dt / 0.24f))); cambio = Math.Min(1, cambio + dt / 0.22f); golpe = Math.Max(0, golpe - dt / 0.25f);
            sel = Acercar(sel, ahora.Sel, paso, 0.01f); despl = Acercar(despl, Primera, paso, 0.01f); alto = Acercar(alto, Alto(ahora), paso, 0.6f); if (cambio >= 1) antes = null;
            if (cerrando && abierto <= 0) { cuadro.Stop(); Close(); return; }
            int an = P(Ancho) + 2 * M, al = (int)alto + 2 * M; var r = new Rectangle(Zona.X + (Zona.Width - an) / 2, Zona.Y + (Zona.Height - al) / 2, an, al); float a = Suavizar(abierto);
            Presentar(r, a, g => { float s = 0.94f + 0.06f * a; g.TranslateTransform(an / 2f, al / 2f + P(14) * (1 - a)); g.ScaleTransform(s, s); g.TranslateTransform(-an / 2f, -al / 2f); Dibujar(g, r); });
            if (abierto >= 1 && !cerrando && cambio >= 1 && golpe <= 0 && sel == ahora.Sel && despl == Primera && alto == Alto(ahora)) cuadro.Stop();
        }

        // La placa es lo más caro de dibujar: se guarda mientras no cambie de tamaño.
        Bitmap placa;
        void Dibujar(Graphics g, Rectangle r)
        {
            if (placa == null || placa.Size != r.Size) { if (placa != null) placa.Dispose(); placa = new Bitmap(r.Width, r.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb); using (var q = Graphics.FromImage(placa)) { q.SmoothingMode = SmoothingMode.AntiAlias; Placa(q, new RectangleF(M, M, r.Width - 2 * M, r.Height - 2 * M), P(Curva), fondo, r.Location); } }
            g.DrawImage(placa, new Rectangle(0, 0, r.Width, r.Height), 0, 0, r.Width, r.Height, GraphicsUnit.Pixel); float c = Suavizar(cambio), lado = (haciaAtras ? -1 : 1) * P(46);
            using (var fa = Letra(16)) Escribir(g, ayuda, fa, new RectangleF(M + P(30), r.Height - M - P(Pie), r.Width - 2 * M - P(60), P(Pie - 6)), Con(Suave, 0.85f));
            var dentro = g.Save(); g.SetClip(new RectangleF(M + 1, M + 1, r.Width - 2 * M - 2, r.Height - 2 * M - P(Pie) - 1), CombineMode.Intersect);
            if (antes != null && cambio < 1) Hoja(g, antes, r, Math.Max(0, 1 - 2.6f * cambio), -lado * c, antes.Sel, Math.Max(0, Math.Min(antes.Sel - Max / 2, antes.Ops.Count - Visibles(antes))), 0); Hoja(g, ahora, r, antes == null ? 1 : Math.Max(0, (cambio - 0.2f) / 0.8f), lado * (1 - c), sel, despl, golpe); g.Restore(dentro);
        }

        // Todos centrados en la misma columna, delante del texto.
        void Simbolo(Graphics g, Opcion o, RectangleF r, Font f, Color c)
        {
            float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2 + P(1);
            if (o.Imagen != null) { float l = P(24); using (var a = new System.Drawing.Imaging.ImageAttributes()) { a.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = c.A / 255f }); var i = g.InterpolationMode; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(o.Imagen, new[] { new PointF(cx - l / 2, cy - l / 2), new PointF(cx + l / 2, cy - l / 2), new PointF(cx - l / 2, cy + l / 2) }, new RectangleF(0, 0, o.Imagen.Width, o.Imagen.Height), GraphicsUnit.Pixel, a); g.InterpolationMode = i; } return; }
            if (o.Icono.StartsWith("#"))
            {
                // Una pantalla con la esquina marcada.
                var p = new RectangleF(cx - P(11), cy - P(8), P(22), P(16)); float w = P(9), h = P(6), s = P(3); using (var b = Redondo(p, P(3))) using (var l = new Pen(c, Math.Max(1f, 1.4f * U))) g.DrawPath(l, b);
                using (var b = new SolidBrush(c)) g.FillRectangle(b, o.Icono.EndsWith("izquierda") ? p.X + s : p.Right - s - w, o.Icono.StartsWith("#arriba") ? p.Y + s : p.Bottom - s - h, w, h); return;
            }
            using (var b = new SolidBrush(c)) g.DrawString(o.Icono, f, b, new RectangleF(r.X - r.Width, r.Y + P(2), r.Width * 3, r.Height), Centro);
        }
        static readonly StringFormat Centro = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };

        void Hoja(Graphics g, Pagina p, Rectangle r, float alfa, float dx, float marcada, float primera, float pulso)
        {
            float x = M + P(30) + dx, an = r.Width - 2 * M - P(60), y0 = M + Cabecera(p), fila = P(Fila);
            using (var ft = Letra(26, true)) using (var fn = Letra(18)) using (var fo = Letra(21)) using (var fs = Letra(21, true)) using (var fi = new Font("Segoe MDL2 Assets", 20 * U, FontStyle.Regular, GraphicsUnit.Pixel))
            {
                Escribir(g, p.T, ft, new RectangleF(x, M + P(20), an, P(44)), Con(Texto, alfa)); if (p.D != "") Parrafo(g, p.D, fn, new RectangleF(x, M + P(66), an, P(56)), Con(Suave, alfa));
                var antesClip = g.Save(); g.SetClip(new RectangleF(M, y0 - P(4), r.Width - 2 * M, Visibles(p) * fila + P(4)), CombineMode.Intersect);
                // Selector: cristal más claro con la marca de color de la aplicación.
                var m = new RectangleF(M + P(14) + dx + pulso * P(4), y0 + (marcada - primera) * fila, r.Width - 2 * M - P(28) - pulso * P(8), fila - P(6));
                using (var c = Redondo(m, P(14))) using (var b = new LinearGradientBrush(RectangleF.Inflate(m, 1, 1), Con(Color.FromArgb(62 + (int)(70 * pulso), 255, 255, 255), alfa), Con(Color.FromArgb(30 + (int)(50 * pulso), 255, 255, 255), alfa), 90f)) using (var l = new Pen(Con(Color.FromArgb(84, 255, 255, 255), alfa), Math.Max(1f, U))) { g.FillPath(b, c); g.DrawPath(l, c); }
                using (var c = Redondo(new RectangleF(m.X, m.Y + m.Height * 0.26f, P(4), m.Height * 0.48f), P(2))) using (var b = new SolidBrush(Con(Acento, alfa))) g.FillPath(b, c);
                for (int i = Math.Max(0, (int)primera); i < p.Ops.Count && i < primera + Visibles(p); i++)
                {
                    var o = p.Ops[i]; float y = y0 + (i - primera) * fila, cerca = Math.Max(0, 1 - Math.Abs(i - marcada)); var q = new RectangleF(x + P(Columna) + P(4) * cerca, y, (o.Nota == "" ? an : an - P(200)) - P(Columna), fila - P(6)); Simbolo(g, o, new RectangleF(x + P(4) * cerca, y, P(28), fila - P(6)), fi, Con(o.Peligro ? Rojo : cerca > 0.5f ? Acento : Suave, alfa));
                    Escribir(g, o.Texto, cerca > 0.5f ? fs : fo, q, Con(o.Peligro ? Rojo : Texto, alfa)); if (o.Nota != "") Escribir(g, o.Nota, fn, new RectangleF(x + an - P(200), y, P(200), fila - P(6)), Con(cerca > 0.5f ? Acento : Suave, alfa), true);
                }
                g.Restore(antesClip);
            }
        }
#if PRUEBA
        // Dibuja un instante en un archivo, sin enseñarlo. Devuelve los milisegundos por imagen: el primero y los siguientes.
        public static double[] Foto(string archivo, Rectangle zona, string pagina, float abierto, float cambio)
        {
            using (var m = new MenuJuego(IntPtr.Zero, zona, true, false))
            {
                if (pagina == "monitor") m.Entrar(() => m.Rendimiento(1)); if (pagina == "confirmar") m.Entrar(() => m.Confirmar("¿Terminar la transmisión?", "Sunshine se reinicia y puede cerrar el juego. Guarda antes la partida.", "Terminar", null)); m.cambio = cambio; m.alto = m.Alto(m.ahora); if (pagina == "principal") { m.ahora.Sel = 3; m.sel = 2.6f; } else m.sel = m.ahora.Sel;
                int an = m.P(Ancho) + 2 * m.M, al = (int)m.alto + 2 * m.M; var r = new Rectangle((zona.Width - an) / 2, (zona.Height - al) / 2, an, al); var t = new List<double>();
                using (var b = new Bitmap(an, al)) { using (var g = Graphics.FromImage(b)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; for (int i = 0; i < 21; i++) { var c = Stopwatch.StartNew(); g.Clear(Color.FromArgb(70, 90, 60)); m.Dibujar(g, r); t.Add(c.Elapsed.TotalMilliseconds); } } b.Save(archivo); }
                return new[] { t[0], t.Skip(1).Average() };
            }
        }
#endif
    }

    // "El PC se suspenderá en 60 s". No quita el foco a lo que haya abierto.
    public class AvisoSuspension : Cristal
    {
        int seg; public AvisoSuspension() : base(Screen.PrimaryScreen.Bounds) { }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x08000000; return c; } }
        public void Poner(int s)
        {
            if (s == seg) return; seg = s; int m = P(20), an = P(580) + 2 * m, al = P(116) + 2 * m; var r = new Rectangle(Zona.X + (Zona.Width - an) / 2, Zona.Y + P(40), an, al);
            Presentar(r, 1, g =>
            {
                Placa(g, new RectangleF(m, m, an - 2 * m, al - 2 * m), P(22), null, r.Location, 1.2f);
                using (var a = Letra(24, true)) Escribir(g, "El PC se suspenderá en " + seg + " s", a, new RectangleF(m + P(26), m + P(18), an - 2 * m - P(52), P(40)), Texto); using (var b = Letra(18)) Escribir(g, "Mueve el ratón o pulsa una tecla para cancelarlo.", b, new RectangleF(m + P(26), m + P(62), an - 2 * m - P(52), P(34)), Suave);
            }); if (!Visible) Show(); Delante();
        }
    }
}
