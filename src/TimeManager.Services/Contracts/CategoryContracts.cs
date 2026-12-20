namespace TimeManager.Services.Contracts;

public sealed record CreateCategoryRequest(string Name, string ColorHex);

public sealed record UpdateCategoryRequest(string Name, string ColorHex);

public sealed record CategoryResponse(
    Guid Id,
    string Name,
    string ColorHex,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);
