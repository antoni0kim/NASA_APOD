# NASA Astronomy Picture of the Day

Browse NASA's APOD archive: a .NET 10 minimal API behind NGINX, three load-balanced backends, Serilog logging, all in Docker.

```
browser ──► nginx :8080 ──┬─► backend1 ─┐
  (static frontend +      ├─► backend2 ─┼─► science.nasa.gov/wp-json/wp/v2/apod-basic
   /api reverse proxy)    └─► backend3 ─┘
```

## Run

```bash
cp .env.example .env        # then put your key from https://api.nasa.gov/ in NASA_API_KEY
docker compose up -d --build
```

Open http://localhost:8080. Logs are written to `./logs/apod-backendN-YYYYMMDD.txt` and to the console (`docker compose logs -f`).

## API

| Endpoint | Description |
|---|---|
| `GET /api/apod/page/{n}` | One month (30 days) per page, newest first; page 1 ends today (US Eastern) |
| `GET /api/apod?date=YYYY-MM-DD` | One day (defaults to today); 404 if that day has no APOD |
| `GET /api/health` | Health and backend instance name (also in the `X-Apod-Instance` header) |

The upstream feed is described in `APOD-APIs-and-RSS-info.pdf`: dates use the legacy `YYMMDD` code
(`?date_from=…&date_to=…`, `/apod-basic/{YYMMDD}`) and `per_page` is capped at 25, so each month is fetched as two pages.
HTML in the explanation and credit is converted to plain text, the image comes from `hdurl` and video sources come from `basic_html`.

## Logging

Each request is logged with **who** (client IP forwarded by NGINX, user agent), **when** (timestamp) and **what**
(method, path, query, status, duration). Errors include the exception. `api_key` values are always redacted.

## Tests

```bash
dotnet test tests/ApodApi.UnitTests          # xUnit + Moq: happy, failure and edge cases
dotnet test tests/ApodApi.IntegrationTests   # full API pipeline, NASA mocked (happy path)
docker compose up -d --build                 # acceptance tests need the running stack
dotnet test tests/ApodApi.AcceptanceTests    # Playwright (downloads Chromium on first run)
```

Set `APOD_BASE_URL` to test another host and `HEADED=1` to watch the browser.
