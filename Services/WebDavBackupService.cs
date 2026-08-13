using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace AnywhereWinUI.Services
{
    public class WebDavBackupItem
    {
        public string Name { get; set; } = string.Empty;
        public string FullPath { get; set; } = string.Empty;
        public DateTime LastModified { get; set; }
        public long Size { get; set; }
    }

    public static class WebDavBackupService
    {
        private static HttpClient CreateClient(string url, string username, string password)
        {
            var handler = new HttpClientHandler();
            if (CoreManager.Instance.IsRunning)
            {
                handler.Proxy = new WebProxy($"socks5://127.0.0.1:{AppSession.Instance.MixedPort}");
                handler.UseProxy = true;
            }

            var client = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(60)
            };

            if (!string.IsNullOrEmpty(username) || !string.IsNullOrEmpty(password))
            {
                var creds = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{username}:{password}"));
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", creds);
            }

            return client;
        }

        private static string CombineUrl(string baseUrl, string path)
        {
            baseUrl = baseUrl.TrimEnd('/');
            path = path.TrimStart('/').TrimEnd('/');
            return $"{baseUrl}/{path}";
        }

        private static string GetBackupFileName()
        {
            return $"SwellProxy_Backup_{DateTime.Now:yyyyMMdd_HHmmss}.zip";
        }

        public static async Task UploadBackupAsync(string url, string username, string password, string remotePath)
        {
            using var client = CreateClient(url, username, password);

            if (!string.IsNullOrWhiteSpace(remotePath) && remotePath != "/")
            {
                await EnsureDirectoryAsync(client, url, remotePath);
            }

            using var zipStream = new MemoryStream();
            await NodesManager.Instance.ExportBackupToStreamAsync(zipStream);
            zipStream.Position = 0;

            var fileName = GetBackupFileName();
            var fullUrl = CombineUrl(url, $"{remotePath.TrimEnd('/')}/{fileName}");

            using var content = new StreamContent(zipStream);
            var response = await client.PutAsync(fullUrl, content);
            response.EnsureSuccessStatusCode();
        }

        public static async Task<List<WebDavBackupItem>> ListBackupsAsync(string url, string username, string password, string remotePath)
        {
            using var client = CreateClient(url, username, password);
            var listUrl = CombineUrl(url, remotePath);

            var request = new HttpRequestMessage(new HttpMethod("PROPFIND"), listUrl);
            request.Headers.Add("Depth", "1");
            request.Content = new StringContent(
                @"<?xml version=""1.0"" encoding=""utf-8""?>
                <propfind xmlns=""DAV:""><allprop/></propfind>",
                Encoding.UTF8,
                "application/xml");

            var response = await client.SendAsync(request);
            if (response.StatusCode == HttpStatusCode.NotFound)
                return new List<WebDavBackupItem>();

            response.EnsureSuccessStatusCode();

            var xml = await response.Content.ReadAsStringAsync();
            var items = ParsePropFind(xml, listUrl);

            return items
                .Where(i => i.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(i => i.LastModified)
                .ToList();
        }

        public static async Task DownloadBackupAsync(string url, string username, string password, string remoteFilePath, string localZipPath)
        {
            using var client = CreateClient(url, username, password);

            var response = await client.GetAsync(remoteFilePath);
            response.EnsureSuccessStatusCode();

            await using var fs = new FileStream(localZipPath, FileMode.Create, FileAccess.Write);
            await response.Content.CopyToAsync(fs);
        }

        public static async Task DeleteBackupAsync(string url, string username, string password, string remoteFilePath)
        {
            using var client = CreateClient(url, username, password);
            var request = new HttpRequestMessage(HttpMethod.Delete, remoteFilePath);
            var response = await client.SendAsync(request);
            response.EnsureSuccessStatusCode();
        }

        private static async Task EnsureDirectoryAsync(HttpClient client, string baseUrl, string path)
        {
            var dirUrl = CombineUrl(baseUrl, path);
            var request = new HttpRequestMessage(new HttpMethod("MKCOL"), dirUrl);
            var response = await client.SendAsync(request);
            if ((int)response.StatusCode != 201 && (int)response.StatusCode != 405)
            {
                response.EnsureSuccessStatusCode();
            }
        }

        private static List<WebDavBackupItem> ParsePropFind(string xml, string baseUrl)
        {
            var items = new List<WebDavBackupItem>();
            try
            {
                var doc = XDocument.Parse(xml);
                XNamespace ns = "DAV:";

                foreach (var response in doc.Descendants(ns + "response"))
                {
                    var href = response.Element(ns + "href")?.Value ?? string.Empty;
                    var propstat = response.Element(ns + "propstat");
                    if (propstat == null) continue;

                    var prop = propstat.Element(ns + "prop");
                    if (prop == null) continue;

                    var resType = prop.Element(ns + "resourcetype");
                    bool isCollection = resType?.Element(ns + "collection") != null;
                    if (isCollection) continue;

                    var displayName = prop.Element(ns + "displayname")?.Value ?? Path.GetFileName(href);
                    var lastModStr = prop.Element(ns + "getlastmodified")?.Value;
                    var sizeStr = prop.Element(ns + "getcontentlength")?.Value;

                    DateTime.TryParse(lastModStr, out var lastMod);
                    long.TryParse(sizeStr, out var size);

                    string fullPath;
                    if (href.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                    {
                        fullPath = href;
                    }
                    else
                    {
                        var baseUri = new Uri(baseUrl);
                        fullPath = new Uri(baseUri, href).AbsoluteUri;
                    }

                    items.Add(new WebDavBackupItem
                    {
                        Name = displayName,
                        FullPath = fullPath,
                        LastModified = lastMod,
                        Size = size
                    });
                }
            }
            catch { }
            return items;
        }
    }
}
