// Prepara las carátulas: Sunshine solo admite PNG, en formato vertical 600 x 900.
using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Pkdor
{
    public static class Caratulas
    {
        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE s, int flags, out IntPtr hbm); }
        [StructLayout(LayoutKind.Sequential)] struct SIZE { public int cx, cy; }
        [StructLayout(LayoutKind.Sequential)] struct BITMAP { public int type, w, h, stride; public short planes, bpp; public IntPtr bits; }
        [StructLayout(LayoutKind.Sequential)] struct BMIH { public int size, w, h; public short planes, bpp; public int comp, img, xp, yp, used, imp; public int c0, c1, c2; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)] static extern void SHCreateItemFromParsingName(string p, IntPtr bc, [In] ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory o);
        [DllImport("gdi32.dll")] static extern int GetObjectW(IntPtr h, int n, out BITMAP b);
        [DllImport("gdi32.dll")] static extern int GetDIBits(IntPtr dc, IntPtr h, uint s, uint n, byte[] bits, ref BMIH bi, uint u);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr w);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr w, IntPtr dc);

        static bool EsImagen(string f)
        {
            string e = Path.GetExtension(f).ToLowerInvariant(); return e == ".png" || e == ".jpg" || e == ".jpeg" || e == ".bmp";
        }

        // Lee una imagen, o saca el icono de un programa o de una app de Windows. Null si no hay.
        public static BitmapSource Leer(string origen, int ancho)
        {
            if (string.IsNullOrEmpty(origen)) return null;
            try
            {
                if (File.Exists(origen) && EsImagen(origen))
                {
                    var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreImageCache; b.UriSource = new Uri(origen);
                    if (ancho > 0) b.DecodePixelWidth = ancho; b.EndInit(); b.Freeze(); return b;
                }
                if (!origen.StartsWith("shell:") && !File.Exists(origen)) return null;
                return Icono(origen);
            }
            catch (Exception e) { Log.Escribir("Imagen " + origen + ": " + e.Message); return null; }
        }

        static BitmapSource Icono(string ruta)
        {
            var iid = typeof(IShellItemImageFactory).GUID; IShellItemImageFactory f; SHCreateItemFromParsingName(ruta, IntPtr.Zero, ref iid, out f);
            IntPtr h; int hr = f.GetImage(new SIZE { cx = 256, cy = 256 }, 4, out h); if (hr != 0) return null; // 4 = solo icono
            IntPtr dc = GetDC(IntPtr.Zero);
            try
            {
                BITMAP b; GetObjectW(h, Marshal.SizeOf(typeof(BITMAP)), out b);
                var bi = new BMIH { size = 40, w = b.w, h = -b.h, planes = 1, bpp = 32 }; var px = new byte[b.w * b.h * 4];
                if (GetDIBits(dc, h, 0, (uint)b.h, px, ref bi, 0) == 0) return null;
                var s = BitmapSource.Create(b.w, b.h, 96, 96, PixelFormats.Pbgra32, null, px, b.w * 4); s.Freeze(); return s;
            }
            finally { ReleaseDC(IntPtr.Zero, dc); DeleteObject(h); }
        }

        public static string Archivo(string id)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) id = id.Replace(c, '_');
            return Path.Combine(Rutas.Caratulas, id + ".png");
        }

        // Crea el PNG. Si la imagen es vertical la ocupa entera; si es un icono, lo centra con el nombre debajo.
        public static void Crear(string destino, string nombre, string origen, bool vertical)
        {
            const int W = 600, H = 900; var im = Leer(origen, 0); var v = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality);
            if (im != null && im.PixelHeight > im.PixelWidth * 1.2) vertical = true;
            using (var d = v.RenderOpen())
            {
                d.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x1B, 0x24, 0x33)), null, new Rect(0, 0, W, H));
                if (im != null)
                {
                    double e = vertical ? Math.Max((double)W / im.PixelWidth, (double)H / im.PixelHeight) : Math.Min(340.0 / im.PixelWidth, 340.0 / im.PixelHeight), w = im.PixelWidth * e, h = im.PixelHeight * e;
                    d.PushClip(new RectangleGeometry(new Rect(0, 0, W, H))); d.DrawImage(im, new Rect((W - w) / 2, vertical ? (H - h) / 2 : 390 - h / 2, w, h)); d.Pop();
                }
                if (im == null || !vertical)
                {
#pragma warning disable 618
                    var t = new FormattedText(nombre, CultureInfo.GetCultureInfo("es"), FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 50, Brushes.White)
#pragma warning restore 618
                    { MaxTextWidth = W - 80, MaxLineCount = 3, TextAlignment = TextAlignment.Center, Trimming = TextTrimming.CharacterEllipsis };
                    d.DrawText(t, new Point(40, im == null ? (H - t.Height) / 2 : 625));
                }
            }
            var r = new RenderTargetBitmap(W, H, 96, 96, PixelFormats.Pbgra32); r.Render(v);
            var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(r));
            Directory.CreateDirectory(Path.GetDirectoryName(destino)); using (var f = File.Create(destino)) p.Save(f);
        }
    }
}
