using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

internal sealed class RecentEntry
{
    public string Path;
    public string Title;
    public bool IsDirectory;
    public string LnkPath;
    public DateTime LastAccessUtc;
}

internal enum RecentDateBucket
{
    Today,
    Yesterday,
    EarlierThisWeek,
    Older
}

internal sealed class RecentBucketGroup
{
    public RecentDateBucket Bucket;
    public string Title;
    public List<RecentEntry> Entries;
}

/// <summary>
/// Reads Windows Recent Items (FOLDERID_Recent .lnk shortcuts). Writes via SHAddToRecentDocs
/// (system Recent + optional SHARD_APPIDINFO for Explorer / app jump lists).
/// </summary>
internal delegate string RecentResolveFn(string lnkPath);
internal delegate bool RecentExistsFn(string path);

internal sealed class RecentLnkStamp
{
    public string LnkPath;
    public DateTime StampUtc;
}

/// <summary>
/// In-memory Recent shortcut cache. Unchanged .lnk stamps reuse the last resolve.
/// Tests inject resolve/exists so they do not need Windows Recent COM.
/// </summary>
internal sealed class RecentScanCache
{
    private readonly Dictionary<string, Slot> _map = new Dictionary<string, Slot>(StringComparer.OrdinalIgnoreCase);
    private IList<RecentEntry> _snapshot = new List<RecentEntry>();
    private bool _hasSnapshot;

    public int ResolveCalls;
    public bool HasSnapshot { get { return _hasSnapshot; } }

    private sealed class Slot
    {
        public DateTime StampUtc;
        public string Target;
        public bool IsDirectory;
        public bool Live;
        public bool Resolved;
    }

    public IList<RecentEntry> Snapshot(int max)
    {
        return BuildListCopy(_snapshot, max);
    }

    public void Clear()
    {
        _map.Clear();
        _snapshot = new List<RecentEntry>();
        _hasSnapshot = false;
        ResolveCalls = 0;
    }

    public IList<RecentEntry> Build(
        IList<RecentLnkStamp> stamps,
        int max,
        RecentResolveFn resolve,
        RecentExistsFn dirExists,
        RecentExistsFn fileExists)
    {
        if (max < 1)
            max = RecentSource.Cap;
        if (stamps == null)
            stamps = new List<RecentLnkStamp>();

        HashSet<string> liveLnks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        List<RecentLnkStamp> ordered = new List<RecentLnkStamp>();
        for (int i = 0; i < stamps.Count; i++)
        {
            RecentLnkStamp s = stamps[i];
            if (s == null || string.IsNullOrEmpty(s.LnkPath))
                continue;
            liveLnks.Add(s.LnkPath);
            ordered.Add(s);
        }

        List<string> drop = new List<string>();
        foreach (KeyValuePair<string, Slot> kv in _map)
        {
            if (!liveLnks.Contains(kv.Key))
                drop.Add(kv.Key);
        }
        for (int i = 0; i < drop.Count; i++)
            _map.Remove(drop[i]);

        ordered.Sort(CompareStampNewestFirst);

        List<RecentEntry> raw = new List<RecentEntry>();
        HashSet<string> unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int uniqueLive = 0;

        for (int i = 0; i < ordered.Count; i++)
        {
            RecentLnkStamp stamp = ordered[i];
            Slot slot;
            bool hit = _map.TryGetValue(stamp.LnkPath, out slot) && slot != null && slot.Resolved
                && slot.StampUtc == stamp.StampUtc;
            if (!hit)
            {
                slot = ResolveSlot(stamp, resolve, dirExists, fileExists);
                _map[stamp.LnkPath] = slot;
            }
            else if (slot.Live && !string.IsNullOrEmpty(slot.Target))
            {
                bool stillLive = slot.IsDirectory ? SafeExists(dirExists, slot.Target) : SafeExists(fileExists, slot.Target);
                if (!stillLive)
                {
                    slot.Live = false;
                }
            }

            if (slot == null || !slot.Live || string.IsNullOrEmpty(slot.Target))
                continue;
            if (RecentSource.IsExecutable(slot.Target))
                continue;

            raw.Add(new RecentEntry
            {
                Path = slot.Target,
                Title = PinStore.TitleFromPath(slot.Target),
                IsDirectory = slot.IsDirectory,
                LnkPath = stamp.LnkPath,
                LastAccessUtc = stamp.StampUtc
            });

            string key = PinStore.Normalize(slot.Target);
            if (key != null && unique.Add(key))
                uniqueLive++;
            if (uniqueLive >= max)
                break;
        }

        IList<RecentEntry> built = RecentSource.BuildList(raw, max);
        _snapshot = built;
        _hasSnapshot = true;
        return built;
    }

    private Slot ResolveSlot(RecentLnkStamp stamp, RecentResolveFn resolve, RecentExistsFn dirExists, RecentExistsFn fileExists)
    {
        Slot slot = new Slot();
        slot.StampUtc = stamp.StampUtc;
        slot.Resolved = true;
        slot.Live = false;
        ResolveCalls++;
        string target = null;
        try
        {
            if (resolve != null)
                target = resolve(stamp.LnkPath);
        }
        catch
        {
            target = null;
        }
        if (string.IsNullOrEmpty(target) || RecentSource.IsExecutable(target))
            return slot;
        bool isDir = SafeExists(dirExists, target);
        bool isFile = !isDir && SafeExists(fileExists, target);
        if (!isDir && !isFile)
            return slot;
        slot.Target = target;
        slot.IsDirectory = isDir;
        slot.Live = true;
        return slot;
    }

    private static bool SafeExists(RecentExistsFn fn, string path)
    {
        if (fn == null || string.IsNullOrEmpty(path))
            return false;
        try { return fn(path); }
        catch { return false; }
    }

    private static int CompareStampNewestFirst(RecentLnkStamp a, RecentLnkStamp b)
    {
        int c = b.StampUtc.CompareTo(a.StampUtc);
        if (c != 0)
            return c;
        return string.Compare(a.LnkPath, b.LnkPath, StringComparison.OrdinalIgnoreCase);
    }

    private static IList<RecentEntry> BuildListCopy(IList<RecentEntry> src, int max)
    {
        List<RecentEntry> copy = new List<RecentEntry>();
        if (src == null)
            return copy;
        if (max < 1)
            max = RecentSource.Cap;
        for (int i = 0; i < src.Count && copy.Count < max; i++)
        {
            if (src[i] != null)
                copy.Add(src[i]);
        }
        return copy;
    }
}

internal static class RecentSource
{
    public const int DefaultCap = 36;

    private static int _cap = -1;

    /// <summary>Recent flyout cap — user-configurable via Prefs (default 36).</summary>
    public static int Cap
    {
        get
        {
            if (_cap < 1)
                _cap = Prefs.LoadRecentCap();
            return _cap;
        }
    }

    public static void SetCap(int cap)
    {
        if (cap < 6) cap = 6;
        if (cap > 200) cap = 200;
        _cap = cap;
        Prefs.SaveRecentCap(cap);
    }

    private static readonly object CacheLock = new object();
    private static readonly RecentScanCache SharedCache = new RecentScanCache();

    private const uint SHARD_PATHW = 0x00000003;
    /// <summary>SHARDAPPIDINFO: IShellItem* + AppUserModelID (shellapi.h).</summary>
    private const uint SHARD_APPIDINFO = 0x00000004;
    private const uint STGM_READ = 0x00000000;
    private const uint SLGP_RAWPATH = 0x4;
    private static readonly Guid IidShellItem = new Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE");

    public static IList<RecentEntry> Load(int max)
    {
        if (max < 1)
            max = Cap;
        string folder = null;
        try
        {
            folder = Environment.GetFolderPath(Environment.SpecialFolder.Recent);
        }
        catch
        {
            folder = null;
        }
        return LoadFromFolder(folder, max);
    }

    public static bool HasSnapshot()
    {
        lock (CacheLock)
            return SharedCache.HasSnapshot;
    }

    public static IList<RecentEntry> CachedList(int max)
    {
        lock (CacheLock)
            return SharedCache.Snapshot(max);
    }

    public static void ResetCache()
    {
        lock (CacheLock)
            SharedCache.Clear();
    }

    public static IList<RecentEntry> LoadFromFolder(string recentFolder, int max)
    {
        if (max < 1)
            max = Cap;
        List<RecentLnkStamp> stamps = EnumerateStamps(recentFolder);
        lock (CacheLock)
        {
            return SharedCache.Build(stamps, max, ResolveShortcutTarget, Directory.Exists, File.Exists);
        }
    }

    /// <summary>
    /// Resolve Recent items on a dedicated STA thread so IShellLink never blocks the UI.
    /// </summary>
    public static void LoadAsync(int max, Action<IList<RecentEntry>> done)
    {
        if (max < 1)
            max = Cap;

        Thread t = new Thread(delegate()
        {
            IList<RecentEntry> list = null;
            try
            {
                list = Load(max);
            }
            catch
            {
                list = CachedList(max);
            }
            if (done != null)
            {
                try { done(list); }
                catch { }
            }
        });
        t.IsBackground = true;
        t.SetApartmentState(ApartmentState.STA);
        t.Name = "QuickBrowse-Recent";
        t.Start();
    }

    internal static List<RecentLnkStamp> EnumerateStamps(string recentFolder)
    {
        List<RecentLnkStamp> stamps = new List<RecentLnkStamp>();
        if (string.IsNullOrEmpty(recentFolder) || !Directory.Exists(recentFolder))
            return stamps;
        FileInfo[] files;
        try
        {
            files = new DirectoryInfo(recentFolder).GetFiles("*.lnk");
        }
        catch
        {
            return stamps;
        }
        for (int i = 0; i < files.Length; i++)
        {
            FileInfo fi = files[i];
            if (fi == null)
                continue;
            DateTime stamp = DateTime.MinValue;
            try { stamp = fi.LastWriteTimeUtc; }
            catch { continue; }
            RecentLnkStamp s = new RecentLnkStamp();
            s.LnkPath = fi.FullName;
            s.StampUtc = stamp;
            stamps.Add(s);
        }
        return stamps;
    }

    /// <summary>
    /// Pure filter/dedupe/sort/cap for tests and LoadFromFolder.
    /// Drops .exe targets; keeps first occurrence after newest-first sort.
    /// </summary>
    public static IList<RecentEntry> BuildList(IList<RecentEntry> raw, int max)
    {
        List<RecentEntry> result = new List<RecentEntry>();
        if (raw == null || raw.Count == 0)
            return result;
        if (max < 1)
            max = Cap;

        List<RecentEntry> sorted = new List<RecentEntry>(raw.Count);
        for (int i = 0; i < raw.Count; i++)
        {
            RecentEntry e = raw[i];
            if (e == null || string.IsNullOrEmpty(e.Path))
                continue;
            if (IsExecutable(e.Path))
                continue;
            sorted.Add(e);
        }

        sorted.Sort(CompareNewestFirst);

        HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < sorted.Count && result.Count < max; i++)
        {
            RecentEntry e = sorted[i];
            string key = PinStore.Normalize(e.Path);
            if (key == null)
                continue;
            if (!seen.Add(key))
                continue;
            result.Add(new RecentEntry
            {
                Path = key,
                Title = string.IsNullOrEmpty(e.Title) ? PinStore.TitleFromPath(key) : e.Title,
                IsDirectory = e.IsDirectory,
                LnkPath = e.LnkPath,
                LastAccessUtc = e.LastAccessUtc
            });
        }
        return result;
    }

    public static bool IsExecutable(string path)
    {
        if (string.IsNullOrEmpty(path))
            return false;
        try
        {
            string ext = Path.GetExtension(path);
            return string.Equals(ext, ".exe", StringComparison.OrdinalIgnoreCase)
                || string.Equals(ext, ".com", StringComparison.OrdinalIgnoreCase)
                || string.Equals(ext, ".bat", StringComparison.OrdinalIgnoreCase)
                || string.Equals(ext, ".cmd", StringComparison.OrdinalIgnoreCase)
                || string.Equals(ext, ".msi", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public static void NotifyAccess(string path)
    {
        string norm = NormalizeExisting(path);
        if (norm == null)
            return;
        try
        {
            SHAddToRecentDocsPath(SHARD_PATHW, norm);
        }
        catch
        {
        }
    }

    /// <summary>Folder browse / open — system Recent + Explorer jump list.</summary>
    public static void NotifyFolderAccess(string path)
    {
        string norm = NormalizeExisting(path);
        if (norm == null)
            return;
        if (!Directory.Exists(norm))
            return;
        NotifyAccess(norm);
        NotifyAccessForApp(norm, AppIdResolver.ExplorerAppId);
    }

    /// <summary>File opened with the Windows default association — system Recent + handler jump list.</summary>
    public static void NotifyFileAccess(string path)
    {
        string norm = NormalizeExisting(path);
        if (norm == null)
            return;
        if (!File.Exists(norm))
            return;
        NotifyAccess(norm);
        string appId = AppIdResolver.ResolveForDocument(norm);
        if (!string.IsNullOrEmpty(appId))
            NotifyAccessForApp(norm, appId);
    }

    /// <summary>File opened in a specific app (Open with) — system Recent + that app's jump list.</summary>
    public static void NotifyFileOpenedWith(string path, string handlerExePath)
    {
        string norm = NormalizeExisting(path);
        if (norm == null)
            return;
        if (!File.Exists(norm) && !Directory.Exists(norm))
            return;
        NotifyAccess(norm);
        if (string.IsNullOrEmpty(handlerExePath))
            return;
        string appId = AppIdResolver.ResolveForExe(handlerExePath);
        if (!string.IsNullOrEmpty(appId))
            NotifyAccessForApp(norm, appId);
    }

    /// <summary>Adds path to the Automatic Destinations list for the given AppUserModelID.</summary>
    public static void NotifyAccessForApp(string path, string appUserModelId)
    {
        string norm = NormalizeExisting(path);
        if (norm == null || string.IsNullOrEmpty(appUserModelId))
            return;

        IntPtr psi = IntPtr.Zero;
        IntPtr pAppId = IntPtr.Zero;
        IntPtr pInfo = IntPtr.Zero;
        try
        {
            Guid iid = IidShellItem;
            int hr = SHCreateItemFromParsingName(norm, IntPtr.Zero, ref iid, out psi);
            if (hr != 0 || psi == IntPtr.Zero)
                return;

            pAppId = Marshal.StringToCoTaskMemUni(appUserModelId);
            SHARDAPPIDINFO info = new SHARDAPPIDINFO();
            info.psi = psi;
            info.pszAppID = pAppId;
            pInfo = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(SHARDAPPIDINFO)));
            Marshal.StructureToPtr(info, pInfo, false);
            SHAddToRecentDocsPtr(SHARD_APPIDINFO, pInfo);
        }
        catch
        {
        }
        finally
        {
            if (pInfo != IntPtr.Zero)
            {
                try { Marshal.FreeHGlobal(pInfo); }
                catch { }
            }
            if (pAppId != IntPtr.Zero)
            {
                try { Marshal.FreeCoTaskMem(pAppId); }
                catch { }
            }
            if (psi != IntPtr.Zero)
            {
                try { Marshal.Release(psi); }
                catch { }
            }
        }
    }

    /// <summary>Pure guard used by tests — returns normalized path or null when notify should no-op.</summary>
    public static string NormalizeForNotify(string path)
    {
        return NormalizeExisting(path);
    }

    private static string NormalizeExisting(string path)
    {
        string norm = PinStore.Normalize(path);
        if (norm == null || IsExecutable(norm))
            return null;
        try
        {
            if (!File.Exists(norm) && !Directory.Exists(norm))
                return null;
        }
        catch
        {
            return null;
        }
        return norm;
    }

    /// <summary>
    /// Legacy pin-row mapping — drops timestamps. Prefer keeping RecentEntry for the Recent panel.
    /// </summary>
    public static IList<PinEntry> ToPinEntries(IList<RecentEntry> recent)
    {
        List<PinEntry> list = new List<PinEntry>();
        if (recent == null)
            return list;
        for (int i = 0; i < recent.Count; i++)
        {
            RecentEntry e = recent[i];
            if (e == null)
                continue;
            list.Add(new PinEntry
            {
                Path = e.Path,
                Title = e.Title,
                IsDirectory = e.IsDirectory
            });
        }
        return list;
    }

    public static RecentDateBucket BucketFor(DateTime lastAccessUtc, DateTime nowLocal)
    {
        DateTime local = lastAccessUtc.Kind == DateTimeKind.Utc
            ? lastAccessUtc.ToLocalTime()
            : DateTime.SpecifyKind(lastAccessUtc, DateTimeKind.Local);
        DateTime today = nowLocal.Date;
        DateTime day = local.Date;
        if (day == today)
            return RecentDateBucket.Today;
        if (day == today.AddDays(-1))
            return RecentDateBucket.Yesterday;

        DayOfWeek first = CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;
        int delta = ((int)today.DayOfWeek - (int)first + 7) % 7;
        DateTime weekStart = today.AddDays(-delta);
        if (day >= weekStart && day < today.AddDays(-1))
            return RecentDateBucket.EarlierThisWeek;
        return RecentDateBucket.Older;
    }

    public static string BucketTitle(RecentDateBucket bucket)
    {
        switch (bucket)
        {
            case RecentDateBucket.Today: return "Today";
            case RecentDateBucket.Yesterday: return "Yesterday";
            case RecentDateBucket.EarlierThisWeek: return "Earlier this week";
            default: return "Older";
        }
    }

    /// <summary>
    /// Groups newest-first entries into Today / Yesterday / Earlier this week / Older.
    /// Empty buckets are omitted; order within each group is preserved.
    /// </summary>
    public static IList<RecentBucketGroup> GroupByDateBucket(IList<RecentEntry> entries)
    {
        return GroupByDateBucket(entries, DateTime.Now);
    }

    public static IList<RecentBucketGroup> GroupByDateBucket(IList<RecentEntry> entries, DateTime nowLocal)
    {
        List<RecentBucketGroup> groups = new List<RecentBucketGroup>();
        if (entries == null || entries.Count == 0)
            return groups;

        RecentBucketGroup[] slots = new RecentBucketGroup[4];
        for (int i = 0; i < entries.Count; i++)
        {
            RecentEntry e = entries[i];
            if (e == null || string.IsNullOrEmpty(e.Path))
                continue;
            RecentDateBucket bucket = BucketFor(e.LastAccessUtc, nowLocal);
            int idx = (int)bucket;
            if (slots[idx] == null)
            {
                slots[idx] = new RecentBucketGroup
                {
                    Bucket = bucket,
                    Title = BucketTitle(bucket),
                    Entries = new List<RecentEntry>()
                };
            }
            slots[idx].Entries.Add(e);
        }

        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] != null && slots[i].Entries.Count > 0)
                groups.Add(slots[i]);
        }
        return groups;
    }

    /// <summary>Relative / friendly stamp for tile meta (local display).</summary>
    public static string FormatRelativeTime(DateTime lastAccessUtc, DateTime nowUtc)
    {
        DateTime accessUtc = lastAccessUtc.Kind == DateTimeKind.Utc
            ? lastAccessUtc
            : lastAccessUtc.ToUniversalTime();
        DateTime now = nowUtc.Kind == DateTimeKind.Utc
            ? nowUtc
            : nowUtc.ToUniversalTime();
        TimeSpan age = now - accessUtc;
        if (age.TotalSeconds < 0)
            age = TimeSpan.Zero;

        if (age.TotalMinutes < 1)
            return "Just now";
        if (age.TotalMinutes < 60)
            return ((int)age.TotalMinutes).ToString(CultureInfo.InvariantCulture) + "m ago";
        if (age.TotalHours < 24 && accessUtc.ToLocalTime().Date == now.ToLocalTime().Date)
            return ((int)age.TotalHours).ToString(CultureInfo.InvariantCulture) + "h ago";

        DateTime local = accessUtc.ToLocalTime();
        DateTime today = now.ToLocalTime().Date;
        if (local.Date == today.AddDays(-1))
            return "Yesterday " + local.ToString("h:mm tt", CultureInfo.CurrentCulture);
        if (local.Date == today)
            return local.ToString("h:mm tt", CultureInfo.CurrentCulture);
        if (local.Year == today.Year)
            return local.ToString("MMM d", CultureInfo.CurrentCulture);
        return local.ToString("MMM d, yyyy", CultureInfo.CurrentCulture);
    }

    private static int CompareNewestFirst(RecentEntry a, RecentEntry b)
    {
        int c = b.LastAccessUtc.CompareTo(a.LastAccessUtc);
        if (c != 0)
            return c;
        return string.Compare(a.Path, b.Path, StringComparison.OrdinalIgnoreCase);
    }

    private static string ResolveShortcutTarget(string lnkPath)
    {
        if (string.IsNullOrEmpty(lnkPath))
            return null;
        IShellLinkW link = null;
        IPersistFile persist = null;
        try
        {
            link = (IShellLinkW)new ShellLinkCoClass();
            persist = (IPersistFile)link;
            persist.Load(lnkPath, STGM_READ);
            StringBuilder sb = new StringBuilder(260);
            link.GetPath(sb, sb.Capacity, IntPtr.Zero, SLGP_RAWPATH);
            string path = sb.ToString();
            if (string.IsNullOrEmpty(path))
            {
                sb.Length = 0;
                link.GetPath(sb, sb.Capacity, IntPtr.Zero, 0);
                path = sb.ToString();
            }
            return string.IsNullOrEmpty(path) ? null : path;
        }
        catch
        {
            return null;
        }
        finally
        {
            if (persist != null)
            {
                try { Marshal.ReleaseComObject(persist); }
                catch { }
            }
            if (link != null)
            {
                try { Marshal.ReleaseComObject(link); }
                catch { }
            }
        }
    }

    [DllImport("shell32.dll", EntryPoint = "SHAddToRecentDocs", CharSet = CharSet.Unicode)]
    private static extern void SHAddToRecentDocsPath(uint uFlags, string pv);

    [DllImport("shell32.dll", EntryPoint = "SHAddToRecentDocs")]
    private static extern void SHAddToRecentDocsPtr(uint uFlags, IntPtr pv);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
    private static extern int SHCreateItemFromParsingName(
        [MarshalAs(UnmanagedType.LPWStr)] string pszPath,
        IntPtr pbc,
        ref Guid riid,
        out IntPtr ppv);

    [StructLayout(LayoutKind.Sequential)]
    private struct SHARDAPPIDINFO
    {
        public IntPtr psi;
        public IntPtr pszAppID;
    }

    [ComImport]
    [Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLinkCoClass
    {
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cch, IntPtr pfd, uint fFlags);
        void GetIDList(out IntPtr ppidl);
        void SetIDList(IntPtr pidl);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cch);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cch);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cch);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
        void GetHotkey(out short pwHotkey);
        void SetHotkey(short wHotkey);
        void GetShowCmd(out int piShowCmd);
        void SetShowCmd(int iShowCmd);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath, int cch, out int piIcon);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, int dwReserved);
        void Resolve(IntPtr hwnd, int fFlags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("0000010b-0000-0000-C000-000000000046")]
    private interface IPersistFile
    {
        void GetClassID(out Guid pClassID);
        [PreserveSig]
        int IsDirty();
        void Load([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, uint dwMode);
        void Save([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, bool fRemember);
        void SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string pszFileName);
        void GetCurFile([MarshalAs(UnmanagedType.LPWStr)] out string ppszFileName);
    }
}
