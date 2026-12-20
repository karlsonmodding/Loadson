using MonoMod.RuntimeDetour;
using MonoMod.Utils;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Policy;
using System.Text;
using System.Threading.Tasks;

namespace GGMPatcher
{
    public class Entrypoint
    {
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        delegate IntPtr CreateFileW_d(IntPtr name, uint access, uint share, IntPtr sa, uint disp, uint flags, IntPtr tmpl);
        delegate IntPtr CreateFileW_hk(CreateFileW_d orig, IntPtr name, uint access, uint share, IntPtr sa, uint disp, uint flags, IntPtr tmpl);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate int Open_d(IntPtr path, int flags, int mode);
        delegate int Open_hk(Open_d orig, IntPtr path, int flags, int mode);
        //[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        //delegate IntPtr Fopen_d(IntPtr path, IntPtr mode);
        //delegate IntPtr Fopen_hk(Fopen_d orig, IntPtr path, IntPtr mode);

        static CreateFileW_hk hkCreateFileW;
        static Open_hk hkOpen;
        //static Fopen_hk hkFopen;
        static NativeHook[] hooks = null;

        public static bool DetouredFile = false;

        public static void Run()
        {
            string src = GamePaths.GetGgmPath();
            if(src == null)
            {
                DetouredFile = true;
                return; // couldn't find source file
            }
            string dst = src + ".loadson";
            if (!Patch.PatchFile(src, dst))
            {
                DetouredFile = true;
                return; // file patching failed (i.e. modified vanilla file)
            }
            if(Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                try
                {
                    IntPtr k32 = DynDll.OpenLibrary("kernel32.dll");
                    hkCreateFileW = (orig, name, access, share, sa, disp, flags, tmpl) =>
                    {
                        if (DetouredFile || (access & 0x40000000) != 0)
                            return orig(name, access, share, sa, disp, flags, tmpl);
                        string path = Marshal.PtrToStringUni(name);
                        if (!Matches(path))
                            return orig(name, access, share, sa, disp, flags, tmpl);
                        DetouredFile = true;
                        name = Marshal.StringToHGlobalUni(path + ".loadson");
                        IntPtr h = orig(name, access, share, sa, disp, flags, tmpl);
                        Marshal.FreeHGlobal(name);
                        hooks[0].Undo();
                        return h;
                    };
                    hooks = new NativeHook[] { new NativeHook(k32.GetExport("CreateFileW"), hkCreateFileW) };
                }
                catch
                {
                    hooks?[0].Undo();
                    DetouredFile = true;
                }
                return;
            }
            try
            {
                IntPtr libc = DynDll.OpenLibrary(Environment.OSVersion.Platform == PlatformID.MacOSX ? "libSystem.dylib" : "libc.so.6");
                hkOpen = (orig, name, flag, mode) =>
                {
                    if (DetouredFile || (flag & 3) != 0)
                        return orig(name, flag, mode);
                    string path = Marshal.PtrToStringAnsi(name);
                    if (!Matches(path))
                        return orig(name, flag, mode);
                    DetouredFile = true;
                    name = Marshal.StringToHGlobalAnsi(path + ".loadson");
                    int fd = orig(name, flag, mode);
                    Marshal.FreeHGlobal(name);
                    hooks[0].Undo();
                    return fd;
                };
                /*
                hkFopen = (orig, name, mode) =>
                {
                    IntPtr alloc = IntPtr.Zero;
                    try
                    {
                        if(!DetouredFile)
                        {
                            string path = Marshal.PtrToStringAnsi(name);
                            if (Matches(path))
                            {
                                alloc = Marshal.StringToHGlobalAnsi(path + ".loadson");
                                name = alloc;
                                DetouredFile = true;
                            }
                        }
                        return orig(name, mode);
                    }
                    finally
                    {
                        if (alloc != IntPtr.Zero) Marshal.FreeHGlobal(alloc);
                    }
                }; // */
                hooks = new NativeHook[]
                {
                    //new NativeHook(libc.GetExport("open"), hkOpen),
                    new NativeHook(libc.GetExport("open64"), hkOpen), // this one does it on linux
                    //new NativeHook(libc.GetExport("fopen"), hkFopen),
                    //new NativeHook(libc.GetExport("fopen64"), hkFopen),
                };
            }
            catch
            {
                hooks?[0].Undo();
                DetouredFile = true;
            }
        }

        static bool Matches(string p) =>
            p != null && p.EndsWith("globalgamemanagers", StringComparison.OrdinalIgnoreCase) &&
            (p.Length == 18 || p[p.Length - 19] == '\\' || p[p.Length - 19] == '/');
    }
}
