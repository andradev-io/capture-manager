using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace CodescoveryCaptureManager.Domain.Remote
{
    /// <summary>
    /// Constants and wire messages of "Invite". Mirrors <c>src/Remote/invite-worker/src/protocol.ts</c> (authoritative):
    /// change both and the design doc together. JSON is camelCase (<see cref="JsonSerializerDefaults.Web"/>).
    /// </summary>
    internal static class InviteProtocol
    {
        public const int Version = 1;
        public const int NameMaxChars = 40;
        public const int MaxWsMessageBytes = 65_536;
        public const int MaxJoinSealedChars = 512;
        public const int MaxSdpSealedChars = 49_152;
        public const int MaxViewersMin = 1;
        public const int MaxViewersMax = 10;
        public const int LifetimeSecondsMin = 300;
        public const int LifetimeSecondsMax = 28_800;

        public const string LinkFragmentKey = "k";
        public const string StateChannel = "state";
        public const string H264Fmtp = "level-asymmetry-allowed=1;packetization-mode=1;profile-level-id=42e01f";

        public const string PurposeJoin = "join";
        public const string PurposeOffer = "offer";
        public const string PurposeAnswer = "answer";

        public const string InvalidLinkReason = "invalid-link";

        private static readonly Regex IdPattern = new Regex("^[A-Za-z0-9_-]{22}$", RegexOptions.CultureInvariant);
        private static readonly Regex SecretPattern = new Regex("^[A-Za-z0-9_-]{43}$", RegexOptions.CultureInvariant);

        public static readonly JsonSerializerOptions Json = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };

        /// <summary>Share code or viewer id: 16 bytes, base64url, 22 chars.</summary>
        public static bool IsId(string value) => value != null && IsMatch(IdPattern, value);

        /// <summary>Presenter token or link secret: 32 bytes, base64url, 43 chars.</summary>
        public static bool IsSecret(string value) => value != null && IsMatch(SecretPattern, value);

        private static bool IsMatch(Regex pattern, string value) => value.Length <= 64 && pattern.IsMatch(value);

        public static string Serialize<T>(T message) => JsonSerializer.Serialize(message, Json);
    }

    // ------------------------------------------------------------------ HTTP

    internal sealed record CreateShareRequest(int V, int MaxViewers, int LifetimeSeconds);

    internal sealed record CreateShareResponse(string Code, string PresenterToken, long ExpiresAt, int MaxViewers);

    // ------------------------------------------------------------------ presenter -> Worker

    internal sealed record DecisionMessage(string ViewerId, bool Allow, string Reason = null)
    {
        public string T => "decision";
    }

    internal sealed record OfferMessage(string ViewerId, string Sealed)
    {
        public string T => "offer";
    }

    /// <summary><c>remove</c> or <c>failed</c>.</summary>
    internal sealed record ViewerCommandMessage(string T, string ViewerId);

    /// <summary><c>end</c> or <c>ping</c>.</summary>
    internal sealed record BareMessage(string T);

    // ------------------------------------------------------------------ Worker -> presenter

    /// <summary>Every Worker -> presenter frame, discriminated by <see cref="T"/>; fields not used by a type are null.</summary>
    internal sealed class WorkerMessage
    {
        public string T { get; set; }

        /// <summary>Share code on <c>ready</c>, error code on <c>error</c>.</summary>
        public string Code { get; set; }

        public long? ExpiresAt { get; set; }

        public int? MaxViewers { get; set; }

        public string ViewerId { get; set; }

        public string Sealed { get; set; }

        public string Reason { get; set; }

        public static WorkerMessage TryParse(string json)
        {
            if (string.IsNullOrEmpty(json) || json.Length > InviteProtocol.MaxWsMessageBytes) return null;
            try
            {
                var message = JsonSerializer.Deserialize<WorkerMessage>(json, InviteProtocol.Json);
                return string.IsNullOrEmpty(message?.T) ? null : message;
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }

    // ------------------------------------------------------------------ sealed plaintexts and data channel

    internal sealed record JoinPlaintext(string Name);

    internal sealed record SdpPlaintext(string Sdp);

    /// <summary>The only message on the data channel: <c>{"show":bool,"paused":bool}</c>.</summary>
    internal readonly record struct RemoteViewState(bool Show, bool Paused)
    {
        public string ToJson() => InviteProtocol.Serialize(new ViewStatePayload(Show, Paused));

        private sealed record ViewStatePayload(bool Show, bool Paused);
    }

    internal static class WorkerMessageTypes
    {
        public const string Ready = "ready";
        public const string Join = "join";
        public const string Answer = "answer";
        public const string Connected = "connected";
        public const string Left = "left";
        public const string Error = "error";
        public const string Ended = "ended";
        public const string Pong = "pong";

        public const string Remove = "remove";
        public const string Failed = "failed";
        public const string End = "end";
        public const string Ping = "ping";
    }

    /// <summary>Unix milliseconds of the wire to <see cref="DateTimeOffset"/>.</summary>
    internal static class UnixTime
    {
        public static DateTimeOffset FromMilliseconds(long value)
        {
            var clamped = Math.Clamp(value, 0, DateTimeOffset.MaxValue.ToUnixTimeMilliseconds());
            return DateTimeOffset.FromUnixTimeMilliseconds(clamped);
        }
    }
}
