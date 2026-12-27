// Ventanas flotantes de cristal: transparentes de verdad, con el fondo desenfocado y animaciones. Dibujo propio, para no cargar la parte gráfica de la ventana.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Pkdor
{
    public abstract class Cristal : Form
    {
        protected static readonly Color Texto = Color.FromArgb(242, 248, 250), Suave = Color.FromArgb(191, 208, 217), Acento = Color.FromArgb(98, 226, 210), Rojo = Color.FromArgb(255, 175, 168);
        [StructLayout(LayoutKind.Sequential)] struct MEZCLA { public byte op, marcas, alfa, formato; }
        [StructLayout(LayoutKind.Sequential)] struct CABECERA { public int tam, ancho, alto; public short planos, bits; public int compresion, imagen, x, y, usados, importantes; }
        [DllImport("user32.dll", SetLastError = true)] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr d, ref Point p, ref Size s, IntPtr o, ref Point po, int c, ref MEZCLA m, int f);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr d);
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr d, ref CABECERA c, uint u, out IntPtr bits, IntPtr s, uint o);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr d, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr d);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr d, int x, int y, int w, int a, uint f);
        [DllImport("user32.dll")] static extern bool SystemParametersInfoW(uint a, uint b, out int c, uint d);

        protected float U; protected Rectangle Zona; IntPtr dc, dib, viejo; Bitmap lienzo; Size hueco;
        // Respeta la opción de Windows "Efectos de animación".
        protected static bool Animar { get { int v; return !SystemParametersInfoW(0x1042, 0, out v, 0) || v != 0; } }

        protected Cristal(Rectangle zona) { FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; ShowInTaskbar = false; TopMost = true; AutoScaleMode = AutoScaleMode.None; Text = "Pkdor Streaming Menu"; Medir(zona); }
        protected void Medir(Rectangle zona) { Zona = zona; U = Math.Max(0.75f, Math.Min(zona.Height / 1080f, zona.Width / 1100f)); }
        protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x80080; return c; } }
        protected int P(float x) { return (int)Math.Round(x * U); }
        protected Font Letra(float px, bool fuerte = false) { return new Font(fuerte ? "Segoe UI Semibold" : "Segoe UI", px * U, FontStyle.Regular, GraphicsUnit.Pixel); }
        protected static Color Con(Color c, float alfa) { return Color.FromArgb((int)(c.A * Math.Max(0, Math.Min(1, alfa))), c); }
        protected static float Suavizar(float t) { t = 1 - Math.Max(0, Math.Min(1, t)); return 1 - t * t * t; }

        // Dibuja y enseña en un paso: nada parpadea. El lienzo solo crece, para no pedir memoria en cada imagen.
        protected void Presentar(Rectangle r, float opacidad, Action<Graphics> dibujar)
        {
            if (IsDisposed || r.Width < 1 || r.Height < 1) return;
            if (lienzo == null || r.Width > hueco.Width || r.Height > hueco.Height)
            {
                var n = new Size(Math.Max(r.Width, hueco.Width), Math.Max(r.Height, hueco.Height)); Soltar(); hueco = n; dc = CreateCompatibleDC(IntPtr.Zero);
                var c = new CABECERA { tam = 40, ancho = n.Width, alto = -n.Height, planos = 1, bits = 32 }; IntPtr b; dib = CreateDIBSection(dc, ref c, 0, out b, IntPtr.Zero, 0); if (dib == IntPtr.Zero) throw new OutOfMemoryException("No hay memoria para dibujar el menú."); viejo = SelectObject(dc, dib); lienzo = new Bitmap(n.Width, n.Height, n.Width * 4, PixelFormat.Format32bppPArgb, b);
            }
            using (var g = Graphics.FromImage(lienzo)) { g.SetClip(new Rectangle(Point.Empty, r.Size)); g.Clear(Color.Transparent); g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; g.PixelOffsetMode = PixelOffsetMode.HighQuality; dibujar(g); }
            var p = r.Location; var s = r.Size; var o = Point.Empty; var m = new MEZCLA { alfa = (byte)(255 * Math.Max(0, Math.Min(1, opacidad))), formato = 1 }; UpdateLayeredWindow(Handle, IntPtr.Zero, ref p, ref s, dc, ref o, 0, ref m, 2);
        }
        // Algunos juegos también se ponen "siempre visibles": se vuelve a pasar delante, sin tomar el foco.
        protected void Delante() { SetWindowPos(Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x13); }
        void Soltar() { if (lienzo != null) { lienzo.Dispose(); lienzo = null; } if (dc != IntPtr.Zero) { SelectObject(dc, viejo); DeleteObject(dib); DeleteDC(dc); dc = IntPtr.Zero; } }
        protected override void Dispose(bool d) { Soltar(); base.Dispose(d); }

        protected static GraphicsPath Redondo(RectangleF r, float d) { var p = new GraphicsPath(); d = Math.Min(d * 2, Math.Min(r.Width, r.Height)); p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p; }
        static void Luz(Graphics g, GraphicsPath dentro, float x, float y, float radio, Color c)
        {
            using (var e = new GraphicsPath()) { e.AddEllipse(x - radio, y - radio, 2 * radio, 2 * radio); using (var b = new PathGradientBrush(e) { CenterColor = c, SurroundColors = new[] { Color.FromArgb(0, c) } }) { var s = g.Save(); g.SetClip(dentro, CombineMode.Intersect); g.FillPath(b, e); g.Restore(s); } }
        }

        // Placa de cristal como las de la aplicación: fondo desenfocado, tinte, luces de color, brillo y borde claro.
        protected void Placa(Graphics g, RectangleF r, float curva, Desenfoque fondo, Point pantalla, float tinte = 1, bool sombra = true)
        {
            // La sombra ocupa unos 18 píxeles alrededor: sin ese margen se corta y se ve como un recuadro oscuro.
            if (sombra) for (int i = 6; i > 0; i--) using (var s = Redondo(RectangleF.Inflate(r, i * 2.2f * U, i * 2.2f * U), curva + i * 2 * U)) using (var b = new SolidBrush(Color.FromArgb(9, 0, 0, 0))) { g.TranslateTransform(0, 4 * U); g.FillPath(b, s); g.TranslateTransform(0, -4 * U); }
            using (var p = Redondo(r, curva))
            {
                if (fondo != null) fondo.Rellenar(g, p, pantalla);
                using (var b = new LinearGradientBrush(RectangleF.Inflate(r, 1, 1), Color.FromArgb((int)(178 * tinte), 9, 36, 46), Color.FromArgb((int)(196 * tinte), 9, 20, 44), 60f)) g.FillPath(b, p);
                Luz(g, p, r.X + r.Width * 0.12f, r.Y, r.Width * 0.62f, Color.FromArgb(88, 40, 176, 166)); Luz(g, p, r.Right, r.Bottom, r.Width * 0.7f, Color.FromArgb(104, 44, 92, 214)); Luz(g, p, r.Right - r.Width * 0.08f, r.Y, r.Width * 0.3f, Color.FromArgb(56, 236, 150, 96));
                using (var b = new LinearGradientBrush(RectangleF.Inflate(r, 1, 1), Color.FromArgb(40, 255, 255, 255), Color.FromArgb(8, 255, 255, 255), 90f)) g.FillPath(b, p);
                using (var b = new LinearGradientBrush(RectangleF.Inflate(r, 2, 2), Color.FromArgb(130, 255, 255, 255), Color.FromArgb(34, 255, 255, 255), 65f)) using (var l = new Pen(b, Math.Max(1f, 1.2f * U))) g.DrawPath(l, p);
            }
        }
        static readonly StringFormat Izq = Formato(StringAlignment.Near), Der = Formato(StringAlignment.Far), Largo = new StringFormat(StringFormat.GenericTypographic) { Trimming = StringTrimming.EllipsisWord };
        static StringFormat Formato(StringAlignment a) { return new StringFormat(StringFormat.GenericTypographic) { Alignment = a, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.LineLimit }; }
        protected static void Escribir(Graphics g, string t, Font f, RectangleF r, Color c, bool derecha = false) { using (var b = new SolidBrush(c)) g.DrawString(t, f, b, r, derecha ? Der : Izq); }
        protected static float Medida(string t, Font f) { using (var b = new Bitmap(1, 1)) using (var g = Graphics.FromImage(b)) return g.MeasureString(t, f, PointF.Empty, StringFormat.GenericTypographic).Width; }
        protected static void Parrafo(Graphics g, string t, Font f, RectangleF r, Color c) { using (var b = new SolidBrush(c)) g.DrawString(t, f, b, r, Largo); }
    }

    // Lo que hay en pantalla, reducido y desenfocado. Es una imagen pequeña: unos 100 KB aunque la pantalla sea 4K.
    public class Desenfoque : IDisposable
    {
        [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr d, int x, int y, int w, int h, IntPtr o, int ox, int oy, int ow, int oh, uint op);
        [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr d, int m);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr d);
        readonly Bitmap b; readonly Rectangle zona; readonly float escala;

        public Desenfoque(Rectangle z)
        {
            zona = z; escala = Math.Max(1f, z.Width / 200f); int w = Math.Max(1, (int)(z.Width / escala)), h = Math.Max(1, (int)(z.Height / escala)); b = new Bitmap(w, h, PixelFormat.Format32bppRgb);
            using (var g = Graphics.FromImage(b)) { var d = g.GetHdc(); var o = GetDC(IntPtr.Zero); SetStretchBltMode(d, 4); StretchBlt(d, 0, 0, w, h, o, z.X, z.Y, z.Width, z.Height, 0x00CC0020); ReleaseDC(IntPtr.Zero, o); g.ReleaseHdc(d); }
            Suavizar(b, 3, 3);
        }
        // Media de los vecinos, tres veces: casi igual que un desenfoque gaussiano.
        static void Suavizar(Bitmap b, int radio, int veces)
        {
            int w = b.Width, h = b.Height; var k = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppRgb); var a = new byte[w * h * 4]; var c = new byte[a.Length]; Marshal.Copy(k.Scan0, a, 0, a.Length);
            for (int v = 0; v < veces; v++) { Pasada(a, c, w, h, 4, w * 4, radio); Pasada(c, a, h, w, w * 4, 4, radio); }
            Marshal.Copy(a, 0, k.Scan0, a.Length); b.UnlockBits(k);
        }
        static void Pasada(byte[] a, byte[] c, int n, int filas, int paso, int salto, int radio)
        {
            for (int f = 0; f < filas; f++) for (int q = 0; q < 3; q++) { int o = f * salto + q, s = 0; for (int i = -radio; i <= radio; i++) s += a[o + Math.Max(0, Math.Min(n - 1, i)) * paso]; for (int i = 0; i < n; i++) { c[o + i * paso] = (byte)(s / (2 * radio + 1)); s += a[o + Math.Min(n - 1, i + radio + 1) * paso] - a[o + Math.Max(0, i - radio) * paso]; } }
        }
        public void Rellenar(Graphics g, GraphicsPath p, Point ventana)
        {
            using (var t = new TextureBrush(b, WrapMode.TileFlipXY)) { t.TranslateTransform(zona.X - ventana.X, zona.Y - ventana.Y); t.ScaleTransform(escala, escala); var i = g.InterpolationMode; g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.FillPath(t, p); g.InterpolationMode = i; }
        }
        public void Dispose() { b.Dispose(); }
    }
}
