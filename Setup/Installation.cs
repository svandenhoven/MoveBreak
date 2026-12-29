using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Windows;
using Microsoft.Win32;
using static System.Environment;

namespace MoveBreak
{
    internal static class Installation
    {
        private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\MoveBreak";
        internal static readonly string Folder = Path.Combine(GetFolderPath(SpecialFolder.LocalApplicationData),
            "Programs", "MoveBreak");
        internal static readonly string Executable = Path.Combine(Folder, "MoveBreak.exe");
        internal static readonly string MenuLink = Path.Combine(GetFolderPath(SpecialFolder.Programs), "MoveBreak.lnk");
        internal static readonly string DesktopLink = Path.Combine(GetFolderPath(SpecialFolder.DesktopDirectory), "MoveBreak.lnk");

        // Setup and the installed tray app share one self-contained runtime and executable.
        internal static bool IsInstalledCopy => string.Equals(ProcessPath, Executable, StringComparison.OrdinalIgnoreCase);

        internal static void RunSetup(string mutexName)
        {
            string action = IsInstalledCopy ? "uninstall" : "install";
            try
            {
                bool launch;
                using (var guard = new Mutex(false, mutexName + ".Setup", out bool available))
                {
                    if (!available)
                    {
                        MessageBox.Show("Another MoveBreak setup window is already open.",
                            "MoveBreak Setup", MessageBoxButton.OK, MessageBoxImage.Information);
                        return;
                    }

                    if (IsInstalledCopy)
                    {
                        using var uninstallGuard = new Mutex(false, mutexName, out bool canRemove);
                        if (!canRemove)
                            throw new InvalidOperationException("Exit MoveBreak from the system tray before uninstalling.");
                        if (MessageBox.Show("Remove MoveBreak and its shortcuts? Your settings and break history will be kept.",
                            "Uninstall MoveBreak", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                            Uninstall();
                        return;
                    }

                    var window = new SetupWindow();
                    if (window.ShowDialog() != true) return;
                    using var appGuard = new Mutex(false, mutexName, out bool idle);
                    if (!idle) WaitForExit(appGuard);
                    Install(window.StartMenu.IsChecked == true, window.Desktop.IsChecked == true,
                        window.Startup.IsChecked == true);
                    launch = window.Launch.IsChecked == true;
                }

                if (launch)
                {
                    action = "launch";
                    Process.Start(new ProcessStartInfo(Executable) { WorkingDirectory = Folder })?.Dispose();
                }
                else
                {
                    MessageBox.Show($"MoveBreak was installed in {Folder}.", "MoveBreak Setup");
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException
                or Win32Exception or COMException or JsonException or InvalidOperationException or NotSupportedException)
            {
                MessageBox.Show($"Could not {action} MoveBreak.\n\n{ex.Message}", "MoveBreak Setup",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static void WaitForExit(Mutex appGuard)
        {
            const string manualExit = "Exit MoveBreak from the system tray and run setup again.";
            if (!File.Exists(Executable) || !EventWaitHandle.TryOpenExisting(App.UpdateExitEvent, out var request))
                throw new InvalidOperationException(manualExit);

            using (request)
                request.Set();

            try
            {
                if (!appGuard.WaitOne(TimeSpan.FromSeconds(10)))
                    throw new InvalidOperationException("MoveBreak did not close in time. " + manualExit);
            }
            catch (AbandonedMutexException)
            {
                // The previous process exited without releasing its mutex. We now own it.
            }
            // Keeping the handle open prevents another tray instance until installation finishes.
            appGuard.ReleaseMutex();
        }

        private static void Install(bool menu, bool desktop, bool startup)
        {
            string settingsPath = AppSettings.FilePath;
            var settings = File.Exists(settingsPath)
                ? JsonNode.Parse(File.ReadAllText(settingsPath)) as JsonObject
                    ?? throw new JsonException($"Invalid settings in {settingsPath}.")
                : new JsonObject();
            settings[nameof(AppSettings.StartWithWindows)] = startup;

            Directory.CreateDirectory(Folder);
            string staged = Path.Combine(Folder, Path.GetRandomFileName());
            try
            {
                File.Copy(ProcessPath ?? throw new InvalidOperationException("Cannot locate the setup executable."), staged);
                File.Move(staged, Executable, overwrite: true);
            }
            finally
            {
                File.Delete(staged);
            }

            using var key = Registry.CurrentUser.CreateSubKey(UninstallKey);
            key.SetValue("DisplayName", "MoveBreak");
            key.SetValue("DisplayVersion", App.AppVersion);
            key.SetValue("DisplayIcon", Executable);
            key.SetValue("InstallLocation", Folder);
            key.SetValue("UninstallString", $"\"{Executable}\" --uninstall");
            key.SetValue("NoModify", 1);
            key.SetValue("NoRepair", 1);

            Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)!);
            string temp = Path.Combine(Path.GetDirectoryName(settingsPath)!, Path.GetRandomFileName());
            try
            {
                File.WriteAllText(temp, settings.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
                File.Move(temp, settingsPath, overwrite: true);
            }
            finally
            {
                File.Delete(temp);
            }

            // Opting out also clears an earlier portable copy's MoveBreak sign-in entry.
            StartupManager.Apply(startup, startup ? Executable : null);
            SetShortcut(MenuLink, menu);
            SetShortcut(DesktopLink, desktop);
        }

        private static void SetShortcut(string path, bool enabled)
        {
            if (!enabled && !File.Exists(path)) return;
            var shellType = Type.GetTypeFromProgID("WScript.Shell")
                ?? throw new InvalidOperationException("Windows shortcut support is unavailable.");
            dynamic shell = Activator.CreateInstance(shellType)!;
            dynamic link = shell.CreateShortcut(path);
            if (File.Exists(path) && !string.Equals((string)link.TargetPath, Executable, StringComparison.OrdinalIgnoreCase))
            {
                if (enabled) throw new IOException($"A different shortcut already exists at {path}.");
                return;
            }
            if (!enabled)
            {
                File.Delete(path);
                return;
            }
            link.TargetPath = Executable;
            link.WorkingDirectory = Folder;
            link.Description = "MoveBreak";
            link.Save();
        }

        private static void Uninstall()
        {
            SetShortcut(MenuLink, false);
            SetShortcut(DesktopLink, false);
            StartupManager.Apply(false, Executable);

            // Windows locks the running image. Rename it first so cleanup cannot delete a reinstall.
            string pending = $@"MoveBreak\MoveBreak-{Guid.NewGuid():N}.tmp";
            string parent = Path.GetDirectoryName(Folder)!;
            string path = Path.Combine(parent, pending);
            File.Move(Executable, path);
            try
            {
                var cleanup = new ProcessStartInfo(Path.Combine(SystemDirectory, "cmd.exe"))
                {
                    WorkingDirectory = parent,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    Arguments = $"/d /q /s /c \"(for /L %i in (1,1,10) do (if exist {pending} " +
                        $"(\"%SystemRoot%\\System32\\ping.exe\" -n 2 127.0.0.1 >nul & del /q {pending}))) & rd MoveBreak\""
                };
                Process.Start(cleanup)?.Dispose();
            }
            catch (Win32Exception)
            {
                File.Move(path, Executable);
                throw;
            }
            Registry.CurrentUser.DeleteSubKey(UninstallKey, throwOnMissingSubKey: false);
        }
    }
}
