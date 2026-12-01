using System.Collections.Concurrent;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Caching.Memory;

namespace TrainSystem.Api.Services;

public sealed record TrainStopInfo(string Station, string? Time, string? Note, bool StopsHere);

public sealed record TrainStopsResult(
    string TrainNumber,
    string SourceUrl,
    IReadOnlyList<TrainStopInfo> Stops);

public sealed class TrainStopLookupService(HttpClient httpClient, IMemoryCache cache)
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> RequestGates = new();
    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(12);
    private const string SourceRoot = "https://www.qetarmasr.com";

    public async Task<TrainStopsResult?> GetStopsAsync(string trainNumber, CancellationToken cancellationToken)
    {
        string cacheKey = $"train-stops:{trainNumber}";
        if (cache.TryGetValue(cacheKey, out TrainStopsResult? cached))
        {
            return cached;
        }

        SemaphoreSlim gate = RequestGates.GetOrAdd(trainNumber, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);

        try
        {
            if (cache.TryGetValue(cacheKey, out cached))
            {
                return cached;
            }

            using HttpResponseMessage response = await httpClient.GetAsync(
                $"train/{Uri.EscapeDataString(trainNumber)}",
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            response.EnsureSuccessStatusCode();
            string html = await response.Content.ReadAsStringAsync(cancellationToken);
            List<TrainStopInfo> stops = ParseStops(html);
            if (stops.Count == 0)
            {
                return null;
            }

            var result = new TrainStopsResult(
                trainNumber,
                $"{SourceRoot}/train/{Uri.EscapeDataString(trainNumber)}",
                stops);

            cache.Set(cacheKey, result, CacheDuration);
            return result;
        }
        finally
        {
            gate.Release();
        }
    }

    private static List<TrainStopInfo> ParseStops(string html)
    {
        Match listMatch = Regex.Match(
            html,
            "<ol\\b(?=[^>]*\\bclass=\"[^\"]*\\bvstops\\b[^\"]*\")[^>]*>(?<items>.*?)</ol>",
            RegexOptions.IgnoreCase | RegexOptions.Singleline);

        if (!listMatch.Success)
        {
            return [];
        }

        var stops = new List<TrainStopInfo>();
        foreach (Match item in Regex.Matches(
            listMatch.Groups["items"].Value,
            "<li\\b(?<attributes>[^>]*)>(?<content>.*?)</li>",
            RegexOptions.IgnoreCase | RegexOptions.Singleline))
        {
            string content = item.Groups["content"].Value;
            string station = ReadClassText(content, "vn");
            if (string.IsNullOrWhiteSpace(station))
            {
                continue;
            }

            string rawTime = ReadClassText(content, "vt");
            string? time = string.IsNullOrWhiteSpace(rawTime) || rawTime == "—" ? null : rawTime;
            string note = ReadClassText(content, "vg");
            bool isThroughPoint = Regex.IsMatch(item.Groups["attributes"].Value, "\\bnt\\b", RegexOptions.IgnoreCase) || time is null;

            stops.Add(new TrainStopInfo(
                station,
                time,
                string.IsNullOrWhiteSpace(note) ? null : note,
                !isThroughPoint));
        }

        return stops;
    }

    private static string ReadClassText(string html, string className)
    {
        Match match = Regex.Match(
            html,
            $"<span\\b(?=[^>]*\\bclass=\"[^\"]*\\b{Regex.Escape(className)}\\b[^\"]*\")[^>]*>(?<text>.*?)</span>",
            RegexOptions.IgnoreCase | RegexOptions.Singleline);

        if (!match.Success)
        {
            return string.Empty;
        }

        string text = Regex.Replace(match.Groups["text"].Value, "<[^>]+>", " ");
        return WebUtility.HtmlDecode(text)
            .Replace('\u00a0', ' ')
            .Replace('\u200e', ' ')
            .Replace('\u200f', ' ')
            .Trim();
    }
}
