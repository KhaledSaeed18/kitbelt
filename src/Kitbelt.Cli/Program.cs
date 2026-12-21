using Kitbelt.Cli;
using Kitbelt.Tools;

using var terminal = new WindowsTerminal();

try
{
    var code = new KitbeltCommand([.. ToolList.All.Select(OwnProcess.LeaveOutOf)], terminal.Streams).Run(args);
    terminal.Flush();
    return code;
}
catch (IOException problem)
{
    // The disk is full, for example. A pipe that was closed early isn't an error in .NET.
    Console.Error.WriteLine($"kitbelt: The result can't be written. {problem.Message}");
    return KitbeltCommand.No;
}
