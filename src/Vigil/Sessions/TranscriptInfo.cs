namespace Vigil.Sessions;

/// <summary>What a transcript tail read yields: title, branch, and context usage.</summary>
public readonly record struct TranscriptInfo(
    string? Title, string? Branch, long ContextTokens, string? Model, double? CtxFraction);
