using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

public static partial class Program
{
    internal static class UpdateChecker
    {
        public const string GITHUB_REPO = "your-username/BinaryEye";

        public static volatile bool HasUpdate = false;
        public static volatile string LatestVersion = "";
        public static volatile string ReleaseUrl = "";
        private static int _checkedOnce = 0;

        public static void CheckOnceAsync(string currentVersion, Action onUpdateFound)
        {
            if (Interlocked.Exchange(ref _checkedOnce, 1) != 0)
                return;

            if (string.IsNullOrWhiteSpace(GITHUB_REPO) ||
                GITHUB_REPO.IndexOf("your-username", StringComparison.OrdinalIgnoreCase) >= 0)
                return;

            Task.Run(delegate
            {
                try
                {
                    ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;

                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(
                        "https://api.github.com/repos/" + GITHUB_REPO + "/releases/latest");
                    req.Method = "GET";
                    req.UserAgent = "BinaryEyeStudio";
                    req.Accept = "application/vnd.github+json";
                    req.Timeout = 5000;
                    req.ReadWriteTimeout = 5000;
                    req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;

                    string json;
                    using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                    using (Stream stream = resp.GetResponseStream())
                    {
                        if (stream == null) return;
                        using (StreamReader reader = new StreamReader(stream))
                        {
                            json = reader.ReadToEnd();
                        }
                    }

                    if (string.IsNullOrEmpty(json))
                        return;

                    Match mTag = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"([^\"]+)\"");
                    Match mUrl = Regex.Match(json, "\"html_url\"\\s*:\\s*\"([^\"]+)\"");
                    if (!mTag.Success || !mUrl.Success)
                        return;

                    string tagName = mTag.Groups[1].Value.Trim();
                    string htmlUrl = mUrl.Groups[1].Value.Replace("\\/", "/").Trim();

                    if (!htmlUrl.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase))
                        return;

                    Version currentVer;
                    Version remoteVer;
                    if (!TryParseVersion(currentVersion, out currentVer) ||
                        !TryParseVersion(tagName, out remoteVer))
                        return;

                    if (remoteVer > currentVer)
                    {
                        LatestVersion = tagName;
                        ReleaseUrl = htmlUrl;
                        HasUpdate = true;

                        if (onUpdateFound != null)
                        {
                            try { onUpdateFound(); }
                            catch { }
                        }
                    }
                }
                catch
                {
                }
            });
        }

        private static bool TryParseVersion(string raw, out Version ver)
        {
            ver = null;
            if (string.IsNullOrWhiteSpace(raw))
                return false;

            string s = raw.Trim();
            if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase))
                s = s.Substring(1);

            int suffixIdx = s.IndexOfAny(new char[] { '-', '+', ' ' });
            if (suffixIdx >= 0)
                s = s.Substring(0, suffixIdx);

            string[] parts = s.Split('.');
            if (parts.Length < 1 || parts.Length > 4)
                return false;

            int[] nums = new int[4];
            for (int i = 0; i < parts.Length; i++)
            {
                int val;
                if (!int.TryParse(parts[i], out val) || val < 0)
                    return false;
                nums[i] = val;
            }

            if (parts.Length == 4)
                ver = new Version(nums[0], nums[1], nums[2], nums[3]);
            else
                ver = new Version(nums[0], nums[1], nums[2]);

            return true;
        }

        public static void OpenReleasePage()
        {
            try
            {
                string url = ReleaseUrl;
                if (!string.IsNullOrEmpty(url) &&
                    url.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase))
                {
                    Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                }
            }
            catch
            {
            }
        }
    }
}
