using System;
using System.Collections.Generic;
using System.Windows.Input;
using System.Windows.Interop;
using Microsoft.Win32;
using Batuta.Domain;

namespace Batuta.Infrastructure
{
    // A shortcut such as "F8" or "Ctrl+Alt+P".
    public sealed class HotkeySpec
    {
        public readonly ModifierKeys Modifiers;
        public readonly Key Key;

        public HotkeySpec(ModifierKeys modifiers, Key key)
        {
            Modifiers = modifiers;
            Key = key;
        }

        public static HotkeySpec Parse(string text, HotkeySpec fallback)
        {
            ModifierKeys modifiers = ModifierKeys.None;
            Key key = Key.None;
            foreach (string part in (text ?? "").Split('+'))
            {
                string name = part.Trim();
                if (name.Equals("Ctrl", StringComparison.OrdinalIgnoreCase)) modifiers |= ModifierKeys.Control;
                else if (name.Equals("Alt", StringComparison.OrdinalIgnoreCase)) modifiers |= ModifierKeys.Alt;
                else if (name.Equals("Shift", StringComparison.OrdinalIgnoreCase)) modifiers |= ModifierKeys.Shift;
                else if (!Enum.TryParse(name, true, out key)) return fallback;
            }
            return key == Key.None ? fallback : new HotkeySpec(modifiers, key);
        }

        // A piano key pressed alone cannot be a shortcut: the song would trigger it.
        public bool ClashesWithPiano
        {
            get
            {
                if ((Modifiers & (ModifierKeys.Control | ModifierKeys.Alt)) != 0) return false;
                int virtualKey = KeyInterop.VirtualKeyFromKey(Key);
                bool typed = (virtualKey >= '0' && virtualKey <= '9') || (virtualKey >= 'A' && virtualKey <= 'Z');
                return typed && PianoKeyboard.IndexOf(char.ToLowerInvariant((char)virtualKey)) >= 0;
            }
        }

        public override string ToString()
        {
            string text = "";
            if ((Modifiers & ModifierKeys.Control) != 0) text += "Ctrl+";
            if ((Modifiers & ModifierKeys.Alt) != 0) text += "Alt+";
            if ((Modifiers & ModifierKeys.Shift) != 0) text += "Shift+";
            return text + Key;
        }
    }

    // System-wide shortcuts, delivered to a hidden message window so they work in any view.
    public sealed class GlobalHotkeys : IDisposable
    {
        private const int ShiftTwin = 1000;
        private static readonly IntPtr MessageOnly = new IntPtr(-3);

        private readonly HwndSource _source;
        private readonly List<int> _registered = new List<int>();

        public event Action<int> Pressed;

        public GlobalHotkeys()
        {
            var parameters = new HwndSourceParameters("BatutaHotkeys")
            {
                ParentWindow = MessageOnly,
                WindowStyle = 0,
                Width = 0,
                Height = 0
            };
            _source = new HwndSource(parameters);
            _source.AddHook(OnMessage);
        }

        // Returns false when another program already owns the shortcut.
        public bool Register(int id, HotkeySpec hotkey)
        {
            uint modifiers = Native.ModNoRepeat;
            if ((hotkey.Modifiers & ModifierKeys.Control) != 0) modifiers |= Native.ModControl;
            if ((hotkey.Modifiers & ModifierKeys.Alt) != 0) modifiers |= Native.ModAlt;
            if ((hotkey.Modifiers & ModifierKeys.Shift) != 0) modifiers |= Native.ModShift;
            uint virtualKey = (uint)KeyInterop.VirtualKeyFromKey(hotkey.Key);

            if (!Native.RegisterHotKey(_source.Handle, id, modifiers, virtualKey)) return false;
            _registered.Add(id);

            // While a black key plays, the app itself holds Shift, and Windows only matches a
            // shortcut whose modifiers are exactly the ones held. The twin keeps it working.
            if ((modifiers & Native.ModShift) == 0 && Native.RegisterHotKey(_source.Handle, id + ShiftTwin, modifiers | Native.ModShift, virtualKey))
            {
                _registered.Add(id + ShiftTwin);
            }
            return true;
        }

        public void Clear()
        {
            foreach (int id in _registered) Native.UnregisterHotKey(_source.Handle, id);
            _registered.Clear();
        }

        public void Dispose()
        {
            Clear();
            _source.Dispose();
        }

        private IntPtr OnMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message == Native.WmHotkey)
            {
                int id = wParam.ToInt32();
                Action<int> pressed = Pressed;
                if (pressed != null) pressed(id >= ShiftTwin ? id - ShiftTwin : id);
                handled = true;
            }
            return IntPtr.Zero;
        }
    }

    public static class SystemTheme
    {
        // Whether Windows is set to dark apps. Light when the setting cannot be read.
        public static bool PrefersDark()
        {
            try
            {
                object value = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1);
                return value is int && (int)value == 0;
            }
            catch (Exception error)
            {
                if (error is System.Security.SecurityException || error is System.IO.IOException) return false;
                throw;
            }
        }
    }
}
