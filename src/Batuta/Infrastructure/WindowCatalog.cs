using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Batuta.Infrastructure
{
    public sealed class WindowInfo
    {
        public IntPtr Handle;
        public string Title;
        public string Process;
    }

    // The windows a song can be played into.
    public static class WindowCatalog
    {
        private const string RobloxProcess = "RobloxPlayerBeta";
        private static readonly uint OwnProcess = (uint)Process.GetCurrentProcess().Id;

        public static bool IsOwn(IntPtr window)
        {
            uint process;
            Native.GetWindowThreadProcessId(window, out process);
            return process == OwnProcess;
        }

        // Whether one of this app's own windows is the one in front.
        public static bool HasFocus
        {
            get { return IsOwn(Native.GetForegroundWindow()); }
        }

        // The desktop and the taskbar take the focus too, and nobody plays piano on them.
        public static bool IsShell(IntPtr window)
        {
            string name = Native.ClassName(window);
            return name == "Progman" || name == "WorkerW" || name == "Shell_TrayWnd" || name == "Shell_SecondaryTrayWnd";
        }

        public static bool Exists(IntPtr window)
        {
            return window != IntPtr.Zero && Native.IsWindow(window);
        }

        // Visible main windows of other programs, Roblox first.
        public static List<WindowInfo> List()
        {
            var windows = new List<WindowInfo>();
            Native.EnumWindows((window, parameter) =>
            {
                if (IsCandidate(window)) windows.Add(Describe(window));
                return true;
            }, IntPtr.Zero);

            windows.Sort((a, b) =>
            {
                int byGame = IsRoblox(b).CompareTo(IsRoblox(a));
                return byGame != 0 ? byGame : string.Compare(a.Title, b.Title, StringComparison.CurrentCultureIgnoreCase);
            });
            return windows;
        }

        public static WindowInfo FindRoblox()
        {
            foreach (WindowInfo window in List())
            {
                if (IsRoblox(window)) return window;
            }
            return null;
        }

        public static WindowInfo Describe(IntPtr window)
        {
            uint process;
            Native.GetWindowThreadProcessId(window, out process);
            string name = "";
            try
            {
                using (Process owner = Process.GetProcessById((int)process)) name = owner.ProcessName;
            }
            catch (ArgumentException)
            {
                // the program closed while we were looking
            }
            catch (InvalidOperationException)
            {
            }
            return new WindowInfo { Handle = window, Title = Native.WindowText(window), Process = name };
        }

        // Brings a window to the front; works while this app has the focus.
        public static bool Activate(IntPtr window)
        {
            if (!Exists(window)) return false;
            if (Native.IsIconic(window)) Native.ShowWindow(window, Native.SwRestore);
            return Native.SetForegroundWindow(window);
        }

        private static bool IsRoblox(WindowInfo window)
        {
            return string.Equals(window.Process, RobloxProcess, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsCandidate(IntPtr window)
        {
            if (!Native.IsWindowVisible(window) || IsOwn(window) || IsShell(window)) return false;
            if (Native.GetWindow(window, Native.GwOwner) != IntPtr.Zero) return false;
            if ((Native.ExStyle(window) & Native.WsExToolWindow) != 0) return false;
            if (Native.WindowText(window).Trim().Length == 0) return false;

            int cloaked;   // store apps keep hidden windows that still count as visible
            if (Native.DwmGetWindowAttribute(window, Native.DwmCloaked, out cloaked, sizeof(int)) == 0 && cloaked != 0) return false;
            return true;
        }
    }
}
