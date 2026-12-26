using System.Linq.Expressions;
using System.Text;
using FluentValidation;
using GoldEx.Sdk.Common;
using GoldEx.Sdk.Common.DependencyInjections;
using GoldEx.Sdk.Server.Application.Abstractions;
using GoldEx.Sdk.Server.Application.Exceptions;
using GoldEx.Server.Domain.BulkSms;
using GoldEx.Server.Domain.CustomerAggregate;
using GoldEx.Server.Domain.StoreAggregate;
using GoldEx.Server.Infrastructure;
using GoldEx.Server.Infrastructure.Services;
using GoldEx.Shared.Constants;
using GoldEx.Shared.DTOs.BulkSms;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace GoldEx.Server.Application.Services;

[ScopedService]
internal sealed class BulkSmsService(GoldExDbContext db, IStoreContext stores, IUserContext user, IHttpContextAccessor http, IBulkSmsGateway gateway) : IBulkSmsService
{
    private const string Mobile = "BulkSmsMobile";
    private async Task<Guid> Guard(CancellationToken ct)
    {
        if (stores.StoreId is not { } sid || user.GetUserId() is not { } uid || !user.IsAuthenticated() ||
            (!user.IsInRole(BuiltinRoles.Administrators) && !user.IsInRole(BuiltinRoles.Owners)) ||
            user.IsInRole(DemoAccess.Role) || DemoAccess.IsDemo(http.HttpContext?.User) ||
            !await db.Set<StoreUser>().AsNoTracking().AnyAsync(x => x.StoreId == new StoreId(sid) && x.UserId == uid,ct))
            throw new ForbiddenException("اجازه دسترسی به پیامک گروهی این فروشگاه را ندارید.");
        await StoreModuleAccess.RequireAsync(db,new StoreId(sid),StoreModule.BulkSms,ct);
        return uid;
    }
    private IQueryable<Customer> Filtered(AudienceFilter filter)
    {
        var query=filter.Query?.Trim() ?? "";
        if(query.Length>100) throw new ValidationException("عبارت جستجو طولانی است.");
        var digits = new StringBuilder();
        foreach(var ch in query) digits.Append(ch is >= '۰' and <= '۹' ? (char)('0'+ch-'۰') : ch is >= '٠' and <= '٩' ? (char)('0'+ch-'٠') : ch);
        // Rank within the filtered store, not globally: a shared number never transfers eligibility across stores.
        var sid=db.CurrentStoreId.Value;
        int? type=filter.Type is { } t?(int)t:null;
        return db.Set<Customer>().FromSqlInterpolated($"""
            SELECT ranked.* FROM (SELECT c.*, ROW_NUMBER() OVER(PARTITION BY c.BulkSmsMobile ORDER BY c.Id) AS SmsRank
              FROM [Customers] c WHERE c.StoreId={sid} AND c.BulkSmsMobile IS NOT NULL
              AND ({type} IS NULL OR c.CustomerType={type})
              AND ({query}=N'' OR CHARINDEX({query},c.FullName)>0 OR CHARINDEX({digits.ToString()},c.BulkSmsMobile)>0)
            ) ranked WHERE ranked.SmsRank=1
            """).AsNoTracking();
    }
    private static readonly Expression<Func<Customer,AudienceRow>> Row = c => new AudienceRow(c.Id.Value,c.FullName,EF.Property<string>(c,Mobile),c.CustomerType);
    public async Task<AudiencePage> AudienceAsync(AudienceFilter filter,int skip,int take,CancellationToken ct=default)
    {
        await Guard(ct);
        var q=Filtered(filter); var total=await q.CountAsync(ct);
        var rows=await q.OrderBy(c=>c.FullName).ThenBy(c=>c.Id).Skip(Math.Max(0,skip)).Take(Math.Clamp(take,1,200)).Select(Row).ToListAsync(ct);
        return new(total,rows);
    }
    public async Task<CampaignPreview> PrepareAsync(PrepareCampaign request,CancellationToken ct=default)
    {
        var uid=await Guard(ct);
        var text=request.Text?.Trim() ?? "";
        if(request.RequestId==Guid.Empty || !request.HasPermission || text.Length is 0 or > BulkSmsRules.MaxLength || !BulkSmsTemplate.IsValid(text) || request.Selection?.Filter is null ||
           request.Selection.CustomerIds is null || request.Selection.CustomerIds.Length>BulkSmsRules.MaxRecipients)
            throw new ValidationException("متن، انتخاب گیرندگان و اجازهٔ ارسال را بررسی کنید.");
        var prior=await db.Set<BulkSmsCampaign>().AsNoTracking().FirstOrDefaultAsync(x=>x.CreatedBy==uid && x.RequestId==request.RequestId,ct);
        if(prior!=null) return await PreviewInfo(prior.Id,ct);
        var sel=request.Selection; var ids=sel.CustomerIds.Select(id=>new CustomerId(id)).ToArray();
        var q=Filtered(sel.Filter);
        if(ids.Length!=0) q=sel.AllMatching?q.Where(c=>!ids.Contains(c.Id)):q.Where(c=>ids.Contains(c.Id));
        else if(!sel.AllMatching) throw new ValidationException("حداقل یک مشتری انتخاب کنید.");
        var rows=await q.OrderBy(c=>c.Id).Take(BulkSmsRules.MaxRecipients+1).Select(Row).ToListAsync(ct);
        if(rows.Count is 0 or > BulkSmsRules.MaxRecipients) throw new ValidationException("انتخاب باید بین ۱ تا ۱۰٬۰۰۰ شمارهٔ همراه معتبر باشد.");
        var campaign=new BulkSmsCampaign { Id=Guid.CreateVersion7(),RequestId=request.RequestId,StoreId=db.CurrentStoreId,CreatedBy=uid,CreatedUtc=DateTime.UtcNow,Text=text };
        var storeName=await db.Set<Store>().AsNoTracking().Where(x=>x.Id==db.CurrentStoreId).Select(x=>x.Name).SingleAsync(ct);
        campaign.Recipients=rows.Select(x=>{
            var rendered=BulkSmsTemplate.Render(text,storeName,x.FullName);
            if(rendered.Length is 0 or > BulkSmsRules.MaxLength)
                throw new ValidationException("متن پس از جایگزینی نام‌ها از حد مجاز ۶۷۰ نویسه بیشتر می‌شود.");
            return new BulkSmsRecipient { CampaignId=campaign.Id,StoreId=db.CurrentStoreId,CustomerId=x.CustomerId,Mobile=x.Mobile,RenderedText=rendered };
        }).ToList();
        db.Add(campaign);
        try { await db.SaveChangesAsync(ct); }
        catch(DbUpdateException)
        {
            db.ChangeTracker.Clear();
            var found=await db.Set<BulkSmsCampaign>().AsNoTracking().SingleOrDefaultAsync(x=>x.CreatedBy==uid&&x.RequestId==request.RequestId,ct);
            if(found==null) throw;
            return await PreviewInfo(found.Id,ct);
        }
        db.ChangeTracker.Clear(); return await PreviewInfo(campaign.Id,ct);
    }
    private static Expression<Func<BulkSmsCampaign,CampaignInfo>> Summary => c=>new CampaignInfo(c.Id,c.Text,c.CreatedUtc,c.State,c.Recipients.Count,
        c.Recipients.Count(r=>r.Outcome==SmsOutcome.Pending),c.Recipients.Count(r=>r.Outcome==SmsOutcome.Accepted),c.Recipients.Count(r=>r.Outcome==SmsOutcome.Rejected),
        c.Recipients.Count(r=>r.Outcome==SmsOutcome.Unknown || r.Outcome==SmsOutcome.InFlight),c.Recipients.Count(r=>r.Outcome==SmsOutcome.Skipped),c.Recipients.Count(r=>r.Outcome==SmsOutcome.Simulated));
    private Task<CampaignInfo> Info(Guid id,CancellationToken ct)=>db.Set<BulkSmsCampaign>().AsNoTracking().Where(c=>c.Id==id).Select(Summary).SingleAsync(ct);
    private async Task<CampaignPreview> PreviewInfo(Guid id,CancellationToken ct)
    {
        var info=await Info(id,ct);
        var bodies=await db.Set<BulkSmsRecipient>().AsNoTracking().Where(r=>r.CampaignId==id).OrderBy(r=>r.Mobile)
            .Select(r=>r.RenderedText).ToListAsync(ct);
        var rendered=bodies.Select(x=>x??info.Text).ToArray();
        var parts=rendered.Select(BulkSmsRules.Parts).ToArray();
        return new(info,rendered.Distinct(StringComparer.Ordinal).Take(2).ToArray(),parts.Min(),parts.Max(),parts.Sum(x=>(long)x));
    }
    public async Task<CampaignPage> HistoryAsync(CampaignFilter filter,int skip,int take,CancellationToken ct=default)
    {
        var uid=await Guard(ct);
        var q=db.Set<BulkSmsCampaign>().AsNoTracking().Where(c=>c.CreatedBy==uid && c.State!=CampaignState.Prepared);
        var search=filter.Query?.Trim()??"";
        if(search.Length>BulkSmsRules.MaxLength) throw new ValidationException("عبارت جستجو طولانی است.");
        if(search.Length>0) q=q.Where(c=>c.Text.Contains(search));
        q=filter.Status switch {
            CampaignStatusFilter.Sending=>q.Where(c=>c.State==CampaignState.Sending),
            CampaignStatusFilter.Accepted=>q.Where(c=>c.State==CampaignState.Finished && c.Recipients.All(r=>r.Outcome==SmsOutcome.Accepted)),
            CampaignStatusFilter.Issues=>q.Where(c=>c.Recipients.Any(r=>r.Outcome==SmsOutcome.Rejected || r.Outcome==SmsOutcome.Unknown || r.Outcome==SmsOutcome.Skipped || r.Outcome==SmsOutcome.InFlight || (r.Outcome==SmsOutcome.Pending && c.State==CampaignState.Finished))),
            CampaignStatusFilter.Simulated=>q.Where(c=>c.Recipients.Any(r=>r.Outcome==SmsOutcome.Simulated)),
            _=>q
        };
        var total=await q.CountAsync(ct);
        var rows=await q.OrderByDescending(c=>c.CreatedUtc).ThenByDescending(c=>c.Id).Skip(Math.Max(0,skip)).Take(Math.Clamp(take,1,200)).Select(Summary).ToListAsync(ct);
        return new(total,rows);
    }
    public async Task<CampaignInfo> DispatchAsync(Guid id,bool retry,CancellationToken ct=default)
    {
        var uid=await Guard(ct); var campaigns=db.Set<BulkSmsCampaign>().Where(c=>c.Id==id && c.CreatedBy==uid);
        var c=await campaigns.AsNoTracking().SingleOrDefaultAsync(ct) ?? throw new ValidationException("ارسال پیدا نشد.");
        if(gateway.UnavailableReason() is { } reason) throw new ValidationException(reason);
        if(!retry && c.State==CampaignState.Prepared && c.CreatedUtc<DateTime.UtcNow.AddMinutes(-15)) throw new ValidationException("پیش‌نمایش منقضی شده؛ گیرندگان را دوباره بررسی کنید.");
        var claim=retry?campaigns.Where(x=>x.State==CampaignState.Finished && x.Recipients.Any(r=>r.Outcome==SmsOutcome.Rejected || r.Outcome==SmsOutcome.Pending)):
                         campaigns.Where(x=>x.State==CampaignState.Prepared);
        if(await claim.ExecuteUpdateAsync(u=>u.SetProperty(x=>x.State,CampaignState.Sending),ct)!=1) return await Info(id,ct);
        // After a confirmed send, browser disconnects must not undo dispatch or cause duplicate handoff.
        var end=CancellationToken.None;
        try
        {
            var rows=await db.Set<BulkSmsRecipient>().Where(r=>r.CampaignId==id && (r.Outcome==SmsOutcome.Pending || (retry && r.Outcome==SmsOutcome.Rejected))).OrderBy(r=>r.Mobile).ToListAsync(end);
            foreach(var bodyGroup in rows.GroupBy(r=>r.RenderedText??c.Text,StringComparer.Ordinal))
            foreach(var batch in bodyGroup.Chunk(BulkSmsRules.BatchSize))
            {
                await Guard(end);
                var ids=batch.Select(x=>new CustomerId(x.CustomerId)).ToArray();
                var current=await db.Set<Customer>().AsNoTracking().Where(x=>ids.Contains(x.Id)).Select(Row).ToListAsync(end);
                var targets=batch.Where(x=>current.Any(y=>y.CustomerId==x.CustomerId && y.Mobile==x.Mobile)).ToArray();
                foreach(var item in batch) item.Outcome=targets.Contains(item)?SmsOutcome.InFlight:SmsOutcome.Skipped;
                await db.SaveChangesAsync(end); // persist handoff before contacting the provider
                if(targets.Length==0) continue;
                var result=await gateway.SendAsync(bodyGroup.Key,targets.Select(r=>r.Mobile).ToArray());
                for(var i=0;i<targets.Length;i++)
                {
                    targets[i].Outcome=result.Outcomes[i]; targets[i].ProviderId=result.MessageIds[i]; targets[i].PackId=result.PackId;
                }
                await db.SaveChangesAsync(end);
            }
        }
        finally
        {
            await campaigns.ExecuteUpdateAsync(u=>u.SetProperty(x=>x.State,CampaignState.Finished),end);
        }
        return await Info(id,end);
    }
}