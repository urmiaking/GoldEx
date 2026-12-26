namespace GoldEx.Server.Infrastructure.Configurations;
internal static class BulkMobileColumn
{
    internal const string Name = "BulkSmsMobile";
    internal static string Sql()
    {
        var p = "TRANSLATE([PhoneNumber] COLLATE Latin1_General_100_BIN2,N'۰۱۲۳۴۵۶۷۸۹٠١٢٣٤٥٦٧٨٩',N'01234567890123456789')";
        foreach (var ch in new[] { " ", "-", "(", ")", "\u00a0", "\u200c" }) p = $"REPLACE({p},N'{ch}',N'')";
        var digits = $"RIGHT({p},10)";
        return $"CONVERT(varchar(11), CASE WHEN ((LEN({p})=11 AND LEFT({p},2)='09') OR (LEN({p})=13 AND LEFT({p},4)='+989') OR (LEN({p})=14 AND LEFT({p},5)='00989') OR (LEN({p})=12 AND LEFT({p},3)='989') OR (LEN({p})=10 AND LEFT({p},1)='9')) AND {digits} COLLATE Latin1_General_100_BIN2 NOT LIKE '%[^0-9]%' THEN '0'+{digits} END)";
    }
}