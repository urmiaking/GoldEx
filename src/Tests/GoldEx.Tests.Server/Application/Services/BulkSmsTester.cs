using GoldEx.Sdk.Common;
using GoldEx.Sdk.Server.Application.Abstractions;
using GoldEx.Sdk.Server.Application.Exceptions;
using GoldEx.Sdk.Server.Domain.Entities.Identity;
using GoldEx.Server.Application.Services;
using GoldEx.Server.Domain.CustomerAggregate;
using GoldEx.Server.Domain.StoreAggregate;
using GoldEx.Server.Infrastructure;
using GoldEx.Server.Infrastructure.Services;
using GoldEx.Shared.DTOs.BulkSms;
using GoldEx.Shared.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace GoldEx.Tests.Server.Application.Services;

[TestFixture]
public sealed class BulkSmsTester
{
    [TestCase(70,1)] [TestCase(71,2)] [TestCase(134,2)] [TestCase(135,3)]
    public void PersianParts(int count,int expected)=>Assert.That(BulkSmsRules.Parts(new string('ش',count)),Is.EqualTo(expected));

    [Test]
    public void GsmAndExtendedAlphabet()
    {
        Assert.That(BulkSmsRules.Parts(new string('a',160)),Is.EqualTo(1));
        Assert.That(BulkSmsRules.Parts(new string('^',81)),Is.EqualTo(2));
    }

    [Test]
    public async Task SqlAudienceAndDispatchNeverContactProvider()
    {
        // Opt in explicitly; never run this scenario on a remote DB or in ordinary CI.
        var connection=Environment.GetEnvironmentVariable("GOLDEX_BULKSMS_LOCAL_TEST");
        if(string.IsNullOrWhiteSpace(connection)){Assert.Ignore("Set GOLDEX_BULKSMS_LOCAL_TEST for local SQL rollback integration.");return;}
        var cs=new SqlConnectionStringBuilder(connection);
        Assert.That(new[]{".","localhost","(local)","(localdb)\\MSSQLLocalDB"},Does.Contain(cs.DataSource).IgnoreCase);
        var context=new StoreContext();
        await using var db=new GoldExDbContext(new DbContextOptionsBuilder<GoldExDbContext>().UseSqlServer(connection).Options,context);
        await using var rollback=await db.Database.BeginTransactionAsync();
        try
        {
            var owner=await db.Set<AppUser>().AsNoTracking().Select(x=>x.Id).FirstAsync();
            var a=Store.Create("Bulk fixture","bulk-"+Guid.NewGuid().ToString("N"));a.SetModules(false,false,false,true);
            var b=Store.Create("Other fixture","other-"+Guid.NewGuid().ToString("N"));b.SetModules(false,false,false,true);
            db.AddRange(a,b,StoreUser.Create(a.Id,owner));context.SetStore(a.Id.Value,a.Slug);
            var uid=new Mock<IUserContext>();uid.Setup(m=>m.GetUserId()).Returns(owner);uid.Setup(m=>m.IsAuthenticated()).Returns(true);uid.Setup(m=>m.IsInRole(BuiltinRoles.Owners)).Returns(true);
            var foreign=Customer.Create(CustomerType.RetailCustomer,"Foreign","foreign","09120000123",null,null,null,b.Id);
            db.Add(foreign);
            for(int i=0;i<101;i++)db.Add(Customer.Create(CustomerType.RetailCustomer,"Synthetic","test-"+i,"0912"+i.ToString("0000000"),null,null,null,a.Id));
            db.Add(Customer.Create(CustomerType.RetailCustomer,"Equivalent","dup","+۹۸ ۹۱۲-۰۰۰۰۰۰۰",null,null,null,a.Id));
            db.Add(Customer.Create(CustomerType.Wholesaler,"Fixed","fixed","04433333333",null,null,null,a.Id));
            db.Add(Customer.Create(CustomerType.Wholesaler,"Invalid","bad","09xx1234567",null,null,null,a.Id));
            db.Add(Customer.Create(CustomerType.Wholesaler,"No number","none",null,null,null,null,a.Id));
            await db.SaveChangesAsync();db.ChangeTracker.Clear();
            var gateway=new FakeGateway();var service=new BulkSmsService(db,context,uid.Object,new HttpContextAccessor(),gateway);
            var page=await service.AudienceAsync(new(),0,30);
            Assert.That(page.Total,Is.EqualTo(101));Assert.That(page.Rows,Has.Count.EqualTo(30));Assert.That((await service.AudienceAsync(new(null,CustomerType.Wholesaler),0,10)).Total,Is.Zero);
            var page2=await service.AudienceAsync(new(),30,30);Assert.That(page.Rows.IntersectBy(page2.Rows.Select(x=>x.Mobile),x=>x.Mobile),Is.Empty);
            Assert.That((await service.AudienceAsync(new("Foreign"),0,10)).Total,Is.Zero);
            var selected=await service.PrepareAsync(new(Guid.NewGuid(),"manual",new(new(),false,[page.Rows[0].CustomerId,foreign.Id.Value]),true)); Assert.That(selected.Total,Is.EqualTo(1));
            var key=Guid.NewGuid();var request=new PrepareCampaign(key,"سلام",new(new(),true,[]),true);
            var preview=await service.PrepareAsync(request);Assert.That(preview.Total,Is.EqualTo(101));Assert.That(gateway.Batches,Is.Empty);
            Assert.That((await service.PrepareAsync(request)).Id,Is.EqualTo(preview.Id));
            var store=await db.Set<Store>().SingleAsync(x=>x.Id==a.Id);store.SetModules(false,false,false,false);await db.SaveChangesAsync();
            await Assert.ThrowsAsync<ForbiddenException>(async()=>await service.DispatchAsync(preview.Id,false)); Assert.That(gateway.Batches,Is.Empty);
            store.SetModules(false,false,false,true);await db.SaveChangesAsync();
            var report=await service.DispatchAsync(preview.Id,false);
            Assert.That(gateway.Batches,Is.EqualTo(new[]{100,1}));Assert.That(report.Accepted,Is.EqualTo(99));Assert.That(report.Unknown,Is.EqualTo(1));Assert.That(report.Rejected,Is.EqualTo(1));
            await service.DispatchAsync(preview.Id,false);Assert.That(gateway.Batches.Count,Is.EqualTo(2));
            var retried=await service.DispatchAsync(preview.Id,true);Assert.That(retried.Accepted,Is.EqualTo(100));Assert.That(retried.Unknown,Is.EqualTo(1));Assert.That(gateway.Batches,Is.EqualTo(new[]{100,1,1}));
            context.SetStore(b.Id.Value,b.Slug);await Assert.ThrowsAsync<ForbiddenException>(async()=>await service.HistoryAsync());
            var demo=Store.Create("Demo","trial-"+Guid.NewGuid().ToString("N"));demo.SetModules(false,false,false,true);
            db.AddRange(demo,StoreUser.Create(demo.Id,owner));await db.SaveChangesAsync();context.SetStore(demo.Id.Value,demo.Slug);
            await Assert.ThrowsAsync<ForbiddenException>(async()=>await service.AudienceAsync(new(),0,20));
        }
        finally{await rollback.RollbackAsync();}
    }
    private sealed class FakeGateway:IBulkSmsGateway
    {
        public List<int> Batches {get;}=[];
        public string? UnavailableReason()=>null;
        public Task<BulkGatewayResult> SendAsync(string text,string[] numbers)
        {
            Batches.Add(numbers.Length);
            var outcomes=Enumerable.Repeat(SmsOutcome.Accepted,numbers.Length).ToArray();
            if(Batches.Count==1){outcomes[0]=SmsOutcome.Unknown;outcomes[1]=SmsOutcome.Rejected;}
            return Task.FromResult(new BulkGatewayResult(Guid.NewGuid(),outcomes,new int?[numbers.Length]));
        }
    }
}