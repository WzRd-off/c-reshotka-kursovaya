using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Serilog;
using stock_market_simulator.Database;
using stock_market_simulator.Models;

namespace stock_market_simulator.Services;

public class GeminiAiService
{
    private readonly HttpClient _http;
    private readonly AppDbContext _db;
    private readonly string? _apiKey;

    public GeminiAiService(HttpClient http, AppDbContext db, string? apiKey)
    {
        _http = http;
        _db = db;
        _apiKey = apiKey;
    }

    public async Task<(bool Success, string Recommendation, string Explanation, string? Error)> GetRecommendationAsync(
        Asset asset,
        IReadOnlyList<decimal> lastCloses,
        decimal? sma,
        decimal? ema,
        decimal? rsi,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_apiKey))
        {
            Log.Warning("Ключ Gemini API не налаштовано");
            return (false, "", "", "Додайте ключ API у appsettings.json (Gemini:ApiKey) або змінну GEMINI_API_KEY.");
        }

        var closesJson = JsonSerializer.Serialize(lastCloses.Select(c => Math.Round(c, 4)));
        var prompt =
            "Ти фінансовий аналітик. Проаналізуй актив " + asset.Symbol + " (" + asset.Name + ").\n" +
            "Поточна ціна: " + asset.CurrentPrice.ToString("F4") + "\n" +
            "Останні 5 цін закриття: " + closesJson + "\n" +
            "SMA(20): " + (sma.HasValue ? sma.Value.ToString("F4") : "н/д") + "\n" +
            "EMA(12): " + (ema.HasValue ? ema.Value.ToString("F4") : "н/д") + "\n" +
            "RSI(14): " + (rsi.HasValue ? rsi.Value.ToString("F2") : "н/д") + "\n\n" +
            "Відповідай СТРОГО одним JSON-об'єктом без markdown:\n" +
            "{\"recommendation\":\"BUY\"|\"HOLD\"|\"SELL\",\"explanation\":\"коротке обґрунтування українською\"}";

        var url = $"https://generativelanguage.googleapis.com/v1beta/models/gemini-2.5-flash:generateContent?key={_apiKey}";
        var body = new
        {
            contents = new[]
            {
                new { parts = new[] { new { text = prompt } } }
            },
            generationConfig = new { responseMimeType = "application/json" }
        };

        try
        {
            var response = await _http.PostAsJsonAsync(url, body, ct);
            if (!response.IsSuccessStatusCode)
            {
                var err = await response.Content.ReadAsStringAsync(ct);
                Log.Error("Помилка Gemini API: {Status} {Body}", response.StatusCode, err);
                return (false, "", "", $"Помилка API: {response.StatusCode}");
            }

            var json = await response.Content.ReadAsStringAsync(ct);
            var text = ExtractTextFromGeminiResponse(json);
            var parsed = JsonSerializer.Deserialize<GeminiTradeAdvice>(text, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (parsed == null || string.IsNullOrWhiteSpace(parsed.Recommendation))
                return (false, "", "", "Не вдалося розпарсити відповідь ІІ.");

            var rec = parsed.Recommendation.ToUpperInvariant();
            if (rec is not ("BUY" or "HOLD" or "SELL"))
                rec = "HOLD";

            _db.AiRecommendations.Add(new AiRecommendation
            {
                AssetId = asset.Id,
                Recommendation = rec,
                Explanation = parsed.Explanation ?? "",
                Timestamp = DateTime.UtcNow
            });
            await _db.SaveChangesAsync(ct);

            return (true, rec, parsed.Explanation ?? "", null);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Мережева помилка Gemini API");
            return (false, "", "", ex.Message);
        }
    }

    private static string ExtractTextFromGeminiResponse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var parts = doc.RootElement
            .GetProperty("candidates")[0]
            .GetProperty("content")
            .GetProperty("parts");
        return parts[0].GetProperty("text").GetString() ?? "{}";
    }

    private sealed class GeminiTradeAdvice
    {
        [JsonPropertyName("recommendation")]
        public string? Recommendation { get; set; }

        [JsonPropertyName("explanation")]
        public string? Explanation { get; set; }
    }
}
