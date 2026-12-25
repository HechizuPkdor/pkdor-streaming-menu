// Declaraciones de las funciones de Windows que usa el programa. Sin lógica propia.
using System;
using System.Runtime.InteropServices;
using System.Text;

namespace Pkdor
{
    [StructLayout(LayoutKind.Sequential)]
    public struct LUID
    {
        public uint Low; public int High;
        public bool Igual(LUID o) { return Low == o.Low && High == o.High; }
    }
    [StructLayout(LayoutKind.Sequential)]
    public struct RATIONAL { public uint Num; public uint Den; }

    [StructLayout(LayoutKind.Sequential)]
    public struct PATH_SOURCE { public LUID adapterId; public uint id; public uint modeIdx; public uint statusFlags; }

    [StructLayout(LayoutKind.Sequential)]
    public struct PATH_TARGET
    {
        public LUID adapterId; public uint id; public uint modeIdx; public uint outputTechnology;
        public uint rotation; public uint scaling; public RATIONAL refreshRate; public uint scanLine;
        public int targetAvailable; public uint statusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PATH_INFO { public PATH_SOURCE source; public PATH_TARGET target; public uint flags; }

    // infoType 1 = origen (resolución y posición); 2 = destino (señal de vídeo). Los campos se solapan.
    [StructLayout(LayoutKind.Explicit, Size = 64)]
    public struct MODE_INFO
    {
        [FieldOffset(0)] public uint infoType;
        [FieldOffset(4)] public uint id;
        [FieldOffset(8)] public LUID adapterId;
        [FieldOffset(16)] public uint width;
        [FieldOffset(20)] public uint height;
        [FieldOffset(24)] public uint pixelFormat;
        [FieldOffset(28)] public int x;
        [FieldOffset(32)] public int y;
        [FieldOffset(16)] public ulong pixelRate;
        [FieldOffset(24)] public RATIONAL hSync;
        [FieldOffset(32)] public RATIONAL vSync;
        [FieldOffset(40)] public ulong activeSize;
        [FieldOffset(48)] public ulong totalSize;
        [FieldOffset(56)] public ulong resto;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct INFO_HEADER { public uint type; public uint size; public LUID adapterId; public uint id; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct SOURCE_NAME
    {
        public INFO_HEADER header;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string gdiName;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct ADAPTER_NAME
    {
        public INFO_HEADER header;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string path;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct TARGET_NAME
    {
        public INFO_HEADER header; public uint flags; public uint outputTechnology;
        public ushort edidManufacturer; public ushort edidProduct; public uint connectorInstance;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string friendlyName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string devicePath;
    }
    [StructLayout(LayoutKind.Sequential)]
    public struct COLOR_INFO2 { public INFO_HEADER header; public uint value; public uint encoding; public uint bits; public uint mode; }
    [StructLayout(LayoutKind.Sequential)]
    public struct COLOR_INFO { public INFO_HEADER header; public uint value; public uint encoding; public uint bits; }
    [StructLayout(LayoutKind.Sequential)]
    public struct SET_VALUE { public INFO_HEADER header; public uint value; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public ushort dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
        public uint dmFields; public int dmPositionX, dmPositionY; public uint dmDisplayOrientation, dmDisplayFixedOutput;
        public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public ushort dmLogPixels; public uint dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
        public uint dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct SP_DEVINFO_DATA { public uint cbSize; public Guid classGuid; public uint devInst; public IntPtr reserved; }
    [StructLayout(LayoutKind.Sequential)]
    public struct SP_PROPCHANGE_PARAMS { public uint cbSize; public uint installFunction; public uint stateChange; public uint scope; public uint hwProfile; }

    [StructLayout(LayoutKind.Sequential)]
    public struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam; public IntPtr lParam; public uint time; public int x; public int y; }

    public static class Win
    {
        public const uint QDC_ALL_PATHS = 1, QDC_ONLY_ACTIVE = 2;
        public const uint SDC_TOPOLOGY_EXTEND = 4, SDC_USE_DATABASE = 0xF, SDC_USE_SUPPLIED = 0x20,
                          SDC_APPLY = 0x80, SDC_SAVE = 0x200, SDC_ALLOW_CHANGES = 0x400;
        public const uint IDX_NINGUNO = 0xFFFFFFFF;

        [DllImport("user32.dll")] public static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
        [DllImport("user32.dll")] public static extern int QueryDisplayConfig(uint flags, ref uint nPaths, [Out] PATH_INFO[] paths, ref uint nModes, [Out] MODE_INFO[] modes, IntPtr topology);
        [DllImport("user32.dll")] public static extern int SetDisplayConfig(uint nPaths, [In] PATH_INFO[] paths, uint nModes, [In] MODE_INFO[] modes, uint flags);
        [DllImport("user32.dll")] public static extern int DisplayConfigGetDeviceInfo(ref SOURCE_NAME p);
        [DllImport("user32.dll")] public static extern int DisplayConfigGetDeviceInfo(ref ADAPTER_NAME p);
        [DllImport("user32.dll")] public static extern int DisplayConfigGetDeviceInfo(ref TARGET_NAME p);
        [DllImport("user32.dll")] public static extern int DisplayConfigGetDeviceInfo(ref COLOR_INFO2 p);
        [DllImport("user32.dll")] public static extern int DisplayConfigGetDeviceInfo(ref COLOR_INFO p);
        [DllImport("user32.dll")] public static extern int DisplayConfigSetDeviceInfo(ref SET_VALUE p);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int ChangeDisplaySettingsExW(string dev, ref DEVMODE dm, IntPtr hwnd, uint flags, IntPtr p);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool EnumDisplaySettingsW(string dev, int mode, ref DEVMODE dm);

        [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(IntPtr hwnd, int id, uint mods, uint vk);
        [DllImport("user32.dll")] public static extern int GetMessageW(out MSG m, IntPtr hwnd, uint min, uint max);
        [DllImport("user32.dll")] public static extern IntPtr SetTimer(IntPtr hwnd, IntPtr id, uint ms, IntPtr fn);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern IntPtr SetupDiGetClassDevsW(ref Guid cls, string enumerator, IntPtr hwnd, uint flags);
        [DllImport("setupapi.dll", SetLastError = true)] public static extern bool SetupDiEnumDeviceInfo(IntPtr h, uint i, ref SP_DEVINFO_DATA d);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool SetupDiGetDeviceRegistryPropertyW(IntPtr h, ref SP_DEVINFO_DATA d, uint prop, out uint type, byte[] buf, uint size, out uint req);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool SetupDiSetDeviceRegistryPropertyW(IntPtr h, ref SP_DEVINFO_DATA d, uint prop, byte[] buf, uint size);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool SetupDiGetDeviceInstanceIdW(IntPtr h, ref SP_DEVINFO_DATA d, StringBuilder s, uint size, out uint req);
        [DllImport("setupapi.dll", SetLastError = true)] public static extern IntPtr SetupDiCreateDeviceInfoList(ref Guid cls, IntPtr hwnd);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool SetupDiCreateDeviceInfoW(IntPtr h, string name, ref Guid cls, string desc, IntPtr hwnd, uint flags, ref SP_DEVINFO_DATA d);
        [DllImport("setupapi.dll", SetLastError = true)] public static extern bool SetupDiCallClassInstaller(uint fn, IntPtr h, ref SP_DEVINFO_DATA d);
        [DllImport("setupapi.dll", SetLastError = true)] public static extern bool SetupDiSetClassInstallParamsW(IntPtr h, ref SP_DEVINFO_DATA d, ref SP_PROPCHANGE_PARAMS p, uint size);
        [DllImport("setupapi.dll", SetLastError = true)] public static extern bool SetupDiDestroyDeviceInfoList(IntPtr h);
        [DllImport("newdev.dll", SetLastError = true)] public static extern bool DiInstallDevice(IntPtr hwnd, IntPtr h, ref SP_DEVINFO_DATA d, IntPtr drv, uint flags, out bool reboot);
        [DllImport("newdev.dll", SetLastError = true)] public static extern bool DiUninstallDevice(IntPtr hwnd, IntPtr h, ref SP_DEVINFO_DATA d, uint flags, out bool reboot);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool SetupCopyOEMInfW(string inf, string origen, uint tipo, uint estilo, IntPtr dest, uint n, IntPtr req, IntPtr nombre);
        [DllImport("cfgmgr32.dll")] public static extern int CM_Get_DevNode_Status(out uint status, out uint problem, uint devInst, uint flags);
    }
}
