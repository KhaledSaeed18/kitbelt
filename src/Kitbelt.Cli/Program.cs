using Kitbelt.Cli;
using Kitbelt.Core;
using Kitbelt.Tools;

Console.Out.Write(Help.Overview([.. ToolList.All.Where(tool => tool is TextTool or ListTool)]));
