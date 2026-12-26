using GoldEx.Shared.DTOs.BulkSms;
using GoldEx.Shared.Enums;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web.Virtualization;

namespace GoldEx.Client.Pages.Settings.Components.BulkSms;
public partial class BulkSmsWorkspace
{
    private string _query="", _typeValue="", _text=""; private bool _all,_consent,_busy,_disposed; private int _total,_revision;
    private readonly HashSet<Guid> _ids=[]; private Guid _key=Guid.NewGuid();
    private CancellationTokenSource? _typing; private readonly CancellationTokenSource _life=new();
    private CampaignInfo? _review,_report,_retry; private string? _error; private List<CampaignInfo> _history=[];
    private int Selected=>_all?Math.Max(0,_total-_ids.Count):_ids.Count;
    private bool CanReview=>!_busy && Selected is >0 and <=BulkSmsRules.MaxRecipients && _consent && !string.IsNullOrWhiteSpace(_text);
    private AudienceFilter Filter=>new(_query.Trim(),int.TryParse(_typeValue,out var t)?(CustomerType)t:null);
    private bool Checked(Guid id)=>_all?!_ids.Contains(id):_ids.Contains(id);
    private static string Fa(object value)=>string.Concat((value.ToString()??"").Select(c=>c is >= '0' and <= '9'?(char)('۰'+c-'0'):c));
    private static string Initial(string name)=>string.IsNullOrWhiteSpace(name)?"؟":System.Globalization.StringInfo.GetNextTextElement(name.Trim());
    private static string TypeName(CustomerType t)=>t switch{CustomerType.RetailCustomer=>"مشتری خرده‌فروشی",CustomerType.Wholesaler=>"بنکدار",CustomerType.MeltedGoldDealer=>"آبشده‌فروش",CustomerType.Workshop=>"کارگاه",CustomerType.Retailer=>"ویترین‌دار",CustomerType.AssayingLab=>"آزمایشگاه",_=>"مشتری"};
    protected override async Task OnInitializedAsync()=>await History();
    private async ValueTask<ItemsProviderResult<AudienceRow>> LoadRows(ItemsProviderRequest request)
    {
        var rev=_revision;
        try{
            var result=await Service.AudienceAsync(Filter,request.StartIndex,Math.Max(1,request.Count),request.CancellationToken);
            if(rev==_revision && !_disposed && _total!=result.Total){_total=result.Total;await InvokeAsync(StateHasChanged);}
            return new(result.Rows,result.Total);
        }
        catch(OperationCanceledException) when(request.CancellationToken.IsCancellationRequested){throw;}
        catch{if(!_disposed){_error="فهرست گیرندگان بارگیری نشد. دسترسی فروشگاه یا اتصال را بررسی کنید.";await InvokeAsync(StateHasChanged);}return new(Array.Empty<AudienceRow>(),0);}
    }
    private void Invalidate(){_key=Guid.NewGuid();_review=null;_retry=null;}
    private void Clear(){_all=false;_ids.Clear();Invalidate();}
    private void Toggle(Guid id){if(!_ids.Add(id))_ids.Remove(id);Invalidate();}
    private void SelectAll(ChangeEventArgs e){_all=e.Value is true;_ids.Clear();Invalidate();}
    private void Reload(){_error=null;_total=0;Clear();_revision++;}
    private async Task QueryChanged(ChangeEventArgs e)
    {
        _query=e.Value?.ToString()??""; Clear(); _typing?.Cancel(); var next=new CancellationTokenSource();_typing=next;
        try{await Task.Delay(260,next.Token);Reload();}catch(OperationCanceledException){}finally{if(_typing==next)_typing=null;next.Dispose();}
    }
    private void TypeChanged(ChangeEventArgs e){_typeValue=e.Value?.ToString()??"";Reload();}
    private async Task History(){try{_history=await Service.HistoryAsync(_life.Token);}catch(OperationCanceledException) when(_disposed){}catch{_error="تاریخچه بارگیری نشد؛ دوباره تلاش کنید.";}}
    private async Task Preview()
    {
        if(!CanReview)return;_busy=true;_error=null;_report=null;
        var key=_key;
        try{var review=await Service.PrepareAsync(new(key,_text,new(Filter,_all,_ids.ToArray()),_consent),_life.Token);if(key==_key)_review=review;}
        catch{_error="پیش‌نمایش ساخته نشد. متن، دسترسی و تعداد گیرندگان را بررسی کنید.";}finally{_busy=false;}
    }
    private async Task Confirm(){if(_review!=null)await Send(_review.Id,false);}
    private void AskRetry(CampaignInfo item){_retry=item;} private void CancelRetry(){_retry=null;}
    private async Task Retry(){if(_retry!=null)await Send(_retry.Id,true);}
    private async Task Send(Guid id,bool retry)
    {
        if(_busy)return;_busy=true;_error=null;
        try{_report=await Service.DispatchAsync(id,retry,_life.Token);Clear();_consent=false;await History();}
        catch{_error="ارسال تأیید نشد. وضعیت را در تاریخچه بررسی کنید؛ ساعت مجاز ارسال ۸ تا ۲۲ است.";}
        finally{_busy=false;}
    }
    private static string Describe(CampaignInfo r)
    {
        List<string> parts=[];if(r.State==CampaignState.Sending)parts.Add("در حال پردازش");
        foreach(var (n,t) in new[]{(r.Accepted,"پذیرفته‌شده"),(r.Simulated,"شبیه‌سازی محلی، بدون ارسال"),(r.Rejected,"ردشده"),(r.Unknown,"وضعیت نامعلوم؛ بدون تکرار"),(r.Skipped,"شماره تغییر کرده"),(r.Pending,"ارسال‌نشده")})if(n>0)parts.Add($"{Fa(n)} {t}");
        return string.Join(" · ",parts);
    }
    public void Dispose(){_disposed=true;_typing?.Cancel();_life.Cancel();_life.Dispose();}
}