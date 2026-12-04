using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

internal static class PublicSignInProbe
{
    // Observe only navigation of the real sign-in controller in a new, anonymous test profile.
    // The upstream service and its redirects are outside Candy's control.
    public static async Task ObserveAsync(Form engine, Func<Task> signIn, CancellationToken token)
    {
        string route = "Unobserved";
        int status = 0;
        var observed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnControlAdded(object? sender, ControlEventArgs args)
        {
            if (args.Control is not WebView2 surface) return;
            surface.CoreWebView2InitializationCompleted += (_, init) =>
            {
                if (!init.IsSuccess) return;
                surface.CoreWebView2.NavigationCompleted += (_, navigation) =>
                {
                    if (surface.IsDisposed || !Uri.TryCreate(surface.CoreWebView2.Source, UriKind.Absolute, out var uri) ||
                        uri.Scheme != "https") return;
                    route = Classify(uri);
                    status = navigation.HttpStatusCode;
                    if (route is "Identifier" or "Rejected" || !navigation.IsSuccess) observed.TrySetResult();
                };
            };
        }

        engine.ControlAdded += OnControlAdded;
        try
        {
            await signIn();
            await observed.Task.WaitAsync(TimeSpan.FromSeconds(12), token);
        }
        catch (TimeoutException) { }
        finally { engine.ControlAdded -= OnControlAdded; }
        var summary = $"Public Google sign-in route={route}, HTTP={status}. No credentials entered.";
        Console.WriteLine(summary);
        if (Environment.GetEnvironmentVariable("GITHUB_STEP_SUMMARY") is { Length: > 0 } destination)
            await File.AppendAllTextAsync(destination, summary + Environment.NewLine, token);
    }

    private static string Classify(Uri uri)
    {
        if (uri.Host == "consent.google.com") return "Consent";
        if (uri.Host == "music.youtube.com") return "Music";
        if (uri.Host != "accounts.google.com") return "Other";
        var segments = uri.AbsolutePath.Split('/');
        if (segments.Contains("rejected", StringComparer.OrdinalIgnoreCase) ||
            System.Web.HttpUtility.ParseQueryString(uri.Query)["error"] == "disallowed_useragent") return "Rejected";
        return segments.Contains("identifier", StringComparer.OrdinalIgnoreCase) ? "Identifier" : "Account";
    }
}
