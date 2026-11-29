using System.Collections.Generic;
using System.Windows.Input;

namespace PinNote
{
    internal static class HotKeyHelper
    {
        public const uint DefaultModifiers = NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT;
        public const uint DefaultVk = 0x53u; // 'S'

        public static bool IsModifierOnlyKey(Key key)
        {
            return key == Key.LeftCtrl || key == Key.RightCtrl ||
                   key == Key.LeftAlt || key == Key.RightAlt ||
                   key == Key.LeftShift || key == Key.RightShift ||
                   key == Key.LWin || key == Key.RWin ||
                   key == Key.System || key == Key.None;
        }

        public static uint GetCurrentWin32Modifiers()
        {
            ModifierKeys m = Keyboard.Modifiers;
            uint res = 0u;
            if ((m & ModifierKeys.Control) != 0) res |= NativeMethods.MOD_CONTROL;
            if ((m & ModifierKeys.Alt) != 0) res |= NativeMethods.MOD_ALT;
            if ((m & ModifierKeys.Shift) != 0) res |= NativeMethods.MOD_SHIFT;
            if ((m & ModifierKeys.Windows) != 0) res |= NativeMethods.MOD_WIN;
            return res;
        }

        public static bool IsFunctionKey(uint vk)
        {
            return vk >= 0x70u && vk <= 0x87u; // F1..F24
        }

        public static string Format(uint mods, uint vk)
        {
            if (vk == 0u)
            {
                return "未启用";
            }

            List<string> parts = new List<string>();
            if ((mods & NativeMethods.MOD_CONTROL) != 0) parts.Add("Ctrl");
            if ((mods & NativeMethods.MOD_ALT) != 0) parts.Add("Alt");
            if ((mods & NativeMethods.MOD_SHIFT) != 0) parts.Add("Shift");
            if ((mods & NativeMethods.MOD_WIN) != 0) parts.Add("Win");

            parts.Add(FormatVkName(vk));
            return string.Join(" + ", parts.ToArray());
        }

        public static string FormatVkName(uint vk)
        {
            if (vk >= 0x41u && vk <= 0x5Au)
            {
                return ((char)vk).ToString();
            }
            if (vk >= 0x30u && vk <= 0x39u)
            {
                return ((char)vk).ToString();
            }
            if (vk >= 0x70u && vk <= 0x87u)
            {
                return "F" + (vk - 0x70u + 1u).ToString();
            }
            if (vk == 0x20u) return "Space";
            if (vk == 0xC0u) return "`";
            if (vk == 0xBDu) return "-";
            if (vk == 0xBBu) return "=";
            if (vk == 0xDBu) return "[";
            if (vk == 0xDDu) return "]";
            if (vk == 0xDCu) return "\\";
            if (vk == 0xBAu) return ";";
            if (vk == 0xDEu) return "'";
            if (vk == 0xBCu) return ",";
            if (vk == 0xBEu) return ".";
            if (vk == 0xBFu) return "/";

            Key k = KeyInterop.KeyFromVirtualKey((int)vk);
            return k.ToString();
        }
    }
}
