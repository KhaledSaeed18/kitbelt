using Kitbelt.Core;
using Kitbelt.Tools.Hashes;

namespace Kitbelt.Tools.Tests;

public class HashToolTests
{
    private const string HelloSha256 = "2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824";
    private const string Fox = "The quick brown fox jumps over the lazy dog";

    [Fact]
    public void Shows_all_hashes_of_a_text()
    {
        var result = Run("hello");
        var lines = result.Text.Split('\n');

        // The column is as wide as the longest name, and SHA-3 is there only on newer Windows.
        Assert.Matches("^MD5 +5d41402abc4b2a76b9719d911017c592$", lines[0]);
        Assert.Matches("^SHA-1 +aaf4c61ddcc5e8a2dabede0f3b482cd9aea9434d$", lines[1]);
        Assert.Matches($"^SHA-256 +{HelloSha256}$", lines[2]);
        Assert.Matches("^CRC-32 +3610a686$", lines[^1]);
        Assert.Single(lines.Select(line => line.IndexOf(line.Split(' ', StringSplitOptions.RemoveEmptyEntries)[1], StringComparison.Ordinal)).Distinct());
        Assert.Equal("Of the text, as UTF-8", result.Note);

        if (System.Security.Cryptography.SHA3_256.IsSupported)
        {
            Assert.Contains("SHA3-256  3338be694f50c5f338814986cdf0686453a888b84f424d792af4b9202398f392", lines);
        }
    }

    [Fact]
    public void Shows_one_hash_alone_ready_to_copy()
    {
        Assert.Equal(HelloSha256, Run("hello", show: "SHA-256").Text);
        Assert.Equal("cbf43926", Run("123456789", show: "CRC-32").Text);
    }

    [Theory]
    [InlineData("Hex in capital letters", "2CF24DBA5FB0A30E26E83B2AC5B9E29E1B161E5C1FA7425E73043362938B9824")]
    [InlineData("Base64", "LPJNul+wow4m6DsqxbninhsWHlwfp0JecwQzYpOLmCQ=")]
    public void Writes_hashes_in_the_form_chosen(string form, string hash) =>
        Assert.Equal(hash, Run("hello", show: "SHA-256", form: form).Text);

    [Fact]
    public void Hashes_the_text_exactly_as_typed() =>
        Assert.NotEqual(Run("hello", show: "SHA-256").Text, Run("hello\n", show: "SHA-256").Text);

    [Fact]
    public void Makes_hmacs_with_a_key()
    {
        var result = Run(Fox, field: "key");

        Assert.Matches("(?m)^HMAC-MD5 +80070713463e7749b90c2dc24911e275$", result.Text);
        Assert.Matches("(?m)^HMAC-SHA-256 +f7bc83f430538424b13298e6aa6fb143ef4d59a14946175997479dbc2d1a3cd8$", result.Text);
        Assert.DoesNotContain("CRC", result.Text);
        Assert.Equal("HMAC with the key", result.Note);
        Assert.Equal("f7bc83f430538424b13298e6aa6fb143ef4d59a14946175997479dbc2d1a3cd8", Run(Fox, field: "key", show: "SHA-256").Text);
    }

    [Theory]
    [InlineData(HelloSha256)]
    [InlineData("2CF24DBA5FB0A30E26E83B2AC5B9E29E1B161E5C1FA7425E73043362938B9824")]
    [InlineData("LPJNul+wow4m6DsqxbninhsWHlwfp0JecwQzYpOLmCQ=")]
    [InlineData("sha256-LPJNul+wow4m6DsqxbninhsWHlwfp0JecwQzYpOLmCQ=")]
    [InlineData($"{HelloSha256}  hello.txt")]
    [InlineData($"SHA256 (a-long-name-of-a-file-that-was-downloaded-from-somewhere.iso) = {HelloSha256}")]
    public void Compares_with_a_pasted_hash(string expected)
    {
        var result = Run("hello", field: expected);

        Assert.Equal("Matches SHA-256", result.Note);
        Assert.False(result.IsNo);
        Assert.Matches($"(?m)^SHA-256 +{HelloSha256}$", result.Text);
    }

    [Fact]
    public void Finds_a_match_that_is_not_shown() =>
        Assert.Equal("Matches MD5", Run("hello", field: "5d41402abc4b2a76b9719d911017c592", show: "SHA-256").Note);

    [Fact]
    public void Says_when_nothing_matches()
    {
        var result = Run("hello!", field: HelloSha256);

        Assert.Equal("Matches none", result.Note);
        Assert.True(result.IsNo);
    }

    [Fact]
    public void Can_be_told_what_the_box_holds()
    {
        Assert.Equal("HMAC with the key", Run("hello", field: HelloSha256, box: "A key for HMAC").Note);
        Assert.Equal(
            "This isn't a hash. Paste one in hex or Base64.",
            Run("hello", field: "secret", box: "A hash to compare with").Problem?.Message);
        Assert.True(Run("hello", field: "secret", box: "A hash to compare with").Problem?.InField);
    }

    [Fact]
    public void Hashes_a_file_from_its_path()
    {
        var path = Path.Combine(Path.GetTempPath(), $"kitbelt-hash-{Guid.NewGuid():N}.txt");
        File.WriteAllText(path, "hello");

        try
        {
            var result = Run($"\"{path}\"\n", show: "SHA-256");

            Assert.Equal(HelloSha256, result.Text);
            Assert.Equal("Of the file, 5 bytes", result.Note);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Hashes_a_path_that_is_no_file_as_text() =>
        Assert.Equal("Of the text, as UTF-8", Run(@"C:\no\such\file.txt").Note);

    [Fact]
    public void Explains_a_crc_with_a_key() =>
        Assert.True(Run("hello", field: "key", show: "CRC-32").Problem?.IsAboutAll);

    [Fact]
    public void Gives_nothing_for_nothing() => Assert.Equal("", Run("").Text);

    [Theory]
    [InlineData("5d:41:40:2a:bc:4b:2a:76:b9:71:9d:91:10:17:c5:92")]
    [InlineData("5D-41-40-2A-BC-4B-2A-76-B9-71-9D-91-10-17-C5-92")]
    public void Compares_with_a_hash_in_pairs(string hash) =>
        Assert.Equal("Matches MD5", Run("hello", field: hash).Note);

    [Fact]
    public void Reads_a_file_that_another_program_writes()
    {
        var path = Path.GetTempFileName();

        try
        {
            using var writer = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite);
            writer.Write("hello"u8);
            writer.Flush();

            Assert.Equal(HelloSha256, Run(path, show: "SHA-256").Text);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Gives_a_large_file_the_same_hashes_as_dotnet()
    {
        var bytes = new byte[5_000_003];
        new Random(1).NextBytes(bytes);
        var path = Path.GetTempFileName();

        try
        {
            File.WriteAllBytes(path, bytes);
            var expected = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes));

            Assert.Matches($"(?m)^SHA-256 +{expected}$", Run(path).Text);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Takes_a_key_of_several_words_as_a_key() =>
        Assert.Equal("HMAC with the key", Run("hello", field: "correct horse deadbeef staple").Note);

    [Theory]
    [InlineData("//a comment")]
    [InlineData(@"\\server")]
    public void Does_not_look_for_a_pc_with_that_name(string text) =>
        Assert.Equal("Of the text, as UTF-8", Run(text).Note);

    [Fact]
    public void Hashes_bytes_that_are_no_text()
    {
        var options = new Dictionary<string, string>
        {
            ["show"] = "SHA-256",
            ["box"] = "Decide by itself",
            ["form"] = "Hex in small letters",
        };
        byte[] bytes = [0xFF, 0x00, (byte)'\r', (byte)'\n'];
        var result = HashTool.Tool.Run(new TextInput("", "", options) { Data = new MemoryStream(bytes) });

        Assert.Equal(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes)), result.Text);
        Assert.Equal("Of the input, 4 bytes", result.Note);
    }

    [Fact]
    public void Even_no_bytes_have_a_hash()
    {
        var options = HashTool.Tool.Options.ToDictionary(option => option.Id, option => option.Choices[0]);
        var result = HashTool.Tool.Run(new TextInput("", "", options) { Data = new MemoryStream() });

        Assert.Contains("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", result.Text);
    }

    [Theory]
    [InlineData("SHA-256:{0}")]
    [InlineData("SHA3-256:{0}")]
    [InlineData("sha256={0}")]
    [InlineData("sha-256=LPJNul+wow4m6DsqxbninhsWHlwfp0JecwQzYpOLmCQ=")]
    [InlineData("SHA-256: {0}")]
    [InlineData("0x{0}")]
    [InlineData("\"{0}\"")]
    [InlineData("'sha256:{0}',")]
    [InlineData("sha256=\"{0}\"")]
    public void Knows_a_hash_with_a_label(string field)
    {
        var result = Run("hello", string.Format(System.Globalization.CultureInfo.InvariantCulture, field, HelloSha256));

        // The hash decides, and not what the label calls it.
        Assert.Equal("Matches SHA-256", result.Note);
        Assert.False(result.IsNo);
    }

    [Theory]
    [InlineData("NhCmhg==")]
    [InlineData("crc32:3610a686")]
    public void Knows_a_short_hash(string field) => Assert.Equal("Matches CRC-32", Run("hello", field).Note);

    // About one in 2,000 starts like a number in hex.
    [Theory]
    [InlineData("text91", "0XvMjyY85D0IOV02m3YWOTH1qlrfdWElHNkFwfIZYcw=")]
    [InlineData("text698", "0xniCz6Ox9HyRV5jgG2uETvilJ/3NikDw4jcg4K+BvA=")]
    [InlineData("text91", "sha256-0XvMjyY85D0IOV02m3YWOTH1qlrfdWElHNkFwfIZYcw=")]
    public void Knows_a_hash_in_Base64_that_starts_with_0x(string text, string field) =>
        Assert.Equal("Matches SHA-256", Run(text, field).Note);

    private static TextResult Run(
        string text,
        string field = "",
        string show = "All",
        string box = "Decide by itself",
        string form = "Hex in small letters") =>
        HashTool.Tool.Run(new TextInput(text, field, new Dictionary<string, string>
        {
            ["show"] = show,
            ["box"] = box,
            ["form"] = form,
        }));
}
