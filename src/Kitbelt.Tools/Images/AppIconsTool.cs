using Kitbelt.Core;

namespace Kitbelt.Tools.Images;

/// <summary>Makes the icons of an app for the web, Windows, Android and iOS out of one image.</summary>
public static class AppIconsTool
{
    private const string Everything = "everything";
    private const string Web = "web";
    private const string Windows = "Windows";
    private const string Android = "Android";
    private const string Ios = "iOS";
    private const string White = "white";

    private const int Largest = 1024;

    // Phones cut icons into a shape of their own. Only what is in this circle can always be seen, as a part of
    // the width: https://developer.android.com/develop/ui/views/launch/icon_design_adaptive and
    // https://developer.mozilla.org/en-US/docs/Web/Progressive_web_apps/How_to/Define_app_icons.
    private const double AndroidCircle = 66 / 108.0;
    private const double WebCircle = 0.8;

    // How many pixels one of its units has on each kind of screen.
    private static readonly (string Name, double Scale)[] AndroidScreens =
        [("mdpi", 1), ("hdpi", 1.5), ("xhdpi", 2), ("xxhdpi", 3), ("xxxhdpi", 4)];

    public static PictureSetTool Tool { get; } = new()
    {
        Id = "app-icons",
        Name = "App icons",
        Description = "One image in every icon size you need",
        Group = ToolGroups.Screen,
        Section = "Images",
        Icon = "\uECAA",
        OtherWords =
        [
            "favicon", "ico", "launcher icon", "icon generator", "apple touch icon", "adaptive icon",
            "maskable icon", "logo", "png to ico", "android icon", "ios icon", "windows icon", "make icon",
            "web manifest", "site icon",
        ],
        Options =
        [
            new("for", "For", Everything, Web, Windows, Android, Ios),
            new("behind", "Behind clear parts", White, "black"),
        ],
        Hint = "Open an image, paste one, or drop it here. A square one with 1024 pixels or more is best.",
        Make = Make,
    };

    private static PictureSet Make(Picture picture, IReadOnlyDictionary<string, string> chosen)
    {
        var name = Path.GetFileNameWithoutExtension(picture.Name);
        var behind = Behind(picture, chosen["behind"]);
        var reach = picture.Reach;
        var parts = new (string Name, Func<IEnumerable<PictureSetFile>> Files, string About)[]
        {
            (Web, () => ForWeb(picture, behind, reach), "web: copy the files next to your start page, and the lines of icons.html into its head."),
            (Windows, () => ForWindows(picture), "windows: app.ico has all sizes from 16 to 256."),
            (Android, () => ForAndroid(picture, behind, reach), "android: delete the old ic_launcher files of your app, then copy the folder res into app/src/main. play-store.png is for the store."),
            (Ios, () => ForIos(picture, behind), "ios: copy AppIcon.appiconset into Assets.xcassets, in place of the old one."),
        };
        var wanted = parts.Where(part => chosen["for"] is Everything || chosen["for"] == part.Name).ToList();
        var longest = Math.Max(picture.Width, picture.Height);

        return new(
            $"{name} icons",
            [.. wanted.SelectMany(part => part.Files())],
            [.. new[] { 16, 32, 48, 128 }.Select(size => picture.InSquare(size))])
        {
            About = [.. wanted.Select(part => part.About)],
            Note = longest < Largest ? $"The image has only {longest} pixels, so larger icons get a little soft." : null,
        };
    }

    /// <summary>An image without clear parts goes on in the color of its corner, and doesn't get a frame.</summary>
    private static Rgb Behind(Picture picture, string chosen) =>
        !picture.IsSeeThrough ? new(picture.Pixels[2], picture.Pixels[1], picture.Pixels[0])
        : chosen == White ? new(255, 255, 255)
        : new(0, 0, 0);

    private static IEnumerable<PictureSetFile> ForWeb(Picture picture, Rgb behind, double reach) =>
    [
        new("web/favicon.ico", Sizes(picture, 16, 32, 48)),
        new("web/apple-touch-icon.png", picture.InSquare(180).On(behind)),
        new("web/icon-192.png", picture.InSquare(192)),
        new("web/icon-512.png", picture.InSquare(512)),
        new("web/icon-maskable-512.png", InCircle(picture, 512, WebCircle, reach).On(behind)),
        new("web/site.webmanifest") { Text = """
            {
              "icons": [
                { "src": "icon-192.png", "sizes": "192x192", "type": "image/png" },
                { "src": "icon-512.png", "sizes": "512x512", "type": "image/png" },
                { "src": "icon-maskable-512.png", "sizes": "512x512", "type": "image/png", "purpose": "maskable" }
              ]
            }

            """ },
        new("web/icons.html") { Text = """
            <link rel="icon" href="/favicon.ico" sizes="16x16 32x32 48x48">
            <link rel="icon" href="/icon-192.png" type="image/png" sizes="192x192">
            <link rel="apple-touch-icon" href="/apple-touch-icon.png">
            <link rel="manifest" href="/site.webmanifest">

            """ },
    ];

    /// <summary>
    /// The sizes that Windows asks for at the usual scalings, as in
    /// https://learn.microsoft.com/windows/apps/design/iconography/app-icon-construction.
    /// </summary>
    private static IEnumerable<PictureSetFile> ForWindows(Picture picture) =>
        [new("windows/app.ico", Sizes(picture, 16, 20, 24, 32, 40, 48, 64, 256))];

    private static IEnumerable<PictureSetFile> ForAndroid(Picture picture, Rgb behind, double reach)
    {
        const int icon = 48;
        const int layer = 108;
        const string adaptive = """
            <?xml version="1.0" encoding="utf-8"?>
            <adaptive-icon xmlns:android="http://schemas.android.com/apk/res/android">
                <background android:drawable="@color/ic_launcher_background" />
                <foreground android:drawable="@mipmap/ic_launcher_foreground" />
            </adaptive-icon>

            """;

        foreach (var (name, scale) in AndroidScreens)
        {
            var folder = $"android/res/mipmap-{name}";
            var size = (int)(icon * scale);
            yield return new($"{folder}/ic_launcher.png", picture.InSquare(size));
            yield return new($"{folder}/ic_launcher_round.png", InCircle(picture, size, 1, reach));
            yield return new($"{folder}/ic_launcher_foreground.png", InCircle(picture, (int)(layer * scale), AndroidCircle, reach));
        }

        yield return new("android/res/mipmap-anydpi-v26/ic_launcher.xml") { Text = adaptive };
        yield return new("android/res/mipmap-anydpi-v26/ic_launcher_round.xml") { Text = adaptive };
        yield return new("android/res/values/ic_launcher_background.xml") { Text = $"""
            <?xml version="1.0" encoding="utf-8"?>
            <resources>
                <color name="ic_launcher_background">#{behind.Red:X2}{behind.Green:X2}{behind.Blue:X2}</color>
            </resources>

            """ };
        yield return new("android/play-store.png", picture.InSquare(512).On(behind));
    }

    /// <summary>Xcode makes all other sizes out of the large one. It may not have clear parts.</summary>
    private static IEnumerable<PictureSetFile> ForIos(Picture picture, Rgb behind) =>
    [
        new("ios/AppIcon.appiconset/AppIcon.png", picture.InSquare(Largest).On(behind)),
        new("ios/AppIcon.appiconset/Contents.json") { Text = """
            {
              "images" : [
                {
                  "filename" : "AppIcon.png",
                  "idiom" : "universal",
                  "platform" : "ios",
                  "size" : "1024x1024"
                }
              ],
              "info" : {
                "author" : "xcode",
                "version" : 1
              }
            }

            """ },
    ];

    private static IReadOnlyList<Picture> Sizes(Picture picture, params int[] sizes) => [.. sizes.Select(size => picture.InSquare(size))];

    /// <summary>As large as it can be without anything of it outside of the circle, and never larger than the square.</summary>
    private static Picture InCircle(Picture picture, int size, double circle, double reach)
    {
        // An even number, so it is exactly in the middle, and rounded down, so it doesn't stick out.
        var half = Math.Floor(size / 2.0 * Math.Min(1, circle / 2 / Math.Max(reach, 0.01)));
        return picture.InSquare(size, half * 2 / size);
    }
}
