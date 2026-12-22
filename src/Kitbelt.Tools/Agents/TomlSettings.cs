using System.Buffers;
using System.Text.Json;
using Tomlyn;
using Tomlyn.Model;

namespace Kitbelt.Tools.Agents;

/// <summary>Reads TOML as JSON values, so settings are looked through the same way in both.</summary>
internal static class TomlSettings
{
    /// <exception cref="SettingsMistake">It isn't TOML.</exception>
    public static JsonElement Read(string text)
    {
        try
        {
            return ToJson(TomlSerializer.Deserialize<TomlTable>(text) ?? []);
        }
        catch (TomlException problem)
        {
            throw new SettingsMistake(problem.Line);
        }
        catch (Exception problem) when (problem is ArgumentException or InvalidOperationException or FormatException or OverflowException or JsonException)
        {
            // Such as tables that are nested too deep.
            throw new SettingsMistake(line: null);
        }
    }

    private static JsonElement ToJson(TomlTable table)
    {
        var buffer = new ArrayBufferWriter<byte>();

        using (var writer = new Utf8JsonWriter(buffer))
        {
            Write(writer, table);
        }

        using var document = JsonDocument.Parse(buffer.WrittenMemory);
        return document.RootElement.Clone();
    }

    private static void Write(Utf8JsonWriter writer, object? value)
    {
        switch (value)
        {
            case TomlTable table:
                writer.WriteStartObject();

                foreach (var (name, inside) in table)
                {
                    writer.WritePropertyName(name);
                    Write(writer, inside);
                }

                writer.WriteEndObject();
                break;

            case string text:
                writer.WriteStringValue(text);
                break;

            case bool yes:
                writer.WriteBooleanValue(yes);
                break;

            case System.Collections.IEnumerable items:
                writer.WriteStartArray();

                foreach (var item in items)
                {
                    Write(writer, item);
                }

                writer.WriteEndArray();
                break;

            default:
                // Numbers and dates. Nothing that is shown is one.
                writer.WriteNullValue();
                break;
        }
    }
}
