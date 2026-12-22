using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace ListaryWinKey
{
    /// <summary>A key combination such as "Ctrl+Shift+Alt+Win+F".</summary>
    internal sealed class Hotkey
    {
        public const string Default = "Ctrl+Shift+Alt+Win+F";

        public readonly ushort[] Modifiers;
        public readonly ushort Key;
        public readonly string Text;

        private Hotkey(ushort[] modifiers, ushort key, string text)
        {
            Modifiers = modifiers;
            Key = key;
            Text = text;
        }

        public static Hotkey Parse(string spec)
        {
            if (string.IsNullOrWhiteSpace(spec))
                throw new FormatException("The hotkey is empty.");

            string[] parts = spec.Split('+');
            var modifiers = new List<ushort>();
            for (int i = 0; i < parts.Length - 1; i++)
            {
                ushort vk = ParseModifier(parts[i].Trim());
                if (modifiers.Contains(vk))
                    throw new FormatException("\"" + parts[i].Trim() + "\" appears twice in the hotkey.");
                modifiers.Add(vk);
            }

            ushort key = ParseKey(parts[parts.Length - 1].Trim());
            return new Hotkey(modifiers.ToArray(), key, spec.Trim());
        }

        private static ushort ParseModifier(string name)
        {
            switch (name.ToLowerInvariant())
            {
                case "ctrl":
                case "control": return NativeMethods.VK_LCONTROL;
                case "shift": return NativeMethods.VK_LSHIFT;
                case "alt": return NativeMethods.VK_LMENU;
                case "win": return NativeMethods.VK_LWIN;
                default:
                    throw new FormatException("\"" + name + "\" is not a modifier. Use Ctrl, Shift, Alt or Win.");
            }
        }

        private static ushort ParseKey(string name)
        {
            if (name.Length == 0)
                throw new FormatException("The hotkey has no key after the last \"+\".");

            // "1" would otherwise parse as the numeric enum value 1 (LButton).
            if (name.Length == 1 && char.IsDigit(name[0]))
                return (ushort)name[0];

            int ignored;
            Keys parsed;
            if (int.TryParse(name, out ignored) || !Enum.TryParse(name, true, out parsed))
                throw new FormatException("\"" + name + "\" is not a key name (examples: F, Space, F13).");

            int vk = (int)parsed;
            if (vk <= 0 || vk > 0xFE || (parsed & Keys.Modifiers) != 0)
                throw new FormatException("\"" + name + "\" can't be used as the hotkey's key.");
            if (vk == NativeMethods.VK_LWIN || vk == NativeMethods.VK_RWIN ||
                (vk >= 0x10 && vk <= 0x12) || (vk >= 0xA0 && vk <= 0xA5))
                throw new FormatException("The hotkey must end with a normal key, not a modifier.");
            return (ushort)vk;
        }
    }
}
