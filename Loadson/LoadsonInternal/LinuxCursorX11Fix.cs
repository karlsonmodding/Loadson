using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace LoadsonInternal
{
    static class LinuxCursorX11Fix
    {
        [DllImport("libX11.so.6")] static extern IntPtr XOpenDisplay(IntPtr name);
        [DllImport("libX11.so.6")] static extern int XGetInputFocus(IntPtr dpy, out IntPtr focus, out int revertTo);
        [DllImport("libX11.so.6")] static extern int XWarpPointer(IntPtr dpy, IntPtr srcW, IntPtr destW,
            int srcX, int srcY, uint srcWidth, uint srcHeight, int destX, int destY);
        [DllImport("libX11.so.6")] static extern int XFlush(IntPtr dpy);

        static IntPtr dpy = IntPtr.Zero;
        static bool failed = false;

        public static bool CenterInWindow()
        {
            if (failed) return false;
            try
            {
                if (dpy == IntPtr.Zero)
                {
                    dpy = XOpenDisplay(IntPtr.Zero);
                    if (dpy == IntPtr.Zero)
                    {
                        failed = true;
                        return false;
                    }
                }
                XGetInputFocus(dpy, out IntPtr win, out _);
                if ((long)win <= 1) return false;
                XWarpPointer(dpy, IntPtr.Zero, win, 0, 0, 0, 0, Screen.width / 2, Screen.height / 2);
                return true;
            }
            catch (DllNotFoundException) { failed = true; }
            catch (EntryPointNotFoundException) { failed = true; }
            return false;
        }
        public static void PausePostfix(bool ___paused)
        {
            if (___paused && !CenterInWindow())
                Cursor.lockState = CursorLockMode.Confined;
        }
        public static void CenterPostfix()
        {
            if (!CenterInWindow())
                Cursor.lockState = CursorLockMode.Confined;
        }
        public static void MainMenuPostfix()
        {
            if (failed)
                Cursor.lockState = CursorLockMode.None;
        }
    }
}
