using Kitbelt.Core;
using Kitbelt.Tools.Ids;

namespace Kitbelt.Tools.Tests;

public class IdToolTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);

    private const string Random = "UUID version 4, random";
    private const string Sorted = "UUID version 7, sorted by time";
    private const string UlidKind = "ULID, sorted by time";

    [Fact]
    public void Makes_one_random_uuid_at_once()
    {
        var result = Run("");

        Assert.Equal(4, Guid.Parse(result.Text).Version);
        Assert.Equal("Random", result.Note);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("10001")]
    [InlineData("1000000")]
    [InlineData("99999999999")]
    public void Says_how_many_are_possible(string text) =>
        Assert.Equal("Type a number from 1 to 10,000.", Run(text).Problem?.Message);

    [Fact]
    public void Makes_as_many_as_typed()
    {
        var ids = Run(" 50 ").Text.Split('\n');

        Assert.Equal(50, ids.Length);
        Assert.Equal(50, ids.Distinct().Count());
        Assert.All(ids, id => Assert.Equal(4, Guid.Parse(id).Version));
    }

    [Fact]
    public void Makes_uuids_of_version_7_in_order()
    {
        var ids = Run("100", kind: Sorted).Text.Split('\n');

        Assert.All(ids, id => Assert.Equal(7, Guid.Parse(id).Version));
        Assert.Equal(ids.Order(StringComparer.Ordinal), ids);
        Assert.StartsWith("Made 2026-12-21 13:00:00.000", Run(ids[0]).Text.Split('\n')[2]);
    }

    [Fact]
    public void Makes_ulids_in_order()
    {
        var result = Run("100", kind: UlidKind);
        var ids = result.Text.Split('\n');

        Assert.All(ids, id => Assert.Matches("^[0-7][0-9A-HJKMNP-TV-Z]{25}$", id));
        Assert.Equal(ids.Order(StringComparer.Ordinal), ids);
        Assert.Equal(100, ids.Distinct().Count());
        Assert.Equal("Sorted by time", result.Note);
        Assert.Contains("Made 2026-12-21 13:00:00.000, now", Run(ids[0]).Text);
    }

    [Theory]
    [InlineData("In capital letters", "^[0-9A-F]{8}-[0-9A-F]{4}-4[0-9A-F]{3}-[89AB][0-9A-F]{3}-[0-9A-F]{12}$")]
    [InlineData("Without hyphens", "^[0-9a-f]{12}4[0-9a-f]{3}[89ab][0-9a-f]{15}$")]
    [InlineData("In braces, as in C#", "^\\{[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}\\}$")]
    public void Writes_uuids_in_the_form_chosen(string form, string pattern) =>
        Assert.Matches(pattern, Run("", form: form).Text);

    [Theory]
    [InlineData("0")]
    [InlineData("10001")]
    [InlineData("999999")]
    public void Explains_a_count_that_is_too_small_or_too_large(string text) =>
        Assert.Equal("Type a number from 1 to 10,000.", Run(text).Problem?.Message);

    [Fact]
    public void Reads_a_ulid() => Assert.Equal(
        """
        01ARZ3NDEKTSV4RRFFQ69G5FAV
        ULID, sorted by time
        Made 2016-07-31 00:54:10.259, 10 years ago
        As a UUID: 01563e3a-b5d3-d676-4c61-efb99302bd5b
        """.ReplaceLineEndings("\n"),
        Run("01arz3ndektsv4rrffq69g5fav").Text);

    // The examples of RFC 9562, all made at the same moment.
    [Theory]
    [InlineData("C232AB00-9414-11EC-B3C8-9F6BDECED846", "UUID version 1, with the time and the network card of the PC that made it")]
    [InlineData("1EC9414C-232A-6B00-B3C8-9F6BDECED846", "UUID version 6, version 1 in another order, sorted by time")]
    [InlineData("017F22E2-79B0-7CC3-98C4-DC0C0C07398F", "UUID version 7, sorted by time")]
    public void Reads_when_a_uuid_was_made(string id, string kind)
    {
        var lines = Run(id).Text.Split('\n');

        Assert.Equal(id.ToLowerInvariant(), lines[0]);
        Assert.Equal(kind, lines[1]);
        Assert.Equal("Made 2022-02-22 20:22:22.000, 4 years ago", lines[2]);
    }

    [Fact]
    public void Gives_a_uuid_of_version_7_as_a_ulid_and_back()
    {
        var ulid = Run("017F22E2-79B0-7CC3-98C4-DC0C0C07398F").Text.Split('\n')[3]["As a ULID: ".Length..];
        var uuid = Run(ulid).Text.Split('\n')[3]["As a UUID: ".Length..];

        Assert.Equal("017f22e2-79b0-7cc3-98c4-dc0c0c07398f", uuid);
    }

    [Theory]
    [InlineData("919108f7-52d1-4320-9bac-f847db4148a8", "UUID version 4, random")]
    [InlineData("{919108F7-52D1-4320-9BAC-F847DB4148A8}", "UUID version 4, random")]
    [InlineData("919108f752d143209bacf847db4148a8", "UUID version 4, random")]
    [InlineData("urn:uuid:919108f7-52d1-4320-9bac-f847db4148a8", "UUID version 4, random")]
    [InlineData("  \"919108f7-52d1-4320-9bac-f847db4148a8\",", "UUID version 4, random")]
    [InlineData("00000000-0000-0000-0000-000000000000", "The nil UUID, all zeros. It stands for no id")]
    [InlineData("ffffffff-ffff-ffff-ffff-ffffffffffff", "The max UUID, all ones")]
    [InlineData("919108f7-52d1-4320-cbac-f847db4148a8", "Not a standard UUID: an old kind of Microsoft GUID")]
    [InlineData("12345678123412341234123456789012", "Not a standard UUID: its variant bits are of another kind")]
    public void Says_what_kind_of_uuid_it_is(string id, string kind) => Assert.Equal(kind, Run(id).Text.Split('\n')[1]);

    [Fact]
    public void Reads_several_ids()
    {
        var result = Run("919108f7-52d1-4320-9bac-f847db4148a8\n\n01ARZ3NDEKTSV4RRFFQ69G5FAV\n");

        Assert.Equal("Read 2 ids", result.Note);
        Assert.Equal(2, result.Text.Split("\n\n").Length);
    }

    [Theory]
    [InlineData("hello", 0, "This isn't a UUID or a ULID.")]
    [InlineData("919108f7-52d1-4320-9bac-f847db4148a8\n  919108f7-52d1", 39, "This isn't a UUID or a ULID.")]
    [InlineData("81ARZ3NDEKTSV4RRFFQ69G5FAV", 0, "This isn't a ULID.")]
    [InlineData("01ARZ3NDEKTSV4RRFFQ69G5FAU", 0, "This isn't a ULID.")]
    public void Points_at_what_is_not_an_id(string text, int position, string start)
    {
        var problem = Run(text).Problem;

        Assert.StartsWith(start, problem?.Message);
        Assert.Equal(position, problem?.Position);
    }

    [Theory]
    [InlineData("0x0e8400-e29b-41d4-a716-446655440000")]
    [InlineData("+50e8400-e29b-41d4-a716-446655440000")]
    [InlineData("0x0e8400e29b41d4a716446655440000")]
    public void Never_corrects_a_typing_mistake(string text) => Assert.NotNull(Run(text).Problem);

    private static TextResult Run(string text, string kind = Random, string form = "As usual") =>
        IdTool.Run(
            new TextInput(text, "", new Dictionary<string, string> { ["kind"] = kind, ["form"] = form }),
            Now,
            TimeZoneInfo.CreateCustomTimeZone("Plus one", TimeSpan.FromHours(1), "Plus one", "Plus one"));
}
