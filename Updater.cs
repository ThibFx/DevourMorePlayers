using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace DevourMorePlayers;

internal static class Updater
{
    private const string BaseUrl = "https://github.com/ThibFx/DevourMorePlayers/releases/latest/download/";
    private const string ManifestName = "update.txt";
    private const string DllName = "DevourMorePlayers.dll";

    private const string PublicKey =
        "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAE3Z0WyCqBHdjpUGtD7jmmeGWPTGf8HxRx1MYnp7+KhFLFX8I3+O5ZeovwlHlkacS+V8D8i1ALtRi0+hipj+RNpg==";

    private const int MaxManifestBytes = 1024;
    private const int MaxDllBytes = 8 * 1024 * 1024;

    public static void CleanUp(string pluginPath, Action<string> log)
    {
        try
        {
            var folder = Path.GetDirectoryName(pluginPath);
            if (folder == null) return;

            foreach (var old in Directory.GetFiles(folder, Path.GetFileName(pluginPath) + "*.old"))
            {
                try { File.Delete(old); }
                catch (Exception e) { log($"[maj] ancienne version non supprimee ({e.GetType().Name})"); }
            }

            var incoming = pluginPath + ".new";
            if (File.Exists(incoming)) File.Delete(incoming);
        }
        catch (Exception e)
        {
            log($"[maj] nettoyage impossible ({e.GetType().Name})");
        }
    }

    public static void Start(string pluginPath, Version current, Action<string> log)
    {
        Task.Run(async () =>
        {
            try
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
                http.DefaultRequestHeaders.UserAgent.ParseAdd("DevourMorePlayers");

                var manifest = await Download(http, BaseUrl + ManifestName, MaxManifestBytes);
                var signature = Encoding.ASCII.GetString(await Download(http, BaseUrl + ManifestName + ".sig", MaxManifestBytes));

                if (!TryReadManifest(manifest, signature, PublicKey, out var version, out var sha256))
                {
                    log("[maj] manifeste refuse : signature ou format invalide");
                    return;
                }

                if (version <= current)
                {
                    log($"[maj] a jour ({current})");
                    return;
                }

                var dll = await Download(http, BaseUrl + DllName, MaxDllBytes);
                if (!HashMatches(dll, sha256))
                {
                    log("[maj] fichier refuse : son empreinte ne correspond pas au manifeste signe");
                    return;
                }

                Install(pluginPath, dll);
                Notice.UpdateInstalled(version);
                log($"[maj] version {version} installee, active au prochain lancement du jeu");
            }
            catch (Exception e)
            {
                log($"[maj] verification impossible ({e.GetType().Name}: {e.Message})");
            }
        });
    }

    private static async Task<byte[]> Download(HttpClient http, string url, int maxBytes)
    {
        using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength > maxBytes) throw new InvalidDataException("fichier trop volumineux");

        var bytes = await response.Content.ReadAsByteArrayAsync();
        if (bytes.Length > maxBytes) throw new InvalidDataException("fichier trop volumineux");
        return bytes;
    }

    internal static bool TryReadManifest(byte[] manifest, string signatureBase64, string publicKeyBase64, out Version version, out string sha256)
    {
        version = new Version(0, 0);
        sha256 = string.Empty;
        try
        {
            using var key = ECDsa.Create();
            key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicKeyBase64), out _);
            if (!key.VerifyData(manifest, Convert.FromBase64String(signatureBase64.Trim()), HashAlgorithmName.SHA256)) return false;

            var lines = Encoding.UTF8.GetString(manifest).Split('\n', StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length != 2) return false;
            if (!Version.TryParse(lines[0].Trim(), out var parsed)) return false;

            var hash = lines[1].Trim().ToLowerInvariant();
            if (hash.Length != 64) return false;

            version = parsed;
            sha256 = hash;
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    internal static bool HashMatches(byte[] data, string sha256)
    {
        using var sha = SHA256.Create();
        var actual = Convert.ToHexString(sha.ComputeHash(data)).ToLowerInvariant();
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(actual), Encoding.ASCII.GetBytes(sha256));
    }

    internal static void Install(string pluginPath, byte[] dll)
    {
        var incoming = pluginPath + ".new";
        var old = pluginPath + ".old";

        File.WriteAllBytes(incoming, dll);
        if (File.Exists(old))
        {
            try { File.Delete(old); }
            catch (Exception) { old = pluginPath + "." + Guid.NewGuid().ToString("N") + ".old"; }
        }

        File.Move(pluginPath, old);
        try
        {
            File.Move(incoming, pluginPath);
        }
        catch
        {
            File.Move(old, pluginPath);
            throw;
        }
    }
}
