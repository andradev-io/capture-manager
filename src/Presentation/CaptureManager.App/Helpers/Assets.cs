using System.IO;
using System.Reflection;

namespace CaptureManager.App.Helpers
{
    internal static class Assets
    {
        public static Stream GetIconImageStream() => Assembly.GetExecutingAssembly()
            .GetManifestResourceStream($"CaptureManager.App.Assets.icon.ico");
    }
}
