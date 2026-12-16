// SPDX-License-Identifier: GPL-3.0-only
using Microsoft.Win32;
using System;
using System.Windows.Forms;

namespace FollowLens
{
    internal static class LoginStart
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string Name = "FollowLens";
        internal static string Command(string path)
        {
            return "\"" + path + "\" --tray";
        }
        public static bool Enabled()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                return key != null && string.Equals(key.GetValue(Name) as string,
                    Command(Application.ExecutablePath), StringComparison.OrdinalIgnoreCase);
        }
        public static void Set(bool enable)
        {
            string command = Command(Application.ExecutablePath);
            using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (enable)
                {
                    if (command.Length > 260)
                        throw new InvalidOperationException("路径过长，请把程序移到较短的路径。");
                    key.SetValue(Name, command, RegistryValueKind.String);
                }
                else if (string.Equals(key.GetValue(Name) as string, command, StringComparison.OrdinalIgnoreCase))
                    key.DeleteValue(Name, false);
            }
        }
    }
}
