using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using TheSecret.Models.Configuration;
using TheSecret.Services.Interfaces;

namespace TheSecret.Services.Implementations;

public sealed class GeminiChatService(HttpClient http, IOptions<AiSettings> options) : IAiChatService
{
    public async Task<string> AskAsync(string message, IReadOnlyList<AiChatTurn>? history = null,
        CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
            throw new ApiException(503, "AI chat is not configured. Set Ai:ApiKey on the server.");
        if (string.IsNullOrWhiteSpace(message) || message.Length > 4000)
            throw ApiException.Invalid("Enter a message of up to 4000 characters.");
        var contents = (history ?? []).TakeLast(20)
            .Select(t => new { role = t.Role, parts = new[] { new { text = t.Text } } }).ToList();
        contents.Add(new { role = "user", parts = new[] { new { text = message.Trim() } } });
        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(settings.Model)}:generateContent");
        request.Headers.Add("x-goog-api-key", settings.ApiKey);
        request.Content = JsonContent.Create(new
        {
            contents,
            systemInstruction = new { parts = new[] { new { text = "You are The Secret gift store's helpful support assistant. Help customers with gift ideas, product questions and general delivery information. Staff may also ask you to draft customer replies. For exact order status, direct customers to My Orders or human support. Delivery charges are confirmed at checkout. You have no live access to orders, stock, deliveries, or payments and cannot change records. Never invent store facts or claim to have performed an action. Reply in the user's language." } } },
            generationConfig = new { maxOutputTokens = 2048 }
        });
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(settings.TimeoutSeconds, 5, 120)));
        try
        {
            using var response = await http.SendAsync(request, timeout.Token);
            if (!response.IsSuccessStatusCode)
                throw new ApiException(response.StatusCode == System.Net.HttpStatusCode.TooManyRequests ? 429 : 502,
                    response.StatusCode == System.Net.HttpStatusCode.TooManyRequests
                        ? "The AI request limit was reached. Please try again later."
                        : "The AI provider could not complete the request. Check the server's API key and model settings.");
            using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(timeout.Token), cancellationToken: timeout.Token);
            if (json.RootElement.TryGetProperty("candidates", out var candidates) && candidates.GetArrayLength() > 0
                && candidates[0].TryGetProperty("content", out var content) && content.TryGetProperty("parts", out var parts))
            {
                var answer = string.Join("\n", parts.EnumerateArray()
                    .Where(p => !p.TryGetProperty("thought", out var thought) || thought.ValueKind != JsonValueKind.True)
                    .Where(p => p.TryGetProperty("text", out _)).Select(p => p.GetProperty("text").GetString())).Trim();
                if (answer.Length > 0) return answer;
            }
            throw new ApiException(502, "The AI returned no text. Try rephrasing your message.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        { throw new ApiException(504, "The AI request timed out. Please try again."); }
        catch (HttpRequestException)
        { throw new ApiException(502, "The AI provider is unavailable. Please try again."); }
        catch (JsonException)
        { throw new ApiException(502, "The AI provider returned an invalid response."); }
    }
}
