namespace Spruce.Core.Storage;

/// <summary>One capture in a workspace as shown in the gallery.</summary>
public sealed record CaptureItem(string Id, string ImagePath, DateTimeOffset TakenAt, bool HasSidecar);
