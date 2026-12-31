using System;
using System.Diagnostics;
using System.IO;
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
    private static void Main(string[] args)
    {
        try
        {
            SetProcessDpiAwarenessContext(new IntPtr(-4));
        }
        catch
        {
        }
        WaitForRelaunch(args);
        bool created;
        Mutex mutex = new Mutex(true, @"Local\QuickBrowse", out created);
        if (!created)
        {
            for (int i = 0; i < 25 && !created; i++)
            {
                Thread.Sleep(100);
                try { mutex.Dispose(); } catch { }
                mutex = new Mutex(true, @"Local\QuickBrowse", out created);
            }
        }
        using (mutex)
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

    private static void WaitForRelaunch(string[] args)
    {
        int pid = 0;
        string[] all = args;
        if (all == null || all.Length == 0)
            all = Environment.GetCommandLineArgs();
        if (all != null)
        {
            for (int i = 0; i < all.Length - 1; i++)
            {
                if (string.Equals(all[i], "--wait-pid", StringComparison.OrdinalIgnoreCase))
                {
                    int.TryParse(all[i + 1], out pid);
                    break;
                }
            }
        }
        if (pid <= 0)
            return;
        try
        {
            Process p = Process.GetProcessById(pid);
            p.WaitForExit(8000);
        }
        catch { }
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
                if (!exists)
                    CreateShortcut(shortcut, exe);
                return;
            }
            // First run: Start with Windows stays off unless the user enables it.
            if (exists)
            {
                Directory.CreateDirectory(PrefDir());
                File.WriteAllText(pref, "on");
                return;
            }
            Directory.CreateDirectory(PrefDir());
            File.WriteAllText(pref, "off");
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
        string dir = Path.GetDirectoryName(exe) ?? "";
        ShellLinkWriter.Save(lnk, exe, dir, "QuickBrowse");
    }
}

internal static class ShellLinkWriter
{
    public static void Save(string lnk, string exe, string dir, string description)
    {
        IShellLinkW link = (IShellLinkW)new CShellLink();
        link.SetPath(exe);
        link.SetWorkingDirectory(dir ?? "");
        link.SetDescription(description ?? "");
        link.SetShowCmd(1);
        IPersistFile file = (IPersistFile)link;
        file.Save(lnk, true);
        Marshal.ReleaseComObject(link);
    }

    [ComImport]
    [Guid("00021401-0000-0000-C000-000000000046")]
    private class CShellLink { }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder pszFile, int cch, IntPtr pfd, uint fFlags);
        void GetIDList(out IntPtr ppidl);
        void SetIDList(IntPtr pidl);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder pszName, int cch);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder pszDir, int cch);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder pszArgs, int cch);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
        void GetHotkey(out short pwHotkey);
        void SetHotkey(short wHotkey);
        void GetShowCmd(out int piShowCmd);
        void SetShowCmd(int iShowCmd);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder pszIconPath, int cch, out int piIcon);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, uint dwReserved);
        void Resolve(IntPtr hwnd, uint fFlags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("0000010b-0000-0000-C000-000000000046")]
    private interface IPersistFile
    {
        void GetClassID(out Guid pClassID);
        [PreserveSig] int IsDirty();
        void Load([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, uint dwMode);
        void Save([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, [MarshalAs(UnmanagedType.Bool)] bool fRemember);
        void SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string pszFileName);
        void GetCurFile([MarshalAs(UnmanagedType.LPWStr)] out string ppszFileName);
    }
}
