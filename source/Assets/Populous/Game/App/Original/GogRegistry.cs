using System;
using System.Runtime.InteropServices;
using System.Text;

namespace Populous.App.Original
{
    /// <summary>Where GOG installed the original, as its installer wrote it in the Windows registry.</summary>
    internal static class GogRegistry
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private const string Key = @"SOFTWARE\GOG.com\Games\1207659027";
        private const string Value = "path";
        private const int LongestPath = 1024;

        private const uint OnlyText = 0x00000002; // RRF_RT_REG_SZ
        private const uint Of32Bits = 0x00020000; // RRF_SUBKEY_WOW6432KEY: its installer is a 32-bit program

        private static readonly IntPtr LocalMachine = new IntPtr(unchecked((int)0x80000002));

        /// <summary>The folder, or null.</summary>
        public static string InstallFolder()
        {
            var text = new StringBuilder(LongestPath);
            int bytes = LongestPath * sizeof(char);
            return RegGetValue(LocalMachine, Key, Value, OnlyText | Of32Bits, IntPtr.Zero, text, ref bytes) == 0 && text.Length > 0
                ? text.ToString()
                : null;
        }

        [DllImport("advapi32.dll", EntryPoint = "RegGetValueW", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int RegGetValue(IntPtr key, string subKey, string value, uint flags, IntPtr type, StringBuilder data, ref int bytes);
#else
        /// <summary>The folder, or null.</summary>
        public static string InstallFolder() => null;
#endif
    }
}
