namespace SafeClip.Models;

public sealed record ClipboardPayload(
    string Text,
    string? Html,
    IReadOnlyList<string> FilePaths);
