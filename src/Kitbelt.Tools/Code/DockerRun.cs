using System.Text.RegularExpressions;
using Kitbelt.Tools.Json;
using Kitbelt.Tools.Requests;
using Kitbelt.Tools.Yaml;

namespace Kitbelt.Tools.Code;

/// <summary>Reads a "docker run" command and writes the same container for Docker Compose.</summary>
internal sealed partial class DockerRun
{
    /// <summary>How a setting is written in Compose.</summary>
    private enum Form
    {
        One,
        Many,
        Switch,

        /// <summary>It only says how the command itself runs.</summary>
        LeftOut,
        LeftOutWithValue,
    }

    private static readonly Dictionary<string, (Form Form, string Name)> Options = new()
    {
        ["--name"] = (Form.One, "container_name"), ["--hostname"] = (Form.One, "hostname"), ["--user"] = (Form.One, "user"),
        ["--workdir"] = (Form.One, "working_dir"), ["--restart"] = (Form.One, "restart"), ["--entrypoint"] = (Form.One, "entrypoint"),
        ["--memory"] = (Form.One, "mem_limit"), ["--memory-reservation"] = (Form.One, "mem_reservation"), ["--memory-swap"] = (Form.One, "memswap_limit"),
        ["--cpus"] = (Form.One, "cpus"), ["--cpu-shares"] = (Form.One, "cpu_shares"), ["--cpuset-cpus"] = (Form.One, "cpuset"),
        ["--shm-size"] = (Form.One, "shm_size"), ["--platform"] = (Form.One, "platform"), ["--pull"] = (Form.One, "pull_policy"),
        ["--pid"] = (Form.One, "pid"), ["--ipc"] = (Form.One, "ipc"), ["--mac-address"] = (Form.One, "mac_address"), ["--runtime"] = (Form.One, "runtime"),
        ["--stop-signal"] = (Form.One, "stop_signal"), ["--pids-limit"] = (Form.One, "pids_limit"), ["--gpus"] = (Form.One, "gpus"),
        ["--publish"] = (Form.Many, "ports"), ["--volume"] = (Form.Many, "volumes"), ["--env"] = (Form.Many, "environment"),
        ["--env-file"] = (Form.Many, "env_file"), ["--expose"] = (Form.Many, "expose"), ["--label"] = (Form.Many, "labels"),
        ["--link"] = (Form.Many, "external_links"), ["--add-host"] = (Form.Many, "extra_hosts"), ["--dns"] = (Form.Many, "dns"),
        ["--dns-search"] = (Form.Many, "dns_search"), ["--device"] = (Form.Many, "devices"), ["--cap-add"] = (Form.Many, "cap_add"),
        ["--cap-drop"] = (Form.Many, "cap_drop"), ["--tmpfs"] = (Form.Many, "tmpfs"), ["--security-opt"] = (Form.Many, "security_opt"),
        ["--sysctl"] = (Form.Many, "sysctls"), ["--group-add"] = (Form.Many, "group_add"), ["--volumes-from"] = (Form.Many, "volumes_from"),
        ["--interactive"] = (Form.Switch, "stdin_open"), ["--tty"] = (Form.Switch, "tty"), ["--privileged"] = (Form.Switch, "privileged"),
        ["--read-only"] = (Form.Switch, "read_only"), ["--init"] = (Form.Switch, "init"),
        ["--detach"] = (Form.LeftOut, ""), ["--rm"] = (Form.LeftOut, ""), ["--quiet"] = (Form.LeftOut, ""), ["--publish-all"] = (Form.LeftOut, ""),
        ["--attach"] = (Form.LeftOutWithValue, ""), ["--cidfile"] = (Form.LeftOutWithValue, ""), ["--detach-keys"] = (Form.LeftOutWithValue, ""),
    };

    private static readonly Dictionary<char, string> Short = new()
    {
        ['h'] = "--hostname", ['u'] = "--user", ['w'] = "--workdir", ['m'] = "--memory", ['c'] = "--cpu-shares", ['p'] = "--publish", ['v'] = "--volume",
        ['e'] = "--env", ['l'] = "--label", ['i'] = "--interactive", ['t'] = "--tty", ['d'] = "--detach", ['q'] = "--quiet", ['P'] = "--publish-all",
        ['a'] = "--attach",
    };

    private readonly List<JsonEntry> _service = [];
    private readonly List<string> _volumes = [];
    private readonly List<string> _networks = [];
    private string? _name;

    /// <summary>What Compose has no word for.</summary>
    public List<string> LeftOut { get; } = [];

    /// <exception cref="RequestMistake">It isn't complete, or has an option that isn't known here.</exception>
    public static DockerRun Read(string command)
    {
        var words = Split(command);
        var at = words.TakeWhile(word => word.Text != "run").Count() + 1;

        if (at > words.Count || at > 4 || !words.Take(at).Any(word => word.Text is "docker" or "podman" or "docker.exe"))
        {
            throw new RequestMistake("This is no docker run command.", 0);
        }

        var run = new DockerRun();
        run.Read(words, at);
        return run;
    }

    private static List<(string Text, int Position)> Split(string command)
    {
        // They keep the length of the command, so a mistake is still shown in the right place.
        const char backslash = '\uE000';
        const char nothing = '\uE001';

        // Compose finds a path that begins with a point next to its own file. And the \ of a path of Windows is a part
        // of it in the terminals there, which is where such a command comes from.
        var written = CurrentFolder().Replace(command, folder => ".".PadRight(folder.Length, nothing));
        written = WindowsPath().Replace(written, path => path.Value.Replace('\\', backslash));

        return [.. ShellWords.Split(written).Select(word => (word.Text.Replace(backslash, '\\').Replace($"{nothing}", ""), word.Position))];
    }

    public string Write()
    {
        var parts = new List<JsonEntry> { Entry("services", Object([Entry(_name!, Object(_service))])) };

        if (_volumes.Count > 0)
        {
            // Otherwise Compose would put the name of the project in front, and begin with an empty one.
            parts.Add(Entry("volumes", Object([.. _volumes.Select(name => Entry(name, Object([Entry("name", Text(name))])))])));
        }

        if (_networks.Count > 0)
        {
            parts.Add(Entry("networks", Object([.. _networks.Select(name => Entry(name, Object([Entry("external", new(JsonKind.True))])))])));
        }

        return new YamlWriter(2).Write(Object(parts));
    }

    private void Read(IReadOnlyList<(string Text, int Position)> words, int at)
    {
        for (; at < words.Count && words[at].Text is ['-', _, ..]; at++)
        {
            var (word, position) = words[at];

            if (word.StartsWith("--", StringComparison.Ordinal))
            {
                var equals = word.IndexOf('=');
                Take(equals < 0 ? word : word[..equals], equals < 0 ? null : word[(equals + 1)..], position);
                continue;
            }

            // Such as -it, -d or -p80:80.
            for (var letter = 1; letter < word.Length; letter++)
            {
                if (!Short.TryGetValue(word[letter], out var name))
                {
                    throw new RequestMistake($"Kitbelt doesn't know -{word[letter]}.", position);
                }

                if (Options[name].Form is Form.Switch or Form.LeftOut)
                {
                    Take(name, null, position);
                    continue;
                }

                Take(name, letter + 1 < word.Length ? word[(letter + 1)..].TrimStart('=') : null, position);
                break;
            }
        }

        if (at >= words.Count)
        {
            throw new RequestMistake("The image is missing.", words[^1].Position);
        }

        var image = words[at].Text;
        var command = words.Skip(at + 1).Select(word => word.Text).ToArray();
        _service.Insert(0, Entry("image", Text(image)));

        if (command.Length > 0)
        {
            _service.Add(Entry("command", List(command)));
        }

        _name ??= image.Split('/')[^1].Split(':', '@')[0];

        if (_name.Length == 0)
        {
            throw new RequestMistake("This is no name of an image.", words[at].Position);
        }

        void Take(string name, string? value, int position)
        {
            if (name is "--network" or "--net")
            {
                TakeNetwork(Value());
                return;
            }

            if (name == "--mount")
            {
                Add("volumes", Mount(Value(), position));
                return;
            }

            if (name is "--log-driver" or "--log-opt")
            {
                TakeLogging(name, Value());
                return;
            }

            if (name == "--ulimit")
            {
                TakeLimit(Value(), position);
                return;
            }

            if (name.StartsWith("--health-", StringComparison.Ordinal))
            {
                TakeHealth(name["--health-".Length..], Value(), position);
                return;
            }

            if (!Options.TryGetValue(name, out var option))
            {
                throw new RequestMistake($"Kitbelt doesn't know {name}.", position);
            }

            switch (option.Form)
            {
                case Form.Switch:
                    if (value != "false")
                    {
                        Set(option.Name, new(JsonKind.True));
                    }

                    break;

                case Form.LeftOut:
                    if (name is "--rm" or "--publish-all" && !LeftOut.Contains(name))
                    {
                        LeftOut.Add(name);
                    }

                    break;

                case Form.LeftOutWithValue:
                    Value();
                    break;

                case Form.One:
                    Set(option.Name, Text(Value()));

                    if (name == "--name")
                    {
                        _name = _service[^1].Value.Text;
                    }

                    break;

                default:
                    Add(option.Name, Value());

                    if (name == "--volume")
                    {
                        KeepVolume(_service.Find(entry => entry.Name == "volumes")!.Value.Entries[^1].Value.Text);
                    }

                    break;
            }

            string Value()
            {
                if (value is null && ++at >= words.Count)
                {
                    throw new RequestMistake($"Something is missing behind {name}.", position);
                }

                return value ?? words[at].Text;
            }
        }
    }

    private void TakeNetwork(string network)
    {
        if (network is "host" or "none" or "bridge" || network.StartsWith("container:", StringComparison.Ordinal))
        {
            Set("network_mode", Text(network));
            return;
        }

        Add("networks", network);
        _networks.Add(network);
    }

    private void TakeLogging(string name, string value)
    {
        var logging = Part("logging");

        if (name == "--log-driver")
        {
            logging.Entries.Insert(0, Entry("driver", Text(value)));
            return;
        }

        if (logging.Find("options") is not { } options)
        {
            options = Object([]);
            logging.Entries.Add(Entry("options", options));
        }

        var equals = value.IndexOf('=');
        options.Entries.Add(Entry(equals < 0 ? value : value[..equals], Text(equals < 0 ? "" : value[(equals + 1)..])));
    }

    /// <summary>Such as nofile=1024 or nofile=1024:2048.</summary>
    private void TakeLimit(string value, int position)
    {
        if (Limit().Match(value) is not { Success: true } limit)
        {
            throw new RequestMistake("A limit looks like nofile=1024 or nofile=1024:2048.", position);
        }

        var soft = YamlScalar.Read(limit.Groups[2].Value);
        Part("ulimits").Entries.Add(Entry(
            limit.Groups[1].Value,
            limit.Groups[3].Success ? Object([Entry("soft", soft), Entry("hard", YamlScalar.Read(limit.Groups[3].Value))]) : soft));
    }

    private void TakeHealth(string name, string value, int position)
    {
        var key = name switch
        {
            "cmd" => "test",
            "interval" or "timeout" or "retries" => name,
            "start-period" => "start_period",
            "start-interval" => "start_interval",
            _ => throw new RequestMistake($"Kitbelt doesn't know --health-{name}.", position),
        };
        Part("healthcheck").Entries.Add(Entry(key, key == "retries" ? YamlScalar.Read(value) : Text(value)));
    }

    /// <summary>In the short form, which Compose reads too.</summary>
    private string Mount(string value, int position)
    {
        var parts = value.Split(',').Select(part => part.Split('=', 2)).ToDictionary(part => part[0].Trim(), part => part.Length > 1 ? part[1] : "true");
        var source = parts.GetValueOrDefault("source") ?? parts.GetValueOrDefault("src");
        var target = parts.GetValueOrDefault("target") ?? parts.GetValueOrDefault("destination") ?? parts.GetValueOrDefault("dst");

        if (source is null || target is null || parts.GetValueOrDefault("type") is "tmpfs" or "npipe" or "cluster")
        {
            throw new RequestMistake("Only a --mount with a source and a target is possible here.", position);
        }

        var isReadOnly = parts.TryGetValue("readonly", out var one) || parts.TryGetValue("ro", out one) ? one != "false" : false;
        KeepVolume(source + ":");
        return $"{source}:{target}{(isReadOnly ? ":ro" : "")}";
    }

    /// <summary>One with a name, and not a folder of the PC, needs an entry of its own.</summary>
    private void KeepVolume(string volume)
    {
        if (NamedVolume().Match(volume) is { Success: true } named && !_volumes.Contains(named.Groups[1].Value))
        {
            _volumes.Add(named.Groups[1].Value);
        }
    }

    private JsonItem Part(string name)
    {
        if (_service.Find(entry => entry.Name == name) is { } known)
        {
            return known.Value;
        }

        _service.Add(Entry(name, Object([])));
        return _service[^1].Value;
    }

    private void Set(string name, JsonItem value)
    {
        _service.RemoveAll(entry => entry.Name == name);
        _service.Add(Entry(name, value));
    }

    private void Add(string name, string value)
    {
        if (_service.Find(entry => entry.Name == name) is not { } list)
        {
            list = Entry(name, new(JsonKind.Array));
            _service.Add(list);
        }

        list.Value.Entries.Add(new(null, null, Text(value)));
    }

    private static JsonItem Text(string text) => YamlScalar.Text(text);

    private static JsonItem List(IEnumerable<string> texts) => new(JsonKind.Array) { Entries = [.. texts.Select(text => new JsonEntry(null, null, Text(text)))] };

    private static JsonItem Object(List<JsonEntry> entries) => new(JsonKind.Object) { Entries = entries };

    private static JsonEntry Entry(string name, JsonItem value) => new(name, name, value);

    [GeneratedRegex(@"\A([a-z]+)=(-?\d+)(?::(-?\d+))?\z")]
    private static partial Regex Limit();

    // Two letters at least, because C:\ is a drive.
    [GeneratedRegex(@"\A([A-Za-z0-9][A-Za-z0-9_.-]+):")]
    private static partial Regex NamedVolume();

    [GeneratedRegex("""(?<=[\s=])[A-Za-z]:\\[^\s'"]+""")]
    private static partial Regex WindowsPath();

    [GeneratedRegex(@"\$\(pwd\)|\$\{PWD\}|\$PWD\b|%cd%", RegexOptions.IgnoreCase)]
    private static partial Regex CurrentFolder();
}
