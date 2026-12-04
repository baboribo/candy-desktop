using Microsoft.Web.WebView2.WinForms;

internal static class PublicSignInProbe
{
    // Observe only navigation of the real sign-in controller in a new, anonymous test profile.
    // The upstream service and its redirects are outside Candy's control.
    public static async Task ObserveAsync(Form engine, WebView2 playback, Func<Task> signIn, CancellationToken token)
    {
        string route = "Unobserved";
        int status = 0;
        var observed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void Watch(WebView2 surface)
        {
            if (surface == playback) return;
            void Observe()
            {
                var core = surface.CoreWebView2;
                if (core == null) return;
                bool reachedGoogle = false;
                core.NavigationStarting += (_, navigation) =>
                {
                    if (Uri.TryCreate(navigation.Uri, UriKind.Absolute, out var uri) && uri.Host == "accounts.google.com")
                        reachedGoogle = true;
                };
                core.NavigationCompleted += (_, navigation) =>
                {
                    if (!reachedGoogle || surface.IsDisposed || !Uri.TryCreate(core.Source, UriKind.Absolute, out var uri) ||
                        uri.Scheme != "https") return;
                    route = Classify(uri);
                    status = navigation.HttpStatusCode;
                    if (route is "Identifier" or "Rejected" || !navigation.IsSuccess) observed.TrySetResult();
                };
            }
            if (surface.CoreWebView2 != null) Observe();
            else surface.CoreWebView2InitializationCompleted += (_, init) => { if (init.IsSuccess) Observe(); };
        }
        void OnControlAdded(object? sender, ControlEventArgs args)
        {
            if (args.Control is WebView2 surface) Watch(surface);
        }

        engine.ControlAdded += OnControlAdded;
        foreach (var surface in engine.Controls.OfType<WebView2>()) Watch(surface);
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
