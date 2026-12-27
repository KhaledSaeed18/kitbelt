using System.Runtime.InteropServices;

namespace Kitbelt.Core;

/// <param name="Id">What Windows calls it. It starts the app, also one from the Store.</param>
public sealed record InstalledApp(string Name, string Id)
{
    /// <summary>What to open to start it.</summary>
    public string Target => $@"shell:AppsFolder\{Id}";
}

/// <summary>The apps of the start menu.</summary>
public static class InstalledApps
{
    private const uint NameForPeople = 0;
    private const uint NameInFolder = 0x80018001;

    /// <summary>Takes up to a second, so call it outside the thread of the window.</summary>
    public static IReadOnlyList<InstalledApp> Read()
    {
        try
        {
            return Clean(All());
        }
        catch (Exception problem) when (problem is COMException or InvalidCastException or IOException or UnauthorizedAccessException)
        {
            // Search still finds everything else.
            return [];
        }
    }

    /// <summary>Installers also put web pages, manuals and what removes the app into the start menu.</summary>
    internal static IReadOnlyList<InstalledApp> Clean(IEnumerable<InstalledApp> apps) =>
    [
        .. apps
            .Where(app => app.Name.Length > 0 && !IsOther(app))
            .DistinctBy(app => app.Name, StringComparer.CurrentCultureIgnoreCase)
            .OrderBy(app => app.Name, StringComparer.CurrentCultureIgnoreCase),
    ];

    private static bool IsOther(InstalledApp app) =>
        app.Name.StartsWith("Uninstall", StringComparison.OrdinalIgnoreCase)
        || app.Id.StartsWith("http:", StringComparison.OrdinalIgnoreCase)
        || app.Id.StartsWith("https:", StringComparison.OrdinalIgnoreCase)
        || Path.GetExtension(app.Id).ToLowerInvariant() is ".txt" or ".htm" or ".html" or ".pdf" or ".chm" or ".url" or ".rtf" or ".md";

    private static List<InstalledApp> All()
    {
        var folderId = typeof(IShellItem).GUID;
        SHCreateItemFromParsingName("shell:AppsFolder", 0, ref folderId, out var folder);

        var itemsHandler = new Guid("94f60519-2850-4924-aa5a-d15e84868039");
        var listId = typeof(IEnumShellItems).GUID;
        folder.BindToHandler(0, ref itemsHandler, ref listId, out var found);

        var items = (IEnumShellItems)found;
        var apps = new List<InstalledApp>();

        while (items.Next(1, out var item, out var count) == 0 && count == 1)
        {
            if (NameOf(item, NameForPeople) is { } name && NameOf(item, NameInFolder) is { } id)
            {
                apps.Add(new(name.Trim(), id));
            }
        }

        return apps;
    }

    private static string? NameOf(IShellItem item, uint kind)
    {
        if (item.GetDisplayName(kind, out var text) != 0)
        {
            return null;
        }

        try
        {
            return Marshal.PtrToStringUni(text);
        }
        finally
        {
            Marshal.FreeCoTaskMem(text);
        }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    private static extern void SHCreateItemFromParsingName(string path, nint context, ref Guid type, out IShellItem item);

    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItem
    {
        void BindToHandler(nint context, ref Guid handler, ref Guid type, [MarshalAs(UnmanagedType.Interface)] out object found);

        void GetParent(out IShellItem parent);

        [PreserveSig]
        int GetDisplayName(uint kind, out nint name);
    }

    [ComImport, Guid("70629033-e363-4a28-a567-0db78006e6d7"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IEnumShellItems
    {
        [PreserveSig]
        int Next(uint count, out IShellItem item, out uint fetched);
    }
}
