using System.Text.Json;

namespace DevPath.Core.Domain;

public record KnowledgeCheckEvaluation(bool IsCorrect, int CorrectIndex, string Explanation);

public static class InteractivePayloadSanitizer
{
    private sealed class KnowledgeCheckPayload
    {
        public string Prompt { get; set; } = string.Empty;
        public List<string> Options { get; set; } = new();
        public int? CorrectIndex { get; set; }
        public string Explanation { get; set; } = string.Empty;
    }

    private sealed class PublicKnowledgeCheckPayload
    {
        public string Prompt { get; set; } = string.Empty;
        public List<string> Options { get; set; } = new();
    }

    /// <summary>
    /// Strips correct answers and explanations from interactive section payloads before returning them to learners.
    /// </summary>
    public static string StripSecrets(string? interactivePayloadJson)
    {
        if (string.IsNullOrWhiteSpace(interactivePayloadJson))
            return string.Empty;

        try
        {
            var payload = JsonSerializer.Deserialize<KnowledgeCheckPayload>(interactivePayloadJson, JsonHelpers.DefaultOptions);
            if (payload is null || (string.IsNullOrWhiteSpace(payload.Prompt) && payload.Options.Count == 0))
                return string.Empty;

            var publicPayload = new PublicKnowledgeCheckPayload
            {
                Prompt = payload.Prompt,
                Options = payload.Options
            };
            return JsonHelpers.Serialize(publicPayload);
        }
        catch
        {
            return string.Empty;
        }
    }

    public static KnowledgeCheckEvaluation EvaluateKnowledgeCheck(string? interactivePayloadJson, int selectedIndex)
    {
        if (string.IsNullOrWhiteSpace(interactivePayloadJson))
            throw new InvalidOperationException("This lesson section does not contain an interactive knowledge check.");

        var payload = JsonSerializer.Deserialize<KnowledgeCheckPayload>(interactivePayloadJson, JsonHelpers.DefaultOptions)
            ?? throw new InvalidOperationException("Interactive knowledge check payload is invalid.");

        if (!payload.CorrectIndex.HasValue || payload.Options.Count == 0)
            throw new InvalidOperationException("Interactive knowledge check is missing answer configuration.");

        if (selectedIndex < 0 || selectedIndex >= payload.Options.Count)
            throw new ArgumentOutOfRangeException(nameof(selectedIndex), "Selected option index is out of range.");

        var correctIndex = payload.CorrectIndex.Value;
        return new KnowledgeCheckEvaluation(
            IsCorrect: selectedIndex == correctIndex,
            CorrectIndex: correctIndex,
            Explanation: payload.Explanation ?? string.Empty);
    }
}
