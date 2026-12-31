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

        // Driver del mando: lo que se lee del PC responde en cualquier equipo, lo tenga o no.
        static void Mando(string dir)
        {
            string inf = Path.Combine(dir, "INF"); Directory.CreateDirectory(inf); File.WriteAllText(Path.Combine(inf, "oem1.inf"), "[Version]\r\nCatalogFile=ViGEmBus.cat\r\n"); File.WriteAllText(Path.Combine(inf, "oem2.inf"), "[Version]\r\n; ViGEmBus.cat\r\nCatalogFile = otro.cat\r\n", Encoding.Unicode); File.WriteAllText(Path.Combine(inf, "oem3.inf"), "[Version]\r\n catalogfile = vigembus.cat \r\n", Encoding.Unicode); File.WriteAllText(Path.Combine(inf, "input.inf"), "CatalogFile=ViGEmBus.cat");
            V("mando: reconoce solo sus copias en Windows", Dispositivos.Paquetes(inf, DriverMando.Catalogo).OrderBy(q => q).SequenceEqual(new[] { "oem1.inf", "oem3.inf" }));
            V("mando: reconoce solo los programas que toca", new[] { "ViGEm Bus Driver", "Nefarius Virtual Gamepad Emulation Bus Driver" }.All(q => DriverMando.Paquete.IsMatch(q)) && new[] { "libvirtualhid", "Virtual HID Broker" }.All(q => DriverMando.DePago.IsMatch(q)) && !new[] { "Sunshine", "HidHide", "DS4Windows", "ViGEm Bus Driver Tools", "" }.Any(q => DriverMando.Paquete.IsMatch(q) || DriverMando.DePago.IsMatch(q)));
            var s = DriverMando.Ver(); var u = DriverMando.EnUso(); o.AppendLine("--    mando: " + s + ", versión " + u + ", actualizador " + DriverMando.HayActualizador() + ", de pago " + DriverMando.HayDePago() + ", falta reiniciar " + DriverMando.FaltaReiniciar());
            V("mando: el estado y la versión concuerdan", (s == Driver.Situacion.NoInstalado) == (u == null));
        }
        static void PaginaMando(Ventana v)
        {
            var m = v.Modulos.OfType<ModuloMando>().First(); Func<EstadoMando, string> ve = q => { m.Pintar(q); var l = new System.Collections.Generic.List<string>(); Visibles((System.Windows.Controls.Panel)((System.Windows.Controls.ScrollViewer)m.Vista).Content, l); return string.Join("|", l); };
            string no = ve(new EstadoMando { HaySunshine = true }), si = ve(new EstadoMando { Driver = Driver.Situacion.Activo, Actualizador = true, DePago = true, HaySunshine = true, Solo = true }), re = ve(new EstadoMando { Driver = Driver.Situacion.ConError, Reiniciar = true }), er = ve(new EstadoMando { Driver = Driver.Situacion.ConError });
            V("mando: sin driver ofrece instalarlo", no.Contains("Instalar driver") && !no.Contains("Quitar"));
            V("mando: con driver ofrece quitar cada cosa", si.Contains("Quitar driver") && si.Contains("Quitar el actualizador") && si.Contains("Quitar el driver de pago") && !si.Contains("Instalar driver"));
            V("mando: si falta reiniciar, no ofrece nada más", re.Contains("reiniciar") && !re.Contains("Instalar driver") && !re.Contains("Quitar"));
            V("mando: con error ofrece quitarlo", er.Contains("Quitar driver") && er.Contains("no funciona"));
        }
        static void Visibles(System.Windows.Controls.Panel p, System.Collections.Generic.List<string> l)
        {
            foreach (UIElement x in p.Children)
            {
                if (x.Visibility != Visibility.Visible) continue;
                if (x is System.Windows.Controls.TextBlock) l.Add(((System.Windows.Controls.TextBlock)x).Text); else if (x is System.Windows.Controls.ContentControl) l.Add(((System.Windows.Controls.ContentControl)x).Content + "");
                else if (x is System.Windows.Controls.Border && ((System.Windows.Controls.Border)x).Child is System.Windows.Controls.Panel) Visibles((System.Windows.Controls.Panel)((System.Windows.Controls.Border)x).Child, l);
            }
        }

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
                string o1 = Sunshine.PonerOpcion(conf, "gamepad_driver", "vigembus"), o2 = Sunshine.PonerOpcion(o1, "gamepad_driver", "all"); V("sunshine.conf: una opción suelta", o1 == conf + "gamepad_driver = vigembus\n" && o2 == conf + "gamepad_driver = all\n" && Sunshine.Opcion(o2, "gamepad_driver") == "all" && Sunshine.Opcion(conf, "gamepad") == null && Sunshine.PonerOpcion("gamepad_driver=x\r\nb = 1", "gamepad_driver", "all") == "gamepad_driver = all\r\nb = 1");
                Mando(dir);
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
                Func<string, bool, string> ve = (q, pr) => { var e = Actualizador.Elegir("[" + string.Join(",", q.Split(' ').Select(z => "{\"tag_name\":\"" + z.TrimEnd('*') + "\",\"draft\":false,\"prerelease\":" + (z.EndsWith("*") ? "true" : "false") + ",\"body\":\"\",\"assets\":[{\"name\":\"a.zip\",\"digest\":\"sha256:aa\",\"browser_download_url\":\"u\"}]}")) + "]", new Version(0, 4, 0, 2), pr); return e == null ? "" : Actualizador.Texto(e.Version); };
                V("versiones: de prueba numeradas", ve("v0.4* v0.3.1", true) == "" && ve("v0.4-rc2* v0.4-rc3*", true) == "0.4 rc3" && ve("v0.4-rc3*", false) == "" && ve("v0.4-rc10* v0.4-rc9*", true) == "0.4 rc10" && ve("v0.4-rc3* v0.4", true) == "0.4" && ve("v0.4", false) == "0.4" && ve("v0.4.1-rc1* v0.4", true) == "0.4.1 rc1" && ve("otra", true) == "");
                V("versiones: 0.4 y 0.4.0 son la misma", Actualizador.Elegir(rel.Replace("v1.2.0", "v0.4"), new Version(0, 4, 0), false) == null && Actualizador.Elegir(rel.Replace("v1.2.0", "v0.5"), new Version(0, 4, 0), false).Version == new Version(0, 5, 0, 0) && Actualizador.Texto(new Version(0, 5, 0)) == "0.5");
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
                var le = new LectorMando(); Boton cm = Botones.PorDefecto; Func<Boton, bool, long, string> pa = (b, me, ms) => le.Paso(b, cm, me, ms);
                V("mando: hay que mantener la combinación", pa(cm, false, 0) == null && pa(cm, false, 300) == null && pa(Boton.Nada, false, 400) == null && pa(cm, false, 500) == null && pa(cm, false, 1000) == null && pa(cm, false, 1100) == "abrir");
                V("mando: no se cierra sin soltar", pa(cm, true, 1200) == null && pa(cm, true, 3000) == null && pa(Boton.Nada, true, 3100) == null);
                V("mando: se mueve y repite", pa(Boton.Abajo, true, 3200) == "abajo" && pa(Boton.Abajo, true, 3300) == null && pa(Boton.Abajo, true, 3600) == "abajo" && pa(Boton.Abajo, true, 3650) == null && pa(Boton.Abajo, true, 3730) == "abajo");
                V("mando: elige al soltar", pa(Boton.Aceptar, true, 4000) == null && pa(Boton.Nada, true, 4100) == "aceptar" && pa(Boton.Volver, true, 4200) == null && pa(Boton.Nada, true, 4300) == "volver");
                V("mando: abre aunque se roce otro botón", pa(cm | Boton.Aceptar, false, 5000) == null && pa(cm | Boton.Aceptar, false, 5700) == "abrir" && pa(cm, true, 5800) == null);
                Func<int[], bool> tv = q => Teclas.Problema(q) == null; V("atajo: acepta las útiles", tv(new[] { 17, 18, 16, 0x7A }) && tv(new[] { 17, 0x7B }) && tv(new[] { 17, 18, 0x4D }) && tv(new[] { 0x13 }) && tv(new[] { 16, 0x2D }));
                V("atajo: rechaza las que molestan o ya se usan", !tv(new int[0]) && !tv(new[] { 17, 18 }) && !tv(new[] { 0x41 }) && !tv(new[] { 16, 0x57 }) && !tv(new[] { 0x70 }) && !tv(new[] { 18, 0x73 }) && !tv(new[] { 17, 18, 0x2E }) && !tv(new[] { 17, 18, 16, 0x51 }) && !tv(new[] { 17, 18, 16, 0x79 }));
                V("atajo: nombres (" + Teclas.Nombre(Teclas.PorDefecto) + "; " + Teclas.Nombre(new[] { 17, 0x2D }) + ")", Teclas.Nombre(Teclas.PorDefecto) == "Ctrl + Alt + Mayús + F11");
                V("atajo: botones de cada mando", Botones.Nombre(cm, false) == "Vista (View) + stick derecho (RS)" && Botones.Nombre(cm, true) == "Share + R3" && Botones.Problema(Boton.Aceptar) != null && Botones.Problema(Boton.L2 | Boton.R2) == null && Botones.Leer("select_r3") == cm && Botones.Leer("no") == Boton.Nada && Botones.Leer(((int)(Boton.L2 | Boton.Y)) + "") == (Boton.L2 | Boton.Y));
                var gr = new Grabador<int[]>(new int[0], q => q.Length); gr.Paso(new[] { 65 }); gr.Paso(new int[0]); gr.Paso(new[] { 17 }); gr.Paso(new[] { 17, 18, 66 }); gr.Paso(new[] { 17 }); bool g1 = !gr.Terminado; gr.Paso(new int[0]); bool g2 = gr.Terminado && gr.Mejor.Length == 3; gr.Paso(new[] { 17 }); V("atajo: graba lo que se pulsa a la vez y deja repetir", g1 && g2 && !gr.Terminado && gr.Mejor.Length == 1);
                V("mando: Xbox", Mandos.DeXbox(0x0020 | 0x0080, 0) == cm && Mandos.DeXbox(0x1000, 0) == Boton.Aceptar && Mandos.DeXbox(0, -30000) == Boton.Abajo);
                var ps = new byte[] { 1, 128, 128, 128, 128, 8, 0x90, 0, 0, 0 }; V("mando: PlayStation", Mandos.DePlayStation(ps, 0, 10) == cm && Mandos.DePlayStation(new byte[] { 1, 128, 128, 128, 128, 0x28, 0, 0, 0, 0 }, 0, 10) == Boton.Aceptar && Mandos.DePlayStation(new byte[] { 1, 128, 128, 128, 128, 4, 0, 0, 0, 0 }, 0, 10) == Boton.Abajo && Mandos.DePlayStation(new byte[] { 1, 128, 128, 128, 128, 8, 0, 0, 0, 0 }, 0, 10) == Boton.Nada);
                var md = new MonitorPantalla.Datos { HayFps = true, Fps = 87.6, Bajo = 61.2, Tiempos = Enumerable.Range(0, 120).Select(q => q % 37 == 5 ? 24f : 11f + (q * 7 % 5) * 0.4f).ToArray(), G = new LecturaGrafica { temperatura = 64, relojNucleo = 2715, ventilador = 1450 }, M = new Muestra { activa = true, gpuTotal = 91.4, gpu = 4.2, cpuTotal = 23, cpu = 1.4, cod = 18, vramTotal = 9216, vramHay = 16303, ramTotal = 15360, ramHay = 65210, vram = 412, ram = 96, latencia = 2.3, fps = 88, red = 41.7, vatios = 246 } };
                foreach (var q in MonitorPantalla.Modos.Skip(1)) { string fo = Path.Combine(dir, "monitor-" + q + ".png"); MonitorPantalla.Foto(fo, q, md, new System.Drawing.Size(1920, 1080)); using (var foto = new System.Drawing.Bitmap(fo)) V("monitor " + q + ": sin recuadro alrededor", new[] { foto.GetPixel(0, 0), foto.GetPixel(foto.Width - 1, 0), foto.GetPixel(0, foto.Height - 1), foto.GetPixel(foto.Width - 1, foto.Height - 1) }.All(z => z.R == 70 && z.G == 90 && z.B == 60)); }
                V("monitor: mínimo con lo justo", string.Join(",", MonitorPantalla.Minimas(md).Select(q => q.N + " " + q.V)) == "FPS 88,GPU 91 %,VRAM " + (9.0).ToString("0.0") + " GB,CPU 23 %,RAM " + (15.0).ToString("0.0") + " GB,Codif. 18 %,Red " + (41.7).ToString("0.0") + " Mbps");
                var mc = MonitorPantalla.Lineas(md, false); var mt = MonitorPantalla.Lineas(md, true); md.HayFps = false; md.G = new LecturaGrafica(); md.M.vatios = 0; var mz = MonitorPantalla.Lineas(md, true);
                V("monitor: compacto con lo importante", string.Join(",", mc.Select(q => q.N)) == "FPS,1 % más bajo,Gráfica,VRAM,Procesador,RAM,Transmisión,Codificador,Red enviada" && mc[0].V == "88" && mc[1].V == "61 FPS" && mc[7].V == "18 %  " + (2.3).ToString("0.0") + " ms" && mc[8].V == (41.7).ToString("0.0") + " Mbps");
                md.M.activa = false; var mp = MonitorPantalla.Lineas(md, false); md.HayFps = true; var mq = MonitorPantalla.Lineas(md, false); md.HayFps = false; md.M.activa = true; V("monitor: compacto sin transmisión, una sola fila", mp.Count == 6 && mq.Count == 7 && new[] { mp, mq }.All(q => q.Last().N == "Transmisión" && q.Last().V == "parada" && !q.Last().Titulo)); V("monitor: completo con todo", mt.Count > 18 && mt.Any(q => q.N == "1 % más bajo") && mt.Any(q => q.N == "Temperatura")); V("monitor: sin sensores no inventa datos", !mz.Any(q => q.N == "Temperatura" || q.N == "Consumo") && mz[0].V == "no disponible");
                var fg = new Fotogramas(); for (int q = 0; q < 480; q++) { fg.Evento(7, 0, 100 + q / 120.0); if (q % 2 == 0) { fg.Evento(7, 4, 100 + q / 120.0); fg.Evento(7, 6, 100 + q / 120.0); } fg.Evento(8, 0, 100 + q / 120.0); } V("fps: separa los reales de los generados", Math.Abs(fg.Fps(7, 104) - 120) < 0.5 && Math.Abs(fg.Reales(7, 104) - 60) < 0.5 && fg.Reales(8, 104) == 0);
                var mg = new MonitorPantalla.Datos { HayFps = true, Fps = 120, Reales = 60, Bajo = 90, G = new LecturaGrafica(), M = new Muestra() }; Func<string, string> va = q => { var x1 = MonitorPantalla.Lineas(mg, true).FirstOrDefault(z => z.N == q); return x1 == null ? null : x1.V; }; bool v1 = va("Reales") == "60  (×2)" && va("Generados") == "60"; mg.Reales = 118; bool v2 = va("Reales") == null && va("Generados") == "0"; mg.Reales = 0; V("monitor: reales, generados y sin dato", v1 && v2 && va("Generados") == "el juego no lo indica");
                // Una marca de Reflex fabricada en memoria, como la entrega Windows.
                var cf = new ContadorFps(true); IntPtr re = Marshal.AllocHGlobal(112), da = Marshal.AllocHGlobal(16); try { for (int q = 0; q < 112; q += 8) Marshal.WriteInt64(re, q, 0); Marshal.Copy(new Guid("0D216F06-82A6-4D49-BC4F-8F38AE56EFAB").ToByteArray(), 0, re + 24, 16); Marshal.WriteInt32(re, 12, 9); Marshal.WriteIntPtr(re, 96, da); double hz = System.Diagnostics.Stopwatch.Frequency, ah = System.Diagnostics.Stopwatch.GetTimestamp() / hz; Action<int, int, double> mr = (m1, la1, se) => { Marshal.WriteInt16(re, 86, (short)la1); Marshal.WriteInt32(da, m1); Marshal.WriteInt64(re, 16, (long)(se * hz)); cf.Recibir(re); }; for (int q = 0; q < 200; q++) { double se = ah - 2 + q / 100.0; mr(4, 16, se); mr(5, 16, se); mr(11, 12, se); mr(4, 4, se); } double fr = cf.Reales(9); V("fps: lee las marcas de Reflex (" + fr.ToString("0") + ")", Math.Abs(fr - 100) < 2); } finally { Marshal.FreeHGlobal(re); Marshal.FreeHGlobal(da); }
                var zm = new System.Drawing.Rectangle(0, 0, 1920, 1080); var tm = MenuJuego.Foto(Path.Combine(dir, "menu-principal.png"), zm, "principal", 1, 1); MenuJuego.Foto(Path.Combine(dir, "menu-monitor.png"), zm, "monitor", 1, 1); MenuJuego.Foto(Path.Combine(dir, "menu-cambio.png"), zm, "monitor", 1, 0.25f); MenuJuego.Foto(Path.Combine(dir, "menu-confirmar.png"), zm, "confirmar", 1, 1); o.AppendLine("--    menú: primera imagen " + tm[0].ToString("0.0") + " ms, siguientes " + tm[1].ToString("0.0") + " ms");
                // Pausa: un programa que cuenta deja de contar, sigue al soltarlo y también si quien lo detuvo desaparece.
                string la = Path.Combine(dir, "latido.txt"); File.WriteAllText(la, ""); Func<string, System.Diagnostics.Process> pr = q => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Rutas.Exe, q) { UseShellExecute = false }); Func<int, long> avanza = q => { long i = new FileInfo(la).Length; System.Threading.Thread.Sleep(q); return new FileInfo(la).Length - i; };
                using (var lat = pr("prueba-latido \"" + la + "\"")) { try { System.Threading.Thread.Sleep(900); bool p1 = avanza(400) > 0; string er = Pausa.Poner(lat.Id); System.Threading.Thread.Sleep(100); if (er != null) o.AppendLine("--    pausa: este Windows no la admite: " + er); else { bool p2 = avanza(400) == 0; Pausa.Soltar(); System.Threading.Thread.Sleep(100); bool p3 = avanza(400) > 0; var otro = pr("prueba-pausa " + lat.Id); System.Threading.Thread.Sleep(1200); bool p4 = avanza(400) == 0; otro.Kill(); otro.WaitForExit(); System.Threading.Thread.Sleep(200); V("pausa: detiene, reanuda y se suelta sola si la aplicación falla", p1 && p2 && p3 && p4 && avanza(400) > 0); } } finally { Pausa.Soltar(); if (!lat.HasExited) lat.Kill(); } }
                var es = new EsperaSuspension(300, 77, 100); V("suspensión: cuenta, espera a las descargas y se cancela", es.Faltan(77, false, 100) == 300 && es.Faltan(77, false, 340) == 60 && es.Faltan(77, true, 350) == 300 && es.Faltan(77, false, 650) == 0 && es.Faltan(78, false, 651) == -1);
                var rq = Energia.Revisar(); foreach (var q in rq) o.AppendLine("      " + (q.Bien ? "[bien] " : q.Duda ? "[duda] " : "[falta] ") + q.Nombre + ": " + q.Texto); V("suspensión: la revisión responde", rq.Count >= 3); var cr = System.Diagnostics.Stopwatch.StartNew(); for (int q = 0; q < 5; q++) { Energia.Revisar(); bool z9 = Energia.FaltaPermiso; } o.AppendLine("--    suspensión: " + cr.ElapsedMilliseconds / 5 + " ms por refresco");
                var bi = new Requisito { Bien = true }; var du = new Requisito { Duda = true }; var ma = new Requisito(); Func<Requisito[], Requisito> qf = q => Energia.Falta(q.ToList()); V("suspensión: primero lo que falta y luego lo no comprobado", qf(new[] { bi, du, ma }) == ma && qf(new[] { bi, du }) == du && qf(new[] { bi, bi }) == null);
                if (rq.Any(q => q.Nombre == "Red" && q.Texto.StartsWith("No hay"))) o.AppendLine("--    suspensión: sin red, no se comprueba la confirmación");
                else { bool z0 = Energia.Probado; Energia.Confirmar(true); bool z1 = Energia.Probado; File.WriteAllText(Energia.Archivo, "otra tarjeta|otra BIOS"); bool z2 = Energia.Probado; Energia.Confirmar(false); V("suspensión: se confirma, caduca al cambiar el equipo y se puede quitar", !z0 && z1 && !z2 && !Energia.Probado); }

                new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; var v = new Ventana(); V("la ventana y todos los módulos cargan", v.Modulos.Count > 0 && v.Modulos.All(q => q.Vista != null && q.Nombre != ""));
                PaginaMando(v);
            }
            catch (Exception e) { o.AppendLine("EXCEPCIÓN " + e); mal++; }
            File.WriteAllText(Path.Combine(dir, "resultado-basicas.txt"), o.ToString(), new UTF8Encoding(true)); return mal;
        }
    }
}
#endif
