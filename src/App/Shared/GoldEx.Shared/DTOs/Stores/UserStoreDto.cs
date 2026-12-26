using System;

namespace GoldEx.Shared.DTOs.Stores;

public class UserStoreDto
{
    public Guid Id { get; set; }
    public bool SmartTrayEnabled { get; set; }
    public bool AiEnabled { get; set; }
    public bool VitrineEnabled { get; set; }
    public bool BulkSmsEnabled { get; set; }
    public string Name { get; set; } = default!;
    public string Slug { get; set; } = default!;
    public string? LogoUrl { get; set; }
    public string? BackgroundImageUrl { get; set; }
    public string? CustomDomain { get; set; }
    public bool IsDefault { get; set; }
    public bool IsCurrent { get; set; }
}
