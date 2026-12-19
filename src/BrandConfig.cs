using System;
using System.Diagnostics;
using System.IO;

namespace DuApiCodexZh
{
    internal static class BrandConfig
    {
        public const string WindowTitle = "DuApi · Codex 中文助手";
        public const string HeaderTitle = "DuApi · Codex 中文助手";
        public const string HeaderSubtitle = "Codex Desktop 无损中文启动与菜单汉化工具";
        public const string VersionLabel = "v1.0";
        public const string FullVersion = "1.0.0";

        public const string SponsorName = "DuApi.cc";
        public const string SponsorUrl = "https://duapi.cc/";
        public const string PromoTitle = "全模型 AI API 聚合平台";
        public const string PromoSubtitle = "访问官网控制台  https://duapi.cc/";

        public const string DataFolderName = "DuApiCodexZh";
        public const string StorePackageName = "OpenAI.Codex";

        public static string GetDataDirectory()
        {
            string baseDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string dir = Path.Combine(baseDir, DataFolderName);
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            return dir;
        }

        public static void OpenExternalUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                return;
            }
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(url);
                psi.UseShellExecute = true;
                Process.Start(psi);
            }
            catch (Exception ex)
            {
                AppLogger.Write("url.open.failed " + url + " -> " + ex.Message);
            }
        }
    }
}
