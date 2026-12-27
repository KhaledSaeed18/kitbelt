using Kitbelt.Tools.Code;

namespace Kitbelt.Tools.Tests;

public class ComposeToolTests
{
    [Fact]
    public void Turns_a_command_into_a_service()
    {
        const string command = """
            docker run -d --name db \
              -p 5432:5432 \
              -e POSTGRES_PASSWORD=secret -e "NOTE=two words" \
              -v pgdata:/var/lib/postgresql/data \
              -v "$(pwd)/init":/docker-entrypoint-initdb.d:ro \
              --restart unless-stopped postgres:17 -c max_connections=200
            """;

        Assert.Equal(
            """
            services:
              db:
                image: postgres:17
                container_name: db
                ports:
                  - "5432:5432"
                environment:
                  - POSTGRES_PASSWORD=secret
                  - NOTE=two words
                volumes:
                  - pgdata:/var/lib/postgresql/data
                  - ./init:/docker-entrypoint-initdb.d:ro
                restart: unless-stopped
                command:
                  - "-c"
                  - max_connections=200
            volumes:
              pgdata:
                name: pgdata
            """.ReplaceLineEndings("\n"),
            Text(command));
    }

    [Theory]
    [InlineData("docker run nginx", "nginx:\n    image: nginx")]
    [InlineData("docker run ghcr.io/me/app:1.2", "app:\n    image: ghcr.io/me/app:1.2")]
    [InlineData("sudo docker container run nginx@sha256:12ab", "nginx:\n    image: nginx@sha256:12ab")]
    [InlineData("podman run -it alpine sh", "stdin_open: true\n    tty: true\n    command:\n      - sh")]
    [InlineData("docker run -p80:80 -uroot nginx", "ports:\n      - \"80:80\"\n    user: root")]
    [InlineData("docker run --name=web -p=80:80 nginx", "web:\n    image: nginx\n    container_name: web\n    ports:\n      - \"80:80\"")]
    [InlineData("docker run --network host nginx", "network_mode: host")]
    [InlineData("docker run --network web nginx", "networks:\n      - web\nnetworks:\n  web:\n    external: true")]
    [InlineData("docker run --mount type=bind,source=/data,target=/app,readonly nginx", "- /data:/app:ro")]
    [InlineData("docker run --mount type=volume,src=data,dst=/app nginx", "- data:/app\nvolumes:\n  data:\n    name: data")]
    [InlineData("docker run -v C:\\data:/app nginx", "- C:\\data:/app")]
    [InlineData("docker run --health-cmd \"curl localhost\" --health-retries 3 nginx", "healthcheck:\n      test: curl localhost\n      retries: 3")]
    [InlineData("docker run --ulimit nofile=1024:2048 --ulimit nproc=9 nginx", "ulimits:\n      nofile:\n        soft: 1024\n        hard: 2048\n      nproc: 9")]
    [InlineData("docker run --log-opt max-size=10m --log-driver json-file nginx", "logging:\n      driver: json-file\n      options:\n        max-size: 10m")]
    public void Knows_the_options(string command, string part) => Assert.Contains(part, Text(command));

    [Fact]
    public void Leaves_no_folder_of_the_pc_in_the_volumes() => Assert.DoesNotContain("\nvolumes:", Text("docker run -v C:\\data:/app -v ./x:/y -v /z:/z nginx"));

    [Fact]
    public void Says_what_it_left_out()
    {
        Assert.Equal("--rm left out", ComposeTool.Tool.With("docker run --rm -d nginx").Note);
        Assert.Null(ComposeTool.Tool.With("docker run -d nginx").Note);
    }

    [Theory]
    [InlineData("docker ps", "This is no docker run command.", 0)]
    [InlineData("docker run", "The image is missing.", 7)]
    [InlineData("docker run -d", "The image is missing.", 11)]
    [InlineData("docker run -d -p", "Something is missing behind --publish.", 14)]
    [InlineData("docker run -v $(pwd):/x -v C:\\a:/b --sparkle nginx", "Kitbelt doesn't know --sparkle.", 35)]
    [InlineData("docker run --sparkle nginx", "Kitbelt doesn't know --sparkle.", 11)]
    [InlineData("docker run -Z nginx", "Kitbelt doesn't know -Z.", 11)]
    [InlineData("docker run --mount type=tmpfs,target=/x nginx", "Only a --mount with a source and a target is possible here.", 11)]
    public void Says_what_is_wrong(string command, string message, int position)
    {
        var problem = ComposeTool.Tool.With(command).Problem!;

        Assert.Equal((message, position), (problem.Message, problem.Position));
    }

    private static string Text(string command)
    {
        var result = ComposeTool.Tool.With(command.ReplaceLineEndings("\n"));

        Assert.Null(result.Problem);
        return result.Text;
    }
}
