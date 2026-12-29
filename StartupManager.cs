using System;
using Microsoft.Win32;

namespace MoveBreak
{
    /// <summary>Registers MoveBreak under HKCU\...\Run so it starts when you sign in to Windows.</summary>
    public static class StartupManager
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "MoveBreak";

        public static void Apply(bool enable, string? executable = null)
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true)
                            ?? Registry.CurrentUser.CreateSubKey(RunKey);
            if (key == null) return;

            if (enable)
            {
                var exe = executable ?? Environment.ProcessPath
                    ?? throw new System.InvalidOperationException("Cannot locate MoveBreak.");
                key.SetValue(ValueName, $"\"{exe}\" --startup");
            }
            else
            {
                if (executable == null || string.Equals(key.GetValue(ValueName) as string,
                    $"\"{executable}\" --startup", StringComparison.OrdinalIgnoreCase))
                    key.DeleteValue(ValueName, throwOnMissingValue: false);
            }
        }
    }
}
