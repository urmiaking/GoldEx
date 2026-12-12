using GoldEx.Client.Pages.Settings.Shared;
using GoldEx.Client.Components.Services;
using GoldEx.Shared.DTOs.Backups;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace GoldEx.Client.Pages.Settings;

public partial class BackupRestore
{
    [Inject] private ResponsiveDialogService Dialogs { get; set; } = default!;

    private IBrowserFile? _databaseFile;
    private bool _processing;

    private async Task RestoreFile()
    {
        const long limit = 2L * 1024 * 1024 * 1024;
        if (_processing || _databaseFile is not { } file) return;
        if (file.Size > limit || !file.Name.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
        {
            AddErrorToast("فایل پشتیبان با پسوند bak و حجم حداکثر ۲ گیگابایت انتخاب کنید.");
            return;
        }

        if (!await SettingsConfirm.AskAsync(Dialogs, "تأیید بازنشانی",
                $"تمام داده‌ها با اطلاعات فایل «{file.Name}» جایگزین می‌شوند. این عملیات بازگشت ندارد. ادامه می‌دهید؟",
                "بازنشانی اطلاعات")) return;

        _processing = true;
        try
        {
            await using var stream = file.OpenReadStream(maxAllowedSize: limit);
            var request = new RestoreDatabaseRequest(stream, file.Name);
            await SendRequestAsync<IBackupService>((s, ct) => s.RestoreDatabaseAsync(request, ct),
                afterSend: () =>
                {
                    AddSuccessToast("بازنشانی با موفقیت انجام شد");
                    _databaseFile = null;
                    return Task.CompletedTask;
                });
        }
        catch (IOException)
        {
            AddErrorToast("خواندن فایل پشتیبان انجام نشد. فایل را دوباره انتخاب کنید.");
        }
        finally
        {
            _processing = false;
        }
    }
}
