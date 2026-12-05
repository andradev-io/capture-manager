using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace CodescoveryCaptureManager.Domain.Remote
{
    /// <summary>
    /// Final touch on the non-trickle offer: adds ICE candidates that arrived after the local description was set
    /// (SIPSorcery leaves them out) and drops IPv6 candidates no remote viewer can use (link-local fe80::/10, unique
    /// local fc00::/7), which only bloat the sealed SDP (limit 48 KiB).
    /// </summary>
    internal static class OfferSdp
    {
        private const string CandidatePrefix = "a=candidate:";
        private const string EndOfCandidates = "a=end-of-candidates";

        /// <param name="lateCandidates">Candidate attribute values without the <c>a=candidate:</c> prefix.</param>
        public static string Complete(string sdp, IEnumerable<string> lateCandidates)
        {
            if (string.IsNullOrEmpty(sdp)) return sdp;
            var newline = sdp.Contains("\r\n") ? "\r\n" : "\n";
            var lines = sdp.Split(newline).ToList();
            var trailingEmpty = lines.Count > 0 && lines[^1].Length == 0;
            if (trailingEmpty) lines.RemoveAt(lines.Count - 1);

            var extras = (lateCandidates ?? Array.Empty<string>())
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Select(c => c.Trim())
                .Select(c => c.StartsWith("candidate:", StringComparison.Ordinal) ? c.Substring("candidate:".Length) : c)
                .Where(IsUseful)
                .Distinct(StringComparer.Ordinal)
                .ToArray();

            var output = new StringBuilder(sdp.Length + extras.Sum(e => e.Length + 16));
            var section = new List<string>();
            foreach (var line in lines)
            {
                if (line.StartsWith("m=", StringComparison.Ordinal))
                {
                    Flush(section, extras, output, newline);
                    section.Clear();
                }
                section.Add(line);
            }
            Flush(section, extras, output, newline);

            var result = output.ToString();
            return trailingEmpty ? result : result.Substring(0, result.Length - newline.Length);
        }

        private static void Flush(List<string> section, string[] extras, StringBuilder output, string newline)
        {
            var isMedia = section.Count > 0 && section[0].StartsWith("m=", StringComparison.Ordinal);
            var kept = section.Where(line => !line.StartsWith(CandidatePrefix, StringComparison.Ordinal) || IsUseful(line.Substring(CandidatePrefix.Length))).ToList();
            if (isMedia)
            {
                var present = new HashSet<string>(kept.Where(l => l.StartsWith(CandidatePrefix, StringComparison.Ordinal)).Select(l => l.Substring(CandidatePrefix.Length).Trim()), StringComparer.Ordinal);
                var missing = extras.Where(e => !present.Contains(e)).Select(e => CandidatePrefix + e).ToList();
                if (missing.Count > 0)
                {
                    var at = kept.FindIndex(l => l == EndOfCandidates);
                    if (at < 0) at = kept.Count;
                    kept.InsertRange(at, missing);
                }
            }
            foreach (var line in kept) output.Append(line).Append(newline);
        }

        /// <summary>False for IPv6 link-local and unique-local addresses; anything unparsable is kept.</summary>
        internal static bool IsUseful(string candidate)
        {
            var parts = candidate.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 5 || !IPAddress.TryParse(parts[4].Trim('[', ']'), out var address)) return true;
            if (address.AddressFamily != AddressFamily.InterNetworkV6) return true;
            if (address.IsIPv6LinkLocal) return false;
            var first = address.GetAddressBytes()[0];
            return (first & 0xFE) != 0xFC;
        }
    }
}
