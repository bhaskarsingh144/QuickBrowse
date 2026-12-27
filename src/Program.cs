using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

internal static class Program
{
    private const string ShortcutName = "QuickBrowse.lnk";

    [DllImport("user32.dll")]
    private static extern bool SetProcessDpiAwarenessContext(IntPtr value);

    [STAThread]
    private static void Main()
    {
        try
        {
            SetProcessDpiAwarenessContext(new IntPtr(-4));
        }
        catch
        {
        }
        bool created;
        using (Mutex mutex = new Mutex(true, @"Local\QuickBrowse", out created))
        {
            if (!created)
                return;
            EnsureStartup();
            CrashLog.EnsureReady();
            bool uncleanPrior = CrashNotify.DetectUncleanPriorSession();
            bool unackedFatal = CrashNotify.HasUnackedFatal();
            CrashNotify.MarkSessionRunning();
            CrashLog.WriteInfo("Session start");
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += OnThreadException;
            AppDomain.CurrentDomain.UnhandledException += OnUnhandled;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            // After visual styles so MessageBox matches app chrome; before Run so user sees it first.
            CrashNotify.ShowStartupIfNeeded(uncleanPrior, unackedFatal);
            SystemEvents.SessionEnding += OnSessionEnding;
            try
            {
                Application.Run(new ShellHost());
            }
            catch (Exception ex)
            {
                LogCrash(ex);
                throw;
            }
            finally
            {
                try { SystemEvents.SessionEnding -= OnSessionEnding; } catch { }
                CrashNotify.MarkSessionEnded();
                CrashLog.WriteInfo("Session end");
            }
        }
    }

    private static void OnThreadException(object sender, ThreadExceptionEventArgs e)
    {
        // UI-thread unhandled: offer restart, continue, or exit.
        LogCrash(e.Exception, true);
    }

    private static void OnUnhandled(object sender, UnhandledExceptionEventArgs e)
    {
        // Process is usually ending — restart or exit (no continue).
        LogCrash(e.ExceptionObject as Exception, false);
    }

    /// <summary>Unhandled / fatal — log, alert with dynamic title/body, optionally restart.</summary>
    internal static void LogCrash(Exception ex)
    {
        LogCrash(ex, false);
    }

    internal static void LogCrash(Exception ex, bool offerContinue)
    {
        CrashLog.WriteFatal(ex, "unhandled");
        CrashNotify.ShowFatalNow(ex, offerContinue);
    }

    /// <summary>Recoverable error — appends to app.log only.</summary>
    internal static void LogError(Exception ex, string context)
    {
        CrashLog.WriteError(ex, context);
    }

    /// <summary>Logoff / reboot — clear running flag so next boot is not “unclean”.</summary>
    private static void OnSessionEnding(object sender, SessionEndingEventArgs e)
    {
        try { CrashNotify.MarkSessionEnded(); }
        catch { }
        try { CrashLog.WriteInfo("Session ending (" + e.Reason + ")"); }
        catch { }
    }

    private static string StartupDir()
    {
        return Environment.GetFolderPath(Environment.SpecialFolder.Startup);
    }

    private static string ShortcutPath()
    {
        return Path.Combine(StartupDir(), ShortcutName);
    }

    private static string PrefDir()
    {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "QuickBrowse");
    }

    private static string StartupPrefPath()
    {
        return Path.Combine(PrefDir(), "startup.txt");
    }

    /// <summary>True when the Startup-folder shortcut exists or the pref says on.</summary>
    public static bool StartWithWindowsEnabled()
    {
        try
        {
            string choice = ReadChoice(StartupPrefPath());
            if (choice == "on")
                return true;
            if (choice == "off")
                return false;
            return File.Exists(ShortcutPath());
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Create/remove the Startup shortcut and persist the choice.</summary>
    public static void SetStartWithWindows(bool enable)
    {
        try
        {
            string exe = Application.ExecutablePath;
            if (string.IsNullOrEmpty(exe))
                return;
            string shortcut = ShortcutPath();
            Directory.CreateDirectory(PrefDir());
            if (enable)
            {
                CreateShortcut(shortcut, exe);
                File.WriteAllText(StartupPrefPath(), "on");
            }
            else
            {
                try { if (File.Exists(shortcut)) File.Delete(shortcut); } catch { }
                File.WriteAllText(StartupPrefPath(), "off");
            }
        }
        catch
        {
        }
    }

    private static void EnsureStartup()
    {
        try
        {
            string exe = Application.ExecutablePath;
            if (string.IsNullOrEmpty(exe))
                return;
            string shortcut = ShortcutPath();
            string pref = StartupPrefPath();
            string choice = ReadChoice(pref);
            bool exists = File.Exists(shortcut);
            if (choice == "off")
                return;
            if (choice == "on")
            {
                if (exists)
                    return;
                Directory.CreateDirectory(PrefDir());
                File.WriteAllText(pref, "off");
                return;
            }
            if (!exists)
                CreateShortcut(shortcut, exe);
            if (File.Exists(shortcut))
            {
                Directory.CreateDirectory(PrefDir());
                File.WriteAllText(pref, "on");
            }
        }
        catch
        {
        }
    }

    private static string ReadChoice(string pref)
    {
        try
        {
            if (!File.Exists(pref))
                return "";
            string text = File.ReadAllText(pref).Trim().ToLowerInvariant();
            if (text == "on" || text == "off")
                return text;
        }
        catch
        {
        }
        return "";
    }

    private static void CreateShortcut(string lnk, string exe)
    {
        Type shellType = Type.GetTypeFromProgID("WScript.Shell");
        if (shellType == null)
            return;
        object shell = Activator.CreateInstance(shellType);
        object shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
        Type shortcutType = shortcut.GetType();
        string dir = Path.GetDirectoryName(exe);
        shortcutType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { exe });
        shortcutType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { dir ?? "" });
        shortcutType.InvokeMember("WindowStyle", BindingFlags.SetProperty, null, shortcut, new object[] { 1 });
        shortcutType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { "QuickBrowse" });
        shortcutType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
    }
}
