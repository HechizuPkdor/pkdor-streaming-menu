// Versión del driver de pantalla: cuál se usa, cuál acompaña al programa y cambio de una a otra con vuelta atrás.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace Pkdor
{
    public static class VersionDriver
    {
        [DllImport("newdev.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool UpdateDriverForPlugAndPlayDevicesW(IntPtr hwnd, string id, string inf, uint op, out bool reinicio);
        static readonly string Almacen = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"DriverStore\FileRepository");

        public static Version DeInf(string inf)
        {
            try { var m = Regex.Match(File.ReadAllText(inf), @"^\s*DriverVer\s*=\s*[\d/]+\s*,\s*(\d+(\.\d+){1,3})", RegexOptions.Multiline | RegexOptions.IgnoreCase); return m.Success ? new Version(m.Groups[1].Value) : null; } catch (IOException) { return null; }
        }
        public static Version Incluida { get { return DeInf(Driver.InfIncluido); } }

        // La que usa ahora mismo el dispositivo. Null si no está instalado.
        public static Version EnUso() { return EnUso(Driver.Clase, Driver.HwId); }
        public static Version EnUso(Guid clase, string hw)
        {
            using (var c = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\" + clase.ToString("B")))
                foreach (var n in c.GetSubKeyNames().Where(x => x.Length == 4 && x.All(char.IsDigit)))
                    using (var k = c.OpenSubKey(n)) { Version v; if (k != null && hw.Equals(k.GetValue("MatchingDeviceId") + "", StringComparison.OrdinalIgnoreCase) && Version.TryParse(k.GetValue("DriverVersion") + "", out v)) return v; }
            return null;
        }

        // Versiones que Windows conserva, de más nueva a más antigua.
        public static List<KeyValuePair<Version, string>> Guardadas()
        {
            return Directory.GetDirectories(Almacen, "mttvdd.inf_amd64_*").Select(d => Path.Combine(d, "MttVDD.inf")).Where(File.Exists).Select(f => new KeyValuePair<Version, string>(DeInf(f), f)).Where(x => x.Key != null).OrderByDescending(x => x.Key).ToList();
        }
        public static string Anterior(Version uso) { return uso == null ? null : Guardadas().Where(x => x.Key < uso).Select(x => x.Value).FirstOrDefault(); }

        // El autor numeró la 24.12.24 como 11.30.4.
        public static string Texto(Version v) { return v == null ? "desconocida" : v.Major == 11 ? "24.12.24" : v.ToString(Math.Min(3, v.Build < 0 ? 2 : 3)); }

        static void Poner(string inf)
        {
            bool r; Log.Escribir("Cambiando el driver a la " + Texto(DeInf(inf)));
            if (!UpdateDriverForPlugAndPlayDevicesW(IntPtr.Zero, Driver.HwId, inf, 1, out r)) throw new Exception("Windows no aceptó el driver: " + new System.ComponentModel.Win32Exception().Message);
            if (r) Log.Escribir("Windows sugiere reiniciar el PC para terminar el cambio");
        }

        // Cambia el driver y comprueba que la pantalla vuelve igual que estaba. Si no, repone el que había.
        public static void Cambiar(string inf)
        {
            Operaciones.Exclusivo(() =>
            {
                if (Driver.Ver() == Driver.Situacion.NoInstalado) throw new Exception("Primero activa el driver.");
                var quiero = DeInf(inf); if (quiero == null) throw new Exception("Falta la carpeta \"driver\" junto al programa. Descomprime el .zip completo y vuelve a intentarlo.");
                var tenia = EnUso(); if (tenia == quiero) return 0;
                string volver = Guardadas().Where(x => x.Key == tenia).Select(x => x.Value).FirstOrDefault(); if (volver == null) throw new Exception("Windows no conserva el driver actual, así que no habría vuelta atrás. No se ha cambiado nada.");
                var antes = Pantallas.Ver(); var fis = Pantallas.SoloFisicos(); bool desactivado = antes.Driver == Driver.Situacion.Desactivado;
                string copia = File.Exists(Rutas.DriverXml) ? File.ReadAllText(Rutas.DriverXml) : null; Rutas.Respaldar(Rutas.DriverXml);
                try
                {
                    if (copia != null) Driver.CompletarArchivo(Rutas.DriverXml);
                    Poner(inf); Reponer(antes, fis); if (EnUso() != quiero) throw new Exception("Windows sigue usando el driver anterior.");
                }
                catch (Exception e)
                {
                    Log.Escribir("El driver nuevo no funcionó: " + e.Message + " Se vuelve a la " + Texto(tenia));
                    try { if (copia != null) File.WriteAllText(Rutas.DriverXml, copia, new UTF8Encoding(false)); Poner(volver); Reponer(antes, fis); }
                    catch (Exception x) { Log.Escribir("ERROR al reponer el driver: " + x); throw new Exception("El cambio falló y no se pudo reponer la pantalla. Reinicia el PC. Detalle: " + x.Message); }
                    throw new Exception("El driver nuevo no funcionó en este PC. Sigues con la versión " + Texto(tenia) + ".");
                }
                if (desactivado) Driver.Cambiar(false);
                Log.Escribir("Driver en uso: " + Texto(EnUso())); return 0;
            });
        }

        static void Reponer(Vista antes, Config fis)
        {
            for (int i = 0; i < 50 && Driver.Ver() != Driver.Situacion.Activo; i++) { if (Driver.Ver() == Driver.Situacion.Desactivado) Driver.Cambiar(true); Thread.Sleep(200); }
            Operaciones.EsperarPantalla(); Thread.Sleep(1000);
            if (antes.Activa)
            {
                Pantallas.Encender(antes.W, antes.H, antes.Hz, fis.P.Length > 0 ? Modo.Junto : Modo.Solo, fis); Pantallas.PonerHdr(antes.Hdr);
                if (!Pantallas.EsperarActiva()) throw new Exception("La pantalla virtual no se encendió.");
                var s = Pantallas.Ver(); if (s.W != antes.W || s.H != antes.H || s.Hz != antes.Hz) throw new Exception("La pantalla quedó a " + s.W + "x" + s.H + "@" + s.Hz + ".");
            }
            // Un dispositivo recién cargado aparece en el escritorio: en espera debe quedar solo el monitor.
            else if (fis.P.Length > 0) Pantallas.VolverAFisicos(fis);
        }
    }
}
