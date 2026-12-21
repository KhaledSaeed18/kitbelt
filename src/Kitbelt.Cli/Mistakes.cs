namespace Kitbelt.Cli;

/// <summary>The command was typed wrong. The message says how to type it.</summary>
internal sealed class UsageMistake(string message) : Exception(message);

/// <summary>What was handed over can't be read, such as a file that isn't there.</summary>
internal sealed class InputMistake(string message) : Exception(message);
