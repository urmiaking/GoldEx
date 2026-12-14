using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;

namespace GoldEx.Client.Pages.Settings;

public partial class BackupRestore
{
    private sealed record ArchiveEntry(string Name, long Size, DateTimeOffset SavedAt);
    private sealed record PreviewStatus(bool Enabled, string? StoreName, Guid? StoreId, bool Preview, ArchiveEntry[]? Archives);
    private sealed record Inspection(string StoreName, DateTimeOffset CreatedAt, int Customers, int Products, int Invoices, int Transactions, int FormatVersion, int AssetCount);
    private sealed record DownloadReceipt(long Size, DateTimeOffset DownloadedAt);
    private DownloadReceipt? _lastDownload;
    private bool _inspectTab;
    private bool _downloading;
    private PreviewStatus? _status;
    private Inspection? _inspection;
    private IBrowserFile? _file;
    private IJSObjectReference? _module;
    private bool _loading = true;
    private bool _processing;
    private string? _error;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);
        if (!firstRender) return;
        try
        {
            _module = await JS.InvokeAsync<IJSObjectReference>("import", CancellationToken, "./js/store-backup-preview.js");
            await RefreshAsync();
        }
        catch (Exception ex) when (ex is JSException or InvalidOperationException)
        {
            _error = "بررسی وضعیت پشتیبان‌گیری انجام نشد. صفحه را دوباره باز کنید.";
        }
        finally { _loading = false; if (!IsDisposed) StateHasChanged(); }
    }

    private async Task RefreshAsync()
    {
        if (_module is null) return;
        _loading = true;
        _error = null;
        try
        {
            var previousStore = _status?.StoreId;
            _status = await _module.InvokeAsync<PreviewStatus>("getStatus", CancellationToken);
            if (previousStore != _status?.StoreId) { _lastDownload = null; SelectFile(null); }
        }
        catch (JSException ex) { _status = null; _error = ErrorText(ex, "بررسی وضعیت انجام نشد."); }
        finally { _loading = false; }
    }
    private void ShowTab(bool inspect) { _inspectTab = inspect; _error = null; }
    private void SelectFile(IBrowserFile? file) { _file = file; _inspection = null; _error = null; }
    private static string Fa(string text) => string.Concat(text.Select(c => c is >= '0' and <= '9' ? (char)('۰' + c - '0') : c));
    private static string DateText(DateTimeOffset date)
    {
        var d = date.LocalDateTime;
        var cal = new System.Globalization.PersianCalendar();
        return Fa($"{cal.GetYear(d):0000}/{cal.GetMonth(d):00}/{cal.GetDayOfMonth(d):00} · {d:HH:mm}");
    }
    private static string FileSize(long size) => size < 1048576 ? Fa($"{size / 1024d:N0} کیلوبایت") : Fa($"{size / 1048576d:N1} مگابایت");
    private static string ErrorText(Exception ex, string fallback) => ex.Message switch
    {
        var m when m.Contains("GEX_BACKUP_HTTP_413") => "حجم اطلاعات از ظرفیت فعلی پشتیبان‌گیری بیشتر است. با پشتیبانی تماس بگیرید.",
        var m when m.Contains("GEX_BACKUP_HTTP_429") => "یک عملیات پشتیبان‌گیری در حال انجام است. پس از پایان آن دوباره تلاش کنید.",
        var m when m.Contains("GEX_BACKUP_HTTP_401") || m.Contains("GEX_BACKUP_HTTP_403") => "دسترسی معتبر نیست یا فروشگاه تغییر کرده است. صفحه را بازخوانی کنید.",
        var m when m.Contains("GEX_BACKUP_HTTP_404") => "این نسخه دیگر در دسترس نیست.",
        var m when m.Contains("GEX_BACKUP_HTTP_503") => "آماده‌سازی نسخه پشتیبان ممکن نشد. لطفاً دوباره تلاش کنید؛ در صورت تکرار با پشتیبانی تماس بگیرید.",
        _ => fallback
    };
    private Task DownloadAsync() => DownloadArchiveAsync(null);

    private async Task DownloadArchiveAsync(string? archiveName)
    {
        if (_processing || _module is null || _status?.StoreId is not Guid id) return;
        _processing = true;
        _downloading = true;
        _error = null;
        try
        {
            _lastDownload = await _module.InvokeAsync<DownloadReceipt>("download", CancellationToken, id.ToString(), archiveName);
            AddSuccessToast("نسخه پشتیبان آماده دریافت شد.");
        }
        catch (JSException ex) { _error = ErrorText(ex, "دریافت نسخه انجام نشد. دوباره تلاش کنید یا با پشتیبانی تماس بگیرید."); }
        finally { _processing = false; _downloading = false; }
    }

    private async Task InspectAsync()
    {
        if (_processing || _module is null || _status?.StoreId is not Guid id || _file is not { } file) return;
        _inspection = null;
        _error = null;
        if (file.Size <= 0 || file.Size > 48L * 1024 * 1024 || !file.Name.EndsWith(".gexbackup", StringComparison.OrdinalIgnoreCase))
        {
            _error = "فایل اختصاصی گلدکس با حجم حداکثر ۴۸ مگابایت انتخاب کنید.";
            return;
        }
        _processing = true;
        try
        {
            await using var stream = file.OpenReadStream(48L * 1024 * 1024, CancellationToken);
            using var streamRef = new DotNetStreamReference(stream, leaveOpen: true);
            _inspection = await _module.InvokeAsync<Inspection>("inspect", CancellationToken, streamRef, file.Name, id.ToString());
        }
        catch (Exception ex) when (ex is JSException or IOException)
        {
            _error = ErrorText(ex, "فایل معتبر نیست، متعلق به فروشگاه دیگری است یا بررسی آن انجام نشد.");
        }
        finally { _processing = false; }
    }

    public override async ValueTask DisposeAsync()
    {
        if (_module is not null)
        {
            try { await _module.DisposeAsync(); }
            catch (JSDisconnectedException) { }
        }
        await base.DisposeAsync();
    }
}