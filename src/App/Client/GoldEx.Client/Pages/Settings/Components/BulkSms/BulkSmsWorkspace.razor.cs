using GoldEx.Shared.DTOs.BulkSms;
using GoldEx.Shared.Enums;
using GoldEx.Client.Components.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web.Virtualization;
using MudBlazor;
namespace GoldEx.Client.Pages.Settings.Components.BulkSms;
public partial class BulkSmsWorkspace
{
    [CascadingParameter] public ResponsiveDialogSession Session {get;set;}=default!;
    private string _query="", _text=""; private CustomerType? _type;
    private bool _all,_consent,_busy,_disposed,_loading; private int _total,_revision,_step;
    private readonly HashSet<Guid> _ids=[]; private Guid _key=Guid.NewGuid();
    private readonly CancellationTokenSource _life=new();
    private CampaignPreview? _preview; private string? _error;
    private int Selected=>_all?Math.Max(0,_total-_ids.Count):_ids.Count;
    private bool CanReview=>!_busy && Selected is >0 and <=BulkSmsRules.MaxRecipients && _consent && !string.IsNullOrWhiteSpace(_text) && BulkSmsTemplate.IsValid(_text);
    private AudienceFilter Filter=>new(_query.Trim(),_type);
    private bool Checked(Guid id)=>_all?!_ids.Contains(id):_ids.Contains(id);
    private static string Fa(object value)=>string.Concat((value.ToString()??"").Select(c=>c is >= '0' and <= '9'?(char)('۰'+c-'0'):c));
    private static string Initial(string name)=>string.IsNullOrWhiteSpace(name)?"؟":System.Globalization.StringInfo.GetNextTextElement(name.Trim());
    private static string TypeIcon(CustomerType t)=>t switch{CustomerType.RetailCustomer=>Icons.Material.Outlined.Person,CustomerType.Wholesaler=>Icons.Material.Outlined.Business,CustomerType.MeltedGoldDealer=>Icons.Material.Outlined.Diamond,CustomerType.Workshop=>Icons.Material.Outlined.Build,CustomerType.Retailer=>Icons.Material.Outlined.Storefront,_=>Icons.Material.Outlined.Science};
    private async ValueTask<ItemsProviderResult<AudienceRow>> LoadRows(ItemsProviderRequest request)
    {
        var rev=_revision;
        try{
            var result=await Service.AudienceAsync(Filter,request.StartIndex,Math.Max(1,request.Count),request.CancellationToken);
            if(rev==_revision && !_disposed && (_total!=result.Total || _loading)){_total=result.Total;_loading=false;await InvokeAsync(StateHasChanged);}
            return new(result.Rows,result.Total);
        }
        catch(OperationCanceledException) when(request.CancellationToken.IsCancellationRequested){throw;}
        catch{if(!_disposed && rev==_revision){_loading=false;_error="فهرست گیرندگان بارگیری نشد. اتصال را بررسی و فیلتر را دوباره انتخاب کنید.";await InvokeAsync(StateHasChanged);}return new(Array.Empty<AudienceRow>(),0);}
    }
    private void Invalidate(){_key=Guid.NewGuid();_preview=null;}
    private void Clear(){_all=false;_ids.Clear();Invalidate();}
    private void Toggle(Guid id){if(!_ids.Add(id))_ids.Remove(id);Invalidate();}
    private void SelectAll(ChangeEventArgs e){_all=e.Value is true;_ids.Clear();Invalidate();}
    private void Reload(){_error=null;_total=0;_loading=true;Clear();_revision++;}
    private void QueryChanged(string? value){_query=value??"";Reload();}
    private void TypeChanged(CustomerType? type){_type=type;Reload();}
    private void TextChanged(string? value){_text=value??"";Invalidate();}
    private void Insert(string token){var next=_text+(string.IsNullOrEmpty(_text)||char.IsWhiteSpace(_text[^1])?"":" ")+token;if(next.Length<=BulkSmsRules.MaxLength)TextChanged(next);}
    private void Go(int step){if(!_busy){_error=null;_step=step;}}
    private void Next(){if(Selected>0 && Selected<=BulkSmsRules.MaxRecipients)Go(1);}
    private void Back(){if(_step==0)Session.Cancel();else Go(_step-1);}
    private void SetBusy(bool busy){_busy=busy;Session.SetBusy(busy);}
    private async Task Preview()
    {
        if(!CanReview)return;SetBusy(true);_error=null;var key=_key;
        try{var preview=await Service.PrepareAsync(new(key,_text,new(Filter,_all,_ids.ToArray()),_consent),_life.Token);if(key==_key){_preview=preview;_step=2;}}
        catch{_error="پیش‌نمایش ساخته نشد. تعداد گیرندگان، مجوز و طول متن پس از جایگزینی را بررسی کنید.";}finally{SetBusy(false);}
    }
    private async Task Confirm()
    {
        if(_busy || _preview is null)return;SetBusy(true);_error=null;
        try{var report=await Service.DispatchAsync(_preview.Campaign.Id,false,_life.Token);Session.Close(report);}
        catch{_error="نتیجه دریافت نشد. پیش از تکرار، وضعیت را در فهرست ارسال‌ها بررسی کنید.";}
        finally{SetBusy(false);}
    }
    public void Dispose(){_disposed=true;_life.Cancel();_life.Dispose();}
}