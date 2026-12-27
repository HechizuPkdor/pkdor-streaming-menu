// Comprobaciones que no necesitan Sunshine, driver ni juegos: las ejecuta GitHub con cada cambio.
#if PRUEBA
using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;

namespace Pkdor
{
    public static class PruebasBasicas
    {
        static readonly StringBuilder o = new StringBuilder(); static int mal;
        static void V(string n, bool ok) { o.AppendLine((ok ? "OK    " : "FALLO ") + n); if (!ok) mal++; }

        class Falso : AjusteWindows { public string V; public override bool Aplicado() { return V == "si"; } public override string Leer() { return V; } public override void Restaurar(string v) { V = v; } public override void Aplicar() { V = "si"; } }

        public static int Ejecutar(string dir)
        {
            try
            {
                V("estructuras de Windows", Marshal.SizeOf(typeof(PATH_INFO)) == 72 && Marshal.SizeOf(typeof(MODE_INFO)) == 64 && Marshal.SizeOf(typeof(DEVMODE)) == 220 && Marshal.SizeOf(typeof(SP_DEVINFO_DATA)) == 32);

                string x = Path.Combine(dir, "ci-vdd.xml"); File.Delete(x); Driver.EscribirModos(x, 2880, 1800, 90); Driver.EscribirModos(x, 3024, 1964, 120); var m = Driver.Modos(x);
                V("driver: modo pedido primero y conserva el anterior", m[0].SequenceEqual(new[] { 3024, 1964, 120 }) && m.Any(q => q[0] == 2880 && q[1] == 1800));
                V("driver: sin duplicados y dentro del límite", m.Select(q => string.Join("x", q)).Distinct().Count() == m.Count && m.All(q => Driver.Cabe(q[0], q[1], q[2])));
                bool r = false; try { Driver.Validar(7680, 4320, 240); } catch { r = true; } V("driver: rechaza modos imposibles", r);

                string ci = Path.Combine(dir, "ci.inf"); File.WriteAllText(ci, "[Version]\r\nDriverVer = 12/03/2026,26.12.3.103\r\n", Encoding.Unicode); V("driver: versión del archivo", VersionDriver.Texto(VersionDriver.DeInf(ci)) == "26.12.3" && VersionDriver.Texto(new Version(11, 30, 4, 434)) == "24.12.24" && VersionDriver.DeInf(ci) > new Version(11, 30, 4, 434));
                string xt = File.ReadAllText(x); V("driver: opciones de la versión nueva, una sola vez", new[] { "<AlphaCursorSupport>true<", "<CursorMaxX>128<", "<XorCursorSupportLevel>2<", "<ColourFormat>RGB<", "<D3D12SwapChain>false<" }.All(q => xt.Split(new[] { q }, StringSplitOptions.None).Length == 2)); Driver.CompletarArchivo(x); V("driver: completar dos veces no cambia nada", File.ReadAllText(x) == xt);
                var fa = new Falso { Clave = "a", Nombre = "a", V = "30" }; var fb = new Falso { Clave = "b", Nombre = "b", V = "si" }; var cw = new CopiaAjustes(Path.Combine(dir, "ci-win.json")); cw.Aplicar(new[] { fa, fb }); cw.Aplicar(new[] { fa, fb }); bool ap = fa.V == "si" && cw.Tiene("a") && !cw.Tiene("b"); cw.Revertir(new[] { fa, fb }); V("windows: guarda, aplica y revierte", ap && fa.V == "30" && !cw.Hay);
                cw.Aplicar(new[] { fa }); fa.V = "otro"; cw.Revertir(new[] { fa }); V("windows: respeta lo cambiado a mano", fa.V == "otro" && !cw.Hay);
                V("sonido: el atajo recorre las tres opciones", Sonido.Siguiente(Sonido.Moonlight) == Sonido.Ambos && Sonido.Siguiente(Sonido.Ambos) == Sonido.Pc && Sonido.Siguiente(Sonido.Pc) == Sonido.Moonlight);

                string exe = @"C:\X\Pkdor Streaming Menu.exe", conf = "encoder = nvenc\nglobal_prep_cmd = [{\"do\":\"\\\"C:\\\\V\\\\PantallaVirtual.exe\\\" iniciar\",\"undo\":\"\"},{\"do\":\"otro ] [\",\"undo\":\"\"}]\nupnp = enabled\n";
                string c1 = Sunshine.Editar(conf, true, exe), c0 = Sunshine.Editar(c1, false, exe);
                V("sunshine.conf: conectar", !c1.Contains("PantallaVirtual") && c1.Contains("Pkdor Streaming Menu.exe") && c1.Contains("otro ] [") && c1.EndsWith("\nupnp = enabled\n") && Sunshine.Editar(c1, true, exe) == c1);
                V("sunshine.conf: desconectar", !c0.Contains("Pkdor") && c0.Contains("otro ] [") && c0.StartsWith("encoder = nvenc\n"));
                V("sunshine.conf: vacío", Sunshine.Editar(Sunshine.Editar("a = 1\n", true, exe), false, exe) == "a = 1\n");

                Func<string, string> car = id => Path.Combine(dir, "ci-car", Path.GetFileName(Caratulas.Archivo(id)));
                string apps = "{\"apps\":[{\"name\":\"Desktop\",\"image-path\":\"desktop.png\"},{\"name\":\"Steam Big Picture\",\"cmd\":\"steam://open/bigpicture\"}],\"env\":{\"A\":\"1\"}}";
                var j = new Juego { id = "steam:1", nombre = "Año \"1\" $", abrir = "steam://rungameid/1" };
                string a1 = ListaSunshine.Editar(apps, new[] { j }, new string[0], new string[0], car, @"C:\X\Pkdor Lanzador.exe"); var l = ListaSunshine.Apps(ListaSunshine.Leer(a1));
                V("lista: añade al final y conserva el resto", l.Count == 3 && ListaSunshine.Nombre(l[0]) == "Desktop" && ListaSunshine.IdDe(l[2]) == "steam:1" && ListaSunshine.Nombre(l[2]) == "Año \"1\" $$" && a1.Contains("\"A\": \"1\""));
                V("lista: repetir no cambia nada", ListaSunshine.Editar(a1, new[] { j }, new string[0], new string[0], car, @"C:\X\Pkdor Lanzador.exe") == a1);
                V("lista: quitar", ListaSunshine.Apps(ListaSunshine.Leer(ListaSunshine.Editar(a1, new Juego[0], new[] { "steam:1", "tienda:steam" }, new[] { "Desktop" }, car, "L"))).Count == 0);

                Caratulas.Crear(car("steam:1"), "Juego de prueba", Environment.GetFolderPath(Environment.SpecialFolder.Windows) + @"\explorer.exe", false);
                var im = Caratulas.Leer(car("steam:1"), 0); V("carátula: PNG de 600 x 900", im != null && im.PixelWidth == 600 && im.PixelHeight == 900);

                // Ajustes de Sunshine, con un Sunshine simulado
                string envio = null; var api = new ApiSunshine("u", "c"); api.Transporte = (q, ruta, b) => { if (q == "GET") return "{\"status\":true,\"platform\":\"windows\",\"version\":\"1\",\"encoder\":\"nvenc\",\"nvenc_preset\":\"4\",\"global_prep_cmd\":\"[{\\\"do\\\":\\\"x\\\"}]\"}"; envio = b; return "{\"status\":true}"; };
                Func<string, OpcionSunshine> op = k => OpcionesSunshine.Todas.First(q => q.Clave == k); Func<string, string, string> esc = (k, x1) => OpcionesSunshine.Escribir(op(k), x1);
                bool nada = api.Guardar(new System.Collections.Generic.Dictionary<string, string> { { "nvenc_preset", esc("nvenc_preset", "4") }, { "fec_percentage", esc("fec_percentage", "20") } }); V("sunshine: sin cambios no escribe", !nada && envio == null);
                bool algo = api.Guardar(new System.Collections.Generic.Dictionary<string, string> { { "nvenc_preset", esc("nvenc_preset", "1") }, { "max_bitrate", esc("max_bitrate", "80") }, { "stream_audio", esc("stream_audio", "disabled") }, { "nvenc_twopass", esc("nvenc_twopass", "full_res") } });
                V("sunshine: guarda y conserva lo demás", algo && envio.Contains("\"encoder\":\"nvenc\"") && envio.Contains("[{\\\"do\\\":\\\"x\\\"}]") && envio.Contains("\"max_bitrate\":\"80000\"") && envio.Contains("\"stream_audio\":\"disabled\"") && envio.Contains("\"nvenc_twopass\":\"full_res\"") && !envio.Contains("nvenc_preset") && !envio.Contains("platform"));
                V("sunshine: opciones coherentes", OpcionesSunshine.Todas.Select(q => q.Clave).Distinct().Count() == OpcionesSunshine.Todas.Count && OpcionesSunshine.Todas.All(q => q.Tipo != 'l' || (q.Valores.Length % 2 == 0 && q.Valores.Where((z, n) => n % 2 == 0).Contains(q.Defecto))) && OpcionesSunshine.Error(op("nvenc_vbv_increase"), "401") != null && OpcionesSunshine.Error(op("nvenc_vbv_increase"), "400") == null);

                // Rendimiento
                var ms = Enumerable.Range(1, 100).Select(q => new Muestra { gpu = q / 10.0, cpu = 2, partes = { new Parte { nombre = "Sunshine", cpu = 2, gpu = q / 10.0, ram = 90 } } }).ToList(); var inf = Consumo.Resumir(ms, new DateTime(2026, 1, 2), false);
                V("rendimiento: media y máximo habitual", Math.Abs(inf.media.gpu - 5.05) < 0.01 && Math.Abs(inf.pico.gpu - 9.5) < 0.11 && inf.media.partes.Count == 1 && inf.media.partes[0].ram == 90 && Consumo.Resumir(new System.Collections.Generic.List<Muestra>(), DateTime.Now, false).muestras == 0);
                V("rendimiento: veredictos", Consumo.Veredicto(new Muestra { gpu = 1, cpu = 1 }) == "Bajo" && Consumo.Veredicto(new Muestra { gpu = 9, cpu = 1 }) == "Medio" && Consumo.Veredicto(new Muestra { gpu = 2, cpu = 30 }) == "Alto");
                using (var co = new Consumo()) { System.Threading.Thread.Sleep(500); var mu = co.Tomar(); V("rendimiento: lee memoria y procesador", mu.ramHay > 500 && mu.ramTotal > 100 && mu.partes.Count == 3 && mu.cpuTotal >= 0 && mu.cpuTotal <= 100); }

                // Actualizaciones
                string rel = "[{\"tag_name\":\"v1.3.0\",\"draft\":false,\"prerelease\":true,\"body\":\"p\",\"assets\":[{\"name\":\"a.zip\",\"digest\":\"sha256:aa\",\"browser_download_url\":\"u\"}]},{\"tag_name\":\"v1.10.0\",\"draft\":true,\"prerelease\":false,\"body\":\"\",\"assets\":[]},{\"tag_name\":\"v1.2.0\",\"draft\":false,\"prerelease\":false,\"body\":\"n\",\"assets\":[{\"name\":\"a.zip\",\"digest\":\"sha256:bb\",\"browser_download_url\":\"u\"}]}]";
                V("versiones: estable, de prueba y al día", Actualizador.Elegir(rel, new Version(1, 1, 0), false).Etiqueta == "v1.2.0" && Actualizador.Elegir(rel, new Version(1, 1, 0), true).Etiqueta == "v1.3.0" && Actualizador.Elegir(rel, new Version(1, 3, 0), true) == null);
                V("versiones: 0.4 y 0.4.0 son la misma", Actualizador.Elegir(rel.Replace("v1.2.0", "v0.4"), new Version(0, 4, 0), false) == null && Actualizador.Elegir(rel.Replace("v1.2.0", "v0.5"), new Version(0, 4, 0), false).Version == new Version(0, 5, 0) && Actualizador.Texto(new Version(0, 5, 0)) == "0.5");
                string ac = Path.Combine(dir, "ci-act" + Guid.NewGuid().ToString("N")), or = Path.Combine(ac, "o", "P"), de = Path.Combine(ac, "d"), an = Path.Combine(ac, "a"); Directory.CreateDirectory(or); Directory.CreateDirectory(Path.Combine(de, "datos"));
                foreach (var q in new[] { "Pkdor Streaming Menu.exe", "Pkdor Lanzador.exe" }) { File.WriteAllText(Path.Combine(or, q), "nuevo"); File.WriteAllText(Path.Combine(de, q), "viejo"); } File.WriteAllText(Path.Combine(de, "datos", "ajustes.txt"), "mio");
                Actualizador.Reemplazar(Path.Combine(ac, "o"), de, an); V("versiones: sustituye, guarda copia y respeta tus datos", File.ReadAllText(Path.Combine(de, "Pkdor Lanzador.exe")) == "nuevo" && File.ReadAllText(Path.Combine(de, "datos", "ajustes.txt")) == "mio" && Directory.GetFiles(an, "*.exe", SearchOption.AllDirectories).All(q => File.ReadAllText(q) == "viejo"));
                File.WriteAllText(Path.Combine(or, "Pkdor Lanzador.exe"), "roto"); File.WriteAllText(Path.Combine(or, "Pkdor Streaming Menu.exe"), "roto!"); bool volvio = false; using (File.Open(Path.Combine(de, "Pkdor Streaming Menu.exe"), FileMode.Open, FileAccess.Read, FileShare.Read)) try { Actualizador.Reemplazar(Path.Combine(ac, "o"), de, an); } catch { volvio = true; }
                V("versiones: si falla, vuelve a la anterior", volvio && File.ReadAllText(Path.Combine(de, "Pkdor Streaming Menu.exe")) == "nuevo" && File.ReadAllText(Path.Combine(de, "Pkdor Lanzador.exe")) == "nuevo");

                // Privacidad. Los datos inventados van partidos para que la revisión del código no los confunda con reales.
                var no = Privacidad.Nombres(new[] { "Mengano Ruiz", "mengano" }, "PC-SALON"); Func<string, string> li = t => Privacidad.Limpiar(t, no); string ar = "@";
                V("privacidad: usuario, PC y carpetas", li(@"Error en C:\Us" + @"ers\fulano\x.txt de MENGANO en pc-salon (Mengano Ruiz)") == @"Error en C:\Us" + @"ers\<usuario>\x.txt de <usuario> en <pc> (<usuario>)");
                V("privacidad: no toca palabras que contienen el nombre", li("menganos y PC-SALONES") == "menganos y PC-SALONES");
                V("privacidad: correo, red y cuenta", li("a.b" + ar + "ejemplo.com 192.168." + "7.20 a4:bb:6d:" + "12:34:56 S-1-5-21-" + "1-2-3-1001 fe80:" + ":1c2d:3e4f") == "<correo> <ip> <mac> <cuenta> <ip>");
                V("privacidad: claves", li("pass" + "word=Verano2026x; Authorization: Basic " + "YWJjOmRlZg== {\"tok" + "en\":\"abc\"} https://ana:" + "secreta" + ar + "x.com") == "pass" + "word=<clave>; Authorization: Basic <clave> {\"tok" + "en\":<clave>} https://<clave>" + ar + "x.com");
                V("privacidad: respeta versiones, horas y el propio PC", li("2026-12-27 12:06:52.534 driver 26.12.3, Version=4.0.0.0, https://127.0.0.1:47990/api 1920x1080@60") == "2026-12-27 12:06:52.534 driver 26.12.3, Version=4.0.0.0, https://127.0.0.1:47990/api 1920x1080@60");
                Func<string, bool> sa = u => { try { Privacidad.Salida(u); return true; } catch { return false; } };
                V("privacidad: solo conexiones conocidas", sa("https://api.github.com/repos/HechizuPkdor/pkdor-streaming-menu/releases?per_page=20") && sa("https://127.0.0.1:47990/api/config") && sa("https://release-assets.githubusercontent.com") && !sa("https://ejemplo.com") && !sa("http://api.github.com") && !sa("https://api.github.com.ejemplo.com") && !sa("https://ana:" + "x" + ar + "github.com/") && !sa("https://api.github.com/?q=a.b" + ar + "ejemplo.com"));
                string dp = Path.Combine(dir, "ci-datos"), rl = Path.Combine(dp, "r.log"); Directory.CreateDirectory(dp); File.WriteAllText(rl, "uno\r\nIP 10.20." + "30.40\r\n"); Privacidad.Proteger(dp); Privacidad.LimpiarArchivo(rl);
                V("privacidad: carpeta de datos cerrada a otros y legible para ti", Privacidad.Protegida(dp) && !new FileInfo(rl).GetAccessControl().GetAccessRules(true, true, typeof(System.Security.Principal.SecurityIdentifier)).Cast<System.Security.AccessControl.FileSystemAccessRule>().Any(q => q.IdentityReference.Value == "S-1-5-32-545" || q.IdentityReference.Value == "S-1-5-11") && File.ReadAllText(rl) == "uno\r\nIP <ip>\r\n");

                // Menú del juego y suspensión
                var le = new LectorMando(); Boton cm = Combinacion.Botones("select_r3"); Func<Boton, bool, long, string> pa = (b, me, ms) => le.Paso(b, cm, me, ms);
                V("mando: hay que mantener la combinación", pa(cm, false, 0) == null && pa(cm, false, 300) == null && pa(Boton.Nada, false, 400) == null && pa(cm, false, 500) == null && pa(cm, false, 1000) == null && pa(cm, false, 1100) == "abrir");
                V("mando: no se cierra sin soltar", pa(cm, true, 1200) == null && pa(cm, true, 3000) == null && pa(Boton.Nada, true, 3100) == null);
                V("mando: se mueve y repite", pa(Boton.Abajo, true, 3200) == "abajo" && pa(Boton.Abajo, true, 3300) == null && pa(Boton.Abajo, true, 3600) == "abajo" && pa(Boton.Abajo, true, 3650) == null && pa(Boton.Abajo, true, 3730) == "abajo");
                V("mando: elige al soltar", pa(Boton.Aceptar, true, 4000) == null && pa(Boton.Nada, true, 4100) == "aceptar" && pa(Boton.Volver, true, 4200) == null && pa(Boton.Nada, true, 4300) == "volver");
                V("mando: otros botones a la vez no abren", pa(cm | Boton.Aceptar, false, 5000) == null && pa(cm | Boton.Aceptar, false, 6000) == null);
                V("mando: Xbox", Mandos.DeXbox(0x0020 | 0x0080, 0) == cm && Mandos.DeXbox(0x1000, 0) == Boton.Aceptar && Mandos.DeXbox(0, -30000) == Boton.Abajo);
                var ps = new byte[] { 1, 128, 128, 128, 128, 8, 0x90, 0, 0, 0 }; V("mando: PlayStation", Mandos.DePlayStation(ps, 0, 10) == cm && Mandos.DePlayStation(new byte[] { 1, 128, 128, 128, 128, 0x28, 0, 0, 0, 0 }, 0, 10) == Boton.Aceptar && Mandos.DePlayStation(new byte[] { 1, 128, 128, 128, 128, 4, 0, 0, 0, 0 }, 0, 10) == Boton.Abajo && Mandos.DePlayStation(new byte[] { 1, 128, 128, 128, 128, 8, 0, 0, 0, 0 }, 0, 10) == Boton.Nada);
                var es = new EsperaSuspension(300, 77, 100); V("suspensión: cuenta, espera a las descargas y se cancela", es.Faltan(77, false, 100) == 300 && es.Faltan(77, false, 340) == 60 && es.Faltan(77, true, 350) == 300 && es.Faltan(77, false, 650) == 0 && es.Faltan(78, false, 651) == -1);
                var rq = Energia.Revisar(); foreach (var q in rq) o.AppendLine("      " + (q.Bien ? "[bien] " : "[falta] ") + q.Nombre + ": " + q.Texto); V("suspensión: la revisión responde", rq.Count >= 3);

                new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; var v = new Ventana(); V("la ventana y todos los módulos cargan", v.Modulos.Count > 0 && v.Modulos.All(q => q.Vista != null && q.Nombre != ""));
            }
            catch (Exception e) { o.AppendLine("EXCEPCIÓN " + e); mal++; }
            File.WriteAllText(Path.Combine(dir, "resultado-basicas.txt"), o.ToString(), new UTF8Encoding(true)); return mal;
        }
    }
}
#endif
