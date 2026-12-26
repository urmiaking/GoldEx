using GoldEx.Server.Domain.CustomerAggregate;
using GoldEx.Server.Domain.StoreAggregate;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GoldEx.Server.Infrastructure.Configurations;

internal class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("Customers");

        builder.Property(x => x.Id)
            .HasConversion(id => id.Value,
                value => new CustomerId(value));

        builder.Property(x => x.FullName)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(x => x.NationalId)
            .HasMaxLength(25)
            .IsRequired();

        builder.Property(x => x.PhoneNumber)
            .HasMaxLength(25);

        builder.Property<string?>(BulkMobileColumn.Name).HasMaxLength(11).IsUnicode(false).HasComputedColumnSql(BulkMobileColumn.Sql(), stored: true);
        builder.HasIndex(nameof(Customer.StoreId), BulkMobileColumn.Name);

        builder.Property(x => x.Address)
            .HasMaxLength(200);

        builder.Property(x => x.CreditLimit)
            .HasPrecision(36, 10);

        builder.HasIndex(x => new { x.StoreId, x.NationalId, x.CustomerType })
            .IsUnique();

        builder.HasIndex(x => x.FullName);

        builder.HasOne(x => x.CreditLimitPriceUnit)
            .WithMany()
            .HasForeignKey(x => x.CreditLimitPriceUnitId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
