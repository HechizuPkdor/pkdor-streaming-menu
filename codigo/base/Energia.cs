// Suspender el PC y comprobar que Moonlight podrá despertarlo.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace Pkdor
{
    public class Requisito { public string Nombre, Texto; public bool Bien, Duda; } // Duda: Windows no puede saberlo y nadie lo ha comprobado

    public static class Energia
    {
        [DllImport("powrprof.dll", SetLastError = true)] static extern bool SetSuspendState(bool hibernar, bool forzar, bool sinDespertar);
        [DllImport("powrprof.dll")] static extern bool GetPwrCapabilities(byte[] b);
        [DllImport("powrprof.dll")] static extern uint CallNtPowerInformation(int nivel, IntPtr e, uint te, out uint s, uint ts);
        [DllImport("powrprof.dll")] static extern bool DevicePowerOpen(uint f);
        [DllImport("powrprof.dll")] static extern bool DevicePowerClose();
        [DllImport("powrprof.dll", CharSet = CharSet.Unicode)] static extern bool DevicePowerEnumDevices(uint i, uint interp, uint filtro, StringBuilder b, ref uint n);
        [DllImport("powrprof.dll", CharSet = CharSet.Unicode)] static extern uint DevicePowerSetDeviceState(string d, uint f, IntPtr x);
        [StructLayout(LayoutKind.Sequential)] struct Ultima { public uint tam, ms; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref Ultima u);

        public static bool Admite { get { var b = new byte[128]; return GetPwrCapabilities(b) && (b[5] != 0 || b[20] != 0); } }

        public static void Suspender(string motivo)
        {
            if (!Admite) throw new Exception("Este PC no admite la suspensión.");
            Log.Escribir("Suspendiendo el PC: " + motivo);
            if (!SetSuspendState(false, false, false)) throw new Exception("Windows no pudo suspender el PC (" + Marshal.GetLastWin32Error() + ").");
            Log.Escribir("El PC ha vuelto de la suspensión");
        }

        // Momento de la última pulsación o movimiento de ratón, también los que llegan desde Moonlight.
        public static uint UltimoUso() { var u = new Ultima { tam = 8 }; GetLastInputInfo(ref u); return u.ms; }
        // Algún programa ha pedido a Windows que no se suspenda: una descarga, un vídeo, una copia...
        public static bool Ocupado() { uint s; return CallNtPowerInformation(16, IntPtr.Zero, 0, out s, 4) == 0 && (s & 1) != 0; }

        // ---- Encendido por red
        const string Clase = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e972-e325-11ce-bfc1-08002be10318}";

        // Windows tarda un cuarto de segundo en dar esta lista: se guarda un minuto.
        static readonly Dictionary<bool, KeyValuePair<DateTime, List<string>>> listas = new Dictionary<bool, KeyValuePair<DateTime, List<string>>>();
        static List<string> PuedenDespertar(bool activados)
        {
            lock (listas) { KeyValuePair<DateTime, List<string>> x; if (listas.TryGetValue(activados, out x) && (DateTime.UtcNow - x.Key).Duration() < TimeSpan.FromMinutes(1)) return x.Value; var l = Preguntar(activados); listas[activados] = new KeyValuePair<DateTime, List<string>>(DateTime.UtcNow, l); return l; }
        }
        static List<string> Preguntar(bool activados)
        {
            var r = new List<string>(); if (!DevicePowerOpen(0)) return r;
            try { for (uint i = 0; ; i++) { uint n = 1024; var b = new StringBuilder(512); if (!DevicePowerEnumDevices(i, activados ? 0x28000000u : 0x24000000u, 0, b, ref n)) return r; r.Add(b.ToString()); } }
            finally { DevicePowerClose(); }
        }
        // La tarjeta física por la que este PC sale a la red.
        static NetworkInterface Tarjeta(out string magico)
        {
            magico = null; var l = NetworkInterface.GetAllNetworkInterfaces().Where(x => x.OperationalStatus == OperationalStatus.Up && x.GetIPProperties().GatewayAddresses.Count > 0).OrderBy(x => x.NetworkInterfaceType == NetworkInterfaceType.Wireless80211).ToList();
            using (var c = Registry.LocalMachine.OpenSubKey(Clase))
                foreach (var x in l)
                    foreach (var n in c.GetSubKeyNames().Where(k => k.Length == 4))
                        using (var k = c.OpenSubKey(n)) if (k != null && string.Equals(k.GetValue("NetCfgInstanceId") as string, x.Id, StringComparison.OrdinalIgnoreCase) && ((k.GetValue("Characteristics") as int? ?? 0) & 4) != 0) { magico = k.GetValue("*WakeOnMagicPacket") + ""; return x; }
            return null;
        }

        public static List<Requisito> Revisar()
        {
            var r = new List<Requisito>(); bool s = Admite; r.Add(new Requisito { Nombre = "Suspensión", Bien = s, Texto = s ? "Este PC la admite." : "Este PC no la admite o está desactivada en la BIOS." });
            string mag; var t = Tarjeta(out mag);
            if (t == null) r.Add(new Requisito { Nombre = "Red", Texto = "No hay ninguna red conectada." });
            else
            {
                bool wifi = t.NetworkInterfaceType == NetworkInterfaceType.Wireless80211;
                r.Add(new Requisito { Nombre = "Red", Bien = !wifi, Texto = wifi ? "Estás por Wi-Fi: muchos equipos no despiertan así. Usa el cable." : "Conectado por cable." });
                bool puede = PuedenDespertar(true).Contains(t.Description), m = mag == "1" || mag == "";
                r.Add(new Requisito { Nombre = "Encendido por red", Bien = puede && m, Texto = !m ? "Activa \"Reactivar en Magic Packet\" en las opciones avanzadas de la tarjeta de red." : puede ? "Windows deja que la tarjeta despierte el PC." : "La tarjeta no tiene permiso para despertar el PC." });
            }
            bool pro = Probado; r.Add(new Requisito { Nombre = "Prueba real", Bien = pro, Duda = !pro, Texto = pro ? "Comprobado: Moonlight ha despertado este PC." : "Sin comprobar. La BIOS puede impedirlo y Windows no lo sabe. Suspende el PC, despiértalo desde Moonlight y confírmalo aquí." });
            bool sun = Sunshine.EnMarcha(); r.Add(new Requisito { Nombre = "Sunshine", Bien = sun, Texto = sun ? "En marcha: seguirá ahí al despertar." : "Está detenido. El PC despertará, pero no podrás conectarte." });
            return r;
        }
        // Qué impide contar con que Moonlight despierte el PC. Null si está todo comprobado.
        public static Requisito Falta(List<Requisito> r) { return r.FirstOrDefault(x => !x.Bien && !x.Duda) ?? r.FirstOrDefault(x => !x.Bien); }
        public static Requisito Falta() { return Falta(Revisar()); }

        // ---- Prueba real. Muchas placas apuntan cualquier despertar como "botón de encendido", así que lo confirma el usuario.
        public static readonly string Archivo = Path.Combine(Rutas.Datos, "despertar.txt");
        // Vale para esta tarjeta y esta versión de la BIOS: al actualizarla, sus opciones vuelven a las de fábrica.
        static string Equipo()
        {
            string m; var t = Tarjeta(out m); if (t == null) return null;
            using (var k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS")) return t.Id + "|" + (k == null ? "" : k.GetValue("BIOSVersion") + "");
        }
        public static bool Probado { get { try { return File.Exists(Archivo) && File.ReadAllText(Archivo).Trim() == Equipo(); } catch (IOException) { return false; } } }
        public static void Confirmar(bool si)
        {
            if (!si) { File.Delete(Archivo); Log.Escribir("Encendido por red: sin comprobar"); return; }
            string e = Equipo(); if (e == null) throw new Exception("No hay ninguna red conectada."); Directory.CreateDirectory(Rutas.Datos); File.WriteAllText(Archivo, e); Log.Escribir("Encendido por red: comprobado por el usuario");
        }

        // Da permiso a la tarjeta de red para despertar el PC.
        public static bool FaltaPermiso { get { string m; var t = Tarjeta(out m); return t != null && !PuedenDespertar(true).Contains(t.Description) && PuedenDespertar(false).Contains(t.Description); } }
        public static void DarPermiso()
        {
            string m; var t = Tarjeta(out m); if (t == null) throw new Exception("No hay ninguna red conectada."); if (!DevicePowerOpen(0)) throw new Exception("Windows no dejó cambiar el permiso.");
            try { uint e = DevicePowerSetDeviceState(t.Description, 1, IntPtr.Zero); if (e != 0) throw new Exception("Windows no dejó cambiar el permiso (" + e + ")."); } finally { DevicePowerClose(); }
            lock (listas) listas.Clear();
            Log.Escribir("La tarjeta de red ya puede despertar el PC");
        }
    }

    // Decide cuándo suspender tras una transmisión. Sin dependencias, para poder comprobarlo.
    public class EsperaSuspension
    {
        public const int Aviso = 60; readonly int limite; readonly uint uso; double desde;
        public EsperaSuspension(int segundos, uint ultimoUso, double ahora) { limite = segundos; uso = ultimoUso; desde = ahora; }
        // Segundos que faltan. -1: alguien está usando el PC, así que ya no se suspende.
        public int Faltan(uint ultimoUso, bool ocupado, double ahora)
        {
            if (ultimoUso != uso) return -1;
            if (ocupado) desde = ahora; // una descarga en marcha: se empieza a contar cuando acabe
            return Math.Max(0, (int)Math.Ceiling(limite - (ahora - desde)));
        }
    }
}
