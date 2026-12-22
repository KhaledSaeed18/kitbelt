using Kitbelt.Cli;
using Kitbelt.Core;
using Kitbelt.Tools;
using Kitbelt.Tools.Own;

using var terminal = new WindowsTerminal();

try
{
    var own = OwnTools.Read(OwnTools.FolderIn(SettingsFolder.Usual), ToolList.All);
    var code = new KitbeltCommand([.. ToolList.All.Select(OwnProcess.LeaveOutOf), .. own.Tools], terminal.Streams)
    {
        Problems = own.Problems,
    }.Run(args);
    terminal.Flush();
    return code;
}
catch (IOException problem)
{
    // The disk is full, for example. A pipe that was closed early isn't an error in .NET.
    Console.Error.WriteLine($"kitbelt: The result can't be written. {problem.Message}");
    return KitbeltCommand.No;
}
