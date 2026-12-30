using System;
using System.Runtime.InteropServices;
using System.Text;

namespace Batuta.Infrastructure
{
    internal static class Native
    {
        public const int WmKeyDown = 0x0100;
        public const int WmKeyUp = 0x0101;
        public const int WmHotkey = 0x0312;
        public const int WmStyleChanging = 0x007C;

        public const uint ModAlt = 0x0001;
        public const uint ModControl = 0x0002;
        public const uint ModShift = 0x0004;
        public const uint ModNoRepeat = 0x4000;

        public const int GwlStyle = -16;
        public const int GwlExStyle = -20;
        public const int WsMaximizeBox = 0x00010000;
        public const int WsExToolWindow = 0x00000080;
        public const int WsExLayered = 0x00080000;
        public const int WsExNoActivate = 0x08000000;
        public const uint LwaAlpha = 0x2;
        public const uint GwOwner = 4;
        public const int SwRestore = 9;

        public const int DwmUseImmersiveDarkMode = 20;
        public const int DwmWindowCornerPreference = 33;
        public const int DwmCloaked = 14;

        public const ushort LeftShiftScanCode = 0x2A;
        public const int VkShift = 0x10;

        private const uint InputKeyboard = 1;
        private const uint KeyEventKeyUp = 0x0002;
        private const uint KeyEventScanCode = 0x0008;

        [StructLayout(LayoutKind.Sequential)]
        private struct MouseInput
        {
            public int Dx;
            public int Dy;
            public uint MouseData;
            public uint Flags;
            public uint Time;
            public IntPtr ExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct KeyboardInput
        {
            public ushort VirtualKey;
            public ushort ScanCode;
            public uint Flags;
            public uint Time;
            public IntPtr ExtraInfo;
        }

        // The union must be as large as its largest member (the mouse one), or SendInput
        // rejects the call on 64-bit Windows.
        [StructLayout(LayoutKind.Explicit)]
        private struct InputUnion
        {
            [FieldOffset(0)] public MouseInput Mouse;
            [FieldOffset(0)] public KeyboardInput Keyboard;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Input
        {
            public uint Type;
            public InputUnion Data;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct Rect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct Point
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct GuiThreadInfo
        {
            public int Size;
            public uint Flags;
            public IntPtr Active;
            public IntPtr Focus;
            public IntPtr Capture;
            public IntPtr MenuOwner;
            public IntPtr MoveSize;
            public IntPtr Caret;
            public Rect CaretRect;
        }

        public delegate bool EnumWindowsCallback(IntPtr window, IntPtr parameter);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint count, Input[] inputs, int size);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool PostMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr window);

        [DllImport("user32.dll")]
        public static extern bool IsWindow(IntPtr window);

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr window);

        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr window);

        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr window, int command);

        [DllImport("user32.dll")]
        public static extern bool EnumWindows(EnumWindowsCallback callback, IntPtr parameter);

        [DllImport("user32.dll")]
        public static extern IntPtr GetWindow(IntPtr window, uint command);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr window, StringBuilder text, int capacity);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr window, StringBuilder text, int capacity);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

        [DllImport("user32.dll")]
        public static extern bool GetGUIThreadInfo(uint thread, ref GuiThreadInfo info);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        private static extern IntPtr GetWindowLongPtr(IntPtr window, int index);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        private static extern IntPtr SetWindowLongPtr(IntPtr window, int index, IntPtr value);

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out Point point);

        [DllImport("user32.dll")]
        public static extern bool SetLayeredWindowAttributes(IntPtr window, uint colorKey, byte alpha, uint flags);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint virtualKey);

        [DllImport("user32.dll")]
        public static extern bool UnregisterHotKey(IntPtr window, int id);

        [DllImport("winmm.dll")]
        public static extern uint timeBeginPeriod(uint milliseconds);

        [DllImport("winmm.dll")]
        public static extern uint timeEndPeriod(uint milliseconds);

        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        [DllImport("dwmapi.dll")]
        public static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);

        // Presses or releases keys by scan code, all in one batch so a chord lands together.
        public static bool SendScanCodes(ushort[] scanCodes, bool release)
        {
            var inputs = new Input[scanCodes.Length];
            for (int i = 0; i < scanCodes.Length; i++)
            {
                inputs[i].Type = InputKeyboard;
                inputs[i].Data.Keyboard.ScanCode = scanCodes[i];
                inputs[i].Data.Keyboard.Flags = KeyEventScanCode | (release ? KeyEventKeyUp : 0);
            }
            return SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(Input))) == inputs.Length;
        }

        public static string WindowText(IntPtr window)
        {
            var text = new StringBuilder(256);
            GetWindowText(window, text, text.Capacity);
            return text.ToString();
        }

        public static string ClassName(IntPtr window)
        {
            var text = new StringBuilder(128);
            GetClassName(window, text, text.Capacity);
            return text.ToString();
        }

        public static int ExStyle(IntPtr window)
        {
            return (int)GetWindowLongPtr(window, GwlExStyle).ToInt64();
        }

        // Turns one bit of the window's style (GwlStyle) or extended style (GwlExStyle) on or off.
        public static void SetWindowFlag(IntPtr window, int index, int flag, bool on)
        {
            int style = (int)GetWindowLongPtr(window, index).ToInt64();
            int changed = on ? style | flag : style & ~flag;
            if (changed != style) SetWindowLongPtr(window, index, new IntPtr(changed));
        }

        public static Point CursorPosition()
        {
            Point point;
            GetCursorPos(out point);
            return point;
        }
    }
}
