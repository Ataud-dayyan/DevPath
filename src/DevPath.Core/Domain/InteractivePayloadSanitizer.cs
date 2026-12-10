using System.Text.Json;

namespace DevPath.Core.Domain;

public record KnowledgeCheckEvaluation(bool IsCorrect, int? CorrectIndex, string Feedback);

public static class InteractivePayloadSanitizer
{
    private sealed class KnowledgeCheckPayload
    {
        public string Prompt { get; set; } = string.Empty;
        public List<string> Options { get; set; } = new();
        public int? CorrectIndex { get; set; }
        public string Explanation { get; set; } = string.Empty;
        public string Hint { get; set; } = string.Empty;
    }

    private sealed class PublicKnowledgeCheckPayload
    {
        public string Prompt { get; set; } = string.Empty;
        public List<string> Options { get; set; } = new();
    }

    /// <summary>
    /// Strips correct answers, hints, and explanations from interactive section payloads before returning them to learners.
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

    /// <summary>
    /// Evaluates a learner's knowledge-check selection on the backend.
    /// When incorrect, explains the reasoning gap / hint WITHOUT immediately revealing the correct answer index.
    /// When correct, confirms the answer and returns the full explanation.
    /// </summary>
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
        var isCorrect = selectedIndex == correctIndex;

        if (isCorrect)
        {
            return new KnowledgeCheckEvaluation(
                IsCorrect: true,
                CorrectIndex: correctIndex,
                Feedback: string.IsNullOrWhiteSpace(payload.Explanation)
                    ? "Correct reasoning — you accurately applied this concept."
                    : payload.Explanation);
        }

        // Wrong answer: guide toward reasoning instead of immediately displaying the solution
        var guidedHint = !string.IsNullOrWhiteSpace(payload.Hint)
            ? payload.Hint
            : "Not quite — revisit the code walkthrough and common mistakes above, trace what actually happens at runtime, and try another option.";

        return new KnowledgeCheckEvaluation(
            IsCorrect: false,
            CorrectIndex: null,
            Feedback: guidedHint);
    }
}
