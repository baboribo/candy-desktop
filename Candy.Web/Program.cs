using Candy.Online;
using System.Globalization;

namespace Candy.Web;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Length != 2 || !args[0].StartsWith(PlayerProtocol.PipePrefix, StringComparison.Ordinal)
            || !Guid.TryParseExact(args[0][PlayerProtocol.PipePrefix.Length..], "N", out _)
            || !nint.TryParse(args[1], NumberStyles.None, CultureInfo.InvariantCulture, out var parent)
            || !PlayerSurfaceHost.IsValidParent(parent))
            return;
        ApplicationConfiguration.Initialize();
        Application.Run(new PlayerWindow(args[0], parent));
    }
}
