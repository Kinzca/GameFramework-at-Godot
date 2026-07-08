namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain realtime message envelope that avoids protocol-generated payload classes.
/// </summary>
public sealed record RealtimeMessageEnvelope
{
    /// <summary>Creates a realtime message envelope.</summary>
    public RealtimeMessageEnvelope(
        string messageId,
        string profileId,
        RealtimeMessagePayloadKind payloadKind,
        string? textPayload = null,
        IReadOnlyList<byte>? binaryPayload = null,
        string? contentType = null)
    {
        if (!Enum.IsDefined(payloadKind))
        {
            throw new ArgumentOutOfRangeException(nameof(payloadKind), "Realtime payload kind must be defined.");
        }

        var normalizedBinaryPayload = binaryPayload?.ToArray() ?? [];
        if (payloadKind == RealtimeMessagePayloadKind.Text && textPayload is null)
        {
            throw new ArgumentException("Text realtime messages require a text payload.", nameof(textPayload));
        }

        if (payloadKind == RealtimeMessagePayloadKind.Binary && normalizedBinaryPayload.Length == 0)
        {
            throw new ArgumentException("Binary realtime messages require at least one payload byte.", nameof(binaryPayload));
        }

        MessageId = messageId?.Trim() ?? string.Empty;
        ProfileId = profileId?.Trim() ?? string.Empty;
        PayloadKind = payloadKind;
        TextPayload = payloadKind == RealtimeMessagePayloadKind.Text ? textPayload ?? string.Empty : null;
        BinaryPayload = Array.AsReadOnly(payloadKind == RealtimeMessagePayloadKind.Binary ? normalizedBinaryPayload : []);
        ContentType = string.IsNullOrWhiteSpace(contentType) ? null : contentType.Trim();
        PayloadSizeBytes = payloadKind == RealtimeMessagePayloadKind.Text
            ? System.Text.Encoding.UTF8.GetByteCount(TextPayload!)
            : BinaryPayload.Count;
    }

    /// <summary>Gets the stable message id candidate.</summary>
    public string MessageId { get; }

    /// <summary>Gets the realtime profile id candidate.</summary>
    public string ProfileId { get; }

    /// <summary>Gets the payload kind.</summary>
    public RealtimeMessagePayloadKind PayloadKind { get; }

    /// <summary>Gets the text payload when this is a text message.</summary>
    public string? TextPayload { get; }

    /// <summary>Gets the binary payload copy when this is a binary message.</summary>
    public IReadOnlyList<byte> BinaryPayload { get; }

    /// <summary>Gets sanitized optional content type metadata.</summary>
    public string? ContentType { get; }

    /// <summary>Gets the payload size in bytes.</summary>
    public long PayloadSizeBytes { get; }
}
