using System.Text.Json;
using System.Text.Json.Nodes;
using TftDesk;

static class Program
{
    public static void Log(Exception e) => Console.WriteLine("Rejected damaged cache (" + e.GetType().Name + ")");
    static void Check(bool ok) { if (!ok) throw new Exception("Update test failed"); }
    static async Task Main(string[] args)
    {
        var old = new Version(0, 12, 0);
        const string name = "AmeeTFT-Setup-0.13.0-win-x64.exe";
        var release = JsonSerializer.SerializeToNode(new {
            tag_name = "v0.13.0", draft = false, prerelease = false,
            assets = new[] { new { name, state = "uploaded", size = 80000000,
                browser_download_url = "https://github.com/doubleD1302/AmeeTFT/releases/download/v0.13.0/" + name,
                digest = "sha256:" + new string('a',64) } }
        })!;
        ReleaseUpdate? Parse(Version v) => ReleaseUpdate.Parse(release.Deserialize<JsonElement>(), v);
        Check(Parse(old)?.Name == name && Parse(new(0,13,0)) == null && Parse(new(1,0,0)) == null);
        release["prerelease"] = true;
        Check(Parse(old) == null);
        release["prerelease"] = false;
        foreach (var field in new[] { "digest", "browser_download_url" })
        {
            var asset = release["assets"]![0]!;
            var saved = asset[field]!.GetValue<string>();
            asset[field] = "https://example.invalid/a.exe";
            try { Parse(old); throw new Exception("Accepted invalid asset"); }
            catch (InvalidDataException) { }
            asset[field] = saved;
        }
        var root = Directory.CreateTempSubdirectory("AmeeTest-").FullName;
        try
        {
            var catalogs = new CatalogUpdates(root, "App/www");
            var data = JsonNode.Parse(catalogs.Current.GetRawText())!;
            Check(!catalogs.Validate(catalogs.Current));
            data["meta"]!["date"] = DateTimeOffset.Parse("2099-01-01T00:00:00Z");
            Check(catalogs.Validate(data.Deserialize<JsonElement>()));
            var aug = data["augs"]!.AsObject().First().Value!;
            var tier = aug["tier"]!.GetValue<string>();
            aug["tier"] = "–";
            try { catalogs.Validate(data.Deserialize<JsonElement>()); throw new Exception("Accepted unranked augment"); }
            catch (InvalidDataException) { }
            aug["tier"] = tier;
            var cache = Path.Combine(root, "updates", "catalog.json");
            UpdateFiles.Save(cache, JsonSerializer.SerializeToUtf8Bytes(data));
            Check(new CatalogUpdates(root,"App/www").Current.GetProperty("meta").GetProperty("date").GetDateTimeOffset().Year == 2099);
            data["meta"]!["patch"] = "20.1";
            Check(!catalogs.Validate(data.Deserialize<JsonElement>()));
            UpdateFiles.Save(cache, [0]);
            Check(new CatalogUpdates(root,"App/www").Current.GetRawText() == catalogs.Current.GetRawText());
            Console.WriteLine("Release validation, version ordering, catalog validation and offline fallback passed.");
            if (args.Contains("--online"))
            {
                var target = Path.Combine(root, "data");
                Directory.CreateDirectory(target);
                data = JsonNode.Parse(catalogs.Current.GetRawText())!;
                data["meta"]!["date"] = DateTimeOffset.UnixEpoch;
                File.WriteAllBytes(Path.Combine(target,"catalog.json"), JsonSerializer.SerializeToUtf8Bytes(data));
                var remote = new CatalogUpdates(root,root);
                Check(await remote.Check(default));
                Console.WriteLine(remote.Current.GetProperty("meta").GetProperty("date"));
                Check(!await remote.Check(default));
                var next = await ReleaseUpdate.Latest(args.Contains("--previous") ? new Version(0,11,0) : old, default);
                Check(next != null);
                await next!.Stage(".cache/release-check", default);
                Console.WriteLine("Verified GitHub installer " + next.Name + " " + next.Hash);
            }
        }
        finally { Directory.Delete(root, true); }
    }
}
