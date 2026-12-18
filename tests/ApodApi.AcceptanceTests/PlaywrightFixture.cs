using Microsoft.Playwright;

namespace ApodApi.AcceptanceTests;

/// <summary>
/// Starts one Chromium instance for the whole test run.
/// The stack must already be running: <c>docker compose up -d --build</c>.
/// Override the target with the APOD_BASE_URL environment variable (default http://localhost:8080).
/// </summary>
public sealed class PlaywrightFixture : IAsyncLifetime
{
    public string BaseUrl { get; } =
        (Environment.GetEnvironmentVariable("APOD_BASE_URL") ?? "http://localhost:8080").TrimEnd('/');

    public IPlaywright Playwright { get; private set; } = null!;

    public IBrowser Browser { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        // Downloads Chromium on first run; a no-op afterwards
        var exitCode = Microsoft.Playwright.Program.Main(["install", "chromium"]);
        if (exitCode != 0)
        {
            throw new InvalidOperationException($"Playwright browser install failed with exit code {exitCode}.");
        }

        Playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        Browser = await Playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Headless = Environment.GetEnvironmentVariable("HEADED") != "1",
        });
    }

    public async Task DisposeAsync()
    {
        await Browser.DisposeAsync();
        Playwright.Dispose();
    }
}

[CollectionDefinition(Name)]
public sealed class PlaywrightCollection : ICollectionFixture<PlaywrightFixture>
{
    public const string Name = "Playwright";
}
