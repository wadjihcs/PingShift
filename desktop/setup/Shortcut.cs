using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace Skippr.Setup
{
    /// <summary>A Windows shortcut. .NET can't make one itself, so this asks Windows' shell.</summary>
    static class Shortcut
    {
        public static void Make(string file, string program)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            var link = (IShellLink)new ShellLink();
            try
            {
                link.SetPath(program);
                link.SetWorkingDirectory(Path.GetDirectoryName(program));
                link.SetIconLocation(program, 0);
                ((IPersistFile)link).Save(file, true);
            }
            finally { Marshal.FinalReleaseComObject(link); }
        }

        /// <summary>The program that a shortcut opens.</summary>
        public static string Target(string file)
        {
            var link = (IShellLink)new ShellLink();
            try
            {
                ((IPersistFile)link).Load(file, 0);
                var path = new System.Text.StringBuilder(1024);
                link.GetPath(path, path.Capacity, System.IntPtr.Zero, 0);
                return path.ToString();
            }
            finally { Marshal.FinalReleaseComObject(link); }
        }

        [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class ShellLink { }

        // Windows finds these by their order, so the unused ones hold their places.
        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
        interface IShellLink
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder path, int size, System.IntPtr details, uint flags);
            void Unused1(); void Unused2(); void Unused3(); void Unused4(); void Unused5();
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string folder);
            void Unused6(); void Unused7(); void Unused8(); void Unused9(); void Unused10(); void Unused11(); void Unused12();
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string file, int index);
            void Unused13(); void Unused14();
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string program);
        }
    }
}
