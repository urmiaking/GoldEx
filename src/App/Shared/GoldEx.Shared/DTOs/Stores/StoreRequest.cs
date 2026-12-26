namespace GoldEx.Shared.DTOs.Stores;

public record StoreRequest(
    string Name,
    string Slug,
    byte[]? LogoContent,
    string? LogoExtension,
    byte[]? BackgroundImageContent,
    string? BackgroundImageExtension,
    bool IsActive,
    string? CustomDomain = null,
    bool? SmartTrayEnabled = null,
    bool? AiEnabled = null,
    bool? VitrineEnabled = null,
    bool? BulkSmsEnabled = null
);
