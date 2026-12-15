using System.ComponentModel.DataAnnotations;
using backend.Common;
using backend.Data;
using backend.Models;
using Microsoft.EntityFrameworkCore;

namespace backend.Challenges;

public record CategoryRequest([Required, MaxLength(100)] string Name);
public record CategoryResponse(int Id, string Name);

/// <summary>Categories (majors) that challenges are classified into (D34). Admins add and rename them.</summary>
public class CategoryService(AppDbContext db)
{
    public Task<List<CategoryResponse>> ListAsync(CancellationToken ct) =>
        db.Categories.AsNoTracking().OrderBy(c => c.Name).Select(c => new CategoryResponse(c.Id, c.Name)).ToListAsync(ct);

    public async Task<ServiceResult<CategoryResponse>> CreateAsync(CategoryRequest request, CancellationToken ct)
    {
        var name = request.Name.Trim();
        if (await NameTakenAsync(name, null, ct))
            return ServiceResult<CategoryResponse>.Fail(ServiceError.Conflict, "A category with this name already exists.");
        var category = new Category { Name = name };
        db.Categories.Add(category);
        await db.SaveChangesAsync(ct);
        return new CategoryResponse(category.Id, category.Name);
    }

    public async Task<ServiceResult<CategoryResponse>> RenameAsync(int id, CategoryRequest request, CancellationToken ct)
    {
        var category = await db.Categories.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (category is null)
            return ServiceResult<CategoryResponse>.Fail(ServiceError.NotFound, "Category not found.");
        var name = request.Name.Trim();
        if (await NameTakenAsync(name, id, ct))
            return ServiceResult<CategoryResponse>.Fail(ServiceError.Conflict, "A category with this name already exists.");
        category.Name = name;
        await db.SaveChangesAsync(ct);
        return new CategoryResponse(category.Id, category.Name);
    }

    private Task<bool> NameTakenAsync(string name, int? exceptId, CancellationToken ct)
    {
        var lowered = name.ToLowerInvariant();
        return db.Categories.AnyAsync(c => c.Name.ToLower() == lowered && c.Id != exceptId, ct);
    }
}

/// <summary>
/// Fills an empty Categories table with a starting list of majors at startup (D34). The AI service's
/// category names must match these; Admins can add or rename categories later.
/// </summary>
public static class CategorySeeder
{
    public static readonly string[] Defaults =
    [
        "Computer Science", "Software Engineering", "Computer Engineering", "Data Science and Artificial Intelligence",
        "Cybersecurity", "Information Systems", "Electrical Engineering", "Mechanical Engineering", "Civil Engineering",
        "Industrial Engineering", "Chemical Engineering", "Architecture", "Business Administration",
        "Accounting and Finance", "Marketing", "Economics", "Pharmacy", "Medicine", "Nursing", "Dentistry",
        "Biology", "Chemistry", "Law", "Graphic Design", "Media and Communication", "Education",
        "Languages and Translation"
    ];

    public static async Task SeedAsync(IServiceProvider services, ILogger logger, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (await db.Categories.AnyAsync(ct))
            return;
        db.Categories.AddRange(Defaults.Select(name => new Category { Name = name }));
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Seeded {Count} categories.", Defaults.Length);
    }
}
