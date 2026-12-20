using Microsoft.EntityFrameworkCore;
using TimeManager.Data;
using TimeManager.Domain.Entities;
using TimeManager.Domain.Exceptions;
using TimeManager.Domain.Validation;
using TimeManager.Services.Contracts;

namespace TimeManager.Services.Services;

public interface ICategoryService
{
    Task<IReadOnlyList<CategoryResponse>> GetAllAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<CategoryResponse> GetByIdAsync(Guid userId, Guid categoryId, CancellationToken cancellationToken = default);
    Task<CategoryResponse> CreateAsync(Guid userId, CreateCategoryRequest request, CancellationToken cancellationToken = default);
    Task<CategoryResponse> UpdateAsync(Guid userId, Guid categoryId, UpdateCategoryRequest request, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid userId, Guid categoryId, CancellationToken cancellationToken = default);
}

public sealed class CategoryService : ICategoryService
{
    private readonly AppDbContext _db;
    private readonly TimeProvider _timeProvider;

    public CategoryService(AppDbContext db, TimeProvider timeProvider)
    {
        _db = db;
        _timeProvider = timeProvider;
    }

    public async Task<IReadOnlyList<CategoryResponse>> GetAllAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var categories = await _db.Categories
            .AsNoTracking()
            .Where(c => c.UserId == userId)
            .OrderBy(c => c.Name)
            .ToListAsync(cancellationToken);

        return categories.Select(Map).ToList();
    }

    public async Task<CategoryResponse> GetByIdAsync(Guid userId, Guid categoryId, CancellationToken cancellationToken = default)
    {
        var category = await _db.Categories
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == categoryId && c.UserId == userId, cancellationToken)
            ?? throw new NotFoundAppException("Category was not found.");

        return Map(category);
    }

    public async Task<CategoryResponse> CreateAsync(Guid userId, CreateCategoryRequest request, CancellationToken cancellationToken = default)
    {
        var (name, colorHex) = ValidateAndNormalize(request.Name, request.ColorHex);

        // Сравнение в памяти с OrdinalIgnoreCase гарантирует корректную работу для кириллицы/Unicode
        // независимо от локали БД (PostgreSQL или SQLite).
        var existingNames = await _db.Categories
            .AsNoTracking()
            .Where(c => c.UserId == userId)
            .Select(c => c.Name)
            .ToListAsync(cancellationToken);

        if (existingNames.Any(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new ConflictAppException($"Category '{name}' already exists.");
        }

        var nowUtc = _timeProvider.GetUtcNow();
        var category = new Category
        {
            UserId = userId,
            Name = name,
            ColorHex = colorHex,
            CreatedAtUtc = nowUtc,
            UpdatedAtUtc = nowUtc
        };

        _db.Categories.Add(category);
        await _db.SaveChangesAsync(cancellationToken);
        return Map(category);
    }

    public async Task<CategoryResponse> UpdateAsync(Guid userId, Guid categoryId, UpdateCategoryRequest request, CancellationToken cancellationToken = default)
    {
        var (name, colorHex) = ValidateAndNormalize(request.Name, request.ColorHex);

        var category = await _db.Categories
            .FirstOrDefaultAsync(c => c.Id == categoryId && c.UserId == userId, cancellationToken)
            ?? throw new NotFoundAppException("Category was not found.");

        var otherNames = await _db.Categories
            .AsNoTracking()
            .Where(c => c.UserId == userId && c.Id != categoryId)
            .Select(c => c.Name)
            .ToListAsync(cancellationToken);

        if (otherNames.Any(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new ConflictAppException($"Category '{name}' already exists.");
        }

        category.Name = name;
        category.ColorHex = colorHex;
        category.UpdatedAtUtc = _timeProvider.GetUtcNow();

        await _db.SaveChangesAsync(cancellationToken);
        return Map(category);
    }

    public async Task DeleteAsync(Guid userId, Guid categoryId, CancellationToken cancellationToken = default)
    {
        var category = await _db.Categories
            .FirstOrDefaultAsync(c => c.Id == categoryId && c.UserId == userId, cancellationToken)
            ?? throw new NotFoundAppException("Category was not found.");

        _db.Categories.Remove(category);
        await _db.SaveChangesAsync(cancellationToken);
    }

    private static (string Name, string ColorHex) ValidateAndNormalize(string? name, string? colorHex)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 80)
        {
            throw new ValidationAppException("Category name must be between 1 and 80 characters.");
        }

        if (!DomainRules.IsValidHexColor(colorHex))
        {
            throw new ValidationAppException("Category color must be a valid hex value like #3B82F6.");
        }

        return (name.Trim(), DomainRules.NormalizeHexColor(colorHex)!);
    }

    private static CategoryResponse Map(Category category) => new(
        category.Id,
        category.Name,
        category.ColorHex,
        category.CreatedAtUtc,
        category.UpdatedAtUtc);
}
