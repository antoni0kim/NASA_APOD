using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ApodApi.Models;

namespace ApodApi.IntegrationTests;

/// <summary>Happy-path integration tests: one host is shared by all tests in this class.</summary>
public class ApodEndpointsTests(ApodApiFactory factory) : IClassFixture<ApodApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task Get_ApodPage_FirstPage_Returns200WithMonthOfEntriesNewestFirst()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/apod/page/1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.Content.ReadFromJsonAsync<ApodPage>(Json);
        Assert.NotNull(page);
        Assert.Equal(1, page.Page);
        Assert.True(page.TotalPages > 300);
        Assert.Equal(30, page.Items.Count);
        Assert.Equal(page.Items.OrderByDescending(i => i.Date).Select(i => i.Date), page.Items.Select(i => i.Date));
        Assert.Equal("Test Astronomer", page.Items[0].Credit);
        Assert.Equal("A fake picture of the cosmos.", page.Items[0].Explanation);
        Assert.StartsWith("https://assets.science.nasa.gov/", page.Items[0].ImageUrl);

        // 30 days with a 25-per-page cap => NASA was asked for page 1 and page 2 with YYMMDD filters
        var rangeRequests = factory.NasaRequests.Where(u => u.Query.Contains("date_from=")).ToList();
        Assert.Contains(rangeRequests, u => u.Query.Contains("&page=1"));
        Assert.Contains(rangeRequests, u => u.Query.Contains("&page=2"));
        Assert.All(rangeRequests, u =>
        {
            Assert.Matches(@"date_from=\d{6}&date_to=\d{6}", u.Query);
            Assert.Contains($"api_key={ApodApiFactory.ApiKey}", u.Query);
        });
    }

    [Fact]
    public async Task Get_Apod_WithDate_Returns200WithEntryForThatDate()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/apod?date=2024-01-01");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var entry = await response.Content.ReadFromJsonAsync<ApodEntry>(Json);
        Assert.NotNull(entry);
        Assert.Equal(new DateOnly(2024, 1, 1), entry.Date);
        Assert.Equal("Fake APOD 2024-01-01", entry.Title);
        Assert.Equal("image", entry.MediaType);
        Assert.Contains(factory.NasaRequests, u => u.AbsolutePath.EndsWith("/apod-basic/240101"));
    }

    [Fact]
    public async Task Get_Health_Always_Returns200WithInstanceNameInBodyAndHeader()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Json);
        Assert.Equal("healthy", body.GetProperty("status").GetString());
        Assert.Equal(ApodApiFactory.InstanceName, body.GetProperty("instance").GetString());
        Assert.Equal(ApodApiFactory.InstanceName, response.Headers.GetValues("X-Apod-Instance").Single());
    }

    [Fact]
    public async Task Get_Apod_AnyRequest_WritesWhoWhenWhatToLogFileWithoutApiKey()
    {
        var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/apod?date=2023-07-04");
        request.Headers.Add("X-Forwarded-For", "198.51.100.23");
        request.Headers.UserAgent.ParseAdd("IntegrationTestAgent/1.0");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var log = await ReadLogUntilAsync(text => text.Contains("date=2023-07-04"));
        var line = log.Split('\n').Single(l => l.Contains("date=2023-07-04"));
        Assert.Matches(@"^\[\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}", line);   // when
        Assert.Contains("198.51.100.23", line);                             // who (forwarded by NGINX)
        Assert.Contains("IntegrationTestAgent/1.0", line);                  // who (client)
        Assert.Contains("GET /api/apod", line);                             // what
        Assert.Contains("200", line);                                       // outcome
        Assert.Contains(ApodApiFactory.InstanceName, line);                 // which backend
        Assert.DoesNotContain(ApodApiFactory.ApiKey, log);
    }

    /// <summary>Request logging completes just after the response is sent, so poll briefly.</summary>
    private async Task<string> ReadLogUntilAsync(Func<string, bool> condition)
    {
        var text = string.Empty;
        for (var attempt = 0; attempt < 40; attempt++)
        {
            if (Directory.Exists(factory.LogDirectory))
            {
                text = string.Concat(Directory.GetFiles(factory.LogDirectory, "apod-*.txt").Select(ReadShared));
                if (condition(text))
                {
                    return text;
                }
            }
            await Task.Delay(50);
        }
        Assert.Fail($"Expected log entry was not written to {factory.LogDirectory}. Log so far:\n{text}");
        return text;
    }

    private static string ReadShared(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
