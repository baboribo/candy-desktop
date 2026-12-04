using Candy.Online;

namespace Candy.Web;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Length != 1 || !args[0].StartsWith(PlayerProtocol.PipePrefix, StringComparison.Ordinal)
            || !Guid.TryParseExact(args[0][PlayerProtocol.PipePrefix.Length..], "N", out _))
            return;
        ApplicationConfiguration.Initialize();
        Application.Run(new PlayerWindow(args[0]));
    }
}
