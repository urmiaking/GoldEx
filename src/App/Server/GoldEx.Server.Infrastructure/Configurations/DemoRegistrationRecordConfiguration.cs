using GoldEx.Server.Domain.StoreAggregate;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GoldEx.Server.Infrastructure.Configurations;

internal sealed class DemoRegistrationRecordConfiguration : IEntityTypeConfiguration<DemoRegistrationRecord>
{
    public void Configure(EntityTypeBuilder<DemoRegistrationRecord> builder)
    {
        builder.ToTable("DemoRegistrations");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Username).HasMaxLength(256).IsRequired();
        builder.Property(x => x.Mobile).HasMaxLength(32);
        builder.HasIndex(x => x.StoreId);
    }
}
