using System.Runtime.InteropServices;
using Kitbelt.Core;

namespace Kitbelt.Native;

/// <summary>
/// Reads what a window consists of, with UI Automation, the part of Windows that screen readers use as well.
/// It never asks for the value of a box, because that can be a password.
/// </summary>
internal static class PartReader
{
    // https://learn.microsoft.com/windows/win32/winauto/uiauto-automation-element-propids
    private const int Place = 30001;
    private const int Role = 30004;
    private const int Name = 30005;
    private const int Id = 30011;
    private const int IsOffScreen = 30022;

    // Enough for any window, and it ends for an app that never does.
    private const int Most = 20_000;

    /// <param name="all">The part of the desktop with all screens. Places are counted from its start.</param>
    /// <returns>Empty when the app says nothing, such as one that runs as administrator.</returns>
    public static IReadOnlyList<ScreenPart> Read(FoundWindow window, ScreenArea all)
    {
        try
        {
            const int everythingInIt = 7;
            const int onlyWhatWasRead = 0;
            var automation = (IAutomation)Activator.CreateInstance(
                Type.GetTypeFromCLSID(new Guid("e22ad333-b25f-460c-83d0-0581107395c9"), throwOnError: true)!)!;
            var request = automation.CreateCacheRequest();

            foreach (var property in (int[])[Place, Role, Name, Id, IsOffScreen])
            {
                request.AddProperty(property);
            }

            // In one go, because every question to another app takes time.
            request.SetTreeScope(everythingInIt);
            request.SetElementMode(onlyWhatWasRead);
            request.SetTreeFilter(automation.GetControlViewCondition());

            var parts = new List<ScreenPart>();
            Add(automation.ElementFromHandleBuildCache(window.Handle, request), window, all, parts);
            return parts;
        }
        catch (Exception problem) when (problem is COMException or UnauthorizedAccessException or TimeoutException or InvalidCastException)
        {
            return [];
        }
    }

    private static void Add(IElement element, FoundWindow window, ScreenArea all, List<ScreenPart> parts)
    {
        // Not one method that calls itself, because a page can be nested very deep.
        var next = new Stack<IElement>([element]);

        while (next.TryPop(out var current) && parts.Count < Most)
        {
            // The window itself comes first. Windows counts the invisible edge for resizing as a part of it.
            var area = parts.Count == 0 ? window.Area : AreaOf(current, all);

            if (area is { } found && current.GetCachedPropertyValue(IsOffScreen) is not true)
            {
                parts.Add(new(TextOf(current, Role), TextOf(current, Name), TextOf(current, Id), found));
            }

            if (current.GetCachedChildren() is { } children)
            {
                for (var at = children.GetLength() - 1; at >= 0; at--)
                {
                    next.Push(children.GetElement(at));
                }
            }
        }
    }

    private static ScreenArea? AreaOf(IElement element, ScreenArea all) =>
        element.GetCachedPropertyValue(Place) is double[] { Length: 4 } place
            && place.All(double.IsFinite) && place[2] >= 1 && place[3] >= 1
            ? new((int)place[0] - all.Left, (int)place[1] - all.Top, (int)place[2], (int)place[3])
            : null;

    private static string TextOf(IElement element, int property) => element.GetCachedPropertyValue(property) as string ?? "";

    // Only the methods that are used have a name. The others keep the order that Windows expects.
    [ComImport, Guid("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAutomation
    {
        void Unused1();
        void Unused2();
        void Unused3();
        void Unused4();
        void Unused5();
        void Unused6();
        void Unused7();
        IElement ElementFromHandleBuildCache(nint window, ICacheRequest request);
        void Unused9();
        void Unused10();
        void Unused11();
        void Unused12();
        void Unused13();
        void Unused14();
        void Unused15();
        [return: MarshalAs(UnmanagedType.IUnknown)]
        object GetControlViewCondition();
        void Unused17();
        ICacheRequest CreateCacheRequest();
    }

    [ComImport, Guid("d22108aa-8ac5-49a5-837b-37bbb3d7591e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IElement
    {
        void Unused1();
        void Unused2();
        void Unused3();
        void Unused4();
        void Unused5();
        void Unused6();
        void Unused7();
        void Unused8();
        void Unused9();
        object? GetCachedPropertyValue(int property);
        void Unused11();
        void Unused12();
        void Unused13();
        void Unused14();
        void Unused15();
        void Unused16();
        IElements? GetCachedChildren();
    }

    [ComImport, Guid("14314595-b4bc-4055-95f2-58f2e42c9855"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IElements
    {
        int GetLength();
        IElement GetElement(int at);
    }

    [ComImport, Guid("b32a92b5-bc25-4078-9c08-d7ee95c48e03"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ICacheRequest
    {
        void AddProperty(int property);
        void Unused2();
        void Unused3();
        void Unused4();
        void SetTreeScope(int scope);
        void Unused6();
        void SetTreeFilter([MarshalAs(UnmanagedType.IUnknown)] object condition);
        void Unused8();
        void SetElementMode(int mode);
    }
}
