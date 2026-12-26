using GoldEx.Shared.DTOs.BulkSms;
using Microsoft.AspNetCore.Components.Web.Virtualization;
namespace GoldEx.Client.Pages.Settings.Components.BulkSms;
public partial class BulkSmsDirectory
{
    private int _total,_revision;private bool _dialogOpen,_failed,_disposed;private string _query="";private CampaignStatusFilter _status;
    private CampaignInfo? _report;
    private async ValueTask<ItemsProviderResult<CampaignInfo>> Load(ItemsProviderRequest request)
    {
        var rev=_revision;
        try
        {
            var result=await Service.HistoryAsync(new(_query,_status),request.StartIndex,Math.Max(1,request.Count),request.CancellationToken);
            if(rev==_revision && !_disposed && (_total!=result.Total || _failed)){_total=result.Total;_failed=false;await InvokeAsync(StateHasChanged);}
            return new(result.Rows,result.Total);
        }
        catch(OperationCanceledException) when(request.CancellationToken.IsCancellationRequested){throw;}
        catch{if(rev==_revision && !_disposed){_failed=true;await InvokeAsync(StateHasChanged);}return new(Array.Empty<CampaignInfo>(),0);}
    }
    private void Reload(){_failed=false;_revision++;}
    private void SearchChanged(string? q){_query=q??"";Reload();}
    private void StatusChanged(CampaignStatusFilter s){_status=s;Reload();}
    private void Reset(){_query="";_status=CampaignStatusFilter.All;Reload();}
    private async Task NewCampaign()
    {
        if(_dialogOpen)return;_dialogOpen=true;
        try{
            var result=await Dialogs.Show<BulkSmsWorkspace>("پیامک جدید",wide:true).Result;
            if(!result.Canceled && result.Data is CampaignInfo info){_report=info;Reset();}else Reload();
        }finally{_dialogOpen=false;}
    }
    private async Task Details(CampaignInfo item)
    {
        if(_dialogOpen)return;_dialogOpen=true;
        try{
            var result=await Dialogs.Show<BulkSmsDetails>("جزئیات ارسال",new(){{nameof(BulkSmsDetails.Campaign),item}}).Result;
            if(!result.Canceled && result.Data is CampaignInfo info)_report=info;
            Reload();
        }finally{_dialogOpen=false;}
    }
    internal static string Fa(object value)=>string.Concat((value.ToString()??"").Select(c=>c is >= '0' and <= '9'?(char)('۰'+c-'0'):c));
    internal static string DateLabel(DateTime utc)=>Fa(utc.ToLocalTime().ToString("yyyy/MM/dd، HH:mm",new System.Globalization.CultureInfo("fa-IR")));
    internal static string StatusFilterTitle(CampaignStatusFilter s)=>s switch{CampaignStatusFilter.Sending=>"در حال ارسال",CampaignStatusFilter.Accepted=>"پذیرفته‌شده",CampaignStatusFilter.Issues=>"نیازمند بررسی",CampaignStatusFilter.Simulated=>"شبیه‌سازی",_=>"همه وضعیت‌ها"};
    internal static string StateTitle(CampaignInfo c)=>c.State==CampaignState.Sending?"در حال ارسال":c.Unknown+c.Rejected+c.Skipped+c.Pending>0?"نیازمند بررسی":c.Simulated>0?"شبیه‌سازی":c.Accepted==c.Total?"پذیرفته‌شده":"ثبت‌شده";
    internal static string Tone(CampaignInfo c)=>c.State==CampaignState.Sending?"running":c.Unknown+c.Rejected+c.Skipped+c.Pending>0?"attention":c.Simulated>0?"simulated":"ok";
    internal static string Summary(CampaignInfo c)=>string.Join(" · ",new[]{(c.Accepted,"پذیرفته"),(c.Rejected,"ردشده"),(c.Unknown,"نامعلوم"),(c.Skipped,"رد شده به دلیل تغییر شماره"),(c.Pending,"ارسال‌نشده"),(c.Simulated,"شبیه‌سازی محلی")}.Where(x=>x.Item1>0).Select(x=>$"{Fa(x.Item1)} {x.Item2}"));
    public void Dispose(){_disposed=true;}
}