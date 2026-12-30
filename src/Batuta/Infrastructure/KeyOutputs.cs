using System;
using System.Collections.Generic;
using System.Threading;
using Batuta.Application;

namespace Batuta.Infrastructure
{
    // Keys are addressed by their position on a US QWERTY keyboard (scan codes), so playback
    // does not depend on the keyboard layout Windows is set to.
    internal static class KeyCodes
    {
        private static readonly Dictionary<char, ushort> ScanCodes = Build();

        private static Dictionary<char, ushort> Build()
        {
            var codes = new Dictionary<char, ushort>();
            AddRow(codes, "1234567890", 0x02);
            AddRow(codes, "qwertyuiop", 0x10);
            AddRow(codes, "asdfghjkl", 0x1E);
            AddRow(codes, "zxcvbnm", 0x2C);
            return codes;
        }

        private static void AddRow(Dictionary<char, ushort> codes, string keys, int first)
        {
            for (int i = 0; i < keys.Length; i++) codes[keys[i]] = (ushort)(first + i);
        }

        public static ushort ScanCode(char key)
        {
            return ScanCodes[key];
        }

        public static ushort[] ScanCodesOf(char[] keys)
        {
            var codes = new ushort[keys.Length];
            for (int i = 0; i < keys.Length; i++) codes[i] = ScanCodes[keys[i]];
            return codes;
        }

        public static int VirtualKey(char key)
        {
            return char.ToUpperInvariant(key);   // digits and letters share their codes with ASCII
        }
    }

    // Types into whichever window has the focus, as long as it is the game.
    public sealed class ForegroundOutput : IKeyOutput
    {
        private static readonly ushort[] ShiftKey = { Native.LeftShiftScanCode };
        private IntPtr _target;

        // With no target, the first window of another program to take the focus becomes it.
        public ForegroundOutput(IntPtr target)
        {
            _target = target;
        }

        public IntPtr Target
        {
            get { return _target; }
        }

        public bool CanSend()
        {
            IntPtr foreground = Native.GetForegroundWindow();
            if (foreground == IntPtr.Zero) return false;

            IntPtr target = _target;
            if (target == IntPtr.Zero)
            {
                if (WindowCatalog.IsOwn(foreground) || WindowCatalog.IsShell(foreground)) return false;
                Interlocked.CompareExchange(ref _target, foreground, IntPtr.Zero);
                return true;
            }
            return foreground == target;
        }

        public bool Press(char[] keys)
        {
            return Native.SendScanCodes(KeyCodes.ScanCodesOf(keys), false);
        }

        public bool Release(char[] keys)
        {
            return Native.SendScanCodes(KeyCodes.ScanCodesOf(keys), true);
        }

        public bool Shift(bool down)
        {
            return Native.SendScanCodes(ShiftKey, !down);
        }
    }

    // Posts key messages straight to one window, so the game can stay in the background.
    // Programs that read the keyboard state instead of their messages will not hear this.
    public sealed class BackgroundOutput : IKeyOutput
    {
        private readonly IntPtr _window;

        public BackgroundOutput(IntPtr window)
        {
            _window = window;
        }

        public bool CanSend()
        {
            return Native.IsWindow(_window);
        }

        public bool Press(char[] keys)
        {
            bool sent = true;
            foreach (char key in keys) sent &= Post(KeyCodes.VirtualKey(key), KeyCodes.ScanCode(key), true);
            return sent;
        }

        public bool Release(char[] keys)
        {
            bool sent = true;
            foreach (char key in keys) sent &= Post(KeyCodes.VirtualKey(key), KeyCodes.ScanCode(key), false);
            return sent;
        }

        public bool Shift(bool down)
        {
            return Post(Native.VkShift, Native.LeftShiftScanCode, down);
        }

        private bool Post(int virtualKey, ushort scanCode, bool down)
        {
            // lParam: repeat count 1, the scan code, and for a release the "was down" and "going up" bits.
            long detail = 1L | ((long)scanCode << 16);
            if (!down) detail |= 0xC0000000L;
            return Native.PostMessage(Receiver(), down ? Native.WmKeyDown : Native.WmKeyUp, new IntPtr(virtualKey), new IntPtr(detail));
        }

        // Keys belong to the control that holds the keyboard focus inside the window, if any.
        private IntPtr Receiver()
        {
            uint process;
            uint thread = Native.GetWindowThreadProcessId(_window, out process);
            var info = new Native.GuiThreadInfo();
            info.Size = System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.GuiThreadInfo));
            if (thread != 0 && Native.GetGUIThreadInfo(thread, ref info) && info.Focus != IntPtr.Zero) return info.Focus;
            return _window;
        }
    }
}
