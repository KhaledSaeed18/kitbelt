using System.Runtime.InteropServices;

namespace Kitbelt.Tools.Prompts;

/// <summary>
/// Moves files to the Recycle Bin, and leaves them alone where there is none, such as on a network drive.
/// Windows would delete them for good there without a word.
/// </summary>
internal static class RecycleBin
{
    private const int Cancelled = unchecked((int)0x80004004);

    /// <summary>Takes a moment, so don't call it on the thread of a window.</summary>
    /// <returns>False when the file can't go there. It is still in its place then.</returns>
    /// <exception cref="IOException">Windows can't move the file right now.</exception>
    public static bool TryMove(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("The file is already gone.");
        }

        var isPossible = false;
        Exception? problem = null;

        // This part of Windows wants a thread of its own kind.
        var thread = new Thread(() =>
        {
            try
            {
                isPossible = Move(path);
            }
            catch (Exception mistake)
            {
                problem = mistake;
            }
        });
        thread.TrySetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        return problem is null ? isPossible : throw new IOException(problem.Message, problem);
    }

    private static bool Move(string path)
    {
        const uint silent = 0x4;
        const uint noConfirmation = 0x10;
        const uint allowUndo = 0x40;
        const uint noErrorWindow = 0x400;
        const uint recycle = 0x80000;

        var itemId = typeof(IShellItem).GUID;
        SHCreateItemFromParsingName(path, 0, ref itemId, out var item);
        var operation = (IFileOperation)new FileOperation();
        var watcher = new Watcher();

        operation.SetOperationFlags(silent | noConfirmation | allowUndo | noErrorWindow | recycle);
        operation.DeleteItem(item, watcher);
        var result = operation.PerformOperations();

        if (watcher.IsRefused)
        {
            return false;
        }

        Marshal.ThrowExceptionForHR(watcher.Result);
        Marshal.ThrowExceptionForHR(result);
        return !File.Exists(path) ? true : throw new IOException("Another program may be using the file.");
    }

    /// <summary>Is asked before the file is touched, and learns there whether it goes to the Recycle Bin.</summary>
    [ComVisible(true)]
    private sealed class Watcher : IFileOperationProgressSink
    {
        private const uint GoesToRecycleBin = 0x80;

        public bool IsRefused { get; private set; }

        public int Result { get; private set; }

        public int PreDeleteItem(uint flags, IShellItem item)
        {
            IsRefused = (flags & GoesToRecycleBin) == 0;
            return IsRefused ? Cancelled : 0;
        }

        public int PostDeleteItem(uint flags, IShellItem item, int result, IShellItem? created)
        {
            Result = result;
            return 0;
        }

        public int StartOperations() => 0;

        public int FinishOperations(int result) => 0;

        public int PreRenameItem(uint flags, nint item, nint name) => 0;

        public int PostRenameItem(uint flags, nint item, nint name, int result, nint created) => 0;

        public int PreMoveItem(uint flags, nint item, nint folder, nint name) => 0;

        public int PostMoveItem(uint flags, nint item, nint folder, nint name, int result, nint created) => 0;

        public int PreCopyItem(uint flags, nint item, nint folder, nint name) => 0;

        public int PostCopyItem(uint flags, nint item, nint folder, nint name, int result, nint created) => 0;

        public int PreNewItem(uint flags, nint folder, nint name) => 0;

        public int PostNewItem(uint flags, nint folder, nint name, nint template, uint attributes, int result, nint created) => 0;

        public int UpdateProgress(uint total, uint done) => 0;

        public int ResetTimer() => 0;

        public int PauseTimer() => 0;

        public int ResumeTimer() => 0;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    private static extern void SHCreateItemFromParsingName(string path, nint context, ref Guid kind, out IShellItem item);

    [ComImport, Guid("3ad05575-8857-4850-9277-11b85bdb8e09")]
    private class FileOperation;

    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItem;

    // Only what is called has its real types. The others hold the place, because the order counts.
    [ComImport, Guid("947aab5f-0a5c-4c13-b4d6-4bf7836fc9f8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFileOperation
    {
        void Advise();
        void Unadvise();
        void SetOperationFlags(uint flags);
        void SetProgressMessage();
        void SetProgressDialog();
        void SetProperties();
        void SetOwnerWindow();
        void ApplyPropertiesToItem();
        void ApplyPropertiesToItems();
        void RenameItem();
        void RenameItems();
        void MoveItem();
        void MoveItems();
        void CopyItem();
        void CopyItems();
        void DeleteItem(IShellItem item, IFileOperationProgressSink watcher);
        void DeleteItems();
        void NewItem();

        [PreserveSig]
        int PerformOperations();
    }

    [ComImport, Guid("04b0f1a7-9490-44bc-96e1-4296a31252e2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFileOperationProgressSink
    {
        [PreserveSig] int StartOperations();
        [PreserveSig] int FinishOperations(int result);
        [PreserveSig] int PreRenameItem(uint flags, nint item, nint name);
        [PreserveSig] int PostRenameItem(uint flags, nint item, nint name, int result, nint created);
        [PreserveSig] int PreMoveItem(uint flags, nint item, nint folder, nint name);
        [PreserveSig] int PostMoveItem(uint flags, nint item, nint folder, nint name, int result, nint created);
        [PreserveSig] int PreCopyItem(uint flags, nint item, nint folder, nint name);
        [PreserveSig] int PostCopyItem(uint flags, nint item, nint folder, nint name, int result, nint created);
        [PreserveSig] int PreDeleteItem(uint flags, IShellItem item);
        [PreserveSig] int PostDeleteItem(uint flags, IShellItem item, int result, IShellItem? created);
        [PreserveSig] int PreNewItem(uint flags, nint folder, nint name);
        [PreserveSig] int PostNewItem(uint flags, nint folder, nint name, nint template, uint attributes, int result, nint created);
        [PreserveSig] int UpdateProgress(uint total, uint done);
        [PreserveSig] int ResetTimer();
        [PreserveSig] int PauseTimer();
        [PreserveSig] int ResumeTimer();
    }
}
