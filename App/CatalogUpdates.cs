using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using J = System.Text.Json.JsonElement;

namespace TftDesk;

static class UpdateFiles
{
    internal const string Repository = "doubleD1302/AmeeTFT";
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(5) };
    static UpdateFiles() => Http.DefaultRequestHeaders.UserAgent.ParseAdd("AmeeTFT/Windows");

    public static async Task<byte[]> Get(string url, int limit, CancellationToken token)
    {
        using var buffer = new MemoryStream();
        await Download(url, buffer, limit, token);
        return buffer.ToArray();
    }

    public static async Task Download(string url, Stream output, int limit, CancellationToken token)
    {
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(token);
        cancel.CancelAfter(limit > 10_000_000 ? TimeSpan.FromMinutes(8) : TimeSpan.FromSeconds(40));
        using var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancel.Token);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength > limit) throw new InvalidDataException();
        await using var input = await response.Content.ReadAsStreamAsync(cancel.Token);
        var buffer = new byte[81920];
        int length = 0;
        while (await input.ReadAsync(buffer, cancel.Token) is int n && n > 0)
        {
            length += n;
            if (length > limit) throw new InvalidDataException();
            await output.WriteAsync(buffer.AsMemory(0, n), cancel.Token);
        }
    }

    public static string Hash(byte[] content) => Convert.ToHexStringLower(SHA256.HashData(content));
    public static void Save(string path, byte[] bytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".part";
        try { File.WriteAllBytes(temp, bytes); File.Move(temp, path, true); }
        finally { File.Delete(temp); }
    }
}

sealed class CatalogUpdates
{
    const string Feed = "https://raw.githubusercontent.com/" + UpdateFiles.Repository + "/catalog/";
    const int Limit = 8_000_000;
    readonly string path;
    readonly J bundled;
    public J Current { get; private set; }
    public string Status { get; private set; } = "Đang dùng dữ liệu ngoại tuyến.";
    public CatalogUpdates(string root, string www)
    {
        var bytes = File.ReadAllBytes(Path.Combine(www, "data", "catalog.json"));
        Current = bundled = JsonSerializer.Deserialize<J>(bytes);
        path = Path.Combine(root, "updates", "catalog.json");
        if (!File.Exists(path)) return;
        try
        {
            if (new FileInfo(path).Length > Limit) return;
            var cached = JsonSerializer.Deserialize<J>(File.ReadAllBytes(path));
            if (Validate(cached)) Current = cached;
        }
        catch (Exception e) { Program.Log(e); }
    }

    static DateTimeOffset Date(J data) => data.GetProperty("meta").GetProperty("date").GetDateTimeOffset();
    bool Compatible(J m)
    {
        var original = bundled.GetProperty("meta");
        return m.GetProperty("patch").GetString() == original.GetProperty("patch").GetString()
            && m.GetProperty("version").GetString() == original.GetProperty("version").GetString();
    }

    public bool Validate(J data)
    {
        var m = data.GetProperty("meta");
        if (!Compatible(m) || Date(data) <= Date(Current)) return false;
        var comps = data.GetProperty("comps");
        if (comps.GetArrayLength() is < 10 or > 500 || comps.GetArrayLength() != m.GetProperty("total").GetInt32())
            throw new InvalidDataException();
        foreach (var kind in new[] { "units", "traits", "items", "augs" })
        {
            var known = bundled.GetProperty(kind).EnumerateObject().Select(p => p.Name).ToHashSet();
            if (!known.SetEquals(data.GetProperty(kind).EnumerateObject().Select(p => p.Name)))
                throw new InvalidDataException("Catalog requires different game assets");
        }
        foreach (var aug in data.GetProperty("augs").EnumerateObject())
            if (!aug.Value.TryGetProperty("tier", out var tier) || tier.GetString() is not ("S" or "A" or "B" or "C" or "D"))
                throw new InvalidDataException($"Missing or invalid augment tier for {aug.Name}");
        var ids = new HashSet<string>();
        foreach (var comp in comps.EnumerateArray())
        {
            string id = comp.GetProperty("id").GetString()!;
            if (string.IsNullOrEmpty(id) || !id.All(char.IsAsciiDigit) || !ids.Add(id)
                || comp.GetProperty("count").GetInt32() <= 0 || comp.GetProperty("ids").GetArrayLength() is < 1 or > 28
                || comp.GetProperty("tier").GetString() is not ("S" or "A" or "B" or "C" or "D" or "–"))
                throw new InvalidDataException();
            foreach (var unit in comp.GetProperty("ids").EnumerateArray())
                _ = data.GetProperty("units").GetProperty(unit.GetString()!);
            foreach (var gear in comp.GetProperty("gear").EnumerateObject())
                foreach (var item in gear.Value.EnumerateArray())
                    _ = data.GetProperty("items").GetProperty(item.GetString()!);
        }
        return true;
    }

    public async Task<bool> Check(CancellationToken token)
    {
        var m = JsonSerializer.Deserialize<J>(await UpdateFiles.Get(Feed + "meta.json", 8192, token));
        if (m.GetProperty("schema").GetInt32() != 1 || !Compatible(m) || m.TryGetProperty("availablePatch", out _))
        {
            Status = "Có bản vá mới. Giữ giáo án hiện tại đến khi ứng dụng tương thích.";
            return false;
        }
        if (m.GetProperty("date").GetDateTimeOffset() <= Date(Current))
        {
            Status = "Đã có giáo án mới nhất từ kho đồng bộ.";
            return false;
        }
        var bytes = await UpdateFiles.Get(Feed + "catalog.json", Limit, token);
        if (bytes.Length != m.GetProperty("size").GetInt32() || UpdateFiles.Hash(bytes) != m.GetProperty("sha256").GetString())
            throw new InvalidDataException("Catalog digest mismatch");
        var next = JsonSerializer.Deserialize<J>(bytes);
        if (!Validate(next) || Date(next) != m.GetProperty("date").GetDateTimeOffset()) throw new InvalidDataException();
        token.ThrowIfCancellationRequested();
        UpdateFiles.Save(path, bytes);
        Current = next;
        Status = "Đã đồng bộ giáo án mới.";
        return true;
    }
}
