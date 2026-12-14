using System.Text.RegularExpressions;
using GoldEx.Server.Infrastructure.Backups;

namespace GoldEx.Server.Application.Services;

// Only recognized tenant asset references may enter an archive.
// Store identity, license and current branding are deliberately preserved.
public static partial class StoreBackupAssets
{
    public const long MaxAssetBytes = 30L * 1024 * 1024;
    public const long MaxTotalAssetBytes = 32L * 1024 * 1024;

    [GeneratedRegex(@"^uploads/products/([0-9a-fA-F-]{36})\.(jpg|jpeg|png|webp|gif)$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex ProductPattern();
    [GeneratedRegex(@"^uploads/check-payments/([0-9a-fA-F-]{36})\.(jpg|jpeg|png|webp|gif|bmp)$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex CheckPattern();

    private static HashSet<string> Products(StoreDatabaseSnapshot data)
    {
        var urls = data.Tables["ProductImages"].EnumerateArray().Select(r => r.GetProperty("Url").GetString())
            .Concat(data.Tables["VitrineCollections"].EnumerateArray().Select(r => r.GetProperty("CoverImageUrl").GetString()));
        var result = new HashSet<string>(StringComparer.Ordinal);
        foreach (var url in urls.Where(x => !string.IsNullOrWhiteSpace(x)))
        {
            var path = url!.StartsWith('/') ? url[1..] : url;
            var match = ProductPattern().Match(path);
            if (!match.Success || !Guid.TryParseExact(match.Groups[1].Value, "D", out _))
                throw new InvalidDataException("Unrecognized local product asset.");
            result.Add(path);
        }
        return result;
    }

    private static HashSet<Guid> Payments(StoreDatabaseSnapshot data) => data.Tables["CheckPayments"].EnumerateArray()
        .Select(r => r.GetProperty("InvoicePaymentId").GetGuid()).ToHashSet();

    private static bool CheckBelongs(string path, HashSet<Guid> ids)
    {
        var match = CheckPattern().Match(path);
        return match.Success && Guid.TryParseExact(match.Groups[1].Value, "D", out var id) && ids.Contains(id);
    }

    public static void Validate(StoreDatabaseSnapshot data)
    {
        if (data.Assets is null) throw new InvalidDataException("Missing asset manifest.");
        var products = Products(data);
        var checks = Payments(data);
        var found = new HashSet<string>(StringComparer.Ordinal);
        var paymentFiles = new HashSet<Guid>();
        long size = 0;
        foreach (var (path, bytes) in data.Assets)
        {
            if (bytes is null || bytes.LongLength is <= 0 or > MaxAssetBytes ||
                (size += bytes.LongLength) > MaxTotalAssetBytes)
                throw new InvalidDataException("Asset size limit exceeded.");
            if (products.Contains(path)) { found.Add(path); continue; }
            if (!CheckBelongs(path, checks)) throw new InvalidDataException("Unexpected or foreign asset.");
            if (!paymentFiles.Add(Guid.Parse(Path.GetFileNameWithoutExtension(path))))
                throw new InvalidDataException("Ambiguous check image.");
        }
        if (!products.SetEquals(found)) throw new InvalidDataException("A referenced product image is missing.");
    }

    private static string Resolve(string root, string path)
    {
        if (!Path.IsPathFullyQualified(root) || path.Contains('\\') || path.Contains("..", StringComparison.Ordinal) ||
            !(ProductPattern().IsMatch(path) || CheckPattern().IsMatch(path)))
            throw new InvalidDataException("Invalid asset path.");
        var full = Path.GetFullPath(Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar)));
        var prefix = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)) + Path.DirectorySeparatorChar;
        if (!full.StartsWith(prefix, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            throw new InvalidDataException("Asset outside content root.");
        for (var parent = new FileInfo(full).Directory; parent is not null; parent = parent.Parent)
            if (parent.Exists && (parent.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Symbolic links are not allowed in asset paths.");
        if (File.Exists(full) && (File.GetAttributes(full) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Symbolic links are not allowed in asset paths.");
        return full;
    }

    private static async Task<byte[]> ReadAsync(string file, CancellationToken ct)
    {
        await using var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read,
            65536, FileOptions.Asynchronous | FileOptions.SequentialScan);
        if (input.Length is <= 0 or > MaxAssetBytes) throw new InvalidDataException("Invalid asset size.");
        var bytes = new byte[checked((int)input.Length)];
        await input.ReadExactlyAsync(bytes, ct);
        if (input.ReadByte() != -1) throw new IOException("Asset changed while reading.");
        return bytes;
    }

    private static IEnumerable<string> CheckPaths(string root, HashSet<Guid> ids)
    {
        var folder = Path.Combine(root, "uploads", "check-payments");
        if (!Directory.Exists(folder)) yield break;
        foreach (var id in ids)
        foreach (var file in Directory.EnumerateFiles(folder, id.ToString("D") + ".*", SearchOption.TopDirectoryOnly))
        {
            var path = "uploads/check-payments/" + Path.GetFileName(file);
            if (!CheckBelongs(path, ids)) throw new InvalidDataException("Unrecognized check image format.");
            yield return path;
        }
    }

    public static async Task<StoreDatabaseSnapshot> CaptureAsync(StoreDatabaseSnapshot data, string contentRoot, CancellationToken ct = default)
    {
        var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        long total = 0;
        foreach (var path in Products(data).Concat(CheckPaths(contentRoot, Payments(data))).Distinct(StringComparer.Ordinal))
        {
            var file = await ReadAsync(Resolve(contentRoot, path), ct);
            if ((total += file.LongLength) > MaxTotalAssetBytes) throw new InvalidDataException("Asset backup exceeds size limit.");
            files.Add(path, file);
        }
        var result = data with { FormatVersion = 2, Assets = files };
        Validate(result);
        return result;
    }

    public sealed record ChangePlan(Dictionary<string, byte[]?> Before, Dictionary<string, byte[]?> After);

    // Call only after the SQL engine validates all target keys and references.
    public static async Task<ChangePlan> PrepareAsync(StoreDatabaseSnapshot target, string contentRoot, CancellationToken ct = default)
    {
        Validate(target);
        var before = new Dictionary<string, byte[]?>(StringComparer.Ordinal);
        var after = new Dictionary<string, byte[]?>(StringComparer.Ordinal);
        var currentChecks = CheckPaths(contentRoot, Payments(target)).ToHashSet(StringComparer.Ordinal);
        long previousSize = 0;
        foreach (var path in target.Assets!.Keys.Concat(currentChecks).Distinct(StringComparer.Ordinal))
        {
            var full = Resolve(contentRoot, path);
            var old = File.Exists(full) ? await ReadAsync(full, ct) : null;
            var next = target.Assets.GetValueOrDefault(path);
            if (old is not null && (previousSize += old.LongLength) > MaxTotalAssetBytes)
                throw new InvalidDataException("Asset checkpoint exceeds size limit.");
            // Product URLs may be shared public references. Never overwrite or delete.
            if (ProductPattern().IsMatch(path) && old is not null && (next is null || !old.AsSpan().SequenceEqual(next)))
                throw new InvalidDataException("Immutable product image has conflicting content.");
            if (old is not null && next is not null && old.AsSpan().SequenceEqual(next)) continue;
            before.Add(path, old);
            after.Add(path, next);
        }
        return new(before, after);
    }

    public static async Task ApplyAsync(string root, IReadOnlyDictionary<string, byte[]?> files, CancellationToken ct = default)
    {
        foreach (var (path, bytes) in files.OrderBy(x => x.Key, StringComparer.Ordinal))
        {
            ct.ThrowIfCancellationRequested();
            var full = Resolve(root, path);
            if (bytes is null)
            {
                if (CheckPattern().IsMatch(path) && File.Exists(full)) File.Delete(full);
                continue;
            }
            if (File.Exists(full))
            {
                var old = await ReadAsync(full, ct);
                if (old.AsSpan().SequenceEqual(bytes)) continue;
                if (ProductPattern().IsMatch(path)) throw new InvalidDataException("Immutable product image changed.");
            }
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            var temporary = full + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536,
                    FileOptions.Asynchronous | FileOptions.WriteThrough))
                {
                    await stream.WriteAsync(bytes, ct);
                    await stream.FlushAsync(ct);
                    stream.Flush(true);
                }
                File.Move(temporary, full, overwrite: CheckPattern().IsMatch(path));
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
}
