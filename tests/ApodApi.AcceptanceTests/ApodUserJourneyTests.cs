using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace ApodApi.AcceptanceTests;

/// <summary>
/// User-acceptance tests that drive the site the way a visitor would.
/// Happy paths use the real stack (NGINX -> 3 backends -> NASA).
/// Failure and edge cases intercept /api calls in the browser to simulate conditions on demand.
/// </summary>
[Collection(PlaywrightCollection.Name)]
public sealed class ApodUserJourneyTests(PlaywrightFixture fixture) : IAsyncLifetime
{
    private static readonly Regex PageApi = new(@"/api/apod/page/\d+");
    private static readonly Regex DateApi = new(@"/api/apod\?date=");

    private IBrowserContext _context = null!;
    private IPage _page = null!;

    public async Task InitializeAsync()
    {
        _context = await fixture.Browser.NewContextAsync(new BrowserNewContextOptions
        {
            BaseURL = fixture.BaseUrl,
            ViewportSize = new ViewportSize { Width = 1280, Height = 800 },
        });
        _context.SetDefaultTimeout(20_000);
        _page = await _context.NewPageAsync();
    }

    public async Task DisposeAsync() => await _context.DisposeAsync();

    private ILocator Cards => _page.GetByTestId("apod-card");

    private Task FulfillJsonAsync(IRoute route, string body, int status = 200) =>
        route.FulfillAsync(new RouteFulfillOptions { Status = status, ContentType = "application/json", Body = body });

    private async Task ScrollUntilMonthEndAsync()
    {
        var monthEnd = _page.GetByTestId("month-end");
        for (var i = 0; i < 20 && !await monthEnd.IsVisibleAsync(); i++)
        {
            await _page.Mouse.WheelAsync(0, 5000);
            await _page.WaitForTimeoutAsync(300);
        }
    }

    // ================= Happy paths (real stack) =================

    [Fact]
    public async Task User_OpensHomePage_SeesGridOfApodCards()
    {
        await _page.GotoAsync("/");

        await Expect(_page.GetByTestId("apod-grid")).ToBeVisibleAsync();
        await Expect(Cards.First).ToBeVisibleAsync();
        Assert.True(await Cards.CountAsync() > 1);
    }

    [Fact]
    public async Task User_OpensHomePage_EachCardShowsImageDateAndDescriptionInsideCard()
    {
        await _page.GotoAsync("/");
        var card = Cards.First;

        await Expect(card.GetByTestId("card-image")).ToBeVisibleAsync();
        await Expect(card.GetByTestId("card-date")).ToHaveTextAsync(new Regex(@"\d{4}"));
        await Expect(card.GetByTestId("card-title")).Not.ToBeEmptyAsync();
        await Expect(card.GetByTestId("card-description")).Not.ToBeEmptyAsync();
    }

    [Fact]
    public async Task User_ScrollsDown_MoreCardsLoadContinuouslyUntilEndOfMonth()
    {
        await _page.GotoAsync("/");
        await Expect(Cards.First).ToBeVisibleAsync();
        var initialCount = await Cards.CountAsync();

        await ScrollUntilMonthEndAsync();

        await Expect(_page.GetByTestId("month-end")).ToBeVisibleAsync();
        var finalCount = await Cards.CountAsync();
        Assert.True(finalCount > initialCount, $"Expected more than {initialCount} cards after scrolling, got {finalCount}.");
        Assert.InRange(finalCount, 25, 30);
        await Expect(_page.GetByTestId("pagination")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task User_ClicksPageTwo_SeesPreviousMonth()
    {
        await _page.GotoAsync("/");
        var newestOnPageOne = DateOnly.Parse((await Cards.First.GetAttributeAsync("data-date"))!);

        await _page.GetByTestId("pagination").GetByRole(AriaRole.Button, new() { Name = "Page 2", Exact = true }).ClickAsync();

        await Expect(_page).ToHaveURLAsync(new Regex(@"[?&]page=2"));
        await Expect(_page.GetByTestId("pagination").Locator("[aria-current='page']")).ToHaveTextAsync("2");
        var newestOnPageTwo = DateOnly.Parse((await Cards.First.GetAttributeAsync("data-date"))!);
        Assert.True(newestOnPageTwo.DayNumber <= newestOnPageOne.DayNumber - 29,
            $"Page 2 should start a month before {newestOnPageOne}, but started at {newestOnPageTwo}.");
    }

    [Fact]
    public async Task User_ClicksReadMore_SeesFullExplanationInModal()
    {
        await _page.GotoAsync("/");
        var card = Cards.First;
        var title = await card.GetByTestId("card-title").InnerTextAsync();

        await card.GetByTestId("card-read-more").ClickAsync();

        var modal = _page.GetByTestId("apod-modal");
        await Expect(modal).ToBeVisibleAsync();
        await Expect(modal.GetByTestId("modal-title")).ToHaveTextAsync(title);
        var explanation = modal.GetByTestId("modal-explanation");
        await Expect(explanation).Not.ToBeEmptyAsync();
        await Expect(explanation).Not.ToContainTextAsync("<a ");           // HTML from the feed is cleaned up
        await Expect(explanation).Not.ToContainTextAsync("Explanation:");  // feed label is stripped
        await Expect(modal.GetByTestId("modal-permalink")).ToHaveAttributeAsync("href", new Regex("^https://science\\.nasa\\.gov/"));

        await modal.GetByTestId("modal-close").ClickAsync();
        await Expect(modal).ToBeHiddenAsync();
    }

    [Fact]
    public async Task User_PicksDateInDatePicker_SeesThatDaysApodInModal()
    {
        await _page.GotoAsync("/");

        await _page.GetByTestId("date-picker").FillAsync("2024-01-01");

        var modal = _page.GetByTestId("apod-modal");
        await Expect(modal).ToBeVisibleAsync();
        await Expect(modal).ToHaveAttributeAsync("data-date", "2024-01-01");
        await Expect(modal.GetByTestId("modal-title")).Not.ToBeEmptyAsync();
        await Expect(modal.GetByTestId("modal-explanation")).Not.ToBeEmptyAsync();
    }

    // ================= Failure cases (API intercepted) =================

    [Fact]
    public async Task User_OpensHomePage_ApiUnavailable_SeesFriendlyErrorMessage()
    {
        await _page.RouteAsync(PageApi, route =>
            FulfillJsonAsync(route, FakeApi.Problem(502, "NASA APOD service unavailable", "NASA APOD API returned 503."), 502));

        await _page.GotoAsync("/");

        await Expect(_page.GetByTestId("error-message")).ToBeVisibleAsync();
        await Expect(_page.GetByTestId("error-message")).ToContainTextAsync("NASA APOD service unavailable");
        await Expect(Cards).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task User_ClicksRetryAfterError_SeesCards()
    {
        var calls = 0;
        await _page.RouteAsync(PageApi, async route =>
        {
            if (Interlocked.Increment(ref calls) == 1)
            {
                await FulfillJsonAsync(route, FakeApi.Problem(502, "NASA APOD service unavailable", "Temporary failure."), 502);
                return;
            }
            await FulfillJsonAsync(route, FakeApi.Page(1, 10, FakeApi.EntryObject("2026-12-17"), FakeApi.EntryObject("2026-12-16")));
        });
        await _page.GotoAsync("/");
        await Expect(_page.GetByTestId("error-message")).ToBeVisibleAsync();

        await _page.GetByTestId("retry-button").ClickAsync();

        await Expect(Cards).ToHaveCountAsync(2);
        await Expect(_page.GetByTestId("error-message")).ToBeHiddenAsync();
    }

    [Fact]
    public async Task User_PicksDateWithNoApod_SeesErrorInModal()
    {
        await _page.RouteAsync(DateApi, route =>
            FulfillJsonAsync(route, FakeApi.Problem(404, "Not found", "No APOD entry exists for 2024-01-01."), 404));
        await _page.GotoAsync("/");

        await _page.GetByTestId("date-picker").FillAsync("2024-01-01");

        var modal = _page.GetByTestId("apod-modal");
        await Expect(modal).ToBeVisibleAsync();
        await Expect(modal.GetByTestId("modal-error")).ToContainTextAsync("No APOD entry exists for 2024-01-01.");
    }

    // ================= Edge cases =================

    [Fact]
    public async Task User_OnFirstPage_PreviousButtonIsDisabled()
    {
        await _page.GotoAsync("/");

        await Expect(_page.GetByTestId("page-prev")).ToBeDisabledAsync();
        await Expect(_page.GetByTestId("page-next")).ToBeEnabledAsync();
    }

    [Fact]
    public async Task User_OnLastPage_NextButtonIsDisabledAndCardsStartAtFirstApod()
    {
        await _page.GotoAsync("/");
        var lastPageButton = _page.GetByTestId("pagination").GetByTestId("page-button").Last;
        var lastPage = await lastPageButton.InnerTextAsync();

        await lastPageButton.ClickAsync();

        await Expect(_page.GetByTestId("pagination").Locator("[aria-current='page']")).ToHaveTextAsync(lastPage);
        await Expect(_page.GetByTestId("page-next")).ToBeDisabledAsync();
        await ScrollUntilMonthEndAsync();
        await Expect(Cards.Last).ToHaveAttributeAsync("data-date", "1995-06-16");
    }

    [Fact]
    public async Task User_OpensInvalidPageNumberInUrl_SeesFirstPage()
    {
        await _page.GotoAsync("/?page=abc");

        await Expect(Cards.First).ToBeVisibleAsync();
        await Expect(_page.GetByTestId("pagination").Locator("[aria-current='page']")).ToHaveTextAsync("1");
    }

    [Fact]
    public async Task User_ViewsVideoEntry_SeesStillFrameWithBadgeAndCanPlayVideo()
    {
        const string videoUrl = "https://assets.science.nasa.gov/apod/clip.mp4";
        await _page.RouteAsync(PageApi, route => FulfillJsonAsync(route,
            FakeApi.Page(1, 10, FakeApi.EntryObject("2026-12-17", mediaType: "video", videoUrl: videoUrl))));

        await _page.GotoAsync("/");
        var card = Cards.First;
        await Expect(card.GetByTestId("card-video-badge")).ToBeVisibleAsync();
        await Expect(card.GetByTestId("card-image")).ToHaveAttributeAsync("src", FakeApi.TransparentPixel);

        await card.GetByTestId("card-read-more").ClickAsync();

        await Expect(_page.GetByTestId("apod-modal").GetByTestId("modal-video")).ToHaveAttributeAsync("src", videoUrl);
    }

    [Fact]
    public async Task User_ViewsEntryWithoutCredit_SeesPublicDomainCredit()
    {
        await _page.RouteAsync(PageApi, route => FulfillJsonAsync(route,
            FakeApi.Page(1, 10, FakeApi.EntryObject("2026-12-17", credit: null))));

        await _page.GotoAsync("/");

        await Expect(Cards.First.GetByTestId("card-credit")).ToContainTextAsync("Public domain");
    }

    [Fact]
    public async Task User_OpensDatePicker_CanOnlyChooseDatesWithinApodArchive()
    {
        await _page.GotoAsync("/");
        var picker = _page.GetByTestId("date-picker");

        await Expect(picker).ToHaveAttributeAsync("min", "1995-06-16");
        await Expect(picker).ToHaveAttributeAsync("max", new Regex(@"^\d{4}-\d{2}-\d{2}$"));
    }
}
