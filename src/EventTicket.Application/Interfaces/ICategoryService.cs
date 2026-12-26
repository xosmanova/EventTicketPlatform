using EventTicket.Application.Common;
using EventTicket.Application.ViewModels;

namespace EventTicket.Application.Interfaces;

public interface ICategoryService
{
    Task<IReadOnlyList<CategoryViewModel>> GetAllAsync();

    Task<CategoryFormViewModel?> GetForEditAsync(int id);

    Task<OperationResult> CreateAsync(CategoryFormViewModel form);

    Task<OperationResult> UpdateAsync(int id, CategoryFormViewModel form);

    /// <summary>Deletes a category that no event uses.</summary>
    Task<OperationResult> DeleteAsync(int id);
}
