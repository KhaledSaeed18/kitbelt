using Kitbelt.Core;
using Kitbelt.Tools.KeepAwake;

namespace Kitbelt.Tools.Tests;

public class KeepAwakeToolTests
{
    [Fact]
    public void Windows_accepts_and_drops_the_request()
    {
        var request = KeepAwakeTool.Tool.Start(new ToolOptions().Of(KeepAwakeTool.Tool));

        request.Dispose();
        request.Dispose();
    }
}
