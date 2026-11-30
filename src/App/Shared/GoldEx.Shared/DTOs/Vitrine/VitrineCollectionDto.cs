namespace GoldEx.Shared.DTOs.Vitrine;

public record VitrineCollectionDto(Guid Id, string Title, string Slug, string? Description,
    string? CoverImageUrl, bool IsActive, int DisplayOrder, List<Guid> ProductIds);

public record SaveVitrineCollectionRequest(Guid? Id, string Title, string Slug,
    string? Description, string? CoverImageUrl, bool IsActive);
