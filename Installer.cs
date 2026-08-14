using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace StefanieInstaller
{
    internal static class Program
    {
        private const string ProductName = "Stefanie";
        private const string AppFileName = "Stefanie.exe";
        private const string UninstallerFileName = "Uninstall.exe";
        private const string PayloadResourceName = "Stefanie.Payload.exe";
        private const string AutoStartValueName = "StefanieDesktopPet";
        private const string RunRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string SettingsRegistryPath = @"Software\StefanieDesktopPet";
        private const string UninstallRegistryPath =
            @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Stefanie";
        private const int MoveFileDelayUntilReboot = 0x4;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool MoveFileEx(
            string existingFileName,
            string newFileName,
            int flags);

        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool unattended = HasArgument(args, "/silent") ||
                HasArgument(args, "/quiet");

            try
            {
                if (HasArgument(args, "/uninstall"))
                {
                    BeginUninstall(HasArgument(args, "/quiet"));
                    return;
                }

                if (args.Length >= 2 &&
                    string.Equals(args[0], "/cleanup", StringComparison.OrdinalIgnoreCase))
                {
                    CleanupInstallation(args[1], HasArgument(args, "/quiet"));
                    return;
                }

                Install(HasArgument(args, "/silent"));
            }
            catch (Exception exception)
            {
                WriteInstallerError(exception);
                if (!unattended)
                {
                    MessageBox.Show(
                        "操作未完成：\n" + exception.Message,
                        ProductName,
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }
                Environment.ExitCode = 1;
            }
        }

        private static void WriteInstallerError(Exception exception)
        {
            try
            {
                File.AppendAllText(
                    Path.Combine(Path.GetTempPath(), ProductName + "-Installer.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " +
                    exception.ToString() + Environment.NewLine);
            }
            catch { }
        }

        private static string InstallDirectory
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    ProductName);
            }
        }

        private static void Install(bool silent)
        {
            string installDirectory = InstallDirectory;
            string appPath = Path.Combine(installDirectory, AppFileName);
            string uninstallerPath = Path.Combine(installDirectory, UninstallerFileName);
            bool autoStartEnabled = ReadAutoStartPreference();

            Directory.CreateDirectory(installDirectory);
            StopRunningApp(appPath);
            ExtractPayload(appPath);

            string currentInstaller = Assembly.GetExecutingAssembly().Location;
            if (!string.Equals(
                currentInstaller,
                uninstallerPath,
                StringComparison.OrdinalIgnoreCase))
            {
                File.Copy(currentInstaller, uninstallerPath, true);
            }

            CreateShortcut(StartMenuShortcutPath, appPath);
            CreateShortcut(DesktopShortcutPath, appPath);
            RegisterUninstaller(appPath, uninstallerPath, installDirectory);

            if (autoStartEnabled)
                SetAutoStart(appPath, true);

            if (!silent)
            {
                DialogResult launch = MessageBox.Show(
                    "Stefanie 已安装到：\n" + installDirectory +
                    "\n\n是否立即启动？",
                    ProductName,
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Information);
                if (launch == DialogResult.Yes)
                    Process.Start(appPath);
            }
        }

        private static void ExtractPayload(string destination)
        {
            string temporaryPath = destination + ".new";
            Assembly assembly = Assembly.GetExecutingAssembly();
            using (Stream input = assembly.GetManifestResourceStream(PayloadResourceName))
            {
                if (input == null)
                    throw new InvalidOperationException("安装包中缺少 Stefanie 程序文件。");

                using (FileStream output = new FileStream(
                    temporaryPath,
                    FileMode.Create,
                    FileAccess.Write,
                    FileShare.None))
                {
                    input.CopyTo(output);
                }
            }

            if (File.Exists(destination))
                File.Delete(destination);
            File.Move(temporaryPath, destination);
        }

        private static void BeginUninstall(bool quiet)
        {
            if (!quiet)
            {
                DialogResult confirmation = MessageBox.Show(
                    "确定要卸载 Stefanie 吗？\n\n桌宠、快捷方式、自启动项和保存的设置都会被删除。",
                    ProductName,
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (confirmation != DialogResult.Yes)
                    return;
            }

            string temporaryUninstaller = Path.Combine(
                Path.GetTempPath(),
                "Stefanie-Uninstall-" + Guid.NewGuid().ToString("N") + ".exe");
            File.Copy(Assembly.GetExecutingAssembly().Location, temporaryUninstaller, true);

            ProcessStartInfo startInfo = new ProcessStartInfo();
            startInfo.FileName = temporaryUninstaller;
            startInfo.Arguments =
                "/cleanup \"" + InstallDirectory + "\"" + (quiet ? " /quiet" : "");
            startInfo.UseShellExecute = true;
            Process.Start(startInfo);
        }

        private static void CleanupInstallation(string installDirectory, bool quiet)
        {
            Thread.Sleep(800);
            string appPath = Path.Combine(installDirectory, AppFileName);
            StopRunningApp(appPath);

            DeleteIfExists(StartMenuShortcutPath);
            DeleteIfExists(DesktopShortcutPath);
            SetAutoStart(appPath, false);
            Registry.CurrentUser.DeleteSubKeyTree(SettingsRegistryPath, false);
            Registry.CurrentUser.DeleteSubKeyTree(UninstallRegistryPath, false);

            for (int attempt = 0; attempt < 20; attempt++)
            {
                try
                {
                    if (Directory.Exists(installDirectory))
                        Directory.Delete(installDirectory, true);
                    break;
                }
                catch (IOException)
                {
                    Thread.Sleep(200);
                }
                catch (UnauthorizedAccessException)
                {
                    Thread.Sleep(200);
                }
            }

            MoveFileEx(
                Assembly.GetExecutingAssembly().Location,
                null,
                MoveFileDelayUntilReboot);

            if (!quiet)
            {
                MessageBox.Show(
                    "Stefanie 已卸载。",
                    ProductName,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
        }

        private static void StopRunningApp(string expectedPath)
        {
            Process[] processes = Process.GetProcessesByName("Stefanie");
            foreach (Process process in processes)
            {
                try
                {
                    string path = process.MainModule.FileName;
                    if (!string.Equals(path, expectedPath, StringComparison.OrdinalIgnoreCase))
                        continue;
                    process.Kill();
                    process.WaitForExit(5000);
                }
                catch
                {
                }
                finally
                {
                    process.Dispose();
                }
            }
        }

        private static bool ReadAutoStartPreference()
        {
            using (RegistryKey settings =
                Registry.CurrentUser.OpenSubKey(SettingsRegistryPath, false))
            {
                if (settings != null)
                {
                    object value = settings.GetValue("AutoStart");
                    if (value != null)
                        return Convert.ToInt32(value) != 0;
                }
            }

            using (RegistryKey run =
                Registry.CurrentUser.OpenSubKey(RunRegistryPath, false))
            {
                return run != null && run.GetValue(AutoStartValueName) != null;
            }
        }

        private static void SetAutoStart(string appPath, bool enabled)
        {
            using (RegistryKey run = Registry.CurrentUser.CreateSubKey(RunRegistryPath))
            {
                if (run == null)
                    return;
                if (enabled)
                {
                    run.SetValue(
                        AutoStartValueName,
                        "\"" + appPath + "\"",
                        RegistryValueKind.String);
                }
                else
                {
                    run.DeleteValue(AutoStartValueName, false);
                }
            }
        }

        private static void RegisterUninstaller(
            string appPath,
            string uninstallerPath,
            string installDirectory)
        {
            using (RegistryKey key =
                Registry.CurrentUser.CreateSubKey(UninstallRegistryPath))
            {
                if (key == null)
                    return;
                key.SetValue("DisplayName", "Stefanie 桌宠", RegistryValueKind.String);
                key.SetValue("DisplayVersion", "1.0.0", RegistryValueKind.String);
                key.SetValue("Publisher", "Stefanie Desktop Pet", RegistryValueKind.String);
                key.SetValue("DisplayIcon", appPath + ",0", RegistryValueKind.String);
                key.SetValue("InstallLocation", installDirectory, RegistryValueKind.String);
                key.SetValue(
                    "UninstallString",
                    "\"" + uninstallerPath + "\" /uninstall",
                    RegistryValueKind.String);
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
        }

        private static string StartMenuShortcutPath
        {
            get
            {
                string programs = Environment.GetFolderPath(
                    Environment.SpecialFolder.Programs);
                return Path.Combine(programs, "Stefanie.lnk");
            }
        }

        private static string DesktopShortcutPath
        {
            get
            {
                string desktop = Environment.GetFolderPath(
                    Environment.SpecialFolder.DesktopDirectory);
                return Path.Combine(desktop, "Stefanie.lnk");
            }
        }

        private static void CreateShortcut(string shortcutPath, string appPath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(shortcutPath));
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null)
                return;

            object shellObject = Activator.CreateInstance(shellType);
            dynamic shell = shellObject;
            dynamic shortcut = shell.CreateShortcut(shortcutPath);
            shortcut.TargetPath = appPath;
            shortcut.WorkingDirectory = Path.GetDirectoryName(appPath);
            shortcut.IconLocation = appPath + ",0";
            shortcut.Description = "Stefanie 桌面宠物";
            shortcut.Save();
            Marshal.FinalReleaseComObject(shortcut);
            Marshal.FinalReleaseComObject(shellObject);
        }

        private static void DeleteIfExists(string path)
        {
            if (File.Exists(path))
                File.Delete(path);
        }

        private static bool HasArgument(string[] args, string expected)
        {
            foreach (string argument in args)
            {
                if (string.Equals(argument, expected, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }
    }
}
