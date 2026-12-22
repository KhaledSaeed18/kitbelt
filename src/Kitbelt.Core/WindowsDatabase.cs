using System.Runtime.InteropServices;

namespace Kitbelt.Core;

/// <summary>
/// Reads a SQLite database with the library that is part of Windows. It can't write, so the program that
/// owns the database is never disturbed.
/// </summary>
public static class WindowsDatabase
{
    private const int Ok = 0;
    private const int Row = 100;
    private const int Done = 101;

    /// <returns>The rows, with every value as text.</returns>
    /// <exception cref="IOException">It can't be opened, or it doesn't have these tables.</exception>
    public static IReadOnlyList<string?[]> Read(string path, string question)
    {
        const int readOnly = 1;
        const int waitAtMost = 500;

        nint statement = 0;
        var status = Open(path, out var database, readOnly, 0);

        try
        {
            if (status == Ok)
            {
                _ = BusyTimeout(database, waitAtMost);
                status = Prepare(database, question, -1, out statement, 0);
            }

            var rows = new List<string?[]>();

            while (status is Ok or Row && (status = Step(statement)) == Row)
            {
                rows.Add([.. Enumerable.Range(0, ColumnCount(statement))
                    .Select(column => Marshal.PtrToStringUTF8(ColumnText(statement, column)))]);
            }

            return status == Done
                ? rows
                : throw new IOException(Marshal.PtrToStringUTF8(Message(database)) ?? "The database can't be read.");
        }
        finally
        {
            _ = Finish(statement);
            _ = Close(database);
        }
    }

    [DllImport("winsqlite3.dll", EntryPoint = "sqlite3_open_v2")]
    private static extern int Open([MarshalAs(UnmanagedType.LPUTF8Str)] string path, out nint database, int how, nint system);

    [DllImport("winsqlite3.dll", EntryPoint = "sqlite3_busy_timeout")]
    private static extern int BusyTimeout(nint database, int milliseconds);

    [DllImport("winsqlite3.dll", EntryPoint = "sqlite3_prepare_v2")]
    private static extern int Prepare(
        nint database, [MarshalAs(UnmanagedType.LPUTF8Str)] string question, int length, out nint statement, nint rest);

    [DllImport("winsqlite3.dll", EntryPoint = "sqlite3_step")]
    private static extern int Step(nint statement);

    [DllImport("winsqlite3.dll", EntryPoint = "sqlite3_column_count")]
    private static extern int ColumnCount(nint statement);

    [DllImport("winsqlite3.dll", EntryPoint = "sqlite3_column_text")]
    private static extern nint ColumnText(nint statement, int column);

    [DllImport("winsqlite3.dll", EntryPoint = "sqlite3_errmsg")]
    private static extern nint Message(nint database);

    [DllImport("winsqlite3.dll", EntryPoint = "sqlite3_finalize")]
    private static extern int Finish(nint statement);

    [DllImport("winsqlite3.dll", EntryPoint = "sqlite3_close_v2")]
    private static extern int Close(nint database);
}
