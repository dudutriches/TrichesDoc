using System;
using System.IO;

namespace TrichesDoc.Core.Infra
{
    public static class Caminhos
    {
        public static string PastaVersao => Path.GetDirectoryName(typeof(Caminhos).Assembly.Location);
        public static string PastaLogs => Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.ApplicationData), "TrichesDoc", "logs");
        public static string PastaWebView2 => Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData), "TrichesDoc", "WebView2");
    }
}
