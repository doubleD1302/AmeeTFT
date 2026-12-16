using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using J = System.Text.Json.JsonElement;

namespace TftDesk;

sealed record ReleaseUpdate(Version Version, string Name, string Url, int Size, string Hash)
{
    const string Repo = UpdateFiles.Repository;
    const string Api = "https://api.github.com/repos/" + Repo + "/releases/latest";
    public static async Task<ReleaseUpdate?> Latest(Version current, CancellationToken token) =>
        Parse(JsonSerializer.Deserialize<J>(await UpdateFiles.Get(Api, 1_000_000, token)), current);

    public static ReleaseUpdate? Parse(J release, Version current)
    {
        if (release.GetProperty("draft").GetBoolean() || release.GetProperty("prerelease").GetBoolean()) return null;
        string tag = release.GetProperty("tag_name").GetString() ?? "";
        if (!Regex.IsMatch(tag, @"\Av[0-9]+\.[0-9]+\.[0-9]+\z") || !Version.TryParse(tag[1..], out var version)
            || "v" + version != tag) throw new InvalidDataException("Unexpected tag");
        if (version <= current) return null;
        string name = $"AmeeTFT-Setup-{version}-win-x64.exe";
        var asset = release.GetProperty("assets").EnumerateArray().Single(a => a.GetProperty("name").GetString() == name);
        var url = $"https://github.com/{Repo}/releases/download/{tag}/{name}";
        string digest = asset.GetProperty("digest").GetString() ?? "";
        int size = asset.GetProperty("size").GetInt32();
        if (asset.GetProperty("state").GetString() != "uploaded" || asset.GetProperty("browser_download_url").GetString() != url
            || !Regex.IsMatch(digest, @"\Asha256:[0-9a-f]{64}\z") || size is < 1_000_000 or > 268_435_456)
            throw new InvalidDataException("Unexpected release asset");
        return new(version, name, url, size, digest[7..]);
    }

    string FilePath(string root) => Path.Combine(root, "updates", Name);
    void Verify(FileStream file)
    {
        if (file.Length != Size || Convert.ToHexStringLower(SHA256.HashData(file)) != Hash ||
            FileVersionInfo.GetVersionInfo(file.Name).ProductVersion?.Trim() != Version.ToString())
            throw new InvalidDataException("Invalid installer");
    }
    public async Task Stage(string root, CancellationToken token)
    {
        var path = FilePath(root);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (File.Exists(path))
        {
            try { using var cached = File.OpenRead(path); Verify(cached); return; }
            catch (InvalidDataException) { File.Delete(path); }
        }
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".part";
        try
        {
            await using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true))
                await UpdateFiles.Download(Url, file, Size, token).ConfigureAwait(false);
            using (var input = File.OpenRead(temp)) Verify(input);
            token.ThrowIfCancellationRequested();
            File.Move(temp, path, true);
        }
        finally { File.Delete(temp); }
    }

    public void Install(string root)
    {
        using var file = File.OpenRead(FilePath(root));
        Verify(file);
        Process.Start(new ProcessStartInfo(file.Name)
        {
            UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden,
            WorkingDirectory = Path.GetDirectoryName(file.Name)!,
            Arguments = $"/VERYSILENT /SUPPRESSMSGBOXES /SP- /NORESTART /NOCLOSEAPPLICATIONS /WAITPID={Environment.ProcessId}"
        })?.Dispose();
    }
}
