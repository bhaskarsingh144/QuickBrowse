using System;
using System.Collections.Generic;
using System.IO;

internal sealed class DirEntry
{
    public string Name;
    public string FullPath;
    public bool IsDirectory;
    public bool IsDrive;
    public long Length;
    public DateTime LastWriteTime;
    public string TypeName;
    public bool HasSize;
    public bool HasDate;
}

internal sealed class DirectoryListing
{
    public string Path;
    public string Error;
    public IList<DirEntry> Entries;
}

internal static class DirectoryModel
{
    public static DirectoryListing ListThisPc()
    {
        DirectoryListing result = new DirectoryListing();
        result.Path = "This PC";
        result.Entries = new List<DirEntry>();
        try
        {
            foreach (DriveInfo drive in DriveInfo.GetDrives())
            {
                if (!drive.IsReady)
                    continue;
                string label = drive.Name.TrimEnd('\\');
                try
                {
                    if (!string.IsNullOrEmpty(drive.VolumeLabel))
                        label = drive.VolumeLabel + " (" + drive.Name.TrimEnd('\\') + ")";
                }
                catch
                {
                }
                DirEntry entry = new DirEntry
                {
                    Name = label,
                    FullPath = drive.RootDirectory.FullName,
                    IsDirectory = true,
                    IsDrive = true,
                    TypeName = "Drive",
                    HasSize = false,
                    HasDate = false
                };
                try
                {
                    entry.LastWriteTime = drive.RootDirectory.LastWriteTime;
                    entry.HasDate = true;
                }
                catch
                {
                }
                result.Entries.Add(entry);
            }
            SortEntries((List<DirEntry>)result.Entries);
        }
        catch (Exception ex)
        {
            result.Error = ex.Message;
        }
        return result;
    }

    public static DirectoryListing ListPath(string path)
    {
        return ListPath(path, false);
    }

    public static DirectoryListing ListPath(string path, bool showHidden)
    {
        DirectoryListing result = new DirectoryListing();
        result.Path = path;
        result.Entries = new List<DirEntry>();
        if (string.IsNullOrEmpty(path))
        {
            result.Error = "Path is empty.";
            return result;
        }
        try
        {
            if (!Directory.Exists(path))
            {
                result.Error = "Folder not found.";
                return result;
            }
            DirectoryInfo root = new DirectoryInfo(path);
            foreach (DirectoryInfo dir in root.GetDirectories())
            {
                if (ShouldSkip(dir.Attributes, showHidden))
                    continue;
                result.Entries.Add(new DirEntry
                {
                    Name = dir.Name,
                    FullPath = dir.FullName,
                    IsDirectory = true,
                    TypeName = "File folder",
                    LastWriteTime = dir.LastWriteTime,
                    HasDate = true,
                    HasSize = false
                });
            }
            foreach (FileInfo file in root.GetFiles())
            {
                if (ShouldSkip(file.Attributes, showHidden))
                    continue;
                result.Entries.Add(new DirEntry
                {
                    Name = file.Name,
                    FullPath = file.FullName,
                    IsDirectory = false,
                    TypeName = TypeLabel(file),
                    Length = file.Length,
                    LastWriteTime = file.LastWriteTime,
                    HasDate = true,
                    HasSize = true
                });
            }
            SortEntries((List<DirEntry>)result.Entries);
        }
        catch (UnauthorizedAccessException)
        {
            result.Error = "Access denied.";
        }
        catch (Exception ex)
        {
            result.Error = ex.Message;
        }
        return result;
    }

    public static void SortEntries(List<DirEntry> entries)
    {
        if (entries == null)
            return;
        entries.Sort(CompareEntries);
    }

    public static int CompareEntries(DirEntry a, DirEntry b)
    {
        if (a == null && b == null)
            return 0;
        if (a == null)
            return 1;
        if (b == null)
            return -1;
        if (a.IsDirectory != b.IsDirectory)
            return a.IsDirectory ? -1 : 1;
        return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
    }

    public static int CompareByColumn(DirEntry a, DirEntry b, int column, bool ascending)
    {
        int dir = ascending ? 1 : -1;
        if (a == null && b == null)
            return 0;
        if (a == null)
            return 1;
        if (b == null)
            return -1;
        // Folders first always.
        if (a.IsDirectory != b.IsDirectory)
            return a.IsDirectory ? -1 : 1;

        int cmp;
        switch (column)
        {
            case 1: // Date
                cmp = a.LastWriteTime.CompareTo(b.LastWriteTime);
                break;
            case 2: // Type
                cmp = string.Compare(a.TypeName ?? "", b.TypeName ?? "", StringComparison.OrdinalIgnoreCase);
                break;
            case 3: // Size
                cmp = a.Length.CompareTo(b.Length);
                break;
            default:
                cmp = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                break;
        }
        if (cmp == 0)
            cmp = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        return cmp * dir;
    }

    public static string ParentPath(string path)
    {
        if (string.IsNullOrEmpty(path))
            return null;
        try
        {
            DirectoryInfo parent = Directory.GetParent(path);
            if (parent == null)
                return null;
            return parent.FullName;
        }
        catch
        {
            return null;
        }
    }

    public static string FormatBytes(long bytes)
    {
        if (bytes < 1024)
            return bytes + " B";
        double kb = bytes / 1024.0;
        if (kb < 1024)
            return kb.ToString("0.#") + " KB";
        double mb = kb / 1024.0;
        if (mb < 1024)
            return mb.ToString("0.#") + " MB";
        double gb = mb / 1024.0;
        return gb.ToString("0.##") + " GB";
    }

    public static string FormatDate(DirEntry entry)
    {
        if (entry == null || !entry.HasDate || entry.LastWriteTime == DateTime.MinValue)
            return "";
        return entry.LastWriteTime.ToString("g");
    }

    public static string FormatSize(DirEntry entry)
    {
        if (entry == null || entry.IsDirectory || !entry.HasSize)
            return "";
        return FormatBytes(entry.Length);
    }

    private static string TypeLabel(FileInfo file)
    {
        string ext = file.Extension;
        if (string.IsNullOrEmpty(ext))
            return "File";
        return ext.TrimStart('.').ToUpperInvariant() + " File";
    }

    /// <summary>
    /// Always skip System (and Hidden+System protected files).
    /// When <paramref name="showHidden"/> is false, also skip Hidden-only items.
    /// </summary>
    internal static bool ShouldSkip(FileAttributes attrs, bool showHidden)
    {
        if ((attrs & FileAttributes.System) != 0)
            return true;
        if ((attrs & FileAttributes.Hidden) != 0 && !showHidden)
            return true;
        return false;
    }
}

/// <summary>
/// In-memory folder listing cache for instant place switches.
/// Key is path + show-hidden; folder last-write is stored with the listing.
/// </summary>
internal static class ListingCache
{
    private sealed class Slot
    {
        public DateTime StampUtc;
        public DirectoryListing Listing;
    }

    private static readonly object Gate = new object();
    private static readonly Dictionary<string, Slot> Map = new Dictionary<string, Slot>(StringComparer.OrdinalIgnoreCase);
    private const int MaxSlots = 24;

    public static string MakeKey(bool thisPc, string path, bool showHidden)
    {
        string p = thisPc ? "ThisPC" : (path ?? "");
        return (showHidden ? "H|" : "V|") + p;
    }

    public static DateTime FolderStamp(bool thisPc, string path)
    {
        if (thisPc || string.IsNullOrEmpty(path))
            return DateTime.MinValue;
        try
        {
            if (!Directory.Exists(path))
                return DateTime.MinValue;
            return Directory.GetLastWriteTimeUtc(path);
        }
        catch
        {
            return DateTime.MinValue;
        }
    }

    public static bool TryGet(string key, out DirectoryListing listing, out DateTime stampUtc)
    {
        listing = null;
        stampUtc = DateTime.MinValue;
        if (string.IsNullOrEmpty(key))
            return false;
        lock (Gate)
        {
            Slot slot;
            if (!Map.TryGetValue(key, out slot) || slot == null || slot.Listing == null)
                return false;
            listing = Clone(slot.Listing);
            stampUtc = slot.StampUtc;
            return listing != null;
        }
    }

    public static void Store(string key, DateTime stampUtc, DirectoryListing listing)
    {
        if (string.IsNullOrEmpty(key) || listing == null)
            return;
        lock (Gate)
        {
            if (Map.Count >= MaxSlots && !Map.ContainsKey(key))
            {
                string first = null;
                foreach (string k in Map.Keys)
                {
                    first = k;
                    break;
                }
                if (first != null)
                    Map.Remove(first);
            }
            Slot slot = new Slot();
            slot.StampUtc = stampUtc;
            slot.Listing = Clone(listing);
            Map[key] = slot;
        }
    }

    public static void Clear()
    {
        lock (Gate)
            Map.Clear();
    }

    public static bool SameListing(DirectoryListing a, DirectoryListing b)
    {
        if (a == null || b == null)
            return false;
        if (!string.Equals(a.Error ?? "", b.Error ?? "", StringComparison.Ordinal))
            return false;
        if (!string.Equals(a.Path ?? "", b.Path ?? "", StringComparison.OrdinalIgnoreCase))
            return false;
        IList<DirEntry> ea = a.Entries;
        IList<DirEntry> eb = b.Entries;
        int ca = ea == null ? 0 : ea.Count;
        int cb = eb == null ? 0 : eb.Count;
        if (ca != cb)
            return false;
        for (int i = 0; i < ca; i++)
        {
            DirEntry x = ea[i];
            DirEntry y = eb[i];
            if (x == null || y == null)
            {
                if (x != y)
                    return false;
                continue;
            }
            if (x.IsDirectory != y.IsDirectory || x.IsDrive != y.IsDrive)
                return false;
            if (x.Length != y.Length)
                return false;
            if (x.LastWriteTime != y.LastWriteTime)
                return false;
            if (!string.Equals(x.FullPath ?? "", y.FullPath ?? "", StringComparison.OrdinalIgnoreCase))
                return false;
            if (!string.Equals(x.Name ?? "", y.Name ?? "", StringComparison.Ordinal))
                return false;
        }
        return true;
    }

    public static DirectoryListing Clone(DirectoryListing src)
    {
        if (src == null)
            return null;
        DirectoryListing copy = new DirectoryListing();
        copy.Path = src.Path;
        copy.Error = src.Error;
        copy.Entries = new List<DirEntry>();
        if (src.Entries == null)
            return copy;
        for (int i = 0; i < src.Entries.Count; i++)
        {
            DirEntry e = src.Entries[i];
            if (e == null)
                continue;
            DirEntry c = new DirEntry();
            c.Name = e.Name;
            c.FullPath = e.FullPath;
            c.IsDirectory = e.IsDirectory;
            c.IsDrive = e.IsDrive;
            c.Length = e.Length;
            c.LastWriteTime = e.LastWriteTime;
            c.TypeName = e.TypeName;
            c.HasSize = e.HasSize;
            c.HasDate = e.HasDate;
            copy.Entries.Add(c);
        }
        return copy;
    }
}
