// Dispositivos virtuales de Windows: buscarlos por su identificador, crearlos y quitarlos. Lo usan la pantalla virtual y el mando.
using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace Pkdor
{
    public static class Dispositivos
    {
        const uint DIF_REGISTERDEVICE = 0x19;
        static SP_DEVINFO_DATA Nuevo() { return new SP_DEVINFO_DATA { cbSize = (uint)Marshal.SizeOf(typeof(SP_DEVINFO_DATA)) }; }

        // Ejecuta la acción sobre el primer dispositivo con ese identificador. Devuelve false si no existe.
        public static bool Con(Guid clase, string hw, Action<IntPtr, SP_DEVINFO_DATA> accion)
        {
            IntPtr h = Win.SetupDiGetClassDevsW(ref clase, null, IntPtr.Zero, 0);
            if (h == new IntPtr(-1)) throw new Win32Exception();
            try
            {
                var d = Nuevo();
                for (uint i = 0; Win.SetupDiEnumDeviceInfo(h, i, ref d); i++)
                {
                    var buf = new byte[1024]; uint t, r;
                    if (!Win.SetupDiGetDeviceRegistryPropertyW(h, ref d, 1, out t, buf, (uint)buf.Length, out r)) continue;
                    var ids = Encoding.Unicode.GetString(buf, 0, (int)r).Split('\0');
                    if (!ids.Any(x => x.Equals(hw, StringComparison.OrdinalIgnoreCase))) continue;
                    accion(h, d);
                    return true;
                }
                return false;
            }
            finally { Win.SetupDiDestroyDeviceInfoList(h); }
        }

        // "problema" es el código que muestra el Administrador de dispositivos; 0 si no hay ninguno.
        public static Driver.Situacion Ver(Guid clase, string hw, out uint problema)
        {
            var s = Driver.Situacion.NoInstalado; uint p = 0;
            Con(clase, hw, (h, d) =>
            {
                uint st;
                if (Win.CM_Get_DevNode_Status(out st, out p, d.devInst, 0) != 0) { s = Driver.Situacion.ConError; return; }
                if (p == 22) s = Driver.Situacion.Desactivado;
                else if (p != 0) s = Driver.Situacion.ConError;
                else s = (st & 8) != 0 ? Driver.Situacion.Activo : Driver.Situacion.ConError;
            });
            problema = p; return s;
        }

        // Copia a Windows un driver que acompaña al programa. Windows comprueba la firma y puede pedir confirmación.
        public static bool Agregar(string inf) { return Win.SetupCopyOEMInfW(inf, null, 1, 0, IntPtr.Zero, 0, IntPtr.Zero, IntPtr.Zero); }

        // Crea el dispositivo con el driver firmado que ya está en el almacén de Windows. Devuelve true si hay que reiniciar.
        public static bool Crear(Guid clase, string nombreClase, string hw)
        {
            IntPtr h = Win.SetupDiCreateDeviceInfoList(ref clase, IntPtr.Zero);
            if (h == new IntPtr(-1)) throw new Win32Exception();
            try
            {
                var d = Nuevo();
                if (!Win.SetupDiCreateDeviceInfoW(h, nombreClase, ref clase, null, IntPtr.Zero, 1, ref d)) throw new Win32Exception();
                var id = Encoding.Unicode.GetBytes(hw + "\0\0");
                if (!Win.SetupDiSetDeviceRegistryPropertyW(h, ref d, 1, id, (uint)id.Length)) throw new Win32Exception();
                if (!Win.SetupDiCallClassInstaller(DIF_REGISTERDEVICE, h, ref d)) throw new Win32Exception();
                bool reinicio;
                if (!Win.DiInstallDevice(IntPtr.Zero, h, ref d, IntPtr.Zero, 0, out reinicio))
                {
                    var ex = new Win32Exception(); bool x;
                    Win.DiUninstallDevice(IntPtr.Zero, h, ref d, 0, out x);
                    throw new Exception("Windows no pudo cargar el driver: " + ex.Message);
                }
                if (reinicio) Log.Escribir("Windows pide reiniciar para completar la instalación");
                return reinicio;
            }
            finally { Win.SetupDiDestroyDeviceInfoList(h); }
        }

        // Quita el primer dispositivo con ese identificador. "hay" indica si existía; devuelve true si hay que reiniciar.
        public static bool Quitar(Guid clase, string hw, out bool hay)
        {
            bool r = false;
            hay = Con(clase, hw, (h, d) => { if (!Win.DiUninstallDevice(IntPtr.Zero, h, ref d, 0, out r)) throw new Win32Exception(); });
            return r;
        }

        // ---- Copias que Windows guarda de los drivers instalados (oem12.inf…)
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetupUninstallOEMInfW(string inf, uint opciones, IntPtr reservado);
        public static string[] Paquetes(string carpeta, string catalogo)
        {
            return Directory.GetFiles(carpeta, "oem*.inf").Where(f =>
            {
                try { return System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(f), @"^\s*CatalogFile\s*=\s*" + System.Text.RegularExpressions.Regex.Escape(catalogo) + @"\s*$", System.Text.RegularExpressions.RegexOptions.Multiline | System.Text.RegularExpressions.RegexOptions.IgnoreCase); }
                catch (IOException) { return false; }
            }).Select(Path.GetFileName).ToArray();
        }
        public static void Olvidar(string catalogo)
        {
            foreach (var p in Paquetes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "INF"), catalogo))
                if (SetupUninstallOEMInfW(p, 0, IntPtr.Zero)) Log.Escribir("Driver borrado de Windows: " + p); else Log.Escribir("Windows conserva " + p + ": " + new Win32Exception().Message);
        }
    }
}
