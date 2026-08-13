using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace MissionPlanner.Utilities
{
    public static class NativeLibrary
    {
        [DllImport("kernel32.dll")]
        public static extern IntPtr LoadLibrary(string dllToLoad);

        [DllImport("kernel32.dll")]
        public static extern IntPtr GetProcAddress(IntPtr hModule, string procedureName);

        [DllImport("kernel32.dll")]
        public static extern bool FreeLibrary(IntPtr hModule);

        // Linux
        [DllImport("libdl.so.2", EntryPoint = "dlopen")]
        static extern IntPtr dlopen_linux(string filename, int flags);

        [DllImport("libdl.so.2", EntryPoint = "dlerror")]
        static extern IntPtr dlerror_linux();

        [DllImport("libdl.so.2", EntryPoint = "dlsym")]
        static extern IntPtr dlsym_linux(IntPtr handle, string symbol);

        // macOS (libdl is in libSystem)
        [DllImport("/usr/lib/libSystem.dylib", EntryPoint = "dlopen")]
        static extern IntPtr dlopen_macos(string filename, int flags);

        [DllImport("/usr/lib/libSystem.dylib", EntryPoint = "dlerror")]
        static extern IntPtr dlerror_macos();

        [DllImport("/usr/lib/libSystem.dylib", EntryPoint = "dlsym")]
        static extern IntPtr dlsym_macos(IntPtr handle, string symbol);

        public static IntPtr dlopen(string filename, int flags)
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
                return dlopen_macos(filename, flags);
            return dlopen_linux(filename, flags);
        }

        public static StringBuilder dlerror()
        {
            var ptr = RuntimeInformation.IsOSPlatform(OSPlatform.OSX) ? dlerror_macos() : dlerror_linux();
            if (ptr == IntPtr.Zero)
                return new StringBuilder();
            return new StringBuilder(Marshal.PtrToStringAnsi(ptr) ?? string.Empty);
        }

        public static IntPtr dlsym(IntPtr handle, string symbol)
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
                return dlsym_macos(handle, symbol);
            return dlsym_linux(handle, symbol);
        }

        public const int RTLD_NOW = 2; // for dlopen's flags 

        public static string GetLibraryPathname(string filename)
        {
            // If 64-bit process, load 64-bit DLL
            bool is64bit = System.Environment.Is64BitProcess;
            var arch = RuntimeInformation.OSArchitecture;

            // incase we are in 32bit mode on x64
            if (!is64bit && arch == Architecture.X64)
                arch = Architecture.X86;

            var dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);

            var lib1 = dir + Path.DirectorySeparatorChar + arch.ToString().ToLower() + Path.DirectorySeparatorChar +
                       filename;

            return lib1;
        }
    }
}
