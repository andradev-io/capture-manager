using System.Collections.Generic;
using System.Linq;

namespace CodescoveryCaptureManager.Domain.Services
{
    /// <summary>
    /// Ports the web viewer may listen on, in the order they are tried. The preferred one can be unusable with no
    /// program on it: WSL 2 in mirrored networking mode reserves 4096 consecutive Windows ports for Linux, and
    /// Hyper-V reserves blocks too. The alternates are spread across the port space so one such block cannot
    /// cover two candidates.
    /// </summary>
    public static class BridgePorts
    {
        public const int Preferred = 47800;

        private static readonly int[] Alternates = { 37800, 27800, 57800, 17800 };

        public static IReadOnlyList<int> Candidates(int preferred)
            => new[] { preferred }.Concat(Alternates.Where(port => port != preferred)).ToArray();
    }
}
