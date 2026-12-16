using System.Text.Json;
using System.IO;
using Microsoft.Win32;
using System.Windows.Threading;
using J = System.Text.Json.JsonElement;

namespace TftDesk;

sealed partial class Shell
{
    readonly CancellationTokenSource stopping = new();
    readonly DispatcherTimer schedule = new() { Interval = TimeSpan.FromHours(3) };
    static readonly Version currentVersion = typeof(Shell).Assembly.GetName().Version!;
    readonly bool installed = IsInstalled();
    bool autoCatalog, autoRelease, checking, explicitInstall;
    ReleaseUpdate? ready;
    public ReleaseUpdate? PendingInstall => !overlays.InMatch && (explicitInstall || (installed && autoRelease)) ? ready : null;
    string releaseStatus = "Sẵn sàng kiểm tra.";
    static bool IsInstalled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\AmeeTFT_is1");
        return key?.GetValue("InstallLocation") is string path &&
            string.Equals(Path.TrimEndingDirectorySeparator(path), Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory), StringComparison.OrdinalIgnoreCase);
    }
    void InstallNow()
    {
        if (ready == null || checking) return;
        if (overlays.InMatch) { Toast("Hãy cập nhật sau khi kết thúc trận."); return; }
        explicitInstall = true;
        Close();
    }
    string catalogStatus = "Sẵn sàng đồng bộ.";
    string? Last(string key) => store.Read(key) is { ValueKind: JsonValueKind.String } date ? date.GetString() : null;
    void Stamp(string key) => store.Save(key, JsonSerializer.Serialize(DateTimeOffset.UtcNow));
    void StartUpdates()
    {
        if (schedule.IsEnabled) { ReportUpdates(); return; }
        autoCatalog = store.Read("autoCatalog").ValueKind != JsonValueKind.False;
        autoRelease = store.Read("autoRelease").ValueKind != JsonValueKind.False;
        schedule.Tick += async (_, _) => await CheckUpdates(false);
        schedule.Start();
        _ = CheckUpdates(false);
    }
    void StopUpdates()
    {
        schedule.Stop();
        stopping.Cancel();
    }
    void ChangeUpdates(J m)
    {
        var enabled = m.GetProperty("enabled").GetBoolean();
        switch (m.GetProperty("key").GetString())
        {
            case "autoCatalog": autoCatalog = enabled; break;
            case "autoRelease": autoRelease = enabled; break;
            default: return;
        }
        store.Save(m.GetProperty("key").GetString()!, JsonSerializer.Serialize(enabled));
        ReportUpdates();
        if (enabled) _ = CheckUpdates(false);
    }
    void ReportUpdates()
    {
        if (stopping.IsCancellationRequested) return;
        Post(new { type = "updateStatus", checking, installed, autoCatalog, catalogStatus, catalogChecked = Last("catalogChecked"),
            autoRelease, releaseStatus, releaseChecked = Last("releaseChecked"), version = currentVersion.ToString(3), pending = ready?.Version.ToString() });
    }
    async Task CheckUpdates(bool manual)
    {
        if (checking || stopping.IsCancellationRequested) return;
        checking = true;
        ReportUpdates();
        try
        {
            await Task.WhenAll(
                manual || autoCatalog ? SyncCatalog(stopping.Token) : Task.CompletedTask,
                manual || autoRelease ? SyncRelease(stopping.Token) : Task.CompletedTask);
        }
        finally { checking = false; ReportUpdates(); }
    }
    async Task SyncRelease(CancellationToken token)
    {
        try
        {
            releaseStatus = "Đang kiểm tra GitHub Releases…";
            ReportUpdates();
            var next = await ReleaseUpdate.Latest(currentVersion, token);
            token.ThrowIfCancellationRequested();
            Stamp("releaseChecked");
            ready = null;
            if (next == null) { releaseStatus = "Đang dùng phiên bản mới nhất."; return; }
            releaseStatus = $"Đang tải và kiểm tra bản {next.Version}…";
            ReportUpdates();
            await Task.Run(() => next.Stage(Program.Root, token), token);
            token.ThrowIfCancellationRequested();
            ready = next;
            releaseStatus = $"Đã xác minh bộ cài {next.Version}.";
            Toast(releaseStatus + (installed && autoRelease ? " Sẽ cập nhật khi bạn đóng ứng dụng ngoài trận." : " Mở Thiết lập để cài."));
        }
        catch (Exception e) when (!token.IsCancellationRequested)
        {
            releaseStatus = "Chưa kiểm tra hoặc tải được bản cập nhật. Hãy thử lại sau.";
            Program.Log(e);
        }
        catch (Exception) when (token.IsCancellationRequested) { }
    }
    async Task SyncCatalog(CancellationToken token)
    {
        try
        {
            catalogStatus = "Đang kiểm tra giáo án…";
            ReportUpdates();
            var changed = await catalogs.Check(token);
            token.ThrowIfCancellationRequested();
            Stamp("catalogChecked");
            catalogStatus = catalogs.Status;
            if (changed)
            {
                if (overlays.InMatch) catalogStatus = "Đã tải giáo án. Áp dụng khi mở lại ứng dụng sau trận.";
                else Post(new { type = "catalog", catalog = catalogs.Current });
            }
        }
        catch (Exception e) when (!token.IsCancellationRequested)
        {
            catalogStatus = "Chưa đồng bộ được. Đang dùng giáo án đã lưu.";
            Program.Log(e);
        }
        catch (Exception) when (token.IsCancellationRequested) { }
    }
}
