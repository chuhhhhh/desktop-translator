using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

internal static class TranslationService
{
    internal const int InputLimit = 750;
    private const string Endpoint = "https://fanyi-api.baidu.com/api/trans/vip/translate";
    private static readonly Regex Han = new Regex(@"[\u3400-\u4DBF\u4E00-\u9FFF\uF900-\uFAFF]");
    private static readonly Regex Kana = new Regex(@"[\u3041-\u309F\u30A0-\u30FF\uFF66-\uFF9D]");
    private static readonly HttpClient Client = new HttpClient(
        new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(10)
    };

    internal static string ChooseTarget(string input, int direction)
    {
        if (direction == 1)
            return "zh";
        if (direction == 2)
            return "en";

        return Han.IsMatch(input) && !Kana.IsMatch(input) ? "en" : "zh";
    }

    internal static async Task<string> TranslateAsync(string input, string target, BaiduCredentials credentials)
    {
        var query = input.Replace("\r\n", "\n").Replace("\r", "\n");
        var salt = Guid.NewGuid().ToString("N");
        try
        {
            var parameters = new Dictionary<string, string>
            {
                { "q", query },
                { "from", "auto" },
                { "to", target },
                { "appid", credentials.AppId },
                { "salt", salt },
                { "sign", Sign(credentials, query, salt) }
            };

            using (var body = new FormUrlEncodedContent(parameters))
            using (var response = await Client.PostAsync(Endpoint, body).ConfigureAwait(false))
            {
                if ((int)response.StatusCode == 429)
                    throw new TranslationException("请求过于频繁，请稍后再试。");

                response.EnsureSuccessStatusCode();
                var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                return ReadTranslation(json);
            }
        }
        catch (OperationCanceledException)
        {
            throw new TranslationException("直连百度翻译超时，请重试。");
        }
        catch (HttpRequestException)
        {
            throw new TranslationException("无法直连百度翻译，请检查网络后重试。");
        }
        catch (CryptographicException)
        {
            throw new TranslationException("Windows 无法生成百度接口所需的签名。");
        }
        catch (ArgumentException)
        {
            throw new TranslationException("百度翻译返回了无法读取的结果。");
        }
        catch (InvalidOperationException)
        {
            throw new TranslationException("百度翻译返回了无法读取的结果。");
        }
    }

    private static string Sign(BaiduCredentials credentials, string query, string salt)
    {
        var data = Encoding.UTF8.GetBytes(credentials.AppId + query + salt + credentials.Secret);
        try
        {
            using (var md5 = MD5.Create())
                return BitConverter.ToString(md5.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
        }
        finally
        {
            Array.Clear(data, 0, data.Length);
        }
    }

    private static string ReadTranslation(string json)
    {
        var root = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
        if (root == null)
            throw new TranslationException("百度翻译返回了无法读取的结果。");

        object error;
        if (root.TryGetValue("error_code", out error))
        {
            var code = Convert.ToString(error, CultureInfo.InvariantCulture);
            if (code != "52000")
                throw new TranslationException(ErrorMessage(code));
        }

        object parts;
        var lines = new List<string>();
        var segments = root.TryGetValue("trans_result", out parts) ? parts as object[] : null;
        if (segments != null)
        {
            foreach (var segment in segments)
            {
                var fields = segment as Dictionary<string, object>;
                object translated;
                if (fields != null && fields.TryGetValue("dst", out translated) && translated is string)
                    lines.Add((string)translated);
            }
        }

        var result = String.Join("\n", lines).Replace("\r\n", "\n").Replace("\n", Environment.NewLine);
        if (String.IsNullOrWhiteSpace(result))
            throw new TranslationException("百度翻译没有返回译文，请重试。");

        return result;
    }

    private static string ErrorMessage(string code)
    {
        switch (code)
        {
            case "52001":
                return "百度翻译处理超时，请重试。";
            case "52003":
                return "百度未授权此 APP ID，请核对并确认已开通通用文本翻译。";
            case "54001":
                return "百度鉴权失败，请核对 APP ID 和密钥。";
            case "54003":
            case "54005":
                return "请求过于频繁，请稍后再试。";
            case "54004":
                return "百度翻译账户余额不足，请查看开放平台控制台。";
            case "58000":
                return "百度拒绝当前 IP，请检查控制台的 IP 限制。";
            case "58002":
                return "百度翻译服务已关闭，请到控制台开启。";
            case "90107":
                return "百度开发者认证未通过或未生效，请查看控制台。";
            default:
                return "百度翻译请求失败（" + code + "）。";
        }
    }
}

internal sealed class TranslationException : Exception
{
    internal TranslationException(string message) : base(message) { }
}

internal sealed class BaiduCredentials
{
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "DesktopTranslator", "baidu.dat");

    internal string AppId { get; private set; }
    internal string Secret { get; private set; }

    internal BaiduCredentials(string appId, string secret)
    {
        AppId = appId;
        Secret = secret;
    }

    internal static BaiduCredentials Load()
    {
        try
        {
            if (!File.Exists(SettingsPath))
                return null;

            return Unprotect(File.ReadAllBytes(SettingsPath));
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
        catch (CryptographicException) { return null; }
    }

    internal void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
        var temporaryPath = SettingsPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temporaryPath, Protect());
            if (File.Exists(SettingsPath))
                File.Replace(temporaryPath, SettingsPath, null);
            else
                File.Move(temporaryPath, SettingsPath);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }

    private byte[] Protect()
    {
        var data = Encoding.UTF8.GetBytes(AppId + "\n" + Secret);
        try
        {
            return ProtectedData.Protect(data, null, DataProtectionScope.CurrentUser);
        }
        finally
        {
            Array.Clear(data, 0, data.Length);
        }
    }

    private static BaiduCredentials Unprotect(byte[] stored)
    {
        var data = ProtectedData.Unprotect(stored, null, DataProtectionScope.CurrentUser);
        try
        {
            var fields = Encoding.UTF8.GetString(data).Split(new[] { '\n' }, 2);
            if (fields.Length != 2 || fields[0].Length == 0 || fields[1].Length == 0)
                return null;

            return new BaiduCredentials(fields[0], fields[1]);
        }
        finally
        {
            Array.Clear(data, 0, data.Length);
        }
    }
}
