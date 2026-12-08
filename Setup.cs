using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

static class Setup
{
    const string AppName = "Garima";
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\GarimaDesktopCompanion";
    static readonly string InstallDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Garima Desktop Companion");
    static readonly string AppPath = Path.Combine(InstallDirectory, "Garima.exe");
    static readonly string SetupPath = Path.Combine(InstallDirectory, "GarimaSetup.exe");
    static readonly string ShortcutPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Garima.lnk");

    [STAThread]
    static int Main(string[] arguments)
    {
        try
        {
            if (arguments.Length == 1 && arguments[0] == "/quiet-install")
            {
                Install();
            }
            else if (arguments.Length == 1 && arguments[0] == "/quiet-uninstall")
            {
                if (String.Equals(Assembly.GetExecutingAssembly().Location, SetupPath, StringComparison.OrdinalIgnoreCase))
                    return 2;
                Uninstall();
            }
            else if (arguments.Length == 2 && arguments[0] == "/finish-uninstall")
            {
                WaitForInstaller(Int32.Parse(arguments[1]));
                Uninstall();
                MessageBox.Show("Garima was removed from this Windows account.", AppName);
            }
            else if (arguments.Length == 1 && arguments[0] == "/uninstall")
            {
                if (MessageBox.Show("Remove Garima from this Windows account?", AppName,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    string temporarySetup = Path.Combine(Path.GetTempPath(), "GarimaUninstall-" + Guid.NewGuid() + ".exe");
                    File.Copy(Assembly.GetExecutingAssembly().Location, temporarySetup);
                    Process.Start(temporarySetup, "/finish-uninstall " + Process.GetCurrentProcess().Id);
                }
            }
            else if (MessageBox.Show("Install Garima for your Windows account? A Start menu shortcut will be added.",
                AppName, MessageBoxButtons.OKCancel, MessageBoxIcon.Information) == DialogResult.OK)
            {
                Install();
                Process.Start(AppPath);
            }
            return 0;
        }
        catch (Exception error)
        {
            if (arguments.Length == 1 && arguments[0].StartsWith("/quiet-", StringComparison.Ordinal))
                Console.Error.WriteLine(error);
            else
                MessageBox.Show(error.Message, "Garima setup", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }

    static void WaitForInstaller(int processId)
    {
        Process installer;
        try { installer = Process.GetProcessById(processId); }
        catch (ArgumentException) { return; }
        using (installer)
            if (!installer.WaitForExit(10000))
                throw new IOException("Close the original setup window and try again.");
    }

    static void Install()
    {
        Directory.CreateDirectory(InstallDirectory);
        if (File.Exists(AppPath)) EnsureAppClosed();
        using (Stream resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("Garima.exe"))
        using (Stream destination = File.Create(AppPath))
            resource.CopyTo(destination);

        string source = Assembly.GetExecutingAssembly().Location;
        if (!String.Equals(source, SetupPath, StringComparison.OrdinalIgnoreCase))
            File.Copy(source, SetupPath, true);

        Directory.CreateDirectory(Path.GetDirectoryName(ShortcutPath));
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic shortcut = shell.CreateShortcut(ShortcutPath);
        shortcut.TargetPath = AppPath;
        shortcut.WorkingDirectory = InstallDirectory;
        shortcut.Description = "Open Garima, your desktop companion";
        shortcut.Save();

        using (var key = Registry.CurrentUser.CreateSubKey(UninstallKey))
        {
            key.SetValue("DisplayName", "Garima Desktop Companion");
            key.SetValue("DisplayVersion", "1.0");
            key.SetValue("InstallLocation", InstallDirectory);
            key.SetValue("UninstallString", Quote(SetupPath) + " /uninstall");
            key.SetValue("NoModify", 1);
            key.SetValue("NoRepair", 1);
        }
    }

    static void EnsureAppClosed()
    {
        try
        {
            using (File.Open(AppPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
        }
        catch (IOException)
        {
            throw new IOException("Right-click Garima and choose Quit, then run setup again.");
        }
    }

    static void Uninstall()
    {
        if (File.Exists(AppPath)) EnsureAppClosed();
        using (var key = Registry.CurrentUser.OpenSubKey(RunKey, true))
        {
            if (key != null && String.Equals(key.GetValue("Desktop Companion") as string, Quote(AppPath), StringComparison.OrdinalIgnoreCase))
                key.DeleteValue("Desktop Companion", false);
        }
        File.Delete(ShortcutPath);
        File.Delete(AppPath);
        File.Delete(SetupPath);
        if (Directory.Exists(InstallDirectory) && Directory.GetFileSystemEntries(InstallDirectory).Length == 0)
            Directory.Delete(InstallDirectory);
        Registry.CurrentUser.DeleteSubKey(UninstallKey, false);
    }

    static string Quote(string text)
    {
        return "\"" + text + "\"";
    }
}
