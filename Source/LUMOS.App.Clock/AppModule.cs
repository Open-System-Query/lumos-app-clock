using LUMOS.Sdk;
using LUMOS.UI;
using LUMOS.Core;

namespace LUMOS.App.Clock;

public static class AppModule
{
    public static readonly LumosAppManifest Manifest = new(
        Id: "clock",
        DisplayName: "Clock",
        Version: "1.0.0",
        Category: "Utilities",
        BrandHex: "#2E6A9E",
        IconGlyph: LumuiDesignTokens.Glyphs.Clock,
        RequiredPermissions: [LumosPermission.HardwareAudio]);

    public static void Register() =>
        LumosAppRegistry.Register(Manifest, static (ctx, _) => new LumosClockApp(ctx));
}
