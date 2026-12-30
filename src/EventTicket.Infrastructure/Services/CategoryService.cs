using EventTicket.Application.Common;
using EventTicket.Application.Interfaces;
using EventTicket.Application.Resources;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Entities;
using EventTicket.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace EventTicket.Infrastructure.Services;

public class CategoryService(AppDbContext db, IStringLocalizer<Texts> texts) : ICategoryService
{
    private string DuplicateMessage => texts["A category with this name already exists."];

    public async Task<IReadOnlyList<CategoryViewModel>> GetAllAsync() =>
        await db.Categories
            .OrderBy(c => c.Name)
            .Select(c => new CategoryViewModel { Id = c.Id, Name = c.Name, EventCount = c.Events.Count })
            .ToListAsync();

    public async Task<CategoryFormViewModel?> GetForEditAsync(int id) =>
        await db.Categories
            .Where(c => c.Id == id)
            .Select(c => new CategoryFormViewModel { Name = c.Name })
            .SingleOrDefaultAsync();

    public async Task<OperationResult> CreateAsync(CategoryFormViewModel form)
    {
        var name = form.Name.Trim();
        if (await db.Categories.AnyAsync(c => c.Name == name))
        {
            return OperationResult.Failure(DuplicateMessage);
        }

        db.Categories.Add(new Category { Name = name });
        await db.SaveChangesAsync();
        return OperationResult.Success();
    }

    public async Task<OperationResult> UpdateAsync(int id, CategoryFormViewModel form)
    {
        var category = await db.Categories.FindAsync(id);
        if (category is null)
        {
            return OperationResult.NotFound();
        }

        var name = form.Name.Trim();
        if (await db.Categories.AnyAsync(c => c.Id != id && c.Name == name))
        {
            return OperationResult.Failure(DuplicateMessage);
        }

        category.Name = name;
        await db.SaveChangesAsync();
        return OperationResult.Success();
    }

    public async Task<OperationResult> DeleteAsync(int id)
    {
        var category = await db.Categories.FindAsync(id);
        if (category is null)
        {
            return OperationResult.NotFound();
        }

        string inUseMessage = texts["This category cannot be deleted because events use it."];
        if (await db.Events.AnyAsync(e => e.CategoryId == id))
        {
            return OperationResult.Failure(inUseMessage);
        }

        try
        {
            db.Categories.Remove(category);
            await db.SaveChangesAsync();
            return OperationResult.Success();
        }
        catch (DbUpdateException)
        {
            // An event started using it after the check; the foreign key blocked the delete.
            return OperationResult.Failure(inUseMessage);
        }
    }
}
